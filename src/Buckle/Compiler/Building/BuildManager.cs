using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Buckle.CodeAnalysis;
using Buckle.Diagnostics;
using Diagnostics;

namespace Buckle.Building;

public sealed class BuildManager {
    private readonly BuildState _state;

    public BuildManager(string processName, BuildState state) {
        _state = state;

        compiler = new Compiler(new CompilerState()) {
            me = processName
        };
    }

    public Compiler compiler { get; }

    public void CompileBuildScript(string cacheDirectoryToCreate, CacheIndex index) {
        var outputFilename = _state.dllPath;

        var task = new FileState() {
            inputFileName = _state.buildScript,
            outputFilename = outputFilename,
            stage = CompilerStage.Raw,
            fileContent = new FileContent() {
                text = _state.buildScriptText
            }
        };

        var compilerState = new CompilerState() {
            buildMode = BuildMode.Dotnet,
            moduleName = "build",
            references = Compiler.ResolveLibraryLevel(2, noStdLib: _state.noStdLib),
            debugMode = false,
            diagnosticOptions = new TaskDiagnosticOptions() {
                severity = DiagnosticSeverity.Error,
                warningLevel = 1,
                includeWarnings = [],
                excludeWarnings = [],
                includeWarningsAsErrors = [],
                excludeWarningsAsErrors = [],
            },
            finishStage = CompilerStage.Finished,
            outputFilename = outputFilename,
            tasks = [task],
            noOut = false,
            arguments = [],
            projectType = OutputKind.DynamicallyLinkedLibrary,
            verboseMode = _state.showInfo,
            reducedVerboseMode = _state.showInfo,
            verbosePath = null,
            time = _state.showTime,
            concurrentBuild = false,
            maxCores = 1,
            entryName = null,
            noStdLib = _state.noStdLib,
            noBootStrap = false,
            skipTemplateMetadata = true,
            noTemplateMetadata = false,
            noNtvLib = _state.noNtvLib,
            preprocessorSymbols = _state.preprocessorSymbols,
        };

        compiler.state = compilerState;

        Directory.CreateDirectory(cacheDirectoryToCreate);

        if (compiler.Compile() != 0) {
            Directory.Delete(cacheDirectoryToCreate);
            return;
        }

        var copiedCorePath = Path.Join(cacheDirectoryToCreate, "Belte.Core.dll");

        File.Copy(Path.Join(Compiler.GetCompilerBaseDirectory(), "Belte.Core.dll"), copiedCorePath);

        var sizeInBytes = new FileInfo(outputFilename).Length + new FileInfo(copiedCorePath).Length;

        var meta = new CacheMetadata {
            lastAccess = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            sizeBytes = sizeInBytes
        };

        var options = new JsonSerializerOptions {
            WriteIndented = false
        };

        var json = JsonSerializer.Serialize(meta, options);

        File.WriteAllText(_state.metaPath, json);

        AddCacheEntry(_state.buildDirectory, index, outputFilename, meta);

        // TODO Reusing data causes bugs, but if we can get it working it would be more performant
        // TODO Update: because we no longer use a CorLibrary unless evaluating and build scripts are never evaluated, this should do nothing?
        compiler.InvalidateCorLibraryCache();
    }

    private static void AddCacheEntry(
        string cacheRoot,
        CacheIndex index,
        string entryPath,
        CacheMetadata meta) {
        var entry = new CacheIndexEntry {
            path = entryPath,
            lastAccess = meta.lastAccess,
            sizeBytes = meta.sizeBytes
        };

        index.entries[entryPath] = entry;
        index.totalSizeBytes += meta.sizeBytes;

        SaveIndex(cacheRoot, index);
    }

    public static void SaveIndex(string cacheRoot, CacheIndex index) {
        var indexPath = Path.Combine(cacheRoot, "index.json");

        File.WriteAllText(indexPath,
            JsonSerializer.Serialize(index, new JsonSerializerOptions {
                WriteIndented = false
            })
        );
    }

    public Builder RunBuildScript(DiagnosticQueue<Diagnostic> diagnostics) {
        var builder = new Builder(isRootBuilder: true);

        var assembly = Assembly.LoadFrom(_state.dllPath);
        var buildMethod = assembly.GetTypes()
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
            .FirstOrDefault(m => (m.Name == "Build" || m.Name.StartsWith("<Main>ss__Build")) &&
                (m.GetParameters().Length == 1 || m.GetParameters().Length == 2) &&
                typeof(Builder).IsAssignableFrom(m.GetParameters()[0].ParameterType));

        if (buildMethod is not null && (buildMethod.IsGenericMethod || buildMethod.ReturnType != typeof(void)))
            buildMethod = null;

        if (buildMethod is not null && buildMethod.GetParameters().Length == 2) {
            var parameterType = buildMethod.GetParameters()[1].ParameterType;

            if (!typeof(string[]).IsAssignableFrom(parameterType)) {
                var coreAssembly = GetOrLoadCoreAssembly();
                var arrayType = coreAssembly.GetTypes().FirstOrDefault(t => t.FullName == "Array`1");

                if (arrayType is null) {
                    buildMethod = null;
                } else {
                    arrayType = arrayType.MakeGenericType(typeof(string));

                    if (!arrayType.IsAssignableFrom(parameterType))
                        buildMethod = null;
                }
            }
        }

        if (buildMethod is null) {
            diagnostics.Push(Error.NoBuildMethod());
            // TODO We could hook into the compilation of the script to check for the correct symbols instead of doing this post-hoc
            // But this approach has the benefit of not having to touch the main compiler APIs

            // TODO these should be here
            // File.Delete(_state.dllPath);
            // File.Delete(_state.metaPath);
        } else {
            if (buildMethod.GetParameters().Length == 1)
                buildMethod.Invoke(null, [builder]);
            else
                buildMethod.Invoke(null, [builder, FormatArguments(buildMethod)]);
        }

        return builder;
    }

    public void RunPostScript(BuildResult buildResult) {
        var assembly = Assembly.LoadFrom(_state.dllPath);
        var postMethod = assembly.GetTypes()
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
            .FirstOrDefault(m => (m.Name == "Post" || m.Name.StartsWith("<Main>ss__Post")) &&
                m.GetParameters().Length == 1 &&
                typeof(BuildResult).IsAssignableFrom(m.GetParameters()[0].ParameterType));

        if (postMethod is not null && (postMethod.IsGenericMethod || postMethod.ReturnType != typeof(void)))
            postMethod = null;

        postMethod?.Invoke(null, [buildResult]);
    }

    private static Assembly GetOrLoadCoreAssembly() {
        var loadedAssemblies = AppDomain.CurrentDomain.GetAssemblies();
        var candidates = loadedAssemblies
            .Where(a => a.GetName().Name.Equals("Belte.Core", StringComparison.OrdinalIgnoreCase));

        if (candidates.Count() == 1)
            return candidates.Single();

        return Assembly.LoadFrom(Path.Join(Compiler.GetCompilerBaseDirectory(), "Belte.Core.dll"));
    }

    private object FormatArguments(MethodInfo buildMethod) {
        Debug.Assert(buildMethod.GetParameters().Length == 2);
        var parameterType = buildMethod.GetParameters()[1].ParameterType;

        if (typeof(string[]).IsAssignableFrom(parameterType))
            return _state.arguments;

        return Activator.CreateInstance(parameterType, _state.arguments.Length, _state.arguments);
    }
}
