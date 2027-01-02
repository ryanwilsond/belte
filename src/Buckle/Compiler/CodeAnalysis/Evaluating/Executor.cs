using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Threading;
using System.Threading.Tasks;
using Buckle.CodeAnalysis.Binding;
using Buckle.CodeAnalysis.CodeGeneration;
using Buckle.CodeAnalysis.Display;
using Buckle.CodeAnalysis.Symbols;
using Buckle.CodeAnalysis.Text;
using Buckle.Diagnostics;
using Buckle.Libraries;
using Buckle.Utilities;
using Diagnostics;
using Microsoft.CodeAnalysis.PooledObjects;
using Shared;

namespace Buckle.CodeAnalysis.Evaluating;

internal sealed partial class Executor : ModuleBuilder {
    private const string MainWrapperName = "<ExecutorMain>";

    public static readonly Random Random = new Random();
    public static GraphicsHandler GraphicsHandler;
    public static object Program;

    private static readonly Dictionary<string, Assembly> AssemblyCache = [];

    private const string DynamicAssemblyName = "DynamicBoundTreeAssembly";

    private readonly ExecutorMode _mode;
    private readonly Compilation _compilation;
    private readonly BoundProgram _program;
    private readonly ImmutableArray<NamedTypeSymbol> _topLevelTypes;
    private readonly ImmutableArray<NamedTypeSymbol> _linearNestedTypes;
    private readonly ImmutableDictionary<MethodSymbol, BoundBlockStatement> _methodBodies;

    private readonly Dictionary<SpecialType, Type> _specialTypes = new Dictionary<SpecialType, Type>{
        { SpecialType.Object, typeof(object) },
        { SpecialType.Any, typeof(object) },
        { SpecialType.Bool, typeof(bool) },
        { SpecialType.WinBool, typeof(int) },
        { SpecialType.Int, typeof(long) },
        { SpecialType.Int8, typeof(sbyte) },
        { SpecialType.Int16, typeof(short) },
        { SpecialType.Int32, typeof(int) },
        { SpecialType.Int64, typeof(long) },
        { SpecialType.UInt8, typeof(byte) },
        { SpecialType.UInt16, typeof(ushort) },
        { SpecialType.UInt32, typeof(uint) },
        { SpecialType.UInt64, typeof(ulong) },
        { SpecialType.Decimal, typeof(double) },
        { SpecialType.Float32, typeof(float) },
        { SpecialType.Float64, typeof(double) },
        { SpecialType.IntPtr, typeof(IntPtr) },
        { SpecialType.UIntPtr, typeof(UIntPtr) },
        { SpecialType.Nullable, typeof(Nullable<>) },
        { SpecialType.Char, typeof(char) },
        { SpecialType.Void, typeof(void) },
        { SpecialType.Type, typeof(Type) },
        { SpecialType.String, typeof(string) },
        { SpecialType.Array, typeof(Array) },
    };

    private readonly Dictionary<TypeSymbol, TypeBuilder> _types = [];
    private readonly Dictionary<NamedTypeSymbol, Type> _bakedTypes = [];
    private readonly ConcurrentDictionary<TypeSymbol, EnumBuilder> _workingEnums = [];
    private readonly ConcurrentDictionary<TypeSymbol, TypeBuilder> _workingNestedEnums = [];
    private readonly ConcurrentDictionary<TypeSymbol, Type> _enums = [];
    private readonly ConcurrentDictionary<MethodSymbol, MethodInfo> _methods = [];
    private readonly ConcurrentDictionary<MethodSymbol, Type[]> _methodTypeParameters = [];
    private readonly ConcurrentDictionary<MethodSymbol, ConstructorInfo> _constructors = [];
    private readonly ConcurrentDictionary<ConstructorBuilder, (MethodSymbol, BoundBlockStatement)> _constructorBodies = [];
    private readonly ConcurrentDictionary<FieldSymbol, FieldInfo> _fields = [];
    private readonly ConcurrentDictionary<PropertySymbol, PropertyBuilder> _properties = [];

    private readonly System.Reflection.Emit.ModuleBuilder _moduleBuilder;
    private readonly bool _graphicsEnabled;
    private readonly string[] _arguments;
    private readonly MethodSymbol _entryPoint;
    private readonly BelteDiagnosticQueue _diagnostics;

    private NamedTypeSymbol _programNamedType;
    private Type _programType;
    private Dictionary<string, MethodInfo> _stlMap;
    private bool _graphicsInitialized;
    private StringWriter _logger;
    private volatile bool _reportedGraphicsCall;

    private MethodInfo _mainWrapper;
    private CustomAttributeBuilder _lazyBoolMarshalAttribute;

    internal FieldInfo randomField;
    internal FieldInfo graphicsHandlerField;
    internal FieldInfo programField;

    internal Executor(
        BoundProgram program,
        string[] arguments,
        BelteDiagnosticQueue diagnostics,
        ExecutorMode mode = ExecutorMode.Normal) {
        _mode = mode;
        _arguments = arguments;
        _program = program;
        _compilation = program.compilation;
        _diagnostics = diagnostics;
        _graphicsEnabled = _compilation.options.outputKind == OutputKind.GraphicsApplication;

        _topLevelTypes = program.GetTypesToEmit(
            noStdLib: _compilation.options.noStdLib,
            includePrevious: mode == ExecutorMode.Normal
        );

        var assemblyName = new AssemblyName(DynamicAssemblyName);
        var assemblyBuilder = AssemblyBuilder.DefineDynamicAssembly(assemblyName, AssemblyBuilderAccess.Run);
        _moduleBuilder = assemblyBuilder.DefineDynamicModule("MainModule");

        var linearBuilder = ArrayBuilder<NamedTypeSymbol>.GetInstance();

        foreach (var set in _program.nestedTypes)
            linearBuilder.AddRange(set.Value);

        _linearNestedTypes = linearBuilder.ToImmutable();
        _methodBodies = program.GetMethodsToEmit().ToImmutableDictionary(pair => pair.Item1, pair => pair.Item2);

        _entryPoint = _program.entryPoint;
    }

    internal object Execute(bool verbose, bool logTime, string verbosePath, bool noArtifacts) {
        var timer = logTime ? Stopwatch.StartNew() : null;
        _logger = (verbose && !noArtifacts) ? new StringWriter() : null;

        var entryPoint = _entryPoint;

        if (entryPoint is null)
            return null;

        if (_graphicsEnabled && _graphicsInitialized &&
            !(entryPoint.returnsVoid || entryPoint.returnType.specialType == SpecialType.Int32)) {
            _diagnostics.Push(Error.IncompatibleEntryPointReturn(entryPoint.location, entryPoint));
            return null;
        }

        _programNamedType = entryPoint.containingType;
        graphicsHandlerField = typeof(Executor).GetField("GraphicsHandler", BindingFlags.Public | BindingFlags.Static);

        EmitInternal();

        if (_diagnostics.AnyErrors())
            return null;

        if (!_programNamedType.isStatic) {
            Program = Activator.CreateInstance(_programType);
            programField = typeof(Executor).GetField("Program");
        }

        if (_graphicsEnabled && _graphicsInitialized)
            GraphicsHandler = new GraphicsHandler(null, false, false);

        var mainMethod = GetEntryPoint();
        Debug.Assert(mainMethod is not null);

        if (_graphicsEnabled && _graphicsInitialized && _program.updatePoint is not null) {
            var updateMethod = _programType.GetMethod(
                _program.updatePoint.name,
                _programNamedType.isStatic
                    ? BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static
                    : BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
            );

            var updateAction = (Action<double>)Delegate.CreateDelegate(typeof(Action<double>), Program, updateMethod);
            GraphicsHandler.SetExecuteHandler(updateAction);
        }

        if (logTime) {
            timer.Stop();

            if (verbose && !noArtifacts && _compilation.options.enableOutput) {
                var assemblyName = $"{DynamicAssemblyName}.g.dll";
                var assemblyPath = verbosePath is null ? assemblyName : Path.Combine(verbosePath, assemblyName);
                Console.WriteLine($"Dumping dynamic executor assembly to \"{assemblyPath}\"");

                try {
                    var generator = new Lokad.ILPack.AssemblyGenerator();
                    generator.GenerateAssembly(_programType.Assembly, assemblyPath);
                } catch (Exception e) {
                    // Don't let Lokad's bugs crash our program, fallback
                    Console.WriteLine($"\tError: Failed to generate dynamic assembly! Exception caught: {e}");
                    Console.WriteLine("\tFalling back to manual IL logger");
                    var logName = $"{DynamicAssemblyName}.txt";
                    var logPath = verbosePath is null ? logName : Path.Combine(verbosePath, logName);
                    Console.WriteLine($"\tWriting IL log to \"{logPath}\"");

                    using var streamWriter = new StreamWriter(logPath);
                    streamWriter.Write(_logger);
                }
            }

            _diagnostics.Push(new BelteDiagnostic(
                DiagnosticSeverity.Debug,
                $"Emitted the program in {timer.ElapsedMilliseconds} ms"
            ));

            timer.Restart();
        }

        if (!_compilation.options.enableOutput)
            return null;

        System.Runtime.Loader.AssemblyLoadContext.Default.Resolving += (context, assemblyName) => {
            var path = Path.Combine(
                Compiler.GetCompilerBaseDirectory(),
                assemblyName.Name + ".dll"
            );

            return File.Exists(path)
                ? context.LoadFromAssemblyPath(path)
                : null;
        };

        object result;

        if (_graphicsEnabled && _graphicsInitialized) {
            if (_program.entryPoint.parameterCount == 0 && _program.entryPoint.returnsVoid) {
                var mainAction = (Action)Delegate.CreateDelegate(typeof(Action), Program, mainMethod);
                GraphicsHandler.SetExecuteMain(mainAction);
            } else if (_program.entryPoint.parameterCount == 0) {
                var mainAction = (Func<int>)Delegate.CreateDelegate(typeof(Func<int>), Program, mainMethod);
                GraphicsHandler.SetExecuteMain(mainAction);
            } else if (_program.entryPoint.parameterCount == 1 && _program.entryPoint.returnsVoid) {
                var mainAction = (Action<string[]>)Delegate.CreateDelegate(typeof(Action<string[]>), Program, mainMethod);
                GraphicsHandler.SetExecuteMain(mainAction, _arguments);
            } else if (_program.entryPoint.parameterCount == 1) {
                var mainAction = (Func<string[], int>)Delegate.CreateDelegate(typeof(Func<string[], int>), Program, mainMethod);
                GraphicsHandler.SetExecuteMain(mainAction, _arguments);
            } else {
                throw ExceptionUtilities.Unreachable();
            }

            GraphicsHandler.Run();
            result = GraphicsHandler.GetMainReturnOrNull();
        } else {
            result = mainMethod.Invoke(Program, _program.entryPoint.parameterCount == 0 ? null : [_arguments]);
        }

        if (logTime) {
            timer.Stop();
            _diagnostics.Push(new BelteDiagnostic(
                DiagnosticSeverity.Debug,
                $"Executed the program in {timer.ElapsedMilliseconds} ms"
            ));
        }

        return result;
    }

    private MethodInfo GetEntryPointCore(string name) {
        return _programType.GetMethod(
            name,
            // TODO Check whether program is instance or static?
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance
        );
    }

    private MethodInfo GetEntryPoint() {
        return _mainWrapper is null ? GetEntryPointCore(_entryPoint.name) : GetEntryPointCore(MainWrapperName);
    }

    private void CreateMainWrapperIfApplicable(TypeBuilder typeBuilder) {
        if (_mode == ExecutorMode.Handle)
            return;

        Debug.Assert(_entryPoint is not null);

        if (_entryPoint.parameterCount != 1 || _entryPoint.GetParameterType(0).specialType == SpecialType.Array)
            return;

        Debug.Assert(_mainWrapper is null);

        var main = GetMethod(_entryPoint);

        var isStatic = _entryPoint.isStatic;

        var wrapper = typeBuilder.DefineMethod(MainWrapperName, main.Attributes, main.ReturnType, [typeof(string[])]);

        var il = wrapper.GetILGenerator();

        var arrayTypeSymbol = (NamedTypeSymbol)_entryPoint.GetParameterType(0);

        var ctorSymbol = _compilation.GetWellKnownMethod(WellKnownMember.Array_ctor_2).AsMember(arrayTypeSymbol);

        var ctor = GetConstructor(ctorSymbol);

        il.Emit(OpCodes.Ldarg_0);

        if (!isStatic)
            il.Emit(OpCodes.Ldarg_1);

        il.Emit(OpCodes.Ldlen);
        il.Emit(OpCodes.Conv_I8);
        il.Emit(isStatic ? OpCodes.Ldarg_0 : OpCodes.Ldarg_1);
        il.Emit(OpCodes.Newobj, ctor);
        il.Emit(OpCodes.Call, main);
        il.Emit(OpCodes.Ret);

        _mainWrapper = wrapper;
    }

    internal static Executor CreateForHandler(
        BoundProgram program,
        BelteDiagnosticQueue diagnostics,
        NamedTypeSymbol type) {
        var executor = new Executor(program, [], diagnostics, ExecutorMode.Handle) {
            _programNamedType = type,
            _logger = new StringWriter()
        };

        executor.EmitInternal();
        return executor;
    }

    internal object ExecuteMethod(
        MethodSymbol method,
        object[] arguments,
        TextLocation location,
        Compilation compilation,
        BelteDiagnosticQueue diagnostics,
        out bool threw) {
        var methodInv = _programType.GetMethod(
            method.name,
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static
        );

        Debug.Assert(methodInv is not null);

        try {
            var result = methodInv.Invoke(null, arguments);
            threw = false;
            return result;
        } catch (TargetInvocationException e) {
            var exception = e.InnerException;

            if (exception is ExecException ee) {
                var simpleLocation = ee.location;
                var syntaxTree = compilation.syntaxTrees[simpleLocation.syntaxTreeOrdinal];

                var fullLocation = new TextLocation(
                    syntaxTree.text,
                    new TextSpan(simpleLocation.spanStart, simpleLocation.spanLength),
                    syntaxTree
                );

                exception = new TransformedExecException(ee.InnerException, fullLocation);
            }

            threw = true;
            diagnostics.Push(Error.CompileTimeExpressionThrew(location, exception));
            return null;
        }
    }

    internal static Type GetSimpleType(TypeSymbol type) {
        // TODO A lot of copy paste from other parts of the Executor
        if (type.typeKind == TypeKind.FunctionPointer)
            return typeof(IntPtr);

        if (type.specialType == SpecialType.Nullable) {
            var underlyingType = type.GetNullableUnderlyingType();
            var genericArgumentType = GetSimpleType(underlyingType);

            if (!underlyingType.isValueType)
                return genericArgumentType;

            return typeof(Nullable<>).MakeGenericType(genericArgumentType);
        }

        if (type is ArrayTypeSymbol array) {
            var elementType = GetSimpleType(array.elementType);

            if (array.rank == 1)
                return elementType.MakeArrayType();
            else
                return elementType.MakeArrayType(array.rank);
        }

        if (type is PointerTypeSymbol pointer) {
            var elementType = GetSimpleType(pointer.pointedAtType);
            return elementType.MakePointerType();
        }

        switch (type.specialType) {
            case SpecialType.Object: return typeof(object);
            case SpecialType.Any: return typeof(object);
            case SpecialType.Bool: return typeof(bool);
            case SpecialType.WinBool: return typeof(int);
            case SpecialType.Int: return typeof(long);
            case SpecialType.Int8: return typeof(sbyte);
            case SpecialType.Int16: return typeof(short);
            case SpecialType.Int32: return typeof(int);
            case SpecialType.Int64: return typeof(long);
            case SpecialType.UInt8: return typeof(byte);
            case SpecialType.UInt16: return typeof(ushort);
            case SpecialType.UInt32: return typeof(uint);
            case SpecialType.UInt64: return typeof(ulong);
            case SpecialType.Decimal: return typeof(double);
            case SpecialType.Float32: return typeof(float);
            case SpecialType.Float64: return typeof(double);
            case SpecialType.IntPtr: return typeof(IntPtr);
            case SpecialType.UIntPtr: return typeof(UIntPtr);
            case SpecialType.Nullable: return typeof(Nullable<>);
            case SpecialType.Char: return typeof(char);
            case SpecialType.Void: return typeof(void);
            case SpecialType.Type: return typeof(Type);
            case SpecialType.String: return typeof(string);
            case SpecialType.Array: return typeof(Array);
        }

        throw ExceptionUtilities.UnexpectedValue(type);
    }

    private bool TypeNeedsNullabilityAttribute(TypeSymbol type, TextLocation errorLocation) {
        if (type.specialType.CanSkipNullabilityAttributeCheck())
            return false;

        if (!type.isReferenceType && (type is not NamedTypeSymbol namedType || namedType.arity == 0))
            return false;

        ValueWrapper<bool> sawNonNullableReferenceType = false;

        type.VisitType(VisitTypePredicate, sawNonNullableReferenceType, canDigThroughNullable: false);

        if ((bool)sawNonNullableReferenceType) {
            var nullabilityAttribute = _compilation.GetWellKnownType(
                WellKnownType.Belte_CompilerServices_NullabilityAttribute
            );

            var val = nullabilityAttribute.IsErrorType() ? (int)ThreeState.True : (int)ThreeState.False;
            // TODO Failure to emit diagnostic?
            return val != (int)ThreeState.True;
        }

        return false;

        static bool VisitTypePredicate(TypeSymbol type, ValueWrapper<bool> arg, bool canDigThroughNullable = false) {
            if (type.isReferenceType && !type.IsNullableType()) {
                arg.Value = true;
                return true;
            }

            return false;
        }
    }

    internal Type GetType(TypeSymbol type, bool byRef = false) {
        var typeRef = GetTypeCore(type);

        if (byRef)
            typeRef = typeRef.MakeByRefType();

        return typeRef;

        Type GetTypeCore(TypeSymbol type) {
            Debug.Assert(type.specialType is not SpecialType.Code and not SpecialType.Location);

            if (type.specialType == SpecialType.Nullable) {
                var underlyingType = type.GetNullableUnderlyingType();
                var genericArgumentType = GetType(underlyingType);

                if (!underlyingType.isValueType)
                    return genericArgumentType;

                return typeof(Nullable<>).MakeGenericType(genericArgumentType);
            }

            if (type is ArrayTypeSymbol array) {
                var elementType = GetType(array.elementType);

                if (array.rank == 1)
                    return elementType.MakeArrayType();
                else
                    return elementType.MakeArrayType(array.rank);
            }

            if (type is PointerTypeSymbol pointer) {
                var elementType = GetType(pointer.pointedAtType);
                return elementType.MakePointerType();
            }

            if (type is FunctionPointerTypeSymbol)
                throw ExceptionUtilities.Unreachable();

            if (type is FunctionTypeSymbol f)
                return GetFuncType(f.signature);

            if (type.specialType != SpecialType.None && _specialTypes.TryGetValue(type.specialType, out var value))
                return value;

            if (type.IsEnumType() && type.originalDefinition is not PENamedTypeSymbol) {
                if (_workingNestedEnums.TryGetValue(type.originalDefinition, out var found))
                    return found;

                return _enums[type.originalDefinition];
            }

            if (type is TemplateParameterSymbol t) {
                if (t.templateParameterKind == TemplateParameterKind.Method) {
                    var key = (MethodSymbol)type.containingSymbol.originalDefinition;

                    if (!_methodTypeParameters.ContainsKey(key))
                        TryGetPEMethodTypeParameters(key);

                    var containingMethodTypeParameters = _methodTypeParameters[key];
                    return containingMethodTypeParameters[t.ordinal];
                }

                if (_types.TryGetValue(type.containingType.originalDefinition, out var found))
                    return found.GenericTypeParameters[t.ordinal];

                var containingType = GetTypeCoreInternal(type.containingType);

                if (containingType is TypeBuilder tb)
                    return tb.GenericTypeParameters[t.ordinal];
                else
                    return containingType.GetGenericArguments()[t.ordinal];
            }

            return GetTypeWithContainingGenerics((NamedTypeSymbol)type);
        }

        Type GetTypeWithContainingGenerics(NamedTypeSymbol type) {
            var foundType = GetTypeCoreInternal(type);

            // Error types acceptable inside specific contexts like typeof
            if (type.ContainsErrorType() || type.IsEnumType())
                return foundType;

            var chain = new Stack<NamedTypeSymbol>();
            var current = type;

            while (current is not null) {
                chain.Push(current);
                current = current.containingType;
            }

            var allTypeArgs = new List<Type>();

            while (chain.Count > 0) {
                var s = chain.Pop();

                if (s.arity > 0) {
                    foreach (var arg in s.templateArguments)
                        allTypeArgs.Add(GetType(arg.type.type));
                }
            }

            if (allTypeArgs.Count > 0)
                return foundType.MakeGenericType(allTypeArgs.ToArray());

            return foundType;
        }

        Type GetTypeCoreInternal(NamedTypeSymbol type) {
            if (_bakedTypes.TryGetValue(type.originalDefinition, out var baked))
                return baked;

            if (type.originalDefinition is PENamedTypeSymbol or MissingMetadataTypeSymbol)
                return ResolveType(type.originalDefinition);

            if (_types.TryGetValue(type.originalDefinition, out var found))
                return found;

            if (_topLevelTypes.Contains(type.originalDefinition))
                CreateTypeBuilderAndBases(type);

            return _types[type.originalDefinition];
        }
    }

    private void TryGetPEMethodTypeParameters(MethodSymbol method) {
        var info = GetMethod(method);

        if (info.IsGenericMethod)
            _methodTypeParameters.Add(method, info.GetGenericArguments());
    }

    private Type GetFuncType(FunctionMethodSymbol signature) {
        if (signature.returnsVoid && signature.parameterCount == 0) {
            return Type.GetType($"System.Action", throwOnError: true);
        } else if (signature.returnsVoid) {
            var typeRef = Type.GetType($"System.Action`{signature.parameterCount}", throwOnError: true);
            var builder = ArrayBuilder<Type>.GetInstance();

            foreach (var p in signature.GetParameterTypes())
                builder.Add(GetType(p.type));

            return typeRef.MakeGenericType(builder.ToArrayAndFree());
        } else {
            var typeRef = Type.GetType($"System.Func`{signature.parameterCount + 1}", throwOnError: true);
            var builder = ArrayBuilder<Type>.GetInstance();

            foreach (var p in signature.GetParameterTypes())
                builder.Add(GetType(p.type));

            builder.Add(GetType(signature.returnType));

            return typeRef.MakeGenericType(builder.ToArrayAndFree());
        }
    }

    private Type GetOpenFuncType(FunctionMethodSymbol signature) {
        if (signature.returnsVoid && signature.parameterCount == 0)
            return Type.GetType($"System.Action", throwOnError: true);
        else if (signature.returnsVoid)
            return Type.GetType($"System.Action`{signature.parameterCount}", throwOnError: true);
        else
            return Type.GetType($"System.Func`{signature.parameterCount + 1}", throwOnError: true);
    }

    internal static Type ResolveType(NamedTypeSymbol type) {
        var metadata = (type.containingAssembly as PEAssemblySymbol).@assembly;

        if (!AssemblyCache.TryGetValue(metadata.location, out var assembly)) {
            try {
                assembly = GetOrLoadAssembly(metadata.location);
            } catch (FileLoadException) {
                Console.WriteLine(metadata.location);
                throw;
            }

            lock (AssemblyCache)
                AssemblyCache.TryAdd(metadata.location, assembly);
        }

        var stack = new Stack<NamedTypeSymbol>();
        var current = type;

        while (current is not null) {
            stack.Push(current);
            current = (NamedTypeSymbol)(current.containingType as PENamedTypeSymbol) ??
                (current.containingType as MissingMetadataTypeSymbol);
        }

        var topType = stack.Pop();
        var displayName = topType.ToDisplayString(SymbolDisplayFormat.NetNamespaceQualifiedNameFormat);
        var currentFoundType = assembly.GetType(displayName);

        while (stack.Count > 0) {
            var nestedType = stack.Pop();
            var flags = nestedType.declaredAccessibility == Accessibility.Public
                ? BindingFlags.Public
                : BindingFlags.NonPublic;

            currentFoundType = currentFoundType.GetNestedType(nestedType.metadataName, flags);
        }

        return currentFoundType;

        static Assembly GetOrLoadAssembly(string path) {
            var assemblyName = Path.GetFileNameWithoutExtension(path);
            var candidates = AppDomain.CurrentDomain.GetAssemblies()
                .Where(a => a.GetName().Name.Equals(assemblyName, StringComparison.OrdinalIgnoreCase));

            if (candidates.Count() == 1)
                return candidates.Single();

            return Assembly.LoadFrom(path);
        }
    }

    internal FieldInfo GetField(FieldSymbol field) {
        FieldInfo value = null;
        var found = false;

        if (field.originalDefinition is PEFieldSymbol f) {
            var containingType = GetType(f.containingType);

            if (IsEmitType(containingType) || containingType.GenericTypeArguments.Any(IsEmitType))
                containingType = ResolveType((PENamedTypeSymbol)f.containingType);

            value = containingType.GetField(f.name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance);
            found = true;
        }

        if (!found)
            value = _fields[field.originalDefinition];

        var constructedType = GetType(field.containingType);

        if (constructedType.IsConstructedGenericType) {
            if (IsEmitType(constructedType) || constructedType.GenericTypeArguments.Any(IsEmitType)) {
                value = TypeBuilder.GetField(constructedType, value);
            } else {
                value = constructedType
                    .GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static)
                    .First(f => f.MetadataToken == value.MetadataToken);
            }
        }

        return value;
    }

    internal MethodInfo GetMethod(MethodSymbol method) {
        MethodInfo value = null;
        var found = false;

        if (method.originalDefinition is PEMethodSymbol m) {
            var containingType = GetType(m.containingType);

            if (IsEmitType(containingType) || containingType.GenericTypeArguments.Any(IsEmitType))
                containingType = ResolveType((PENamedTypeSymbol)m.containingType);

            var targetParams = m.GetParameters();
            var candidates = containingType.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance);

            foreach (var candidate in candidates) {
                if (candidate.Name != method.name)
                    continue;

                var candParams = candidate.GetParameters();

                if (candParams.Length != targetParams.Length)
                    continue;

                var allMatch = true;

                for (var i = 0; i < candParams.Length; i++) {
                    var candP = candParams[i];
                    var p = targetParams[i];

                    if (candP.Name != p.name) {
                        allMatch = false;
                        break;
                    }

                    if (m.templateParameters.Any(t => p.type.ContainsTemplateParameter(t)))
                        continue;

                    var pType = GetType(p.type, p.refKind != RefKind.None);

                    if (pType != candP.ParameterType) {
                        allMatch = false;
                        break;
                    }
                }

                if (allMatch) {
                    value = candidate;
                    break;
                }
            }

            if (value is null)
                // ! Technically reachable in complicated overload cases
                // TODO not sure what to do there without implementing a full overload resolution system
                throw ExceptionUtilities.Unreachable();

            found = true;
        }

        if (!found && method.originalDefinition is FunctionMethodSymbol s) {
            var typeRef = GetFuncType(s);

            if (typeRef.ContainsGenericParameters || typeRef is TypeBuilder || typeRef is GenericTypeParameterBuilder)
                return TypeBuilder.GetMethod(typeRef, GetOpenFuncType(s).GetMethod("Invoke"));
            else
                return typeRef.GetMethod("Invoke");
        }

        if (!found && _methods.TryGetValue(method.originalDefinition, out var val)) {
            found = true;
            value = val;
        }

        if (found) {
            var constructedType = GetType(method.containingType);

            if (constructedType.IsConstructedGenericType) {
                if (IsEmitType(constructedType) || constructedType.GenericTypeArguments.Any(IsEmitType)) {
                    value = TypeBuilder.GetMethod(constructedType, value);
                } else {
                    value = constructedType
                        .GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static)
                        .First(m => m.MetadataToken == value.MetadataToken);
                }
            }

            if (method.arity > 0)
                value = value.MakeGenericMethod(method.templateArguments.Select(t => GetType(t.type.type)).ToArray());

            return value;
        }

        return CheckStandardMap(method);
    }

    private static bool IsEmitType(Type t) {
        return t.Module is System.Reflection.Emit.ModuleBuilder;
    }

    internal ConstructorInfo GetConstructor(MethodSymbol method) {
        ConstructorInfo value = null;
        var found = false;

        if (method.originalDefinition is PEMethodSymbol m) {
            var containingType = GetType(m.containingType);

            if (IsEmitType(containingType) || containingType.GenericTypeArguments.Any(IsEmitType))
                containingType = ResolveType((PENamedTypeSymbol)m.containingType);

            var flags = BindingFlags.Public | BindingFlags.NonPublic;

            if (m.isStatic)
                flags |= BindingFlags.Static;
            else
                flags |= BindingFlags.Instance;

            value = containingType.GetConstructor(flags, m.GetParameterTypes().Select(p => GetType(p.type)).ToArray());
            found = true;
        }

        if (!found && _constructors.TryGetValue(method.originalDefinition, out var val)) {
            found = true;
            value = val;
        }

        if (found) {
            var constructedType = GetType(method.containingType);

            if (constructedType.IsConstructedGenericType) {
                if (IsEmitType(constructedType) || constructedType.GenericTypeArguments.Any(IsEmitType)) {
                    value = TypeBuilder.GetConstructor(constructedType, value);
                } else {
                    value = constructedType
                        .GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static)
                        .First(m => m.MetadataToken == value.MetadataToken);
                }
            }

            return value;
        }

        return CheckConstructorsStandardMap(method);
    }

    internal override void EmitGlobalsClass() {
        randomField = typeof(Executor).GetField("Random", BindingFlags.Public | BindingFlags.Static);
    }

    internal override NamedTypeSymbol GetFixedImplementationType(SourceFixedFieldSymbol field) {
        return _program.fixedImplementationTypes[field];
    }

    internal MethodInfo GetNullAssert(TypeSymbol type) {
        var assertNull = typeof(Belte.Runtime.Utilities).GetMethod("AssertNull", BindingFlags.Public | BindingFlags.Static);
        var closedMethod = assertNull.MakeGenericMethod(GetType(type));
        return closedMethod;
    }

    internal ConstructorInfo GetFuncCtor(FunctionMethodSymbol signature) {
        var typeRef = GetFuncType(signature);

        if (typeRef.ContainsGenericParameters || typeRef is TypeBuilder || typeRef is GenericTypeParameterBuilder)
            return TypeBuilder.GetConstructor(typeRef, GetOpenFuncType(signature).GetConstructor([typeof(object), typeof(nint)]));
        else
            return typeRef.GetConstructor([typeof(object), typeof(nint)]);

    }

    internal ConstructorInfo GetNullableCtor(TypeSymbol type) {
        var generic = GetType(type);
        var nullable = typeof(Nullable<>);
        var closedType = nullable.MakeGenericType(generic);

        if (closedType.ContainsGenericParameters || generic is TypeBuilder || generic is GenericTypeParameterBuilder)
            return TypeBuilder.GetConstructor(closedType, MethodInfoCache.Nullable_ctor);
        else
            return closedType.GetConstructor([generic]);
    }

    internal MethodInfo GetNullableValue(TypeSymbol type) {
        var generic = GetType(type);
        var nullable = typeof(Nullable<>);
        var closedType = nullable.MakeGenericType(generic);

        if (closedType.ContainsGenericParameters || generic is TypeBuilder || generic is GenericTypeParameterBuilder)
            return TypeBuilder.GetMethod(closedType, MethodInfoCache.Nullable_get_Value);
        else
            return closedType.GetMethod("get_Value", BindingFlags.Public | BindingFlags.Instance, Type.EmptyTypes);
    }

    internal MethodInfo GetNullableValueOrDefault(TypeSymbol type) {
        var generic = GetType(type);
        var nullable = typeof(Nullable<>);
        var closedType = nullable.MakeGenericType(generic);

        if (closedType.ContainsGenericParameters || generic is TypeBuilder || generic is GenericTypeParameterBuilder)
            return TypeBuilder.GetMethod(closedType, MethodInfoCache.Nullable_GetValueOrDefault);
        else
            return closedType.GetMethod("GetValueOrDefault", BindingFlags.Public | BindingFlags.Instance, Type.EmptyTypes);
    }

    internal MethodInfo GetNullableValueOrDefaultT(TypeSymbol type) {
        var generic = GetType(type);
        var nullable = typeof(Nullable<>);
        var closedType = nullable.MakeGenericType(generic);

        if (closedType.ContainsGenericParameters || generic is TypeBuilder || generic is GenericTypeParameterBuilder)
            return TypeBuilder.GetMethod(closedType, MethodInfoCache.Nullable_GetValueOrDefault_T);
        else
            return closedType.GetMethod("GetValueOrDefault", BindingFlags.Public | BindingFlags.Instance, [generic]);
    }

    internal MethodInfo GetNullableHasValue(TypeSymbol type) {
        var generic = GetType(type);
        var nullable = typeof(Nullable<>);
        var closedType = nullable.MakeGenericType(generic);

        if (closedType.ContainsGenericParameters || generic is TypeBuilder || generic is GenericTypeParameterBuilder)
            return TypeBuilder.GetMethod(closedType, MethodInfoCache.Nullable_get_HasValue);
        else
            return closedType.GetMethod("get_HasValue", BindingFlags.Public | BindingFlags.Instance, Type.EmptyTypes);
    }

    internal MethodInfo GetArrayEmpty(TypeSymbol elementType) {
        var generic = GetType(elementType);
        return MethodInfoCache.Array_Empty.MakeGenericMethod(generic);
    }

    internal MethodInfo GetSort(TypeSymbol elementType) {
        var generic = GetType(elementType);
        var sort = typeof(Belte.Runtime.Utilities).GetMethod("Sort");
        var closedMethod = sort.MakeGenericMethod(generic);
        return closedMethod;
    }

    internal MethodInfo GetFill(TypeSymbol elementType) {
        var generic = GetType(elementType);
        var sort = typeof(Array).GetMethods().Single(m => m.Name == "Fill" && m.GetParameters().Length == 2);
        var closedMethod = sort.MakeGenericMethod(generic);
        return closedMethod;
    }

    internal MethodInfo GetLength(TypeSymbol elementType) {
        var generic = GetType(elementType);
        var length = typeof(Belte.Runtime.Utilities).GetMethod("Length");
        var closedMethod = length.MakeGenericMethod(generic);
        return closedMethod;
    }

    internal MethodInfo GetSizeOf(TypeSymbol elementType) {
        var generic = GetType(elementType);
        var sizeOf = typeof(System.Runtime.InteropServices.Marshal).GetMethod("SizeOf", Type.EmptyTypes);
        var closedMethod = sizeOf.MakeGenericMethod(generic);
        return closedMethod;
    }

    internal MethodInfo GetBitCast(TypeSymbol tFrom, TypeSymbol tTo) {
        var generic1 = GetType(tFrom);
        var generic2 = GetType(tTo);
        var bitCast = typeof(System.Runtime.CompilerServices.Unsafe).GetMethod("BitCast", [generic1]);
        var closedMethod = bitCast.MakeGenericMethod(generic1, generic2);
        return closedMethod;
    }

    private void CreateTypeBuilderAndBases(NamedTypeSymbol type) {
        var baseStack = new Stack<NamedTypeSymbol>();
        var current = type;

        while (current is not null) {
            if (current.specialType is SpecialType.Object)
                break;

            baseStack.Push(current);
            current = current.baseType;
        }

        while (baseStack.Count > 0)
            CreateTypeBuilder(baseStack.Pop());
    }

    private void EmitInternal() {
        var time = _compilation.options.time;
        var timer = time ? Stopwatch.StartNew() : null;

        GenerateSTLMap();
        CompleteWellKnownTypes();

        foreach (var type in _topLevelTypes)
            CreateTypeBuilderAndBases(type);

        foreach (var type in _linearNestedTypes) {
            // This is for $exec where we want to only emit a nested type but not the parent
            // so we lift it outside of it's parent making it non-nested
            if (!_types.ContainsKey(type.containingType.originalDefinition))
                CreateTypeBuilderAndBases(type);
        }

        if (_compilation.options.concurrentBuild) {
            var maxParallels = _compilation.options.maxCoreCount;
            var parallelOptions = new ParallelOptions { MaxDegreeOfParallelism = maxParallels };

            var topLevelTypes = _topLevelTypes;
            Parallel.For(0, topLevelTypes.Length, parallelOptions, i => CreateMemberDefinitions(topLevelTypes[i]));

            var linearTypes = _linearNestedTypes;
            Parallel.For(0, linearTypes.Length, parallelOptions, i => CreateMemberDefinitions(linearTypes[i]));

            Parallel.Invoke(parallelOptions,
                () => Parallel.ForEach(_types, CreateTypeMetadata),
                () => Parallel.ForEach(_fields, CreateFieldMetadata),
                () => Parallel.ForEach(_methods, CreateMethodMetadata),
                () => Parallel.ForEach(_properties, CreatePropertyMetadata)
            );

            if (time) {
                timer.Stop();

                _diagnostics.Push(new BelteDiagnostic(
                    DiagnosticSeverity.Debug,
                    $"    Emitting time spent in symbol definition creation: {timer.ElapsedMilliseconds} ms"
                ));

                timer.Restart();
            }

            Parallel.ForEach(_methods, parallelOptions, method => {
                if (method.Value is MethodBuilder mb)
                    EmitMethod(method.Key, mb);
            });

            Parallel.ForEach(_constructors, parallelOptions, method => {
                if (method.Value is ConstructorBuilder mb)
                    EmitConstructor(mb);
            });

            if (time) {
                timer.Stop();

                _diagnostics.Push(new BelteDiagnostic(
                    DiagnosticSeverity.Debug,
                    $"    Emitting time spent in code generation: {timer.ElapsedMilliseconds} ms"
                ));
            }
        } else {
            foreach (var type in _topLevelTypes)
                CreateMemberDefinitions(type);

            foreach (var type in _linearNestedTypes)
                CreateMemberDefinitions(type);

            {
                foreach (var pair in _types)
                    CreateTypeMetadata(pair);

                foreach (var pair in _fields)
                    CreateFieldMetadata(pair);

                foreach (var pair in _methods)
                    CreateMethodMetadata(pair);

                foreach (var pair in _properties)
                    CreatePropertyMetadata(pair);
            }

            if (time) {
                timer.Stop();

                _diagnostics.Push(new BelteDiagnostic(
                    DiagnosticSeverity.Debug,
                    $"    Emitting time spent in symbol definition creation: {timer.ElapsedMilliseconds} ms"
                ));

                timer.Restart();
            }

            foreach (var method in _methods) {
                if (method.Value is MethodBuilder mb)
                    EmitMethod(method.Key, mb);
            }

            foreach (var method in _constructors) {
                if (method.Value is ConstructorBuilder cb)
                    EmitConstructor(cb);
            }

            if (time) {
                timer.Stop();

                _diagnostics.Push(new BelteDiagnostic(
                    DiagnosticSeverity.Debug,
                    $"    Emitting time spent in code generation: {timer.ElapsedMilliseconds} ms"
                ));
            }
        }

        BakeTypes();
    }

    // TODO These only exist to apply nullable attributes, eventually we want to emit all attributes for reflection purposes
    private void CreateTypeMetadata(KeyValuePair<TypeSymbol, TypeBuilder> pair) { }

    private void CreateMethodMetadata(KeyValuePair<MethodSymbol, MethodInfo> pair) {
        if (pair.Value is not MethodBuilder methodBuilder)
            return;

        var method = pair.Key;

        if (TypeNeedsNullabilityAttribute(method.returnType, method.location)) {
            var attribute = CreateNullabilityAttribute(method.returnType);

            if (attribute is not null)
                methodBuilder.DefineParameter(0, ParameterAttributes.None, null).SetCustomAttribute(attribute);
        }

        for (var i = 0; i < method.parameterCount; i++) {
            var parameter = method.parameters[i];

            if (TypeNeedsNullabilityAttribute(parameter.type, parameter.location)) {
                var attribute = CreateNullabilityAttribute(parameter.type);

                if (attribute is not null)
                    methodBuilder.DefineParameter(i + 1, ParameterAttributes.None, null).SetCustomAttribute(attribute);
            }
        }
    }

    private void CreateFieldMetadata(KeyValuePair<FieldSymbol, FieldInfo> pair) {
        if (pair.Value is not FieldBuilder fieldBuilder)
            return;

        var field = pair.Key;

        if (TypeNeedsNullabilityAttribute(field.type, field.location)) {
            var attribute = CreateNullabilityAttribute(field.type);

            if (attribute is not null)
                fieldBuilder.SetCustomAttribute(attribute);
        }
    }

    private void CreatePropertyMetadata(KeyValuePair<PropertySymbol, PropertyBuilder> pair) {
        var property = pair.Key;
        var propertyBuilder = pair.Value;

        if (TypeNeedsNullabilityAttribute(property.type, property.location)) {
            var attribute = CreateNullabilityAttribute(property.type);

            if (attribute is not null)
                propertyBuilder.SetCustomAttribute(attribute);
        }

        if (property.getMethod is not null)
            propertyBuilder.SetGetMethod((MethodBuilder)_methods[property.getMethod]);

        if (property.setMethod is not null)
            propertyBuilder.SetSetMethod((MethodBuilder)_methods[property.setMethod]);
    }

    private CustomAttributeBuilder CreateNullabilityAttribute(TypeSymbol type) {
        var nullabilityAttribute = _compilation.GetWellKnownType(
            WellKnownType.Belte_CompilerServices_NullabilityAttribute
        );

        Debug.Assert(!nullabilityAttribute.IsErrorType());

        var attributeType = GetType(nullabilityAttribute);

        // Shouldn't happen but better to be defensive here
        if (attributeType is null)
            return null;

        var attributeCtor = attributeType.GetConstructors().Single(c => c.GetParameters().Length == 1);
        return new CustomAttributeBuilder(attributeCtor, [EncodeNullability(type)]);

        byte[] EncodeNullability(TypeSymbol type) {
            var builder = ArrayBuilder<byte>.GetInstance(2);
            type.VisitType(EncodePredicate, builder, canDigThroughNullable: true);
            Debug.Assert(builder.Contains(1));
            return builder.ToArrayAndFree();
        }

        static bool EncodePredicate(TypeSymbol type, ArrayBuilder<byte> arg, bool canDigThroughNullable = true) {
            if (type.isReferenceType && !type.IsNullableType())
                arg.Add(1);
            else
                arg.Add(0);

            return false;
        }
    }

    private void BakeTypes() {
        // Topologically sorts struct types tracking dependencies (field types) so that when the struct is created it's
        // layout is fully known
        // Bakes non-structs by first baking their bases
        // Also tracks interface implementations and class base types

        var deps = new Dictionary<NamedTypeSymbol, List<NamedTypeSymbol>>();

        foreach (var type in _types.Keys) {
            var namedType = (NamedTypeSymbol)type;
            var list = new List<NamedTypeSymbol>();

            AddTypeDeclarationDependencies([], list, namedType);
            list.Remove(namedType);

            if (!type.IsStructType()) {
                deps[namedType.originalDefinition] = list;
                continue;
            }

            foreach (var member in type.GetMembers()) {
                if (member is FieldSymbol f) {
                    if (!f.isConstExpr && !f.isStatic && f.type is NamedTypeSymbol nt &&
                        nt.IsStructType() &&
                        _types.ContainsKey(nt.originalDefinition)) {

                        list.Add(nt.originalDefinition);
                    }
                }

                if (member is SourceFixedFieldSymbol fix)
                    list.Add(GetFixedImplementationType(fix));
            }

            if (_program.nestedTypes.ContainsKey(namedType)) {
                foreach (var nestedType in _program.nestedTypes[namedType])
                    list.Add(nestedType.originalDefinition);
            }

            if (namedType.containingType?.IsClassType() == true)
                list.Add(namedType.containingType);

            deps[namedType.originalDefinition] = list;
        }

        var result = new List<NamedTypeSymbol>();

        void Visit(NamedTypeSymbol t) {
            if (result.Contains(t))
                return;

            if (deps.TryGetValue(t, out var children)) {
                foreach (var dep in children)
                    Visit(dep);
            }

            result.Add(t);
        }

        foreach (var type in _types.Keys)
            Visit((NamedTypeSymbol)type.originalDefinition);

        foreach (var type in result) {
            if (!_types.TryGetValue(type, out var tb)) {
                // TODO This should only happen inside $exec when skipping a parent
                // Any way to debug assert this?
                continue;
            }

            if (type.IsStructType()) {
                AddInterfaceImplementations(type, tb);
                var baked = tb.CreateType();
                _bakedTypes.Add(type, baked);
            } else {
                BakeNonStructType(type, tb);
            }
        }

#if DEBUG
        foreach (var (type, _) in _types)
            Debug.Assert(result.Contains(type));
#endif

        void BakeNonStructType(NamedTypeSymbol type, TypeBuilder typeBuilder) {
            Debug.Assert(!type.IsStructType());

            if (_bakedTypes.ContainsKey(type)) {
                Debug.Assert(result.Contains(type) ||
                    // Special case
                    type.metadataName == "Exception"
                );

                return;
            }

            AddInterfaceImplementations(type, typeBuilder);

            if (type.Equals(_programNamedType.originalDefinition)) {
                CreateMainWrapperIfApplicable(typeBuilder);
                _programType = typeBuilder.CreateType();
                _bakedTypes.Add(type, _programType);
                return;
            }

            var baked = typeBuilder.CreateType();
            _bakedTypes.Add(type, baked);
        }
    }

    private void AddTypeDeclarationDependencies(
        HashSet<NamedTypeSymbol> visited,
        List<NamedTypeSymbol> list,
        NamedTypeSymbol type) {
        if (!visited.Add(type)) {
            // Due to struct layout needing to be known ahead of time, they should never be included in cycles
            // I.e. never skipped
            Debug.Assert(!type.IsStructType());
            return;
        }

        foreach (var @interface in type.Interfaces()) {
            AddTypeDeclarationDependencies(visited, list, @interface);

            if (ShouldSkipTypeInDependencyGraph(@interface))
                continue;

            list.Add(@interface.originalDefinition);
        }

        if (type is ConstructedNamedTypeSymbol c) {
            foreach (var argument in c.templateArguments) {
                if (argument.isType && argument.type.type is NamedTypeSymbol namedArgument) {
                    AddTypeDeclarationDependencies(visited, list, namedArgument);

                    if (ShouldSkipTypeInDependencyGraph(namedArgument))
                        continue;

                    list.Add(namedArgument.originalDefinition);
                }
            }
        }

        if (!type.IsStructType()) {
            var baseStack = new Stack<NamedTypeSymbol>();
            var current = type.baseType;

            while (current is not null) {
                if (current.specialType is SpecialType.Object or SpecialType.Enum or SpecialType.ValueType)
                    break;

                baseStack.Push(current);
                current = current.baseType;
            }

            while (baseStack.Count > 0) {
                var baseType = baseStack.Pop();
                AddTypeDeclarationDependencies(visited, list, baseType);

                if (ShouldSkipTypeInDependencyGraph(baseType))
                    continue;

                list.Add(baseType.originalDefinition);
            }
        }
    }

    private bool ShouldSkipTypeInDependencyGraph(NamedTypeSymbol type) {
        if (!_types.ContainsKey(type.originalDefinition))
            return true;

        if (type.originalDefinition is PENamedTypeSymbol)
            return true;

        return false;
    }

    private void CompleteWellKnownTypes() {
        var existingWellKnownTypes = new List<WellKnownType>();

        if (_compilation.GetWellKnownType(WellKnownType.System_Exception) is SourceNamedTypeSymbol exception) {
            _bakedTypes.Add(exception, typeof(Exception));
            existingWellKnownTypes.Add(WellKnownType.System_Exception);
        }

        if (_compilation.GetWellKnownType(WellKnownType.Belte_Graphics_Sprite) is not MissingMetadataTypeSymbol &&
            !_topLevelTypes.Contains(_compilation.GetWellKnownType(WellKnownType.Belte_Graphics_Sprite))) {
            _bakedTypes.Add(_compilation.GetWellKnownType(WellKnownType.Belte_Graphics_Sprite), typeof(BSprite));
            existingWellKnownTypes.Add(WellKnownType.Belte_Graphics_Sprite);
            _bakedTypes.Add(_compilation.GetWellKnownType(WellKnownType.Belte_Graphics_Rect), typeof(BRect));
            existingWellKnownTypes.Add(WellKnownType.Belte_Graphics_Rect);
            _bakedTypes.Add(_compilation.GetWellKnownType(WellKnownType.Belte_Graphics_Vec2), typeof(BVec2));
            existingWellKnownTypes.Add(WellKnownType.Belte_Graphics_Vec2);
            _bakedTypes.Add(_compilation.GetWellKnownType(WellKnownType.Belte_Graphics_Texture), typeof(BTexture));
            existingWellKnownTypes.Add(WellKnownType.Belte_Graphics_Texture);
            _bakedTypes.Add(_compilation.GetWellKnownType(WellKnownType.Belte_Graphics_Text), typeof(BText));
            existingWellKnownTypes.Add(WellKnownType.Belte_Graphics_Text);
            _bakedTypes.Add(_compilation.GetWellKnownType(WellKnownType.Belte_Graphics_Sound), typeof(BSound));
            existingWellKnownTypes.Add(WellKnownType.Belte_Graphics_Sound);
        }

        if (_compilation.GetWellKnownType(WellKnownType.Belte_ValueTuple_T1) is not MissingMetadataTypeSymbol &&
            !_topLevelTypes.Contains(_compilation.GetWellKnownType(WellKnownType.Belte_ValueTuple_T1))) {
            _bakedTypes.Add(_compilation.GetWellKnownType(WellKnownType.Belte_ValueTuple_T1), typeof(ValueTuple<>));
            existingWellKnownTypes.Add(WellKnownType.Belte_ValueTuple_T1);
            _bakedTypes.Add(_compilation.GetWellKnownType(WellKnownType.Belte_ValueTuple_T2), typeof(ValueTuple<,>));
            existingWellKnownTypes.Add(WellKnownType.Belte_ValueTuple_T2);
            _bakedTypes.Add(_compilation.GetWellKnownType(WellKnownType.Belte_ValueTuple_T3), typeof(ValueTuple<,,>));
            existingWellKnownTypes.Add(WellKnownType.Belte_ValueTuple_T3);
            _bakedTypes.Add(_compilation.GetWellKnownType(WellKnownType.Belte_ValueTuple_T4), typeof(ValueTuple<,,,>));
            existingWellKnownTypes.Add(WellKnownType.Belte_ValueTuple_T4);
            _bakedTypes.Add(_compilation.GetWellKnownType(WellKnownType.Belte_ValueTuple_T5), typeof(ValueTuple<,,,,>));
            existingWellKnownTypes.Add(WellKnownType.Belte_ValueTuple_T5);
            _bakedTypes.Add(_compilation.GetWellKnownType(WellKnownType.Belte_ValueTuple_T6), typeof(ValueTuple<,,,,,>));
            existingWellKnownTypes.Add(WellKnownType.Belte_ValueTuple_T6);
            _bakedTypes.Add(_compilation.GetWellKnownType(WellKnownType.Belte_ValueTuple_T7), typeof(ValueTuple<,,,,,,>));
            existingWellKnownTypes.Add(WellKnownType.Belte_ValueTuple_T7);
            _bakedTypes.Add(_compilation.GetWellKnownType(WellKnownType.Belte_ValueTuple_TRest), typeof(ValueTuple<,,,,,,,>));
            existingWellKnownTypes.Add(WellKnownType.Belte_ValueTuple_TRest);
        }

        foreach (var type in existingWellKnownTypes) {
            var typeSymbol = _compilation.GetWellKnownType(type);
            var native = _bakedTypes[typeSymbol];

            foreach (var member in typeSymbol.GetMembers()) {
                if (member is FieldSymbol f) {
                    _fields.Add(f, native.GetField(f.name));
                } else if (member is MethodSymbol m) {
                    if (m.methodKind == MethodKind.Constructor) {
                        var parameters = m.parameters.Select(p => GetType(p.type, p.refKind != RefKind.None)).ToArray();
                        var ctor = native.GetConstructor(parameters);

                        Debug.Assert(ctor is not null);
                        _constructors.Add(m, ctor);
                    } else {
                        _methods.Add(m, native.GetMethod(
                            m.name,
                            BindingFlags.Public | BindingFlags.Instance,
                            m.parameters.Select(p => GetType(p.type, p.refKind != RefKind.None)).ToArray()
                        ));
                    }
                }
            }
        }
    }

    private void CreateTypeBuilder(NamedTypeSymbol type) {
        if (type.IsEnumType()) {
            if (_workingEnums.ContainsKey(type.originalDefinition))
                return;

            var underlyingType = GetType(type.enumUnderlyingType);
            var enumBuilder = _moduleBuilder.DefineEnum(
                GetTypeName(type, false),
                GetTypeAttributes(type, false) & TypeAttributes.VisibilityMask,
                underlyingType
            );

            if (type.enumFlagsAttribute) {
                var flagsCtor = typeof(FlagsAttribute).GetConstructor(Type.EmptyTypes);
                var flagsAttr = new CustomAttributeBuilder(flagsCtor, []);
                enumBuilder.SetCustomAttribute(flagsAttr);
            }

            _workingEnums.Add(type, enumBuilder);

            CreateEnumMemberDefinitions(type);
            return;
        }

        if (_types.ContainsKey(type.originalDefinition))
            return;

        if (type is PENamedTypeSymbol)
            return;

        TypeBuilder typeBuilder;

        if (type.isInterface) {
            typeBuilder = _moduleBuilder.DefineType(
                GetTypeName(type, false),
                GetTypeAttributes(type, false)
            );
        } else {
            typeBuilder = _moduleBuilder.DefineType(
                GetTypeName(type, false),
                GetTypeAttributes(type, false),
                typeof(object),
                GetPackSize(type)
            );
        }

        _types.Add(type.originalDefinition, typeBuilder);

        if (!type.isInterface)
            typeBuilder.SetParent(GetBaseType(type));

        string[] workingParams = [];

        if (type.arity > 0) {
            workingParams = type.templateParameters.Select(t => t.name).ToArray();
            typeBuilder.DefineGenericParameters(workingParams);
        }

        CreateNestedTypes(type, typeBuilder, workingParams);
    }

    private void AddInterfaceImplementations(NamedTypeSymbol type, TypeBuilder typeBuilder) {
        foreach (var @interface in type.Interfaces())
            typeBuilder.AddInterfaceImplementation(_types[@interface]);
    }

    private Type GetBaseType(NamedTypeSymbol type) {
        if (type.IsStructType())
            return typeof(ValueType);

        if (type.IsEnumType())
            return typeof(Enum);

        Debug.Assert(type.baseType is not null);
        return GetType(type.baseType);
    }

    private static PackingSize GetPackSize(NamedTypeSymbol type) {
        if (type.explicitAlignment is null)
            return PackingSize.Unspecified;

        return (PackingSize)type.explicitAlignment.Value;
    }

    private void CreateNestedTypes(NamedTypeSymbol type, TypeBuilder typeBuilder, string[] workingParams) {
        foreach (var member in type.GetTypeMembers())
            AddNestedType(member, workingParams);

        if (_program.nestedTypes.ContainsKey(type)) {
            foreach (var nestedType in _program.nestedTypes[type])
                AddNestedType(nestedType, workingParams);
        }

        void AddNestedType(NamedTypeSymbol nestedType, string[] workingParams) {
            if (nestedType.IsEnumType()) {
                var nestedBuilder = typeBuilder.DefineNestedType(
                    GetTypeName(nestedType, true),
                    GetTypeAttributes(nestedType, true) & TypeAttributes.VisibilityMask,
                    GetBaseType(nestedType)
                );

                if (nestedType.enumFlagsAttribute) {
                    var flagsCtor = typeof(FlagsAttribute).GetConstructor(Type.EmptyTypes);
                    var flagsAttr = new CustomAttributeBuilder(flagsCtor, []);
                    nestedBuilder.SetCustomAttribute(flagsAttr);
                }

                _workingNestedEnums.TryAdd(nestedType, nestedBuilder);
            } else {
                TypeBuilder nestedBuilder;

                if (nestedType.isInterface) {
                    nestedBuilder = typeBuilder.DefineNestedType(
                        GetTypeName(nestedType, true),
                        GetTypeAttributes(nestedType, true)
                    );
                } else {
                    nestedBuilder = typeBuilder.DefineNestedType(
                        GetTypeName(nestedType, true),
                        GetTypeAttributes(nestedType, true),
                        typeof(object),
                        GetPackSize(type)
                    );
                }

                workingParams = workingParams.Concat(nestedType.templateParameters.Select(t => t.name)).ToArray();

                if (workingParams.Length > 0)
                    nestedBuilder.DefineGenericParameters(workingParams);

                _types.Add(nestedType.originalDefinition, nestedBuilder);

                if (!nestedType.isInterface)
                    nestedBuilder.SetParent(GetBaseType(nestedType));

                CreateNestedTypes(nestedType, nestedBuilder, workingParams);
            }
        }
    }

    private string GetTypeName(NamedTypeSymbol type, bool isNested) {
        if (type.IsFromCompilation(_compilation)) {
            if (isNested || (type.containingNamespace?.isGlobalNamespace ?? true))
                return type.metadataName;

            Debug.Assert(type.containingNamespace.name == type.containingNamespace.metadataName);
            return $"{type.containingNamespace.name}.{type.metadataName}";
        }

        return $"Belte.{type.metadataName}";
    }

    internal static TypeAttributes GetTypeAttributes(NamedTypeSymbol type, bool isNested) {
        // Structs use TypeAttributes.Class
        var attributes = type.isInterface ? TypeAttributes.Interface : TypeAttributes.Class;

        if (type.isStatic)
            attributes |= TypeAttributes.Abstract | TypeAttributes.Sealed;
        if (type.isAbstract)
            attributes |= TypeAttributes.Abstract;
        if (type.isSealed)
            attributes |= TypeAttributes.Sealed;

        if (type.IsStructType())
            attributes |= type.isUnionStruct ? TypeAttributes.ExplicitLayout : TypeAttributes.SequentialLayout;

        attributes |= type.declaredAccessibility switch {
            Accessibility.Private when isNested => TypeAttributes.NestedPrivate,
            Accessibility.Public when isNested => TypeAttributes.NestedPublic,
            Accessibility.Public => TypeAttributes.Public,
            Accessibility.Protected => TypeAttributes.NestedFamily,
            Accessibility.Internal when isNested => TypeAttributes.NestedAssembly,
            Accessibility.Internal => TypeAttributes.NotPublic,
            Accessibility.InternalOrProtected => TypeAttributes.NestedFamORAssem,
            Accessibility.InternalAndProtected => TypeAttributes.NestedFamANDAssem,
            Accessibility.NotApplicable => 0,
            // TODO This should only happen inside $exec when skipping a parent
            // Any way to debug assert this?
            Accessibility.Private => TypeAttributes.NotPublic,
            _ => throw ExceptionUtilities.UnexpectedValue(type.declaredAccessibility)
        };

        return attributes;
    }

    internal static FieldAttributes GetFieldAttributes(FieldSymbol field) {
        FieldAttributes attributes = field.declaredAccessibility switch {
            Accessibility.Private => FieldAttributes.Private,
            Accessibility.Public => FieldAttributes.Public,
            Accessibility.Protected => FieldAttributes.Family,
            Accessibility.Internal => FieldAttributes.Assembly,
            Accessibility.InternalOrProtected => FieldAttributes.FamORAssem,
            Accessibility.InternalAndProtected => FieldAttributes.FamANDAssem,
            _ => 0
        };

        if (field.isStatic)
            attributes |= FieldAttributes.Static;

        return attributes;
    }

    internal static PropertyAttributes GetPropertyAttributes(PropertySymbol property) {
        return PropertyAttributes.None;
    }

    internal static MethodAttributes GetMethodAttributes(MethodSymbol method) {
        var attributes = MethodAttributes.HideBySig;

        attributes |= method.declaredAccessibility switch {
            Accessibility.Private => MethodAttributes.Private,
            Accessibility.Public => MethodAttributes.Public,
            Accessibility.Protected => MethodAttributes.Family,
            Accessibility.Internal => MethodAttributes.Assembly,
            Accessibility.InternalOrProtected => MethodAttributes.FamORAssem,
            Accessibility.InternalAndProtected => MethodAttributes.FamANDAssem,
            _ => 0
        };

        if (method.isStatic)
            attributes |= MethodAttributes.Static;
        if (method.isAbstract)
            attributes |= MethodAttributes.Abstract;
        if (method.IsMetadataVirtual())
            attributes |= MethodAttributes.Virtual;
        if (method.isOverride)
            attributes |= MethodAttributes.ReuseSlot;
        if (method.isMetadataFinal)
            attributes |= MethodAttributes.Final;

        return attributes;
    }

    private void CreateEnumMemberDefinitions(NamedTypeSymbol type) {
        var enumBuilder = _workingEnums[type.originalDefinition];

        foreach (var member in type.GetMembers()) {
            if (member is not FieldSymbol f)
                continue;

            enumBuilder.DefineLiteral(f.name, f.constantValue);
        }

        var finalEnum = enumBuilder.CreateType();
        _enums.Add(type, finalEnum);

        foreach (var member in type.GetMembers()) {
            if (member is not FieldSymbol f)
                continue;

            _fields.Add(f, finalEnum.GetField(f.name));
        }
    }

    private void CreateMemberDefinitions(NamedTypeSymbol type) {
        if (type.IsEnumType()) {
            if (_workingNestedEnums.TryGetValue(type.originalDefinition, out var nestedBuilder)) {
                var underlyingType = GetType(type.enumUnderlyingType);
                nestedBuilder.DefineField(
                    "value__",
                    underlyingType,
                    FieldAttributes.Public | FieldAttributes.SpecialName | FieldAttributes.RTSpecialName
                );

                foreach (var member in type.GetMembers()) {
                    if (member is not FieldSymbol f)
                        continue;

                    var fieldBuilder = nestedBuilder.DefineField(
                        f.name,
                        underlyingType,
                        FieldAttributes.Public | FieldAttributes.Static | FieldAttributes.Literal
                    );

                    fieldBuilder.SetConstant(f.constantValue);
                }

                var finalEnum = nestedBuilder.CreateType();
                _enums.Add(type, finalEnum);

                foreach (var member in type.GetMembers()) {
                    if (member is not FieldSymbol f)
                        continue;

                    _fields.Add(f, finalEnum.GetField(f.name));
                }
            }

            return;
        }

        if (_bakedTypes.ContainsKey(type))
            return;

        var typeBuilder = _types[type.originalDefinition];
        var isAnonymousUnion = type is AnonymousUnionType;
        var seenGroupIds = new HashSet<int>();

        var members = type.GetMembers();

        foreach (var member in members) {
            if (member is FieldSymbol f) {
                if (!isAnonymousUnion && f.isAnonymousUnionMember) {
                    if (seenGroupIds.Add(f.unionGroupId))
                        CreateAnonymousUnionField(f, typeBuilder, (SourceNamedTypeSymbol)type);

                    continue;
                }

                if (f.isFixedSizeBuffer) {
                    CreateFixedSizeBufferField(f as SourceFixedFieldSymbol, typeBuilder, type);
                    continue;
                }

                var fieldType = (f.type.typeKind == TypeKind.FunctionPointer)
                    ? typeof(IntPtr)
                    : GetType(f.type, f.refKind != RefKind.None);

                var fieldBuilder = typeBuilder.DefineField(
                    f.name,
                    fieldType,
                    GetFieldAttributes(f)
                );

                if (type.IsStructType() && f.type.specialType == SpecialType.Bool)
                    fieldBuilder.SetCustomAttribute(GetBoolMarshalAttribute());

                if (type.isUnionStruct)
                    fieldBuilder.SetOffset(0);

                _fields.Add(f, fieldBuilder);
            } else if (member is NamedTypeSymbol t) {
                CreateMemberDefinitions(t);
            } else if (member is MethodSymbol m && m.isAbstract) {
                CreateMethodDefinition(m, null, typeBuilder);
            } else if (member is PropertySymbol p) {
                var propertyDefinition = typeBuilder.DefineProperty(
                    p.name,
                    GetPropertyAttributes(p),
                    GetType(p.type, p.refKind != RefKind.None),
                    null
                );

                _properties.Add(p, propertyDefinition);
            }
        }

        foreach (var pair in _methodBodies) {
            if (pair.Key.containingType.originalDefinition.Equals(type))
                CreateMethodDefinition(pair.Key, pair.Value, typeBuilder);
        }
    }

    private void CreateFixedSizeBufferField(
        SourceFixedFieldSymbol field,
        TypeBuilder typeBuilder,
        NamedTypeSymbol parent) {
        var fixedImpl = GetFixedImplementationType(field);

        var elementType = ((PointerTypeSymbol)field.type).pointedAtType;
        var elementSize = elementType.FixedBufferElementSizeInBytes();

        var nestedBuilder = typeBuilder.DefineNestedType(
            fixedImpl.name,
            GetTypeAttributes(fixedImpl, true),
            GetBaseType(fixedImpl),
            PackingSize.Unspecified,
            field.fixedSize * elementSize
        );

        var nestedBufferField = fixedImpl.fixedElementField;
        var nestedBufferFieldBuilder = nestedBuilder.DefineField(
            nestedBufferField.name,
            GetType(nestedBufferField.type),
            GetFieldAttributes(nestedBufferField)
        );

        var adaptedFieldBuilder = typeBuilder.DefineField(
            field.name,
            nestedBuilder,
            GetFieldAttributes(field)
        );

        if (parent.isUnionStruct)
            adaptedFieldBuilder.SetOffset(0);

        _fields.Add(field, adaptedFieldBuilder);
        _fields.Add(nestedBufferField, nestedBufferFieldBuilder);

        lock (_types)
            _types.Add(fixedImpl, nestedBuilder);

        nestedBuilder.CreateType();
    }

    private void CreateAnonymousUnionField(FieldSymbol field, TypeBuilder typeBuilder, SourceNamedTypeSymbol parent) {
        var union = parent.anonymousUnionTypes[field];
        var unionField = parent.anonymousUnionFields[union];

        var unionFieldBuilder = typeBuilder.DefineField(
            unionField.name,
            GetType(union),
            GetFieldAttributes(unionField)
        );

        if (parent.isUnionStruct)
            unionFieldBuilder.SetOffset(0);

        _fields.Add(unionField, unionFieldBuilder);
    }

    private void CreateMethodDefinition(MethodSymbol method, BoundBlockStatement body, TypeBuilder typeBuilder) {
        Debug.Assert(!method.shouldExpand);

        if (method.methodKind is MethodKind.Constructor or MethodKind.StaticConstructor) {
            CreateConstructorDefinition(method, body, typeBuilder);
        } else if (method.GetDllImportData() is { } dllImportData) {
            Debug.Assert(method.isExtern);
            CreatePInvokeMethodDefinition(method, typeBuilder, dllImportData);
        } else {
            CreateNormalMethodDefinition(method, typeBuilder);
        }
    }

    private void CreateConstructorDefinition(MethodSymbol method, BoundBlockStatement body, TypeBuilder typeBuilder) {
        var constructorBuilder = typeBuilder.DefineConstructor(
            GetMethodAttributes(method),
            CallingConventions.Standard,
            method.parameters.Select(p => GetTypeOrIntPtr(p.type, p.refKind != RefKind.None)).ToArray()
        );

        Debug.Assert(constructorBuilder is not null);
        _constructors.Add(method, constructorBuilder);
        _constructorBodies.Add(constructorBuilder, (method, body));
    }

    private void CreatePInvokeMethodDefinition(
        MethodSymbol method,
        TypeBuilder typeBuilder,
        DllImportData dllImportData) {
        var methodBuilder = typeBuilder.DefinePInvokeMethod(
            method.name,
            dllImportData.moduleName,
            GetMethodAttributes(method),
            CallingConventions.Standard,
            GetTypeOrIntPtr(method.returnType, method.returnsByRef),
            method.parameters.Select(p => GetTypeOrIntPtr(p.type, p.refKind != RefKind.None)).ToArray(),
            GetCallingConvention(dllImportData.callingConvention),
            dllImportData.characterSet
        );

        if (method.returnType.specialType == SpecialType.Bool) {
            var returnParam = methodBuilder.DefineParameter(0, ParameterAttributes.None, null);
            var attribute = GetBoolMarshalAttribute();
            returnParam.SetCustomAttribute(attribute);
        }

        for (var i = 0; i < method.parameterCount; i++) {
            if (method.GetParameterType(i).specialType == SpecialType.Bool) {
                var param = methodBuilder.DefineParameter(i + 1, ParameterAttributes.None, method.parameters[i].name);
                var attribute = GetBoolMarshalAttribute();
                param.SetCustomAttribute(attribute);
            }
        }

        SetCustomAttributes(method, methodBuilder);

        methodBuilder.SetImplementationFlags(
            System.Reflection.MethodImplAttributes.PreserveSig
        );

        _methods.Add(method, methodBuilder);
    }

    private CustomAttributeBuilder GetBoolMarshalAttribute() {
        if (_lazyBoolMarshalAttribute is null) {
            var marshalAsCtor = typeof(System.Runtime.InteropServices.MarshalAsAttribute)
                .GetConstructor([typeof(System.Runtime.InteropServices.UnmanagedType)]);

            var attribute = new CustomAttributeBuilder(
                marshalAsCtor,
                [System.Runtime.InteropServices.UnmanagedType.I1]
            );

            Interlocked.CompareExchange(ref _lazyBoolMarshalAttribute, attribute, null);
        }

        return _lazyBoolMarshalAttribute;
    }

    internal static System.Runtime.InteropServices.CallingConvention GetCallingConvention(
        CallingConvention callingConvention) {
        return callingConvention switch {
            CallingConvention.Winapi => System.Runtime.InteropServices.CallingConvention.Winapi,
            CallingConvention.FastCall => System.Runtime.InteropServices.CallingConvention.FastCall,
            CallingConvention.Cdecl => System.Runtime.InteropServices.CallingConvention.Cdecl,
            CallingConvention.StdCall => System.Runtime.InteropServices.CallingConvention.StdCall,
            CallingConvention.ThisCall => System.Runtime.InteropServices.CallingConvention.ThisCall,
            _ => throw ExceptionUtilities.UnexpectedValue(callingConvention)
        };
    }

    private void CreateNormalMethodDefinition(MethodSymbol method, TypeBuilder typeBuilder) {
        var methodBuilder = typeBuilder.DefineMethod(
            method.name,
            GetMethodAttributes(method)
        );

        if (method.arity > 0) {
            var typeParameters = methodBuilder.DefineGenericParameters(
                method.templateParameters.Select(t => t.name).ToArray()
            );

            _methodTypeParameters.Add(method, typeParameters);
        }

        methodBuilder.SetReturnType(GetTypeOrIntPtr(method.returnType, method.returnsByRef));
        methodBuilder.SetParameters(
            method.parameters.Select(p => GetTypeOrIntPtr(p.type, p.refKind != RefKind.None)).ToArray()
        );

        SetCustomAttributes(method, methodBuilder);

        _methods.Add(method, methodBuilder);

        if (method.methodKind == MethodKind.Finalizer) {
            var baseFinalize = GetMethod(MethodCompiler.GetBaseTypeFinalizeMethod(method));
            typeBuilder.DefineMethodOverride(methodBuilder, baseFinalize);
        }
    }

    private void SetCustomAttributes(MethodSymbol method, MethodBuilder methodBuilder) {
        var unmanagedAttribute = method.GetUnmanagedCallersOnlyAttributeData(true);

        if (unmanagedAttribute is not null && unmanagedAttribute != UnmanagedCallersOnlyAttributeData.Uninitialized) {
            var attrCtor = typeof(System.Runtime.InteropServices.UnmanagedCallersOnlyAttribute)
                .GetConstructor(Type.EmptyTypes);

            var unmanagedType = typeof(System.Runtime.InteropServices.UnmanagedCallersOnlyAttribute);
            var callConvsField = unmanagedType
                .GetField(nameof(System.Runtime.InteropServices.UnmanagedCallersOnlyAttribute.CallConvs));

            // TODO We only support Cdecl right now
            var callConvArray = new Type[] { typeof(System.Runtime.CompilerServices.CallConvCdecl) };

            var attrBuilder = new CustomAttributeBuilder(
                attrCtor,
                Array.Empty<object>(),
                [callConvsField],
                [callConvArray]
            );

            methodBuilder.SetCustomAttribute(attrBuilder);
        }
    }

    private Type GetTypeOrIntPtr(TypeSymbol type, bool byRef) {
        if (type.typeKind == TypeKind.FunctionPointer)
            return typeof(IntPtr);

        return GetType(type, byRef);
    }

    private void EmitMethod(MethodSymbol method, MethodBuilder methodBuilder) {
        if (_logger is not null) lock (_logger) _logger.WriteLine($"Emitting method {method}");

        if (method.isAbstract || method.isExtern)
            return;

        var body = _methodBodies[method];
        var ilBuilder = new RefILBuilder(method, this, methodBuilder.GetILGenerator(), _logger);
        var codeGen = new CodeGenerator(_compilation, this, method, body, ilBuilder, false, _diagnostics);
        codeGen.Generate();
    }

    private void EmitConstructor(ConstructorBuilder constructorBuilder) {
        var (constructor, body) = _constructorBodies[constructorBuilder];

        if (_logger is not null) lock (_logger) _logger.WriteLine($"Emitting constructor {constructor}");

        var ilBuilder = new RefILBuilder(constructor, this, constructorBuilder.GetILGenerator(), _logger);
        var codeGen = new CodeGenerator(_compilation, this, constructor, body, ilBuilder, false, _diagnostics);
        codeGen.Generate();
    }

    private ConstructorInfo CheckConstructorsStandardMap(MethodSymbol method) {
        var mapKey = LibraryHelpers.BuildMapKey(method);

        return mapKey switch {
            "Object<>_.ctor" => MethodInfoCache.Object_ctor,
            "Exception_.ctor" => MethodInfoCache.Exception_ctor,
            "Exception_.ctor_S?" => MethodInfoCache.Exception_ctor_S,
            "Nullable<>_.ctor_T" => GetNullableCtor(method.containingType.templateArguments[0].type.type),
            _ => throw ExceptionUtilities.UnexpectedValue(mapKey),
        };
    }

    private MethodInfo CheckStandardMap(MethodSymbol method) {
        var mapKey = LibraryHelpers.BuildMapKey(method);

        if (!_compilation.options.noStdLib && !_reportedGraphicsCall) {
            if ((object)method.containingType == _compilation.graphicsLibrary.Graphics.underlyingNamedType &&
                _compilation.options.outputKind != OutputKind.GraphicsApplication) {
                lock (_diagnostics) {
                    if (!_reportedGraphicsCall) {
                        _diagnostics.Push(Error.Unsupported.GraphicsCall());
                        _reportedGraphicsCall = true;
                    }
                }
            }
        }

        switch (mapKey) {
            case "Nullable<>_get_Value":
                return GetNullableValue(method.containingType.templateArguments[0].type.type);
            case "Nullable<>_get_HasValue":
                return GetNullableHasValue(method.containingType.templateArguments[0].type.type);
            case "Nullable<>_GetValueOrDefault":
                return GetNullableValueOrDefault(method.containingType.templateArguments[0].type.type);
            case "Nullable<>_GetValueOrDefault_T":
                return GetNullableValueOrDefaultT(method.containingType.templateArguments[0].type.type);
            case "Graphics_Initialize_SIIB":
                _graphicsInitialized = true;
                goto default;
            default:
                return _stlMap[mapKey];
        }
    }

    #region Libraries

    public static void Fill(long r, long g, long b) {
        GraphicsHandler.Fill(r, g, b);
    }

    public static bool GetKey(string text) {
        return GraphicsHandler.GetKey(text);
    }

    public static long? DrawSprite(BSprite sprite) {
        GraphicsHandler.DrawSprite(
            sprite.texture.mTexture,
            (int)sprite.src.x,
            (int)sprite.src.y,
            (int)sprite.src.w,
            (int)sprite.src.h,
            (int)sprite.dst.x,
            (int)sprite.dst.y,
            (int)sprite.dst.w,
            (int)sprite.dst.h,
            sprite.rotation
        );

        return 0;
    }

    public static long? DrawSprite(BSprite sprite, BVec2 offset) {
        var dstX = (int)sprite.dst.x;
        var dstY = (int)sprite.dst.y;

        if (offset is not null) {
            dstX -= (int)offset.x;
            dstY -= (int)offset.y;
        }

        GraphicsHandler.DrawSprite(
            sprite.texture.mTexture,
            (int)sprite.src.x,
            (int)sprite.src.y,
            (int)sprite.src.w,
            (int)sprite.src.h,
            dstX,
            dstY,
            (int)sprite.dst.w,
            (int)sprite.dst.h,
            sprite.rotation
        );

        return 0;
    }

    public static long? DrawText(BText text) {
        GraphicsHandler.DrawText(
            text.mFont,
            text.text,
            text.position.x,
            text.position.y,
            text.r,
            text.g,
            text.b
        );

        return 0;
    }

    public static long? DrawRect(BRect rect, long r, long g, long b) {
        GraphicsHandler.DrawRect((int)rect.x, (int)rect.y, (int)rect.w, (int)rect.h, r, g, b, null);
        return 0;
    }

    public static long? DrawRect(BRect rect, long r, long g, long b, long a) {
        GraphicsHandler.DrawRect((int)rect.x, (int)rect.y, (int)rect.w, (int)rect.h, r, g, b, a);
        return 0;
    }

    public static long? Draw(
        BTexture texture,
        BRect srcRect,
        BRect dstRect,
        long? rotation,
        bool? flip,
        double? alpha) {
        Microsoft.Xna.Framework.Rectangle? src = srcRect is null
            ? null
            : new Microsoft.Xna.Framework.Rectangle((int)srcRect.x, (int)srcRect.y, (int)srcRect.w, (int)srcRect.h);

        var dst = new Microsoft.Xna.Framework.Rectangle((int)dstRect.x, (int)dstRect.y, (int)dstRect.w, (int)dstRect.h);

        GraphicsHandler.Draw(
            texture.mTexture,
            src,
            dst,
            rotation,
            flip,
            alpha
        );

        return 0;
    }

    public static void InitializeGraphics(string title, long width, long height, bool usePointClamp = false) {
        GraphicsHandler.Title = title;
        GraphicsHandler.Width = (int)width;
        GraphicsHandler.Height = (int)height;
        GraphicsHandler.SetUsePointClamp(usePointClamp);
    }

    public static BSprite LoadSprite(string path, BVec2 position, BVec2 scale, long? rotation) {
        var mTexture = GraphicsHandler.LoadTexture(path, false, 0, 0, 0);
        var texture = new BTexture(mTexture);
        return new BSprite(texture, position, scale, rotation);
    }

    public static BText LoadText(
        string text,
        string path,
        BVec2 position,
        double fontSize,
        double? angle,
        long? r,
        long? g,
        long? b) {
        var mText = GraphicsHandler.LoadText(path, (float)fontSize);
        return new BText(text, path, position, fontSize, angle ?? 0, r ?? 0, g ?? 0, b ?? 0, mText);
    }

    public static BTexture LoadTexture(string path) {
        var mTexture = GraphicsHandler.LoadTexture(path, false, 255, 255, 255);
        return new BTexture(mTexture);
    }

    public static BTexture LoadTexture(string path, long r, long g, long b) {
        var mTexture = GraphicsHandler.LoadTexture(path, true, r, g, b);
        return new BTexture(mTexture);
    }

    public static bool GetMouseButton(string button) {
        return GraphicsHandler.GetMouseButton(button);
    }

    public static BVec2 GetMousePosition() {
        var (x, y) = GraphicsHandler.GetMousePosition();
        return new BVec2(x, y);
    }

    public static long GetScroll() {
        return GraphicsHandler.GetScroll();
    }

    public static BSound LoadSound(string path) {
        var mSound = GraphicsHandler.LoadSound(path);
        return new BSound(1, false, mSound);
    }

    public static void PlaySound(BSound sound) {
        GraphicsHandler.PlaySound(sound.mSound, sound.volume, sound.loop);
    }

    public static void SetCursorVisibility(bool visible) {
        GraphicsHandler.SetCursorVisibility(visible);
    }

    public static void LockFramerate(long fps) {
        GraphicsHandler.LockFramerate((int)fps);
    }

    private void GenerateSTLMap() {
        const BindingFlags Flags = BindingFlags.Public | BindingFlags.Static;
        const BindingFlags InstFlags = BindingFlags.Public | BindingFlags.Instance;
        const BindingFlags FamilyFlags = BindingFlags.Instance | BindingFlags.NonPublic;

        _stlMap = new Dictionary<string, MethodInfo>() {
            { "Console_Clear", typeof(Console).GetMethod("Clear", Flags, Type.EmptyTypes) },
            { "Console_GetWidth", typeof(Belte.Runtime.Console).GetMethod("GetWidth", Flags, Type.EmptyTypes) },
            { "Console_GetHeight", typeof(Belte.Runtime.Console).GetMethod("GetHeight", Flags, Type.EmptyTypes) },
            { "Console_Print_S?", typeof(Console).GetMethod("Write", Flags, [typeof(string)]) },
            { "Console_Print_A?", typeof(Console).GetMethod("Write", Flags, [typeof(object)]) },
            { "Console_Print_[?", typeof(Console).GetMethod("Write", Flags, [typeof(char[])]) },
            { "Console_PrintLine", typeof(Console).GetMethod("WriteLine", Flags, Type.EmptyTypes) },
            { "Console_PrintLine_S?", typeof(Console).GetMethod("WriteLine", Flags, [typeof(string)]) },
            { "Console_PrintLine_A?", typeof(Console).GetMethod("WriteLine", Flags, [typeof(object)]) },
            { "Console_PrintLine_[?", typeof(Console).GetMethod("WriteLine", Flags, [typeof(char[])]) },
            { "Console_Input", typeof(Console).GetMethod("ReadLine", Flags, Type.EmptyTypes) },
            { "Console_ResetColor", typeof(Console).GetMethod("ResetColor", Flags, Type.EmptyTypes) },
            { "Console_SetForegroundColor_I", typeof(Belte.Runtime.Console).GetMethod("SetForegroundColor", Flags, [typeof(long)]) },
            { "Console_SetBackgroundColor_I", typeof(Belte.Runtime.Console).GetMethod("SetBackgroundColor", Flags, [typeof(long)]) },
            { "Console_SetCursorPosition_I?I?", typeof(Belte.Runtime.Console).GetMethod("SetCursorPosition", Flags, [typeof(long?), typeof(long?)]) },
            { "Console_SetCursorVisibility_B", typeof(Belte.Runtime.Console).GetMethod("SetCursorVisibility", Flags, [typeof(bool)]) },
            { "Directory_Create_S", typeof(Belte.Runtime.Utilities).GetMethod("CreateDirectory", Flags, [typeof(string)]) },
            { "Directory_Delete_S", typeof(Belte.Runtime.Utilities).GetMethod("DeleteDirectory", Flags, [typeof(string)]) },
            { "Directory_Exists_S", typeof(Directory).GetMethod("Exists", Flags, [typeof(string)]) },
            { "File_AppendText_SS", typeof(File).GetMethod("AppendAllText", Flags, [typeof(string), typeof(string)]) },
            { "File_Create_S", typeof(File).GetMethod("Create", Flags, [typeof(string)]) },
            { "File_Copy_SS", typeof(File).GetMethod("Copy", Flags, [typeof(string), typeof(string)]) },
            { "File_Delete_S", typeof(File).GetMethod("Delete", Flags, [typeof(string)]) },
            { "File_Exists_S", typeof(File).GetMethod("Exists", Flags, [typeof(string)]) },
            { "File_ReadText_S", typeof(File).GetMethod("ReadAllText", Flags, [typeof(string)]) },
            { "File_WriteText_SS", typeof(File).GetMethod("WriteAllText", Flags, [typeof(string), typeof(string)]) },
            { "Math_Clamp_D?D?D?", typeof(Belte.Runtime.Math).GetMethod("Clamp", Flags, [typeof(double?), typeof(double?), typeof(double?)]) },
            { "Math_Clamp_DDD", typeof(Math).GetMethod("Clamp", Flags, [typeof(double), typeof(double), typeof(double)]) },
            { "Math_Clamp_F4?F4?F4?", typeof(Belte.Runtime.Math).GetMethod("Clamp", Flags, [typeof(float?), typeof(float?), typeof(float?)]) },
            { "Math_Clamp_F4F4F4", typeof(Math).GetMethod("Clamp", Flags, [typeof(float), typeof(float), typeof(float)]) },
            { "Math_Clamp_I?I?I?", typeof(Belte.Runtime.Math).GetMethod("Clamp", Flags, [typeof(long?), typeof(long?), typeof(long?)]) },
            { "Math_Clamp_III", typeof(Math).GetMethod("Clamp", Flags, [typeof(long), typeof(long), typeof(long)]) },
            { "Math_Clamp_U8?U8?U8?", typeof(Belte.Runtime.Math).GetMethod("Clamp", Flags, [typeof(ulong?), typeof(ulong?), typeof(ulong?)]) },
            { "Math_Clamp_U8U8U8", typeof(Math).GetMethod("Clamp", Flags, [typeof(ulong), typeof(ulong), typeof(ulong)]) },
            { "Math_Clamp_I4?I4?I4?", typeof(Belte.Runtime.Math).GetMethod("Clamp", Flags, [typeof(int?), typeof(int?), typeof(int?)]) },
            { "Math_Clamp_I4I4I4", typeof(Math).GetMethod("Clamp", Flags, [typeof(int), typeof(int), typeof(int)]) },
            { "Math_Clamp_U4?U4?U4?", typeof(Belte.Runtime.Math).GetMethod("Clamp", Flags, [typeof(uint?), typeof(uint?), typeof(uint?)]) },
            { "Math_Clamp_U4U4U4", typeof(Math).GetMethod("Clamp", Flags, [typeof(uint), typeof(uint), typeof(uint)]) },
            { "Math_Clamp_I2?I2?I2?", typeof(Belte.Runtime.Math).GetMethod("Clamp", Flags, [typeof(short?), typeof(short?), typeof(short?)]) },
            { "Math_Clamp_I2I2I2", typeof(Math).GetMethod("Clamp", Flags, [typeof(short), typeof(short), typeof(short)]) },
            { "Math_Clamp_U2?U2?U2?", typeof(Belte.Runtime.Math).GetMethod("Clamp", Flags, [typeof(ushort?), typeof(ushort?), typeof(ushort?)]) },
            { "Math_Clamp_U2U2U2", typeof(Math).GetMethod("Clamp", Flags, [typeof(ushort), typeof(ushort), typeof(ushort)]) },
            { "Math_Clamp_I1?I1?I1?", typeof(Belte.Runtime.Math).GetMethod("Clamp", Flags, [typeof(sbyte?), typeof(sbyte?), typeof(sbyte?)]) },
            { "Math_Clamp_I1I1I1", typeof(Math).GetMethod("Clamp", Flags, [typeof(sbyte), typeof(sbyte), typeof(sbyte)]) },
            { "Math_Clamp_U1?U1?U1?", typeof(Belte.Runtime.Math).GetMethod("Clamp", Flags, [typeof(byte?), typeof(byte?), typeof(byte?)]) },
            { "Math_Clamp_U1U1U1", typeof(Math).GetMethod("Clamp", Flags, [typeof(byte), typeof(byte), typeof(byte)]) },
            { "Math_Clamp_C?C?C?", typeof(Belte.Runtime.Math).GetMethod("Clamp", Flags, [typeof(char?), typeof(char?), typeof(char?)]) },
            { "Math_Clamp_CCC", typeof(Belte.Runtime.Math).GetMethod("Clamp", Flags, [typeof(char), typeof(char), typeof(char)]) },
            { "Math_Lerp_D?D?D?", typeof(Belte.Runtime.Math).GetMethod("Lerp", Flags, [typeof(double?), typeof(double?), typeof(double?)]) },
            { "Math_Lerp_DDD", typeof(Belte.Runtime.Math).GetMethod("Lerp", Flags, [typeof(double), typeof(double), typeof(double)]) },
            { "Math_Cos_D", typeof(Math).GetMethod("Cos", Flags, [typeof(double)]) },
            { "Math_Cos_D?", typeof(Belte.Runtime.Math).GetMethod("Cos", Flags, [typeof(double?)]) },
            { "Math_Cosh_D", typeof(Math).GetMethod("Cosh", Flags, [typeof(double)]) },
            { "Math_Cosh_D?", typeof(Belte.Runtime.Math).GetMethod("Cosh", Flags, [typeof(double?)]) },
            { "Math_Acos_D", typeof(Math).GetMethod("Acos", Flags, [typeof(double)]) },
            { "Math_Acos_D?", typeof(Belte.Runtime.Math).GetMethod("Acos", Flags, [typeof(double?)]) },
            { "Math_Acosh_D", typeof(Math).GetMethod("Acosh", Flags, [typeof(double)]) },
            { "Math_Acosh_D?", typeof(Belte.Runtime.Math).GetMethod("Acosh", Flags, [typeof(double?)]) },
            { "Math_Sin_D", typeof(Math).GetMethod("Sin", Flags, [typeof(double)]) },
            { "Math_Sin_D?", typeof(Belte.Runtime.Math).GetMethod("Sin", Flags, [typeof(double?)]) },
            { "Math_Sinh_D", typeof(Math).GetMethod("Sinh", Flags, [typeof(double)]) },
            { "Math_Sinh_D?", typeof(Belte.Runtime.Math).GetMethod("Sinh", Flags, [typeof(double?)]) },
            { "Math_Asin_D", typeof(Math).GetMethod("Asin", Flags, [typeof(double)]) },
            { "Math_Asin_D?", typeof(Belte.Runtime.Math).GetMethod("Asin", Flags, [typeof(double?)]) },
            { "Math_Asinh_D", typeof(Math).GetMethod("Asinh", Flags, [typeof(double)]) },
            { "Math_Asinh_D?", typeof(Belte.Runtime.Math).GetMethod("Asinh", Flags, [typeof(double?)]) },
            { "Math_Tan_D", typeof(Math).GetMethod("Tan", Flags, [typeof(double)]) },
            { "Math_Tan_D?", typeof(Belte.Runtime.Math).GetMethod("Tan", Flags, [typeof(double?)]) },
            { "Math_Tanh_D", typeof(Math).GetMethod("Tanh", Flags, [typeof(double)]) },
            { "Math_Tanh_D?", typeof(Belte.Runtime.Math).GetMethod("Tanh", Flags, [typeof(double?)]) },
            { "Math_Atan_D", typeof(Math).GetMethod("Atan", Flags, [typeof(double)]) },
            { "Math_Atan_D?", typeof(Belte.Runtime.Math).GetMethod("Atan", Flags, [typeof(double?)]) },
            { "Math_Atanh_D", typeof(Math).GetMethod("Atanh", Flags, [typeof(double)]) },
            { "Math_Atanh_D?", typeof(Belte.Runtime.Math).GetMethod("Atanh", Flags, [typeof(double?)]) },
            { "Math_Pow_DD", typeof(Math).GetMethod("Pow", Flags, [typeof(double), typeof(double)]) },
            { "Math_Pow_D?D?", typeof(Belte.Runtime.Math).GetMethod("Pow", Flags, [typeof(double?), typeof(double?)]) },
            { "Math_Pow_II", typeof(Belte.Runtime.Math).GetMethod("Pow", Flags, [typeof(long), typeof(long)]) },
            { "Math_Pow_I?I?", typeof(Belte.Runtime.Math).GetMethod("Pow", Flags, [typeof(long?), typeof(long?)]) },
            { "Math_Max_D?D?", typeof(Belte.Runtime.Math).GetMethod("Max", Flags, [typeof(double?), typeof(double?)]) },
            { "Math_Max_DD", typeof(Math).GetMethod("Max", Flags, [typeof(double), typeof(double)]) },
            { "Math_Max_F4?F4?", typeof(Belte.Runtime.Math).GetMethod("Max", Flags, [typeof(float?), typeof(float?)]) },
            { "Math_Max_F4F4", typeof(Math).GetMethod("Max", Flags, [typeof(float), typeof(float)]) },
            { "Math_Max_I?I?", typeof(Belte.Runtime.Math).GetMethod("Max", Flags, [typeof(long?), typeof(long?)]) },
            { "Math_Max_II", typeof(Math).GetMethod("Max", Flags, [typeof(long), typeof(long)]) },
            { "Math_Max_I4?I4?", typeof(Belte.Runtime.Math).GetMethod("Max", Flags, [typeof(int?), typeof(int?)]) },
            { "Math_Max_I4I4", typeof(Math).GetMethod("Max", Flags, [typeof(int), typeof(int)]) },
            { "Math_Max_U8?U8?", typeof(Belte.Runtime.Math).GetMethod("Max", Flags, [typeof(ulong?), typeof(ulong?)]) },
            { "Math_Max_U8U8", typeof(Math).GetMethod("Max", Flags, [typeof(ulong), typeof(ulong)]) },
            { "Math_Max_U4?U4?", typeof(Belte.Runtime.Math).GetMethod("Max", Flags, [typeof(uint?), typeof(uint?)]) },
            { "Math_Max_U4U4", typeof(Math).GetMethod("Max", Flags, [typeof(uint), typeof(uint)]) },
            { "Math_Min_D?D?", typeof(Belte.Runtime.Math).GetMethod("Min", Flags, [typeof(double?), typeof(double?)]) },
            { "Math_Min_DD", typeof(Math).GetMethod("Min", Flags, [typeof(double), typeof(double)]) },
            { "Math_Min_F4?F4?", typeof(Belte.Runtime.Math).GetMethod("Min", Flags, [typeof(float?), typeof(float?)]) },
            { "Math_Min_F4F4", typeof(Math).GetMethod("Min", Flags, [typeof(float), typeof(float)]) },
            { "Math_Min_I?I?", typeof(Belte.Runtime.Math).GetMethod("Min", Flags, [typeof(long?), typeof(long?)]) },
            { "Math_Min_II", typeof(Math).GetMethod("Min", Flags, [typeof(long), typeof(long)]) },
            { "Math_Min_I4?I4?", typeof(Belte.Runtime.Math).GetMethod("Min", Flags, [typeof(int?), typeof(int?)]) },
            { "Math_Min_I4I4", typeof(Math).GetMethod("Min", Flags, [typeof(int), typeof(int)]) },
            { "Math_Min_U8?U8?", typeof(Belte.Runtime.Math).GetMethod("Min", Flags, [typeof(ulong?), typeof(ulong?)]) },
            { "Math_Min_U8U8", typeof(Math).GetMethod("Min", Flags, [typeof(ulong), typeof(ulong)]) },
            { "Math_Min_U4?U4?", typeof(Belte.Runtime.Math).GetMethod("Min", Flags, [typeof(uint?), typeof(uint?)]) },
            { "Math_Min_U4U4", typeof(Math).GetMethod("Min", Flags, [typeof(uint), typeof(uint)]) },
            { "Math_Abs_D?", typeof(Belte.Runtime.Math).GetMethod("Abs", Flags, [typeof(double?)]) },
            { "Math_Abs_D", typeof(Math).GetMethod("Abs", Flags, [typeof(double)]) },
            { "Math_Abs_I?", typeof(Belte.Runtime.Math).GetMethod("Abs", Flags, [typeof(long?)]) },
            { "Math_Abs_I", typeof(Math).GetMethod("Abs", Flags, [typeof(long)]) },
            { "Math_Round_D?", typeof(Belte.Runtime.Math).GetMethod("Round", Flags, [typeof(double?)]) },
            { "Math_Round_D", typeof(Math).GetMethod("Round", Flags, [typeof(double)]) },
            { "Math_Floor_D?", typeof(Belte.Runtime.Math).GetMethod("Floor", Flags, [typeof(double?)]) },
            { "Math_Floor_D", typeof(Math).GetMethod("Floor", Flags, [typeof(double)]) },
            { "Math_Ceiling_D?", typeof(Belte.Runtime.Math).GetMethod("Ceiling", Flags, [typeof(double?)]) },
            { "Math_Ceiling_D", typeof(Math).GetMethod("Ceiling", Flags, [typeof(double)]) },
            { "Math_Sign_D?", typeof(Belte.Runtime.Math).GetMethod("Sign", Flags, [typeof(double?)]) },
            { "Math_Sign_D", typeof(Math).GetMethod("Sign", Flags, [typeof(double)]) },
            { "Math_Sign_I?", typeof(Belte.Runtime.Math).GetMethod("Sign", Flags, [typeof(long?)]) },
            { "Math_Sign_I", typeof(Math).GetMethod("Sign", Flags, [typeof(long)]) },
            { "Math_Exp_D?", typeof(Belte.Runtime.Math).GetMethod("Exp", Flags, [typeof(double?)]) },
            { "Math_Exp_D", typeof(Math).GetMethod("Exp", Flags, [typeof(double)]) },
            { "Math_Log_D?D?", typeof(Belte.Runtime.Math).GetMethod("Log", Flags, [typeof(double?), typeof(double?)]) },
            { "Math_Log_DD", typeof(Math).GetMethod("Log", Flags, [typeof(double), typeof(double)]) },
            { "Math_Log_D?", typeof(Belte.Runtime.Math).GetMethod("Log", Flags, [typeof(double?)]) },
            { "Math_Log_D", typeof(Math).GetMethod("Log", Flags, [typeof(double)]) },
            { "Math_Sqrt_D?", typeof(Belte.Runtime.Math).GetMethod("Sqrt", Flags, [typeof(double?)]) },
            { "Math_Sqrt_D", typeof(Math).GetMethod("Sqrt", Flags, [typeof(double)]) },
            { "Math_Truncate_D?", typeof(Belte.Runtime.Math).GetMethod("Truncate", Flags, [typeof(double?)]) },
            { "Math_Truncate_D", typeof(Math).GetMethod("Truncate", Flags, [typeof(double)]) },
            { "Math_DegToRad_D?", typeof(Belte.Runtime.Math).GetMethod("DegToRad", Flags, [typeof(double?)]) },
            { "Math_DegToRad_D", typeof(double).GetMethod("DegreesToRadians", Flags, [typeof(double)]) },
            { "Math_RadToDeg_D?", typeof(Belte.Runtime.Math).GetMethod("RadToDeg", Flags, [typeof(double?)]) },
            { "Math_RadToDeg_D", typeof(double).GetMethod("RadiansToDegrees", Flags, [typeof(double)]) },
            { "LowLevel_GetHashCode_O", typeof(Belte.Runtime.Utilities).GetMethod("GetHashCode", Flags, [typeof(object)]) },
            { "LowLevel_GetTypeName_O", typeof(Belte.Runtime.Utilities).GetMethod("GetTypeName", Flags, [typeof(object)]) },
            { "LowLevel_GetType_A", typeof(Belte.Runtime.Utilities).GetMethod("AnyGetType", Flags, [typeof(object)]) },
            { "LowLevel_ThrowNullConditionException", typeof(Belte.Runtime.ThrowHelper).GetMethod("ThrowNullConditionException", Flags, Type.EmptyTypes) },
            { "LowLevel_CreateLPCSTR_S", typeof(Belte.Runtime.Utilities).GetMethod("CreateLPCSTR", Flags, [typeof(string)]) },
            { "LowLevel_CreateLPCSTR_UTF_S", typeof(Belte.Runtime.Utilities).GetMethod("CreateLPCSTR_UTF", Flags, [typeof(string)]) },
            { "LowLevel_CreateLPCWSTR_S", typeof(Belte.Runtime.Utilities).GetMethod("CreateLPCWSTR", Flags, [typeof(string)]) },
            { "LowLevel_FreeLPCSTR_U*", typeof(Belte.Runtime.Utilities).GetMethod("FreeLPCSTR", Flags, [typeof(byte*)]) },
            { "LowLevel_FreeLPCWSTR_C*", typeof(Belte.Runtime.Utilities).GetMethod("FreeLPCWSTR", Flags, [typeof(char*)]) },
            { "LowLevel_ReadLPCSTR_U*", typeof(Belte.Runtime.Utilities).GetMethod("ReadLPCSTR", Flags, [typeof(byte*)]) },
            { "LowLevel_ReadLPCWSTR_C*", typeof(Belte.Runtime.Utilities).GetMethod("ReadLPCWSTR", Flags, [typeof(char*)]) },
            { "LowLevel_GetGCPtr_O", typeof(Belte.Runtime.Utilities).GetMethod("GetGCPtr", Flags, [typeof(object)]) },
            { "LowLevel_FreeGCHandle_V*", typeof(Belte.Runtime.Utilities).GetMethod("FreeGCHandle", Flags, [typeof(void*)]) },
            { "LowLevel_GetObject_V*", typeof(Belte.Runtime.Utilities).GetMethod("GetObject", Flags, [typeof(void*)]) },
            { "LowLevel_IsLittleEndian", typeof(Belte.Runtime.Utilities).GetMethod("IsLittleEndian", Flags, []) },
            { "LowLevel_ReverseEndianness_I4", typeof(System.Buffers.Binary.BinaryPrimitives).GetMethod("ReverseEndianness", Flags, [typeof(int)]) },
            { "HashCode_Combine_I4I4", typeof(Belte.Runtime.Utilities).GetMethod("HashCodeCombine", Flags, [typeof(int), typeof(int)]) },
            { "HashCode_Combine_I4I4I4", typeof(Belte.Runtime.Utilities).GetMethod("HashCodeCombine", Flags, [typeof(int), typeof(int), typeof(int)]) },
            { "HashCode_Combine_I4I4I4I4", typeof(Belte.Runtime.Utilities).GetMethod("HashCodeCombine", Flags, [typeof(int), typeof(int), typeof(int), typeof(int)]) },
            { "HashCode_Combine_I4I4I4I4I4", typeof(Belte.Runtime.Utilities).GetMethod("HashCodeCombine", Flags, [typeof(int), typeof(int), typeof(int), typeof(int), typeof(int)]) },
            { "HashCode_Combine_I4I4I4I4I4I4", typeof(Belte.Runtime.Utilities).GetMethod("HashCodeCombine", Flags, [typeof(int), typeof(int), typeof(int), typeof(int), typeof(int), typeof(int)]) },
            { "HashCode_Combine_I4I4I4I4I4I4I4", typeof(Belte.Runtime.Utilities).GetMethod("HashCodeCombine", Flags, [typeof(int), typeof(int), typeof(int), typeof(int), typeof(int), typeof(int), typeof(int)]) },
            { "HashCode_Combine_I4I4I4I4I4I4I4I4", typeof(Belte.Runtime.Utilities).GetMethod("HashCodeCombine", Flags, [typeof(int), typeof(int), typeof(int), typeof(int), typeof(int), typeof(int), typeof(int), typeof(int)]) },
            { "Time_Now", typeof(Belte.Runtime.Utilities).GetMethod("TimeNow", Flags, Type.EmptyTypes) },
            { "Time_Sleep_I", typeof(Belte.Runtime.Utilities).GetMethod("TimeSleep", Flags, [typeof(long)]) },
            { "String_Ascii_S", typeof(Belte.Runtime.Utilities).GetMethod("Ascii", Flags, [typeof(string)]) },
            { "String_Char_I", typeof(Belte.Runtime.Utilities).GetMethod("Char", Flags, [typeof(long)]) },
            { "String_Split_SS", typeof(Belte.Runtime.Utilities).GetMethod("Split", Flags, [typeof(string), typeof(string)]) },
            { "String_Length_S", typeof(Belte.Runtime.Utilities).GetMethod("StringLength", Flags, [typeof(string)]) },
            { "String_IndexOf_SC", typeof(Belte.Runtime.Utilities).GetMethod("StringIndexOf", Flags, [typeof(string), typeof(char)]) },
            { "String_IsNullOrWhiteSpace_S?", typeof(string).GetMethod("IsNullOrWhiteSpace", Flags, [typeof(string)]) },
            { "String_IsNullOrWhiteSpace_C?", typeof(Belte.Runtime.Utilities).GetMethod("IsNullOrWhiteSpace", Flags, [typeof(char?)]) },
            { "String_IsDigit_C?", typeof(Belte.Runtime.Utilities).GetMethod("IsDigit", Flags, [typeof(char?)]) },
            { "String_Substring_SI?I?", typeof(Belte.Runtime.Utilities).GetMethod("Substring", Flags, [typeof(string), typeof(long?), typeof(long?)]) },
            { "String_PadLeft_SCI", typeof(Belte.Runtime.Utilities).GetMethod("StringPadLeft", Flags, [typeof(string), typeof(char), typeof(long)]) },
            { "String_PadRight_SCI", typeof(Belte.Runtime.Utilities).GetMethod("StringPadRight", Flags, [typeof(string), typeof(char), typeof(long)]) },
            { "String_Replace_SSS", typeof(Belte.Runtime.Utilities).GetMethod("StringReplace", Flags, [typeof(string), typeof(string), typeof(string)]) },
            { "String_Trim_S", typeof(Belte.Runtime.Utilities).GetMethod("StringTrim", Flags, [typeof(string)]) },
            { "String_Trim_S[", typeof(Belte.Runtime.Utilities).GetMethod("StringTrim", Flags, [typeof(string), typeof(char[])]) },
            { "String_TrimStart_S", typeof(Belte.Runtime.Utilities).GetMethod("StringTrimStart", Flags, [typeof(string)]) },
            { "String_TrimStart_S[", typeof(Belte.Runtime.Utilities).GetMethod("StringTrimStart", Flags, [typeof(string), typeof(char[])]) },
            { "String_TrimEnd_S", typeof(Belte.Runtime.Utilities).GetMethod("StringTrimEnd", Flags, [typeof(string)]) },
            { "String_TrimEnd_S[", typeof(Belte.Runtime.Utilities).GetMethod("StringTrimEnd", Flags, [typeof(string), typeof(char[])]) },
            { "String_Contains_SS", typeof(Belte.Runtime.Utilities).GetMethod("StringContains", Flags, [typeof(string), typeof(string)]) },
            { "Int_Parse_S?", typeof(Belte.Runtime.Utilities).GetMethod("IntParse", Flags, [typeof(string)]) },
            { "Int_ToString_IS", typeof(Belte.Runtime.Utilities).GetMethod("IntToString", Flags, [typeof(long), typeof(string)]) },
            { "Decimal_IsNaN_F4", typeof(float).GetMethod("IsNaN", Flags, [typeof(float)]) },
            { "Decimal_IsPosInfinity_F4", typeof(float).GetMethod("IsPositiveInfinity", Flags, [typeof(float)]) },
            { "Decimal_IsNegInfinity_F4", typeof(float).GetMethod("IsNegativeInfinity", Flags, [typeof(float)]) },
            { "Decimal_IsInfinity_F4", typeof(float).GetMethod("IsInfinity", Flags, [typeof(float)]) },
            { "Decimal_IsNaN_F8", typeof(double).GetMethod("IsNaN", Flags, [typeof(double)]) },
            { "Decimal_IsPosInfinity_F8", typeof(double).GetMethod("IsPositiveInfinity", Flags, [typeof(double)]) },
            { "Decimal_IsNegInfinity_F8", typeof(double).GetMethod("IsNegativeInfinity", Flags, [typeof(double)]) },
            { "Decimal_IsInfinity_F8", typeof(double).GetMethod("IsInfinity", Flags, [typeof(double)]) },
            { "Decimal_Parse_S?", typeof(Belte.Runtime.Utilities).GetMethod("DecimalParse", Flags, [typeof(string)]) },
            { "Decimal_ToString_DS", typeof(Belte.Runtime.Utilities).GetMethod("DecimalToString", Flags, [typeof(double), typeof(string)]) },
            { "Object<>_ToString", typeof(object).GetMethod("ToString", InstFlags, Type.EmptyTypes) },
            { "Object<>_Equals_O?", typeof(object).GetMethod("Equals", InstFlags, [typeof(object)]) },
            { "Object<>_GetHashCode", typeof(object).GetMethod("GetHashCode", InstFlags, Type.EmptyTypes) },
            { "Object<>_Finalize", typeof(object).GetMethod("Finalize", FamilyFlags, Type.EmptyTypes) },
            { "Graphics_Initialize_SIIB", typeof(Executor).GetMethod("InitializeGraphics", Flags, [typeof(string), typeof(long), typeof(long), typeof(bool)]) },
            { "Graphics_Fill_III", typeof(Executor).GetMethod("Fill", Flags, [typeof(long), typeof(long), typeof(long)]) },
            { "Graphics_GetKey_S", typeof(Executor).GetMethod("GetKey", Flags, [typeof(string)]) },
            { "Graphics_DrawSprite_S", typeof(Executor).GetMethod("DrawSprite", Flags, [typeof(BSprite)]) },
            { "Graphics_DrawText_T", typeof(Executor).GetMethod("DrawText", Flags, [typeof(BText)]) },
            { "Graphics_DrawRect_RIII", typeof(Executor).GetMethod("DrawRect", Flags, [typeof(BRect), typeof(long), typeof(long), typeof(long)]) },
            { "Graphics_LoadSprite_SVV?I?", typeof(Executor).GetMethod("LoadSprite", Flags, [typeof(string), typeof(BVec2), typeof(BVec2), typeof(long?)]) },
            { "Graphics_LoadText_SSVDD?I?I?I?", typeof(Executor).GetMethod("LoadText", Flags, [typeof(string), typeof(string), typeof(BVec2), typeof(double), typeof(double?), typeof(long?), typeof(long?), typeof(long?)]) },
            { "Graphics_LockFramerate_I", typeof(Executor).GetMethod("LockFramerate", Flags, [typeof(long)]) },
            { "Graphics_DrawSprite_SV", typeof(Executor).GetMethod("DrawSprite", Flags, [typeof(BSprite), typeof(BVec2)]) },
            { "Graphics_LoadTexture_S", typeof(Executor).GetMethod("LoadTexture", Flags, [typeof(string)]) },
            { "Graphics_LoadTexture_SIII", typeof(Executor).GetMethod("LoadTexture", Flags, [typeof(string), typeof(long), typeof(long), typeof(long)]) },
            { "Graphics_Draw_TR?RI?B?D?", typeof(Executor).GetMethod("Draw", Flags, [typeof(BTexture), typeof(BRect), typeof(BRect), typeof(long?), typeof(bool?), typeof(double?)]) },
            { "Graphics_DrawRect_RIIII", typeof(Executor).GetMethod("DrawRect", Flags, [typeof(BRect), typeof(long), typeof(long), typeof(long), typeof(long)]) },
            { "Graphics_GetMouseButton_S", typeof(Executor).GetMethod("GetMouseButton", Flags, [typeof(string)]) },
            { "Graphics_GetMousePosition", typeof(Executor).GetMethod("GetMousePosition", Flags, Type.EmptyTypes) },
            { "Graphics_GetScroll", typeof(Executor).GetMethod("GetScroll", Flags, Type.EmptyTypes) },
            { "Graphics_LoadSound_S", typeof(Executor).GetMethod("LoadSound", Flags, [typeof(string)]) },
            { "Graphics_PlaySound_S", typeof(Executor).GetMethod("PlaySound", Flags, [typeof(BSound)]) },
            { "Graphics_SetCursorVisibility_B", typeof(Executor).GetMethod("SetCursorVisibility", Flags, [typeof(bool)]) },
            { "Vec2_Copy", typeof(BVec2).GetMethod("Copy", InstFlags, Type.EmptyTypes) },
        };
    }

    #endregion
}
