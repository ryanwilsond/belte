using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Buckle.CodeAnalysis;
using Buckle.CodeAnalysis.Emitting;
using Buckle.CodeAnalysis.Syntax;
using Buckle.CodeAnalysis.Text;
using Buckle.Diagnostics;
using Buckle.Libraries;
using Buckle.Utilities;
using Diagnostics;
using Microsoft.CodeAnalysis.PooledObjects;
using Shared;

namespace Buckle;

/// <summary>
/// Handles compiling and handling a single <see cref="CompilerState" />.
/// </summary>
public sealed class Compiler {
    private const int SuccessExitCode = 0;
    private const int ErrorExitCode = 1;
    private const int FatalExitCode = 2;

    // TODO Maybe move this somewhere else
    internal const int BelteMetadataVersion = 1;

    private Compilation _lazyCorLibrary;
    private BelteDiagnosticQueue _lazyCorLibraryDiagnostics;
    private bool _lazyCorLibraryIsSet;
    private Compilation _compilation;

    private CompilationOptions _options => new CompilationOptions(
        // From profiling we found:
        //      1) Interpreter is almost always the slowest option
        //      2) Evaluator is only better than Executor for trivially simple programs
        buildMode: state.buildMode == BuildMode.AutoRun ? BuildMode.Execute : state.buildMode,
        outputKind: state.projectType,
        arguments: state.arguments,
        isScript: false,
        enableOutput: !state.noOut,
        references: state.references,
        concurrentBuild: state.concurrentBuild,
        maxCoreCount: state.maxCores,
        optimizationLevel: state.debugMode ? OptimizationLevel.Debug : OptimizationLevel.Release,
        entryName: state.entryName,
        noStdLib: state.noStdLib,
        globalDiagnosticOptions: state.diagnosticOptions,
        localDiagnosticOptions: state.taskDiagnosticOptions,
        excludeWritingTemplateMetadata: state.skipTemplateMetadata,
        excludeReadingTemplateMetadata: state.noTemplateMetadata,
        evaluatorStrictExceptionMode: true,
        noNtvLib: state.noNtvLib,
        time: state.time,
        generateSynthesizedCodeFile: state.includeSynthesizedCodeFile || state.verboseMode,
        synthesizedCodePath: state.synthesizedCodePath ?? state.verbosePath
    );

    /// <summary>
    /// Creates a new <see cref="Compiler" />, state needs to be set separately.
    /// </summary>
    public Compiler(CompilerState state) {
        this.state = state;
    }

    /// <summary>
    /// Compiler specific state that determines what to compile and how.
    /// Required to compile.
    /// </summary>
    public CompilerState state { get; set; }

    /// <summary>
    /// The name of the compiler (usually displayed with diagnostics).
    /// </summary>
    public string me { get; set; }

    /// <summary>
    /// The diagnostics from the most recent compiler operation.
    /// </summary>
    public BelteDiagnosticQueue diagnostics { get; private set; } = new BelteDiagnosticQueue();

    /// <summary>
    /// The exceptions from the most recent evaluation.
    /// </summary>
    public List<Exception> exceptions { get; private set; } = [];

    /// <summary>
    /// Handles compiling, assembling, and linking of a set of files.
    /// </summary>
    /// <returns>Error code, 0 = success.</returns>
    public int Compile() {
        diagnostics.Clear();

        if (state.noStdLib || state.noBootStrap)
            // In cases where the build script target has different cor library options than the build script itself,
            // we need to invalidate the stored cor library in the compiler to force it to rebuild with the new options
            InvalidateCorLibraryCache();

        if (state.buildMode.RunsImmediately())
            InternalInterpreter();
        else
            InternalCompiler();

        return CalculateExitCode(diagnostics);
    }

    /// <summary>
    /// Gets the install location of the compiler.
    /// This should be used instead of AppContext.BaseDirectory in most cases.
    /// </summary>
    public static string GetCompilerBaseDirectory() {
        var compilerDirectory = Path.GetDirectoryName(typeof(Compiler).Assembly.Location);

        // Not always true, but usually true
        // Debug.Assert(PathUtilities.PathsEqual(AppContext.BaseDirectory, compilerDirectory));

        Debug.Assert(File.Exists(Path.Join(compilerDirectory, "Compiler.dll")));
        return compilerDirectory;
    }

    /// <summary>
    /// Gets .NET library paths for a given library level.
    /// </summary>
    public static string[] ResolveLibraryLevel(int l, bool noStdLib) {
        if (l < 0 && noStdLib)
            return [];

        var tfm = DotnetReferenceResolver.GetTFM();
        var refPackPath = DotnetReferenceResolver.ResolveNetCoreAppRefPath(tfm, out _);

        var references = new List<string>();
        var compilerBaseDirectory = GetCompilerBaseDirectory();

        if (!noStdLib)
            references.Add(Path.Join(compilerBaseDirectory, "Belte.Core.dll"));

        if (l == 0 || l == 1) {
            references.Add(Path.Join(refPackPath, "System.Runtime.dll"));
            references.Add(Path.Join(refPackPath, "System.IO.dll"));
            references.Add(Path.Join(refPackPath, "System.Console.dll"));
            references.Add(Path.Join(refPackPath, "System.Runtime.InteropServices.dll"));
        }

        if (l >= 1) {
            references.Add(Path.Join(compilerBaseDirectory, "Compiler.dll"));
            references.Add(Path.Join(compilerBaseDirectory, "Diagnostics.dll"));
            references.Add(Path.Join(compilerBaseDirectory, "Shared.dll"));
        }

        if (l == 1) {
            references.Add(Path.Join(refPackPath, "System.Collections.Immutable.dll"));
            references.Add(Path.Join(refPackPath, "System.Collections.dll"));
        }

        if (l >= 2)
            references.AddRange(Directory.EnumerateFiles(refPackPath, "*.dll"));

        return references.ToArray();
    }

    /// <summary>
    /// Adds diagnostics from compiling the native libraries to the given queue.
    /// </summary>
    public void AddLibraryErrors(BelteDiagnosticQueue libraryDiagnostics) {
        diagnostics.PushRange(libraryDiagnostics.Errors());
        diagnostics.Push(Fatal.LibraryError());
    }

    /// <summary>
    /// Removes the cached cor library so it is rebuilt on the next compilation.
    /// </summary>
    public void InvalidateCorLibraryCache() {
        _lazyCorLibraryIsSet = false;
        _lazyCorLibrary = null;
        _lazyCorLibraryDiagnostics = null;
    }

    public Compilation GetMostRecentCompilation() {
        return _compilation;
    }

    private static int CalculateExitCode(BelteDiagnosticQueue diagnostics) {
        var worst = SuccessExitCode;

        foreach (Diagnostic diagnostic in diagnostics) {
            if (diagnostic.info.severity == DiagnosticSeverity.Error)
                worst = ErrorExitCode;
        }

        return worst;
    }

    private BelteDiagnosticQueue GetCorLibrary(out Compilation compilation) {
        if (!_lazyCorLibraryIsSet) {
            var options = _options;
            var corLibrary = LibraryHelpers.LoadLibraries(
                options.buildMode,
                options.concurrentBuild,
                options.maxCoreCount,
                explicitLibraryLevel: state.l,
                noStdLib: state.noStdLib || state.noBootStrap,
                includeAllNativeFiles: state.noBootStrap,
                parseOptions: CreateParseOptions(options.buildMode, state.debugMode, state.preprocessorSymbols)
            );

            if (corLibrary is null) {
                Interlocked.Exchange(ref _lazyCorLibraryIsSet, true);
            } else {
                var corLibraryDiagnostics = corLibrary.GetDiagnostics();

                if (Interlocked.CompareExchange(ref _lazyCorLibraryIsSet, true, false) == false) {
                    Interlocked.Exchange(ref _lazyCorLibrary, corLibrary);
                    Interlocked.Exchange(ref _lazyCorLibraryDiagnostics, corLibraryDiagnostics);
                }
            }
        }

        compilation = _lazyCorLibrary;
        return _lazyCorLibraryDiagnostics;
    }

    private void ReportAndReturnLibraryErrors() {
        Debug.Assert(_lazyCorLibrary is not null);
        diagnostics.PushRange(_lazyCorLibraryDiagnostics);
        diagnostics.Push(Fatal.LibraryError());
    }

    private void InternalInterpreter() {
        var timer = state.time ? Stopwatch.StartNew() : null;
        var textLength = 0;
        var textsCount = 0;

        foreach (var task in state.tasks) {
            if (task.fileContent.text is not null) {
                textLength += task.fileContent.text.Length;
                textsCount++;
            }
        }

        var options = _options;
        var buildMode = options.buildMode;

        if (buildMode is BuildMode.Evaluate or BuildMode.Execute or BuildMode.Emulate) {
            if (GetCorLibrary(out var corLibrary)?.AnyErrors() == true) {
                ReportAndReturnLibraryErrors();
                return;
            }

            var libTime = LogLibraryLoadTime(timer);

            var syntaxTrees = CreateSyntaxTrees(CompilerStage.Finished, buildMode);
            _compilation = Compilation.Create(state.moduleName, options, corLibrary, syntaxTrees);

            var parseDiagnostics = _compilation.GetParseDiagnostics()
                .ApplyTransformations(state.diagnosticOptions, state.taskDiagnosticOptions);

            if (parseDiagnostics.AnyErrors()) {
                diagnostics.PushRange(parseDiagnostics);
                return;
            }

            LogParseTime(timer, libTime, syntaxTrees.Length);

            void Wrapper(object parameter) {
                if (buildMode == BuildMode.Execute) {
                    diagnostics.PushRange(_compilation.Execute(
                        state.verboseMode,
                        state.time,
                        state.verbosePath,
                        state.reducedVerboseMode
                    ));
                } else if (buildMode == BuildMode.Evaluate) {
                    var result = _compilation.Evaluate(
                        (ValueWrapper<bool>)parameter,
                        state.verboseMode,
                        state.time,
                        state.verbosePath,
                        state.reducedVerboseMode
                    );

                    exceptions = result.exceptions;
                    diagnostics.PushRange(result.diagnostics);
                } else {
                    Debug.Assert(buildMode == BuildMode.Emulate);
                    diagnostics.PushRange(_compilation.Emulate(
                        state.verboseMode,
                        state.time,
                        state.verbosePath,
                        state.reducedVerboseMode
                    ));
                }
            }

            if (buildMode == BuildMode.Execute)
                Wrapper(false);
            else
                InternalInterpreterStart(Wrapper);
        } else {
            Debug.Assert(buildMode == BuildMode.Interpret);
            Debug.Assert(state.tasks.Length == 1, "multiple tasks while in script mode");

            if (GetCorLibrary(out var corLibrary)?.AnyErrors() == true) {
                ReportAndReturnLibraryErrors();
                return;
            }

            var libTime = LogLibraryLoadTime(timer);

            ref var task = ref state.tasks[0];
            var sourceText = new StringText(task.inputFileName, SourceText.DefaultEncoding, task.fileContent.text);

            var syntaxTree = new SyntaxTree(
                sourceText,
                SourceCodeKind.Regular,
                CreateParseOptions(options.buildMode, state.debugMode, state.preprocessorSymbols)
            );

            task.stage = CompilerStage.Finished;

            _compilation = Compilation.CreateScript(state.moduleName, options, syntaxTree, corLibrary);

            var parseDiagnostics = _compilation.GetParseDiagnostics()
                .ApplyTransformations(state.diagnosticOptions, state.taskDiagnosticOptions);

            if (parseDiagnostics.AnyErrors()) {
                diagnostics.PushRange(_compilation.GetParseDiagnostics());
                return;
            }

            LogParseTime(timer, libTime, 1);

            void Wrapper(object parameter) {
                var result = _compilation.Interpret((ValueWrapper<bool>)parameter, state.time);
                diagnostics.PushRange(result.diagnostics);
            }

            InternalInterpreterStart(Wrapper);
        }

        LogCompilationTime(timer);
    }

    private void InternalCompiler() {
        var timer = state.time ? Stopwatch.StartNew() : null;

        if (GetCorLibrary(out var corLibrary)?.AnyErrors() == true) {
            ReportAndReturnLibraryErrors();
            return;
        }

        var libTime = LogLibraryLoadTime(timer);

        var syntaxTrees = CreateSyntaxTrees(CompilerStage.Compiled, state.buildMode);
        _compilation = Compilation.Create(state.moduleName, _options, corLibrary, syntaxTrees);

        var parseDiagnostics = _compilation.GetParseDiagnostics()
            .ApplyTransformations(state.diagnosticOptions, state.taskDiagnosticOptions);

        if (parseDiagnostics.AnyErrors()) {
            diagnostics.PushRange(parseDiagnostics);
            return;
        }

        LogParseTime(timer, libTime, syntaxTrees.Length);

        diagnostics.PushRange(_compilation.Emit(
            state.outputFilename,
            state.time,
            state.verboseMode,
            state.verbosePath,
            state.reducedVerboseMode
        ));

        LogCompilationTime(timer);
    }

    private SyntaxTree[] CreateSyntaxTrees(CompilerStage stageToSet, BuildMode buildMode) {
        var tasks = state.tasks;
        var length = tasks.Length;
        var builder = new SyntaxTree[length];

        var parseOptions = CreateParseOptions(buildMode, state.debugMode, state.preprocessorSymbols);

        if (state.concurrentBuild) {
            Parallel.For(0, length, new ParallelOptions { MaxDegreeOfParallelism = state.maxCores }, i => {
                var task = tasks[i];

                if (task.stage == CompilerStage.Raw)
                    builder[i] = SyntaxTree.Load(task.inputFileName, task.fileContent.text, parseOptions);
            });
        } else {
            for (var i = 0; i < length; i++) {
                var task = tasks[i];

                if (task.stage == CompilerStage.Raw)
                    builder[i] = SyntaxTree.Load(task.inputFileName, task.fileContent.text, parseOptions);
            }
        }

        var count = 0;

        for (var i = 0; i < length; i++) {
            ref var task = ref tasks[i];

            if (builder[i] is not null) {
                builder[count++] = builder[i];
                task.stage = stageToSet;
            }
        }

        Array.Resize(ref builder, count);
        return builder;
    }

    private void LogParseTime(Stopwatch timer, long libTime, int count) {
        if (timer is null)
            return;

        Log(timer, $"Loaded {count} syntax tree in {timer.ElapsedMilliseconds - libTime} ms");
    }

    private long LogLibraryLoadTime(Stopwatch timer) {
        if (timer is null)
            return 0;

        var libTime = timer.ElapsedMilliseconds;

        Log(timer, $"Loaded the Standard Library in {libTime} ms");

        return libTime;
    }

    private void LogCompilationTime(Stopwatch timer) {
        if (timer is null)
            return;

        Log(timer, $"Total compilation time: {timer.ElapsedMilliseconds} ms");
    }

    private void Log(Stopwatch timer, string message) {
        if (state.time) {
            timer.Stop();
            diagnostics.Push(new BelteDiagnostic(DiagnosticSeverity.Debug, message));
            timer.Start();
        }
    }

    private void InternalInterpreterStart(Action<object> wrapper) {
        ValueWrapper<bool> abort = false;

        void CtrlCHandler(object sender, ConsoleCancelEventArgs args) {
            abort.Value = true;
            args.Cancel = true;
        }

        Console.CancelKeyPress += new ConsoleCancelEventHandler(CtrlCHandler);

        var wrapperReference = new ParameterizedThreadStart(wrapper);
        var wrapperThread = new Thread(wrapperReference) {
            Name = "Compiler.InternalInterpreterStart"
        };

        wrapperThread.Start(abort);
        wrapperThread.Join();
    }

    internal static ParseOptions CreateParseOptions(BuildMode buildMode, bool debugMode, string[] preprocessorSymbols) {
        var buildModeSymbol = buildMode switch {
            BuildMode.Evaluate or BuildMode.Repl => "EVALUATING",
            BuildMode.Execute => "EXECUTING",
            BuildMode.CSharpTranspile => "TRANSPILING",
            BuildMode.Dotnet => "EMITTING",
            BuildMode.Interpret => "INTERPRETING",
            BuildMode.Independent => "INDEPENDENT",
            BuildMode.Emulate => "EMULATING",
            _ or BuildMode.AutoRun => throw ExceptionUtilities.UnexpectedValue(buildMode)
        };

        var builder = ArrayBuilder<string>.GetInstance();
        builder.Add(debugMode ? "DEBUG" : "RELEASE");
        builder.Add(buildModeSymbol);

        if (preprocessorSymbols is not null)
            builder.AddRange(preprocessorSymbols);

        return new ParseOptions(builder.ToImmutableAndFree());
    }
}
