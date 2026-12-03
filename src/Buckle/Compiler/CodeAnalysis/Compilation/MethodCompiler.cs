using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Buckle.CodeAnalysis.Binding;
using Buckle.CodeAnalysis.Evaluating;
using Buckle.CodeAnalysis.FlowAnalysis;
using Buckle.CodeAnalysis.Lowering;
using Buckle.CodeAnalysis.Symbols;
using Buckle.CodeAnalysis.Syntax;
using Buckle.Diagnostics;
using Buckle.Utilities;
using Diagnostics;
using Microsoft.CodeAnalysis.PooledObjects;

namespace Buckle.CodeAnalysis;

internal sealed partial class MethodCompiler : SymbolVisitor<TypeCompilationState, object> {
    private readonly Compilation _compilation;
    private readonly BelteDiagnosticQueue _diagnostics;
    private readonly ConcurrentDictionary<MethodSymbol, BoundBlockStatement> _methodBodies;
    private readonly ConcurrentDictionary<MethodSymbol, EvaluatorSlotManager> _methodLayouts;
    private readonly MultiDictionary<NamedTypeSymbol, NamedTypeSymbol> _synthesizedNestedTypes;
    private readonly ArrayBuilder<NamedTypeSymbol> _types;
    private readonly ImmutableDictionary<NamedTypeSymbol, EvaluatorSlotManager>.Builder _typeLayouts;
    private readonly Dictionary<NamedTypeSymbol, SynthesizedEnumMethodContainer> _enumMethodContainerTypes;
    private readonly Predicate<Symbol> _filter;
    private readonly bool _collectSymbols;
    private readonly bool _hasDeclarationErrors;

    private ConcurrentQueue<Action> _workQueue;
    private ManualResetEventSlim _signal;
    private int _pending;
    private volatile bool _stopping;
    private AutoResetEvent _workAvailable;
    private ManualResetEventSlim _done;

    private ImmutableDictionary<FieldSymbol, NamedTypeSymbol>.Builder _lazyFixedImplementationTypes;
    private ImmutableDictionary<MethodSymbol, BoundBlockStatement>.Builder _lazyExpandedTemplateMethods;
    private ArrayBuilder<SynthesizedTemplateType> _lazyExpandedTemplateTypes;
    private MethodSymbol _entryPoint;
    private MethodSymbol _updatePoint;

    private volatile bool _sawCompileTimeExpression;
    private volatile bool _sawNonTypeTemplate;

    private long _millisecondsBinding;
    private long _millisecondsDiagnosticPass;
    private long _millisecondsLowering;

    private MethodCompiler(
        Compilation compilation,
        BelteDiagnosticQueue diagnostics,
        MethodSymbol entryPoint,
        MethodSymbol updatePoint,
        ImmutableDictionary<NamedTypeSymbol, EvaluatorSlotManager>.Builder typeLayouts,
        Dictionary<NamedTypeSymbol, SynthesizedEnumMethodContainer> enumMethodContainerTypes,
        Predicate<Symbol> filter,
        bool collectSymbols,
        bool hasDeclarationErrors) {
        _compilation = compilation;
        _diagnostics = diagnostics;
        _entryPoint = entryPoint;
        _updatePoint = updatePoint;
        _filter = filter;
        _types = ArrayBuilder<NamedTypeSymbol>.GetInstance();
        _methodBodies = [];
        _methodLayouts = [];
        _typeLayouts = typeLayouts;
        _synthesizedNestedTypes = [];
        _collectSymbols = collectSymbols;
        _enumMethodContainerTypes = enumMethodContainerTypes;
        _hasDeclarationErrors = hasDeclarationErrors;
    }

    internal bool transpiling => _compilation.options.buildMode == BuildMode.CSharpTranspile;

    internal bool evaluating => _compilation.options.buildMode.Evaluating();

    // TODO Experimental: Evaluator resolves non-type templates at runtime
    // Mostly works but currently breaks with compile-time has method constraints
    // internal bool allowNonTypeTemplates => _compilation.options.buildMode.SupportsNonTypeTemplates();
    internal bool allowNonTypeTemplates => false;

    internal static BoundProgram CompileMethodBodies(
        Compilation compilation,
        BelteDiagnosticQueue diagnostics,
        Predicate<Symbol> filter,
        bool hasDeclarationErrors,
        bool skipEntryPoint = false,
        bool collectSymbols = false) {
        var emittingToDll = compilation.options.outputKind == OutputKind.DynamicallyLinkedLibrary;
        var globalNamespace = compilation.globalNamespaceInternal;

        var typeLayouts = ImmutableDictionary.CreateBuilder<NamedTypeSymbol, EvaluatorSlotManager>();

        // Unfortunately we have to do this even if we don't use it
        // We have to allow any future programs to use layouts from this one
        EvaluatorTypeLayoutVisitor.CreateTypeLayouts(typeLayouts, globalNamespace);
        var previousProgram = compilation?.previous?.boundProgram;
        var previousLayouts = previousProgram?.typeLayouts;

        if (previousLayouts is not null) {
            foreach (var layout in previousLayouts)
                typeLayouts.TryAdd(layout.Key, layout.Value);
        }

        // TODO If this gets expensive we can store it in the bound program directly instead of recalculating
        // Figured that this usually will be really small
        var enumMethodContainerTypes = new Dictionary<NamedTypeSymbol, SynthesizedEnumMethodContainer>();

        if (previousProgram is not null) {
            var current = previousProgram;

            do {
                foreach (var type in current.types) {
                    if (type is SynthesizedEnumMethodContainer enumContainer)
                        enumMethodContainerTypes.Add(enumContainer.enumType, enumContainer);
                }

                current = current.previous;
            } while (current is not null);
        }

        var entryPoint = (emittingToDll || skipEntryPoint) ? null : GetEntryPoint(compilation, diagnostics);
        var updatePoint = (emittingToDll || skipEntryPoint) ? null : GetUpdatePoint(compilation, entryPoint, diagnostics);

        if (!compilation.options.isScript) {
            if (updatePoint is not null && !entryPoint.containingType.Equals(updatePoint.containingType))
                diagnostics.Push(Error.SeparateMainAndUpdate(updatePoint.location));
        }

        var methodCompiler = new MethodCompiler(
            compilation,
            diagnostics,
            entryPoint,
            updatePoint,
            typeLayouts,
            enumMethodContainerTypes,
            filter,
            collectSymbols,
            hasDeclarationErrors
        );

        if (compilation.options.concurrentBuild) {
            // TODO Make parallel
            methodCompiler.CompileExpansionMethods(globalNamespace);

            methodCompiler._workQueue = new();
            methodCompiler._signal = new(false);
            methodCompiler._workAvailable = new(false);
            methodCompiler._done = new(false);

            methodCompiler.StartWorkers(compilation.options.maxCoreCount);
            methodCompiler.Enqueue(() => methodCompiler.CompileNamespace(globalNamespace));
            methodCompiler.WaitForCompletion();

            methodCompiler._stopping = true;
            methodCompiler._signal.Set();
        } else {
            methodCompiler.CompileExpansionMethods(globalNamespace);
            methodCompiler.CompileNamespace(globalNamespace);
        }

        var anonymousTypes = compilation.GetAnonymousTypes();

        if (!anonymousTypes.IsDefault)
            methodCompiler._types.AddRange(anonymousTypes);

        // TODO Make parallel?
        var synthesizedTypes = compilation.GetSynthesizedTypes();

        if (!synthesizedTypes.IsDefault) {
            foreach (var type in synthesizedTypes) {
                EvaluatorTypeLayoutVisitor.CreateTypeLayouts(methodCompiler._typeLayouts, type);
                methodCompiler.CompileNamedType(type);
                Debug.Assert(type.containingType is not null);
                methodCompiler._synthesizedNestedTypes.Add(type.containingType, type);
            }
        }

        var timer = compilation.options.time ? Stopwatch.StartNew() : null;

        if (!hasDeclarationErrors && !diagnostics.AnyErrors()) {
            if (methodCompiler._sawCompileTimeExpression)
                methodCompiler.ComputeCompileTimeExpressions();

            // TODO Evaluator supports non-type templates natively but we still to do this for diagnostic collection
            // Is there a way to get around doing this?
            if (methodCompiler._sawNonTypeTemplate/* && !allowNonTypeTemplates*/)
                methodCompiler.ExpandTemplates();

            methodCompiler.PerformEntireProgramOptimizationPass(shouldInline: false);
        }

        if (compilation.options.isScript && methodCompiler._updatePoint is null)
            methodCompiler._updatePoint = compilation.GetLateScriptUpdatePoint(methodCompiler._methodBodies);

        if (compilation.options.optimizationLevel == OptimizationLevel.Debug)
            methodCompiler.InjectSequencePoints();

        if (((SourceModuleSymbol)compilation.sourceModule).hasBadAttributes &&
            !hasDeclarationErrors && !diagnostics.AnyErrors()) {
            diagnostics.Push(Error.ModuleEmitFailure(compilation.sourceModule.name));
        }

        compilation.templateMetadataReader.ForceComplete();

        if (compilation.options.time) {
            timer.Stop();

            diagnostics.Push(new BelteDiagnostic(
                DiagnosticSeverity.Debug,
                $"    Thread-local binding time spent in primary binding: {methodCompiler._millisecondsBinding} ms"
            ));

            diagnostics.Push(new BelteDiagnostic(
                DiagnosticSeverity.Debug,
                $"    Thread-local binding time spent in diagnostics passes: {methodCompiler._millisecondsDiagnosticPass} ms"
            ));

            diagnostics.Push(new BelteDiagnostic(
                DiagnosticSeverity.Debug,
                $"    Thread-local binding time spent in lowering: {methodCompiler._millisecondsLowering} ms"
            ));

            diagnostics.Push(new BelteDiagnostic(
                DiagnosticSeverity.Debug,
                $"    Thread-local binding time spent in post passes: {timer.ElapsedMilliseconds} ms"
            ));
        }

        return methodCompiler.CreateBoundProgram();
    }

    private void StartWorkers(int count) {
        for (var i = 0; i < count; i++) {
            var thread = new Thread(WorkerLoop) {
                IsBackground = true
            };

            thread.Start();
        }
    }

    private void WorkerLoop() {
        while (true) {
            if (_stopping)
                return;

            if (_workQueue.TryDequeue(out var work)) {
                work();

                if (Interlocked.Decrement(ref _pending) == 0)
                    _done.Set();

                continue;
            }

            _workAvailable.WaitOne();
        }
    }

    private void Enqueue(Action work) {
        Interlocked.Increment(ref _pending);

        _workQueue.Enqueue(work);
        _workAvailable.Set();
    }

    private void WaitForCompletion() {
        _done.Wait();
    }

    private static MethodSymbol GetEntryPoint(Compilation compilation, BelteDiagnosticQueue diagnostics) {
        return compilation.GetEntryPoint(diagnostics);
    }

    private static MethodSymbol GetUpdatePoint(
        Compilation compilation,
        MethodSymbol entryPoint,
        BelteDiagnosticQueue diagnostics) {
        return compilation.GetUpdatePoint(entryPoint, diagnostics);
    }

    private BoundProgram CreateBoundProgram() {
        ImmutableDictionary<MethodSymbol, BoundBlockStatement> methodBodies;
        ImmutableArray<NamedTypeSymbol> types;

        if (!allowNonTypeTemplates && _lazyExpandedTemplateTypes is not null && _lazyExpandedTemplateTypes.Any()) {
            _types.AddRange(_lazyExpandedTemplateTypes.Cast<NamedTypeSymbol>());
            types = _types.ToImmutableAndFree();

            foreach (var templateType in _lazyExpandedTemplateTypes) {
                if (templateType.containingType is not null)
                    _synthesizedNestedTypes.Add(templateType.containingType, templateType);
            }
        } else {
            types = _types.ToImmutableAndFree();
        }

        if (!allowNonTypeTemplates && _lazyExpandedTemplateMethods is not null && _lazyExpandedTemplateMethods.Any()) {
            _lazyExpandedTemplateMethods.AddRange(_methodBodies);
            methodBodies = _lazyExpandedTemplateMethods.ToImmutableDictionary();
        } else {
            methodBodies = _methodBodies.ToImmutableDictionary();
        }

        return new BoundProgram(
            _compilation,
            methodBodies,
            _methodLayouts.ToImmutableDictionary(),
            types,
            _typeLayouts.ToImmutable(),
            _synthesizedNestedTypes,
            _lazyFixedImplementationTypes is null ? [] : _lazyFixedImplementationTypes.ToImmutable(),
            _entryPoint,
            _updatePoint,
            _compilation.previous?.boundProgram
        );
    }

    private void PerformEntireProgramOptimizationPass(bool shouldInline) {
        if (_compilation.options.optimizationLevel != OptimizationLevel.Release)
            return;

        if (_lazyExpandedTemplateMethods is not null && _lazyExpandedTemplateMethods.Any()) {
            var emptyMap = new Dictionary<Symbol, ConstantValue>();
            // Modifying the immutable dictionary builder invalidates the enumerator
            var templateMethods = _lazyExpandedTemplateMethods.ToImmutable();

            foreach (var (method, body) in templateMethods) {
                if (body is not null) {
                    // TODO Need to consider combining the constant folding pass into the optimizer pass
                    // This would reduce tree traversals, but could actually end up being more expensive
                    // because during the constant folding loop in compile-time-expression expansion,
                    // the optimizer checks are unnecessary
                    var foldedBody = ConstantFoldingPass.Fold(
                        body,
                        emptyMap,
                        out _,
                        _diagnostics
                    );

                    foldedBody = (BoundBlockStatement)Optimizer.Optimize(
                        _compilation,
                        foldedBody,
                        out var _1,
                        performPureMethodInlining: false
                    );

                    foldedBody = Optimizer.RemoveDeadCode(
                        _compilation,
                        method,
                        foldedBody,
                        BelteDiagnosticQueue.Discarded
                    );

                    Debug.Assert(!_1);

                    _lazyExpandedTemplateMethods[method] = foldedBody;
                }
            }
        }

        return;

        // TODO Many optimizations could happen here
        // TODO Method inlining
        // TODO Additional constant folding passes, especially on expanded template bodies
        /*
        if (_compilation.options.optimizationLevel != OptimizationLevel.Release || !shouldInline)
            return;

        var inlineableMethods = new ConcurrentDictionary<MethodSymbol, CanInlineVisitor.InlineInformation>();

        foreach (var (method, body) in _methodBodies) {
            if (!MethodIsInlineable(method)) {
                inlineableMethods[method] = default;
                continue;
            }

            if (!CanInlineVisitor.MethodBodyIsInlineable(method, body, out var inlineInformation)) {
                inlineableMethods[method] = default;
                continue;
            }

            inlineableMethods[method] = inlineInformation;
        }

        Parallel.ForEach(_methodBodies, OptimizeBody);

        static bool MethodIsInlineable(MethodSymbol method) {
            switch (method.methodKind) {
                case MethodKind.Destructor:
                case MethodKind.Ordinary:
                case MethodKind.LocalFunction:
                case MethodKind.Operator:
                case MethodKind.Conversion:
                case MethodKind.AnonymousFunction:
                case MethodKind.Lambda:
                case MethodKind.Literal:
                case MethodKind.PropertyGet:
                case MethodKind.PropertySet:
                    break;
                case MethodKind.Constructor:
                case MethodKind.StaticConstructor:
                case MethodKind.Finalizer:
                case MethodKind.FunctionPointerSignature:
                case MethodKind.FunctionSignature:
                case MethodKind.ExplicitInterfaceImplementation:
                    return false;
                default:
                    throw ExceptionUtilities.UnexpectedValue(method.methodKind);
            }

            // TODO Could potentially do some devirtualization
            if (method.isOverride && !method.isSealed)
                return false;

            return true;
        }

        void OptimizeBody(KeyValuePair<MethodSymbol, BoundBlockStatement> pair) {
            MethodInliner.Visit(pair.Key, pair.Value, inlineableMethods, _methodBodies);
        }
        */
    }

    private void ComputeCompileTimeExpressions() {
        ImmutableDictionary<MethodSymbol, BoundBlockStatement> newMethodBodies;
        ImmutableDictionary<MethodSymbol, EvaluatorSlotManager> newMethodLayouts;

        if (!evaluating) {
            var methodBodiesBuilder = ImmutableDictionary.CreateBuilder<MethodSymbol, BoundBlockStatement>();
            var methodLayoutsBuilder = ImmutableDictionary.CreateBuilder<MethodSymbol, EvaluatorSlotManager>();

            var current = _methodBodies.ToDictionary();
            var currentCompilation = _compilation;

            while (currentCompilation is not null) {
                // Previous compilation may have been built with Evaluator layouts already
                // But the current one definitely hasn't
                if (currentCompilation != _compilation && currentCompilation.boundProgram.methodLayouts.Count > 0) {
                    Debug.Assert(currentCompilation.boundProgram.methodLayouts.Count == currentCompilation.boundProgram.methodBodies.Count);
                    methodBodiesBuilder.AddRange(currentCompilation.boundProgram.methodBodies);
                    methodLayoutsBuilder.AddRange(currentCompilation.boundProgram.methodLayouts);
                } else {
                    foreach (var (key, value) in current) {
                        methodBodiesBuilder.Add(key, EvaluatorSlotRewriter.Rewrite(
                            _compilation,
                            key,
                            value,
                            _typeLayouts,
                            _compilation.previous?.boundProgram,
                            out var manager
                        ));

                        methodLayoutsBuilder.Add(key, manager);
                    }
                }

                // We have to recompute libraries because they aren't always built with evaluator slots in mind
                currentCompilation = currentCompilation.previous;
                current = currentCompilation?.boundProgram?.methodBodies?.ToDictionary();
            }

            newMethodBodies = methodBodiesBuilder.ToImmutable();
            newMethodLayouts = methodLayoutsBuilder.ToImmutable();
        } else {
            newMethodBodies = _methodBodies.ToImmutableDictionary();
            newMethodLayouts = _methodLayouts.ToImmutableDictionary();
        }

        var boundProgram = new BoundProgram(
            _compilation,
            newMethodBodies,
            newMethodLayouts,
            _types.ToImmutable(),
            _typeLayouts.ToImmutable(),
            _synthesizedNestedTypes,
            _lazyFixedImplementationTypes is null ? [] : _lazyFixedImplementationTypes.ToImmutable(),
            null,
            null,
            _compilation.previous?.boundProgram
        );

        var evaluatorContext = new EvaluatorContext(_compilation.options);
        var constantMap = new Dictionary<Symbol, ConstantValue>();

        var staticConstructors = ArrayBuilder<MethodSymbol>.GetInstance();

        foreach (var (method, body) in _methodBodies) {
            if (body is not null) {
                if (method.methodKind == MethodKind.StaticConstructor)
                    staticConstructors.Add(method);

                var loweredBody = CompileTimeLowerer.Lower(
                    method,
                    body,
                    _diagnostics,
                    boundProgram,
                    evaluatorContext,
                    _compilation,
                    constantMap
                );

                _methodBodies[method] = loweredBody;
            }
        }

        if (constantMap.Count != 0) {
            // First iterate static constructor initializers until all fields are resolved
            // Then do a final pass on all methods to resolve locals which may have field dependencies
            bool progress;

            do {
                progress = false;

                for (var i = staticConstructors.Count - 1; i >= 0; i--) {
                    var cctor = staticConstructors[i];

                    var foldedBody = ConstantFoldingPass.Fold(
                        _methodBodies[cctor],
                        constantMap,
                        out var madeProgress,
                        _diagnostics
                    );

                    progress |= madeProgress;

                    // This happens because we use the static constructor as a placeholder location for constexpr
                    // initializers that need to be constant folded late
                    // This doesn't prevent the symbol from having a static constructor, but it does prevent emitting
                    if (cctor is SynthesizedStaticConstructor && BodyIsEmpty(foldedBody)) {
                        _methodBodies.Remove(cctor, out _);
                        staticConstructors.RemoveAt(i);
                    } else {
                        _methodBodies[cctor] = foldedBody;
                    }
                }
            } while (progress);
        }

        // Primarily for field dependencies resolved by constructors, but this might also catch some folding of
        // operations involving compile-time sub-expressions
        foreach (var (method, body) in _methodBodies) {
            if (body is not null) {
                var foldedBody = ConstantFoldingPass.Fold(
                    body,
                    constantMap,
                    out _,
                    _diagnostics
                );

                _methodBodies[method] = foldedBody;
            }
        }

        staticConstructors.Free();

        static bool BodyIsEmpty(BoundBlockStatement body) {
            foreach (var statement in body.statements) {
                switch (statement.kind) {
                    case BoundKind.NopStatement:
                        break;
                    case BoundKind.ReturnStatement:
                        if (((BoundReturnStatement)statement).expression is not null)
                            return false;

                        break;
                    default:
                        return false;
                }
            }

            return true;
        }
    }

    private void ExpandTemplates() {
        // Expand each non-type template instantiation into a new type
        // Expanded template types don't need evaluator slot layouts because the evaluator supports non-type templates

        Debug.Assert(_lazyExpandedTemplateTypes is null);
        Debug.Assert(_lazyExpandedTemplateMethods is null);
        _lazyExpandedTemplateTypes = ArrayBuilder<SynthesizedTemplateType>.GetInstance();
        _lazyExpandedTemplateMethods = ImmutableDictionary.CreateBuilder<MethodSymbol, BoundBlockStatement>();

        var templateExpander = new TemplateExpander(
            _compilation,
            _lazyExpandedTemplateTypes,
            _lazyExpandedTemplateMethods,
            _diagnostics
        );

        Debug.Assert(!_diagnostics.AnyErrors());

        // InitialMethodSymbolRewrite and TryInitialMethodBodyRewrite handle expanding instantiated non-type templates
        // seen in non-template code

        var initialMethodRewriteMapBuilder = ImmutableDictionary.CreateBuilder<MethodSymbol, MethodSymbol>();

        foreach (var (method, _) in _methodBodies) {
            if (templateExpander.InitialMethodSymbolRewrite(method, out var newMethod)) {
                Debug.Assert(newMethod is not null && method != newMethod);

                if (_diagnostics.AnyErrors())
                    return;

                initialMethodRewriteMapBuilder.Add(method, newMethod);
            }
        }

        templateExpander.SetInitialMethodRewriteMap(initialMethodRewriteMapBuilder.ToImmutable());
        var invalidatedMethodLayouts = new List<(MethodSymbol, BoundBlockStatement)>();

        foreach (var (method, body) in _methodBodies) {
            if (body is not null &&
                templateExpander.TryInitialMethodBodyRewrite(method, body, out var newMethod, out var newBody)) {

                if (_diagnostics.AnyErrors())
                    return;

                if (newMethod is null) {
                    // Evaluator only wants to collect diagnostics
                    if (allowNonTypeTemplates)
                        continue;

                    if (!_methodBodies.TryUpdate(method, newBody, body))
                        throw ExceptionUtilities.Unreachable();
                    else
                        invalidatedMethodLayouts.Add((method, newBody));
                } else {
                    _lazyExpandedTemplateMethods.Add(newMethod, newBody);
                }
            }
        }

        // This second pass handles resolving the found templates in the above pass recursively
        // We need the method bodies from previous compilations in the case that we are
        // instantiating a new template of a previous type

        var builder = ImmutableDictionary.CreateBuilder<MethodSymbol, BoundBlockStatement>();
        builder.AddRange(_methodBodies);

        for (var current = _compilation.previous; current is not null; current = current.previous) {
            if (current.boundProgram?.methodBodies is not null)
                builder.AddRange(current.boundProgram.methodBodies);
        }

        templateExpander.ResolveTemplates(builder.ToImmutable());

        foreach (var synthesizedTemplate in _lazyExpandedTemplateTypes)
            EvaluatorTypeLayoutVisitor.CreateTypeLayouts(_typeLayouts, synthesizedTemplate);

        if (evaluating) {
            foreach (var (method, body) in invalidatedMethodLayouts) {
                var newBody = EvaluatorSlotRewriter.Rewrite(
                    _compilation,
                    method,
                    body,
                    _typeLayouts,
                    _compilation.previous?.boundProgram,
                    out var slotManager
                );

                _methodBodies.TryUpdate(method, newBody, body);
                _methodLayouts.TryUpdate(method, slotManager, _methodLayouts[method]);
            }
        }
    }

    private void InjectSequencePoints() {
        foreach (var (method, body) in _methodBodies) {
            if (body is not null)
                _methodBodies[method] = SequencePointInjector.Lower(body);
        }
    }

    private void CompileExpansionMethods(NamespaceSymbol symbol) {
        VisitNamespace(symbol);

        void VisitNamespace(NamespaceSymbol symbol) {
            if (!PassesFilter(_filter, symbol))
                return;

            foreach (var namespaceMember in symbol.GetMembersUnordered()) {
                if (namespaceMember is NamespaceSymbol nsMember && nsMember is not PENamespaceSymbol)
                    VisitNamespace(nsMember);
                else if (namespaceMember is NamedTypeSymbol ntMember && ntMember is not PENamedTypeSymbol)
                    VisitNamedType(ntMember);
            }
        }

        void VisitNamedType(NamedTypeSymbol symbol) {
            if (!PassesFilter(_filter, symbol))
                return;

            var typeMembers = symbol.GetMembers();
            TypeCompilationState state = null;

            for (var i = 0; i < typeMembers.Length; i++) {
                var typeMember = typeMembers[i];

                if (typeMember is NamedTypeSymbol ntMember) {
                    VisitNamedType(ntMember);
                } else if (typeMember is MethodSymbol method && method.shouldExpand) {
                    Debug.Assert(method.methodKind == MethodKind.Ordinary);
                    state ??= new TypeCompilationState(
                        symbol,
                        _compilation,
                        _typeLayouts,
                        [],
                        []
                    );

                    VisitMethod(method, state);
                }
            }
        }

        void VisitMethod(MethodSymbol symbol, TypeCompilationState state) {
            if (!PassesFilter(_filter, symbol))
                return;

            var methodDiagnostics = CompileExpansionMethod(symbol, state);

            if (methodDiagnostics is not null)
                _diagnostics.PushRangeAndFree(methodDiagnostics);
        }

        BelteDiagnosticQueue CompileExpansionMethod(MethodSymbol method, TypeCompilationState state) {
            var outInitializers = InitializerRewriter.RewriteOutParameters(method);
            var currentDiagnostics = BelteDiagnosticQueue.GetInstance();

            MethodSymbol _ = null;

            var body = BindMethodBody(
                method,
                state,
                currentDiagnostics,
                false,
                default,
                outInitializers,
                // TODO Error if try to modify entry point
                ref _,
                out var _
            );

            if (body is null || currentDiagnostics.AnyErrors())
                return currentDiagnostics;

            if (body is not null) {
                DiagnosticPass.ReportDiagnostics(
                    _compilation,
                    body,
                    method,
                    currentDiagnostics,
                    _entryPoint?.containingType
                );
            }

            if (currentDiagnostics.AnyErrors() || _hasDeclarationErrors)
                return currentDiagnostics;

            body = (BoundBlockStatement)body.statements.Single();
            _compilation.AddExpansionMethod(method, body);
            return currentDiagnostics;
        }
    }

    private void CompileNamespace(NamespaceSymbol symbol) {
        foreach (var member in symbol.GetMembersUnordered())
            member.Accept(this, null);
    }

    internal override object VisitNamespace(NamespaceSymbol symbol, TypeCompilationState _) {
        if (!PassesFilter(_filter, symbol))
            return null;

        if (_compilation.options.concurrentBuild)
            Enqueue(() => CompileNamespace(symbol));
        else
            CompileNamespace(symbol);

        return null;
    }

    internal override object VisitNamedType(NamedTypeSymbol symbol, TypeCompilationState _) {
        if (!PassesFilter(_filter, symbol))
            return null;

        if (_compilation.options.concurrentBuild)
            Enqueue(() => CompileNamedType(symbol));
        else
            CompileNamedType(symbol);

        return null;
    }

    private void CompileNamedType(NamedTypeSymbol symbol) {
        lock (_types)
            _types.Add(symbol);

        var fieldsRequiringAssignment = ArrayBuilder<FieldSymbol>.GetInstance();
        var propertiesRequiringAssignment = ArrayBuilder<PropertySymbol>.GetInstance();
        var members = symbol.GetMembers();

        for (var ordinal = 0; ordinal < members.Length; ordinal++) {
            var member = members[ordinal];

            if (member is FieldSymbol f) {
                if (f.definiteAssignmentError is not null && !(symbol.IsStructType() && f.type.HasDefaultValue()))
                    fieldsRequiringAssignment.Add(f);
            } else if (member is PropertySymbol p) {
                if (p.definiteAssignmentError is not null && !(symbol.IsStructType() && p.type.HasDefaultValue()))
                    propertiesRequiringAssignment.Add(p);
            }
        }

        var state = new TypeCompilationState(
            symbol,
            _compilation,
            _typeLayouts,
            fieldsRequiringAssignment,
            propertiesRequiringAssignment
        );

        var processedInstanceInitializers = new Binder.ProcessedFieldInitializers();
        var processedStaticInitializers = new Binder.ProcessedFieldInitializers();

        var sourceType = symbol as SourceMemberContainerTypeSymbol;

        if (sourceType is not null) {
            Binder.BindFieldInitializers(
                _compilation,
                sourceType.staticInitializers,
                _diagnostics,
                ref processedStaticInitializers
            );

            Binder.BindFieldInitializers(
                _compilation,
                sourceType.instanceInitializers,
                _diagnostics,
                ref processedInstanceInitializers
            );

            var unions = sourceType.anonymousUnionFields;

            if (unions is not null) {
                lock (_synthesizedNestedTypes) {
                    foreach (var union in unions)
                        _synthesizedNestedTypes.Add(symbol, union.Key);
                }
            }
        }

        for (var ordinal = 0; ordinal < members.Length; ordinal++) {
            var member = members[ordinal];

            if (!PassesFilter(_filter, member))
                continue;

            switch (member) {
                case NamedTypeSymbol:
                    member.Accept(this, state);
                    break;
                case MethodSymbol m:
                    var processedInitializers = (m.methodKind == MethodKind.Constructor) ? processedInstanceInitializers
                        : (m.methodKind == MethodKind.StaticConstructor) ? processedStaticInitializers : default;
                    CompileMethod(m, ordinal, ref processedInitializers, state);
                    break;
                case FieldSymbol f:
                    if (f.isConstExpr)
                        f.GetConstantValue(ConstantFieldsInProgress.Empty);

                    if (f.isFixedSizeBuffer)
                        SetFixedImplementationType(f as SourceMemberFieldSymbol);

                    if (_collectSymbols) {
                        f.type.VisitType(
                            SymbolCollector.VisitTypePredicateCollectAndEnqueue,
                            new SymbolCollectorArgument() { compiler = this, visited = [] },
                            true
                        );
                    }

                    break;
                case PropertySymbol p:
                    if (member is SourcePropertySymbolBase sourceProperty && sourceProperty.isSealed)
                        CompileSynthesizedSealedAccessors(sourceProperty, state);

                    break;
            }
        }

        if (state.synthesizedTypes is not null) {
            foreach (var synthesizedType in state.synthesizedTypes) {
                lock (_types)
                    _types.Add(synthesizedType.Item2);

                lock (_synthesizedNestedTypes)
                    _synthesizedNestedTypes.Add(synthesizedType.Item1, synthesizedType.Item2);
            }
        }

        if (state.synthesizedMethods is not null) {
            foreach (var synthesizedMethod in state.synthesizedMethods)
                _methodBodies.Add(synthesizedMethod.Item1, synthesizedMethod.Item2);
        }

        if (state.methodLayouts is not null) {
            foreach (var methodLayout in state.methodLayouts)
                _methodLayouts.Add(methodLayout.Item1, methodLayout.Item2);
        }

        if ((fieldsRequiringAssignment.Count > 0 || propertiesRequiringAssignment.Count > 0) && !_hasDeclarationErrors) {
            state.ReportSymbolsRequiringAssignment(
                fieldsRequiringAssignment,
                propertiesRequiringAssignment,
                _diagnostics
            );
        }

        fieldsRequiringAssignment.Free();
        propertiesRequiringAssignment.Free();
        state.Free();
    }

    private void SetFixedImplementationType(SourceMemberFieldSymbol field) {
        if (_lazyFixedImplementationTypes is null) {
            Interlocked.CompareExchange(
                ref _lazyFixedImplementationTypes,
                ImmutableDictionary.CreateBuilder<FieldSymbol, NamedTypeSymbol>(),
                null
            );
        }

        lock (_lazyFixedImplementationTypes) {
            if (_lazyFixedImplementationTypes.TryGetValue(field, out _))
                return;

            var result = new FixedFieldImplementationType(field);
            _lazyFixedImplementationTypes.Add(field, result);
        }
    }

    internal MethodSymbol GetEnumMethod(NamedTypeSymbol enumType, MethodSymbol originalMethod) {
        if (_enumMethodContainerTypes.TryGetValue(enumType, out var container))
            return container.methodMap[originalMethod];

        var synthesizedContainer = new SynthesizedEnumMethodContainer(
            _compilation,
            enumType,
            enumType.containingNamespace
        );

        lock (_enumMethodContainerTypes)
            _enumMethodContainerTypes.TryAdd(enumType, synthesizedContainer);

        lock (_types)
            _types.Add(synthesizedContainer);

        return synthesizedContainer.methodMap[originalMethod];
    }

    private void CompileSynthesizedSealedAccessors(
        SourcePropertySymbolBase sourceProperty,
        TypeCompilationState compilationState) {
        var synthesizedAccessor = sourceProperty.synthesizedSealedAccessor;

        if (synthesizedAccessor is not null) {
            Debug.Assert(synthesizedAccessor.synthesizesLoweredBoundBody);
            var discardedDiagnostics = BelteDiagnosticQueue.Discarded;
            synthesizedAccessor.GenerateMethodBody(compilationState, discardedDiagnostics);
        }
    }

    private void CompileMethod(
        MethodSymbol method,
        int methodOrdinal,
        ref Binder.ProcessedFieldInitializers processedInitializers,
        TypeCompilationState state) {
        if (method.isAbstract ||
            method.originalDefinition is PEMethodSymbol or SourceStateMethodSymbol ||
            method.shouldExpand) {
            return;
        }

        if (method.containingType.originalDefinition is PENamedTypeSymbol &&
            method is SynthesizedInstanceConstructorSymbol) {
            return;
        }

        var methodDiagnostics = CompileMethodCore(method, methodOrdinal, ref processedInitializers, state);

        if (methodDiagnostics is not null)
            _diagnostics.PushRangeAndFree(methodDiagnostics);
    }

    private BelteDiagnosticQueue CompileMethodCore(
        MethodSymbol method,
        int methodOrdinal,
        ref Binder.ProcessedFieldInitializers processedInitializers,
        TypeCompilationState state,
        bool isStateMethod = false,
        BoundBlockStatement partialTargetBody = null) {
        if (_methodBodies.ContainsKey(method))
            return null;

        var oldImportChain = state.currentImportChain;

        var currentDiagnostics = BelteDiagnosticQueue.GetInstance();
        BoundBlockStatement analyzedInitializers = null;

        var includeInitializers = method.IncludeFieldInitializersInBody();
        var includeNonEmptyInitializers = includeInitializers &&
            !processedInitializers.boundInitializers.IsDefaultOrEmpty;

        if (includeNonEmptyInitializers && processedInitializers.loweredInitializers is null) {
            analyzedInitializers = InitializerRewriter.RewriteConstructor(
                processedInitializers.boundInitializers,
                method
            );

            processedInitializers.hasErrors = processedInitializers.hasErrors || analyzedInitializers.hasAnyErrors;

            RefSafetyAnalysis.Analyze(
                _compilation,
                method,
                new BoundBlockStatement(analyzedInitializers.syntax, analyzedInitializers.statements, [], []),
                currentDiagnostics
            );
        }

        var outInitializers = InitializerRewriter.RewriteOutParameters(method);

        var timer = _compilation.options.time ? Stopwatch.StartNew() : null;

        var body = BindMethodBody(
            method,
            state,
            currentDiagnostics,
            includeInitializers,
            analyzedInitializers,
            outInitializers,
            ref _entryPoint,
            out var importChain
        );

        if (_compilation.options.time) {
            timer.Stop();
            Interlocked.Add(ref _millisecondsBinding, timer.ElapsedMilliseconds);
        }

        if (body is null || currentDiagnostics.AnyErrors()) {
            _methodBodies.Add(method, body);
            return currentDiagnostics;
        }

        importChain ??= processedInitializers.firstImportChain;
        state.currentImportChain = importChain;

        if (body is not null) {
            if (_compilation.options.time)
                timer.Restart();

            DiagnosticPass.ReportDiagnostics(
                _compilation,
                body,
                method,
                currentDiagnostics,
                _entryPoint?.containingType
            );

            if (_compilation.options.time) {
                timer.Stop();
                Interlocked.Add(ref _millisecondsDiagnosticPass, timer.ElapsedMilliseconds);
            }
        }

        if (currentDiagnostics.AnyErrors() || _hasDeclarationErrors || processedInitializers.hasErrors)
            return currentDiagnostics;

        if (_compilation.options.time)
            timer.Restart();

        var loweredBody = LowerBody(
            method,
            methodOrdinal,
            body,
            state,
            _compilation.previousAnalyses,
            currentDiagnostics,
            ref _entryPoint,
            sawCompileTimeExpression: out var sawCompileTimeExpression,
            sawNonTypeTemplate: out var sawNonTypeTemplate
        );

        if (method.methodKind == MethodKind.Ordinary && method.containingType.IsEnumType())
            method = GetEnumMethod(method.containingType, method);

        _sawCompileTimeExpression |= sawCompileTimeExpression;
        _sawNonTypeTemplate |= sawNonTypeTemplate;

        var controlFlowGraph = ControlFlowGraph.Create(_compilation, method, loweredBody);
        var assignments = controlFlowGraph.CheckDefiniteAssignment(
            _compilation,
            currentDiagnostics,
            state.fieldsRequiringAssignment,
            state.propertiesRequiringAssignment
        );

        foreach (var field in method.initFields) {
            if (!assignments.Contains(field))
                currentDiagnostics.Push(Error.MissingFieldInit(method.location, field));
        }

        // TODO Should this also go within the block that the AllPathsReturn check is in?
        foreach (var parameter in method.parameters) {
            if (parameter.refKind == RefKind.Out && !assignments.Contains(parameter))
                currentDiagnostics.Push(Error.OutUnassigned(method.location, parameter.name));
        }

        if ((object)state.type == _entryPoint?.containingType) {
            if (method == _entryPoint)
                state.AddConstructorDefiniteAssignments(method.isStatic, assignments);
            else if (method.IsConstructor() && !method.HasThisConstructorInitializer())
                state.OrConstructorDefiniteAssignments(method.methodKind == MethodKind.StaticConstructor, assignments);
        } else if (state.type.HasEntryTypeAttribute()) {
            if (_compilation.HasEntryPointSignature(method))
                state.AddConstructorDefiniteAssignments(method.isStatic, assignments);
            else if (method.IsConstructor() && !method.HasThisConstructorInitializer())
                state.OrConstructorDefiniteAssignments(method.methodKind == MethodKind.StaticConstructor, assignments);
        } else if (method.IsConstructor() && !method.HasThisConstructorInitializer()) {
            state.AddConstructorDefiniteAssignments(method.methodKind == MethodKind.StaticConstructor, assignments);
        }

        loweredBody = PostLoweringOptimization(method, loweredBody);

        if (isStateMethod)
            loweredBody = StateMethodRewriter.Merge(_compilation, method, partialTargetBody, loweredBody);

        if (method.hasReversalState) {
            currentDiagnostics.PushRangeAndFree(CompileMethodCore(
                method.stateMethod,
                methodOrdinal + 1,
                ref processedInitializers,
                state,
                true,
                loweredBody
            ));
        }

        if (!controlFlowGraph.AllPathsReturn())
            currentDiagnostics.Push(Error.NotAllPathsReturn(method.location));

        if (evaluating) {
            loweredBody = EvaluatorSlotRewriter.Rewrite(
                _compilation,
                method,
                loweredBody,
                _typeLayouts,
                _compilation.previous?.boundProgram,
                out var slotManager
            );

            _methodLayouts.Add(method, slotManager);
        }

        if (_collectSymbols) {
            var visited = SymbolCollector.Collect(
                this,
                loweredBody,
                SymbolCollector.VisitTypePredicateCollectAndEnqueue
            );
        }

        if (_compilation.options.time) {
            timer.Stop();
            Interlocked.Add(ref _millisecondsLowering, timer.ElapsedMilliseconds);
        }

        state.currentImportChain = oldImportChain;
        _methodBodies.TryAdd(method, loweredBody);

        return currentDiagnostics;
    }

    private BoundBlockStatement LowerBody(
        MethodSymbol method,
        int methodOrdinal,
        BoundBlockStatement body,
        TypeCompilationState state,
        List<LocalFunctionRewriter.Analysis> previousAnalyses,
        BelteDiagnosticQueue currentDiagnostics,
        ref MethodSymbol entryPoint,
        out bool sawCompileTimeExpression,
        out bool sawNonTypeTemplate) {
        try {
            var loweredBody = Lowerer.Lower(
                _compilation,
                currentDiagnostics,
                this,
                state.compilation.options.optimizationLevel,
                method,
                body,
                sawCompileTimeExpression: out sawCompileTimeExpression,
                sawNonTypeTemplate: out sawNonTypeTemplate,
                sawLambda: out var sawLambda,
                sawLocalFunction: out var sawLocalFunction
            );

            if (!transpiling) {
                if (sawLambda || sawLocalFunction) {
                    loweredBody = LocalFunctionRewriter.Rewrite(
                        loweredBody,
                        state.type,
                        method.thisParameter,
                        method,
                        methodOrdinal,
                        substitutedSourceMethod: null,
                        state,
                        previousAnalyses,
                        currentDiagnostics,
                        assignLocals: null,
                        ref entryPoint
                    );
                }

                loweredBody = Optimizer.RemoveDeadCode(_compilation, method, loweredBody, currentDiagnostics);
            }

            return loweredBody;
        } catch (BoundTreeVisitor.CancelledByStackGuardException ex) {
            ex.AddAnError(currentDiagnostics);
            sawCompileTimeExpression = false;
            sawNonTypeTemplate = false;

            return new BoundBlockStatement(
                body.syntax,
                [new BoundErrorStatement(body.syntax, [body], hasErrors: true)],
                [],
                [],
                hasErrors: true
            );
        }
    }

    private BoundBlockStatement PostLoweringOptimization(MethodSymbol method, BoundBlockStatement loweredBody) {
        return PostLoweringOptimizationPass.Optimize(method, loweredBody);
    }

    internal static BoundBlockStatement BindSynthesizedMethodBody(
        MethodSymbol method,
        TypeCompilationState compilationState,
        BelteDiagnosticQueue diagnostics) {
        MethodSymbol _1 = null;

        return BindMethodBody(
            method,
            compilationState,
            diagnostics,
            includeInitializers: false,
            initializersBody: null,
            outInitializersBody: null,
            entryPoint: ref _1,
            importChain: out _
        );
    }

    private static BoundBlockStatement BindMethodBody(
        MethodSymbol method,
        TypeCompilationState state,
        BelteDiagnosticQueue diagnostics,
        bool includeInitializers,
        BoundBlockStatement initializersBody,
        BoundBlockStatement outInitializersBody,
        ref MethodSymbol entryPoint,
        out ImportChain importChain) {
        BoundBlockStatement body = null;
        importChain = null;
        var syntax = method.GetNonNullSyntaxNode();
        initializersBody ??= new BoundBlockStatement(syntax, [], [], []);
        var builder = ArrayBuilder<BoundStatement>.GetInstance();
        BelteSyntaxNode syntaxNode = null;

        if (method is SourceMemberMethodSymbol sourceMethod) {
            syntaxNode = sourceMethod.syntaxNode;

            if (sourceMethod.methodKind == MethodKind.StaticConstructor &&
                syntaxNode is ConstructorDeclarationSyntax constructorSyntax &&
                constructorSyntax.constructorInitializer is not null) {
                diagnostics.Push(Error.StaticConstructorWithInitializer(
                    constructorSyntax.constructorInitializer.thisOrBaseKeyword.location
                ));
            }

            if (sourceMethod.isExtern)
                return null;

            var bodyBinder = sourceMethod.TryGetBodyBinder(null, state.compilation.options.isScript);

            if (bodyBinder is not null) {
                importChain = bodyBinder.importChain;

                var methodBody = bodyBinder.BindMethodBody(syntaxNode, diagnostics);

                RefSafetyAnalysis.Analyze(state.compilation, method, methodBody, diagnostics);

                switch (methodBody) {
                    case BoundConstructorMethodBody constructor:
                        body = constructor.body;

                        if (constructor.initializer is BoundExpressionStatement expressionStatement) {
                            ReportConstructorInitializerCycles(
                                method,
                                expressionStatement.expression,
                                state,
                                syntaxNode,
                                diagnostics
                            );

                            if (includeInitializers)
                                builder.Add(initializersBody);

                            builder.Add(constructor.initializer);

                            if (outInitializersBody is not null)
                                builder.Add(outInitializersBody);

                            if (body is not null)
                                builder.Add(body);

                            body = new BoundBlockStatement(syntax, builder.ToImmutableAndFree(), constructor.locals, []);
                            return body;
                        }

                        // TODO Roslyn returns here even in the static constructor case
                        // But for the life of me I can't figure out where the static initializers are added so i'm just
                        // going to break here instead
                        // return body;
                        break;
                    case BoundNonConstructorMethodBody nonConstructor:
                        body = nonConstructor.body ?? nonConstructor.expressionBody;
                        Debug.Assert(body is not null);
                        break;
                    case BoundBlockStatement block:
                        body = block;
                        break;
                    default:
                        throw ExceptionUtilities.UnexpectedValue(methodBody.kind);
                }
            } else {
                if (sourceMethod is SourcePropertyAccessorSymbol { isAutoPropertyAccessor: true })
                    return MethodBodySynthesizer.ConstructAutoPropertyAccessorBody(sourceMethod);

                return null;
            }
        } else if (method is PETemplateType.MetadataMethodSymbol metadataMethod) {
            body = metadataMethod.TryDecodeMethodBody();
        }

        if (method.methodKind == MethodKind.Finalizer && body is not null) {
            return ConstructFinalizerBody(
                method,
                body,
                state.compilation.options.optimizationLevel == OptimizationLevel.Debug
            );
        }

        var constructorInitializer = BindImplicitConstructorInitializerIfAny(method, state, syntaxNode, diagnostics);

        if (includeInitializers)
            builder.Add(initializersBody);

        if (constructorInitializer is not null)
            builder.Add(constructorInitializer);

        if (outInitializersBody is not null)
            builder.Add(outInitializersBody);

        if (method == entryPoint && method is SynthesizedEntryPoint synth && body.localFunctions.Length > 0) {
            var candidateLocals = ArrayBuilder<MethodSymbol>.GetInstance();
            var potentiallyMistakenLocals = ArrayBuilder<MethodSymbol>.GetInstance();

            foreach (var local in body.localFunctions) {
                if (state.compilation.HasEntryPointSignature(local))
                    candidateLocals.Add(local);
                else if (local.name == WellKnownMemberNames.EntryPointMethodName)
                    potentiallyMistakenLocals.Add(local);
            }

            if (candidateLocals.Count > 0) {
                var bodyHasLogic = body.statements.Any(t => t.kind != BoundKind.LocalFunctionStatement);

                if (bodyHasLogic)
                    candidateLocals.Add(synth);

                var newEntryPoint = Compilation.SelectEntryPoint(
                    bodyHasLogic ? synth : null,
                    candidateLocals.ToImmutableAndFree(),
                    diagnostics,
                    false
                );

                if (newEntryPoint is not null && !bodyHasLogic)
                    entryPoint = newEntryPoint;
            } else if (potentiallyMistakenLocals.Count > 0) {
                foreach (var potentiallyMistake in potentiallyMistakenLocals)
                    diagnostics.Push(Warning.LocalFunctionUsingEntryPointName(potentiallyMistake.location));
            }
        }

        if (body is not null)
            builder.Add(body);

        return new BoundBlockStatement(
            syntax,
            builder.ToImmutableAndFree(),
            body?.locals ?? [],
            body?.localFunctions ?? []
        );
    }

    private static BoundStatement BindImplicitConstructorInitializerIfAny(
        MethodSymbol method,
        TypeCompilationState state,
        SyntaxNode syntax,
        BelteDiagnosticQueue diagnostics) {
        if (method.methodKind == MethodKind.Constructor) {
            var compilation = method.declaringCompilation;
            var call = Binder.BindImplicitConstructorInitializer(method, diagnostics, compilation);

            if (call is not null) {
                ReportConstructorInitializerCycles(method, call, state, syntax, diagnostics);
                return new BoundExpressionStatement(call.syntax, call);
            }
        }

        return null;
    }

    private static void ReportConstructorInitializerCycles(
        MethodSymbol method,
        BoundExpression expression,
        TypeCompilationState state,
        SyntaxNode syntax,
        BelteDiagnosticQueue diagnostics) {
        var call = expression as BoundCallExpression;

        if (call is not null &&
            call.method != method &&
            !call.hasAnyErrors &&
            TypeSymbol.Equals(call.method.containingType, method.containingType, TypeCompareKind.ConsiderEverything)) {
            state.ReportConstructorInitializerCycles(method, call.method, syntax, diagnostics);
        }
    }

    private static bool PassesFilter(Predicate<Symbol> filter, Symbol symbol) {
        return (filter is null) || filter(symbol);
    }

    internal static BoundBlockStatement ConstructFinalizerBody(
        MethodSymbol method,
        BoundBlockStatement block,
        bool generateSequencePoint) {
        var syntax = block.syntax;
        var baseTypeFinalize = GetBaseTypeFinalizeMethod(method);

        if (baseTypeFinalize is not null) {
            BoundStatement baseFinalizeCall = new BoundExpressionStatement(syntax,
                new BoundCallExpression(syntax,
                    new BoundBaseExpression(syntax, method.containingType),
                    baseTypeFinalize,
                    [],
                    [],
                    BitVector.Empty,
                    LookupResultKind.Empty,
                    baseTypeFinalize.returnType
                )
            );

            if (syntax.kind == SyntaxKind.BlockStatement && generateSequencePoint) {
                baseFinalizeCall = new BoundSequencePointWithLocation(
                    syntax,
                    baseFinalizeCall,
                    ((BlockStatementSyntax)syntax).closeBrace.location
                );
            }

            return new BoundBlockStatement(syntax,
                [new BoundTryStatement(syntax,
                    block,
                    null,
                    new BoundBlockStatement(syntax,
                        [baseFinalizeCall],
                        [],
                        []
                    )
                )],
                [],
                []
            );
        }

        return block;
    }

    internal static MethodSymbol GetBaseTypeFinalizeMethod(MethodSymbol method) {
        var baseType = method.containingType.baseType;

        while (baseType is not null) {
            foreach (var member in baseType.GetMembers(WellKnownMemberNames.FinalizerName)) {
                if (member.kind == SymbolKind.Method) {
                    var baseTypeMethod = (MethodSymbol)member;
                    var accessibility = baseTypeMethod.declaredAccessibility;

                    if ((accessibility == Accessibility.Protected) &&
                        baseTypeMethod.parameterCount == 0 &&
                        baseTypeMethod.arity == 0 &&
                        baseTypeMethod.returnsVoid) {
                        return baseTypeMethod;
                    }
                }
            }

            baseType = baseType.baseType;
        }

        return null;
    }
}
