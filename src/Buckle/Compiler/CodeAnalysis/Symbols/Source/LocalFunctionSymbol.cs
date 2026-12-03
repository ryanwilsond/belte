using System.Collections.Immutable;
using System.Diagnostics;
using System.Threading;
using Buckle.CodeAnalysis.Binding;
using Buckle.CodeAnalysis.Syntax;
using Buckle.CodeAnalysis.Text;
using Buckle.Diagnostics;
using Buckle.Utilities;
using Microsoft.CodeAnalysis.PooledObjects;

namespace Buckle.CodeAnalysis.Symbols;

internal sealed class LocalFunctionSymbol : SourceMethodSymbol {
    private readonly RefKind _refKind;
    private readonly DeclarationModifiers _modifiers;
    private readonly BelteDiagnosticQueue _declarationDiagnostics;
    private readonly ImmutableArray<SourceMethodTemplateParameterSymbol> _templateParameters;

    private ImmutableArray<ExpressionSyntax> _unboundConstraints;
    private ImmutableArray<ImmutableArray<TypeWithAnnotations>> _lazyTypeParameterConstraintTypes;
    private ImmutableArray<ImmutableArray<MethodSymbol>> _lazyTypeParameterConstraintMethods;
    private ImmutableArray<TypeParameterConstraintKinds> _lazyTypeParameterConstraintKinds;
    private ImmutableArray<BoundExpression> _lazyTemplateConstraints;
    private ImmutableArray<ParameterSymbol> _lazyParameters;
    private TypeWithAnnotations _lazyReturnType;

    internal LocalFunctionSymbol(Binder binder, Symbol containingSymbol, LocalFunctionStatementSyntax syntax)
        : base(new SyntaxReference(syntax)) {
        this.containingSymbol = containingSymbol;
        _declarationDiagnostics = new BelteDiagnosticQueue();
        _modifiers = MakeModifiers(syntax.modifiers, _declarationDiagnostics);

        scopeBinder = binder;
        location = syntax.identifier.location;

        if (syntax.templateParameterList is not null) {
            _templateParameters = MakeTemplateParameters(_declarationDiagnostics);
        } else {
            _templateParameters = [];
            // ReportErrorIfHasConstraints(syntax.constraintClauseList, _declarationDiagnostics);
        }

        syntax.returnType.SkipRef(out _refKind);
    }

    public override string name => syntax.identifier.valueText ?? "";

    public override RefKind refKind => _refKind;

    public override MethodKind methodKind => MethodKind.LocalFunction;

    public override bool returnsVoid => returnType.IsVoidType();

    public override int arity => templateParameters.Length;

    public override ImmutableArray<TemplateParameterSymbol> templateParameters
        => _templateParameters.Cast<SourceMethodTemplateParameterSymbol, TemplateParameterSymbol>();

    public override ImmutableArray<TypeOrConstant> templateArguments => GetTemplateParametersAsTemplateArguments();

    public override Symbol associatedSymbol => null;

    public override ImmutableArray<BoundExpression> templateConstraints => GetTemplateConstraints();

    internal override ImmutableArray<ParameterSymbol> parameters {
        get {
            ComputeParameters();
            return _lazyParameters;
        }
    }

    internal override TypeWithAnnotations returnTypeWithAnnotations {
        get {
            ComputeReturnType();
            return _lazyReturnType;
        }
    }

    internal Binder scopeBinder { get; }

    internal override Binder outerBinder => scopeBinder;

    internal override Binder withTemplateParametersBinder
        => _templateParameters.IsEmpty ? scopeBinder : new WithMethodTemplateParametersBinder(this, scopeBinder);

    internal override Symbol containingSymbol { get; }

    internal LocalFunctionStatementSyntax syntax => (LocalFunctionStatementSyntax)syntaxReference.node;

    internal override TextLocation location { get; }

    internal SyntaxToken identifier => syntax.identifier;

    internal override Accessibility declaredAccessibility => ModifierHelpers.EffectiveAccessibility(_modifiers);

    internal override bool isStatic => (_modifiers & DeclarationModifiers.Static) != 0;

    internal override bool isVirtual => (_modifiers & DeclarationModifiers.Virtual) != 0;

    internal override bool isOverride => (_modifiers & DeclarationModifiers.Override) != 0;

    internal override bool isAbstract => (_modifiers & DeclarationModifiers.Abstract) != 0;

    internal override bool isSealed => (_modifiers & DeclarationModifiers.Sealed) != 0;

    internal override bool isExtern => (_modifiers & DeclarationModifiers.Extern) != 0;

    internal override bool isDeclaredConst => false;

    internal override bool isEffectivelyConst => true;

    internal override bool requiresInstanceReceiver => false;

    internal override CallingConvention callingConvention => CallingConvention.Default;

    internal override ImmutableArray<MethodSymbol> explicitInterfaceImplementations => [];

    internal override void AddDeclarationDiagnostics(BelteDiagnosticQueue diagnostics) {
        _declarationDiagnostics.PushRange(diagnostics);
    }

    internal override ImmutableArray<ImmutableArray<TypeWithAnnotations>> GetTypeParameterConstraintTypes() {
        if (_lazyTypeParameterConstraintTypes.IsDefault) {
            Debug.Assert(_lazyTypeParameterConstraintMethods.IsDefault);

            GetTypeParameterConstraintKinds();

            var syntax = this.syntax;
            var diagnostics = BelteDiagnosticQueue.GetInstance();

            var allConstraints = this.MakeTypeParameterConstraintTypes(
                withTemplateParametersBinder,
                templateParameters,
                syntax.templateParameterList,
                syntax.constraintClauseList?.constraintClauses,
                diagnostics
            );

            lock (_declarationDiagnostics) {
                if (_lazyTypeParameterConstraintTypes.IsDefault) {
                    _declarationDiagnostics.PushRange(diagnostics);
                    _lazyTypeParameterConstraintTypes = allConstraints.SelectAsArray(clause => clause.constraintTypes);
                    _lazyTypeParameterConstraintMethods = allConstraints.SelectAsArray(
                        clause => clause.constraintMethods
                    );
                }
            }

            diagnostics.Free();

            var constraintsBuilder = ArrayBuilder<ExpressionSyntax>.GetInstance();

            foreach (var constraint in allConstraints) {
                if ((constraint.constraints & TypeParameterConstraintKinds.Expression) != 0)
                    constraintsBuilder.Add(constraint.expression);
            }

            ImmutableInterlocked.InterlockedInitialize(
                ref _unboundConstraints,
                constraintsBuilder.ToImmutableAndFree()
            );
        }

        return _lazyTypeParameterConstraintTypes;
    }

    internal override ImmutableArray<ImmutableArray<MethodSymbol>> GetTypeParameterConstraintMethods() {
        _ = GetTypeParameterConstraintTypes();
        return _lazyTypeParameterConstraintMethods;
    }

    internal override ImmutableArray<TypeParameterConstraintKinds> GetTypeParameterConstraintKinds() {
        if (_lazyTypeParameterConstraintKinds.IsDefault) {
            var syntax = this.syntax;
            var constraints = this.MakeTypeParameterConstraintKinds(
                withTemplateParametersBinder,
                templateParameters,
                syntax.templateParameterList,
                syntax.constraintClauseList?.constraintClauses
            );

            ImmutableInterlocked.InterlockedInitialize(ref _lazyTypeParameterConstraintKinds, constraints);
        }

        return _lazyTypeParameterConstraintKinds;
    }

    internal override ImmutableArray<BoundExpression> GetTemplateConstraints() {
        if (_lazyTemplateConstraints.IsDefault) {
            _ = GetTypeParameterConstraintTypes();

            if (_unboundConstraints.IsDefault || _unboundConstraints.Length == 0) {
                ImmutableInterlocked.InterlockedInitialize(ref _lazyTemplateConstraints, []);
            } else {
                // var binderFactory = declaringCompilation.GetBinderFactory(syntaxReference.syntaxTree);
                // var binder = binderFactory.GetBinder(_unboundConstraints[0]);
                var binder = GetBodyBinder(this);
                binder = binder.WithAdditionalFlags(
                    BinderFlags.TemplateConstraintsClause | BinderFlags.SuppressConstraintChecks
                );

                var diagnostics = BelteDiagnosticQueue.GetInstance();
                var constraints = binder.BindExpressionConstraints(
                    _unboundConstraints,
                    templateParameters,
                    diagnostics
                );

                if (ImmutableInterlocked.InterlockedInitialize(
                    ref _lazyTemplateConstraints,
                    constraints)) {
                    AddDeclarationDiagnostics(diagnostics);
                }

                diagnostics.Free();
            }
        }

        return _lazyTemplateConstraints;
    }

    internal override OneOrMany<SyntaxList<AttributeListSyntax>> GetAttributeDeclarations() {
        return OneOrMany.Create(syntax.attributeLists);
    }

    private protected override BehaviorSpecifierInfo MakeSpecifierInfo(BelteDiagnosticQueue diagnostics) {
        var specifiers = MakeBehaviorSpecifiers(diagnostics, MethodKind.LocalFunction);

        if (specifiers == BehaviorSpecifiers.None)
            return BehaviorSpecifierInfo.Default;

        return new BehaviorSpecifierInfo(specifiers);
    }

    internal override bool IsMetadataVirtual(bool forceComplete = false) => false;

    private protected override void NoteAttributesComplete(bool forReturnType) { }

    internal void GetDeclarationDiagnostics(BelteDiagnosticQueue addTo) {
        foreach (var templateParameter in _templateParameters)
            templateParameter.ForceComplete(null);

        ComputeParameters();

        foreach (var p in _lazyParameters)
            p.ForceComplete(null);

        ComputeReturnType();

        GetAttributes();
        GetReturnTypeAttributes();

        _ = isPure;
        _ = templateConstraints;

        addTo.PushRange(_declarationDiagnostics);

        TemplateChecks(addTo);
    }

    internal void ComputeReturnType() {
        if (_lazyReturnType is not null)
            return;

        var diagnostics = BelteDiagnosticQueue.GetInstance();

        var returnTypeSyntax = syntax.returnType;
        var returnType = withTemplateParametersBinder.BindType(returnTypeSyntax.SkipRef(out _), diagnostics);

        if (returnType.nullableUnderlyingTypeOrSelf.isStatic)
            diagnostics.Push(Error.CannotReturnStatic(location, returnType.nullableUnderlyingTypeOrSelf));

        lock (_declarationDiagnostics) {
            if (_lazyReturnType is not null) {
                diagnostics.Free();
                return;
            }

            _declarationDiagnostics.PushRange(diagnostics);
            diagnostics.Free();
            Interlocked.CompareExchange(ref _lazyReturnType, returnType, null);
        }
    }

    internal override bool TryGetThisParameter(out ParameterSymbol thisParameter) {
        thisParameter = null;
        return true;
    }

    private DeclarationModifiers MakeModifiers(SyntaxTokenList modifiers, BelteDiagnosticQueue diagnostics) {
        var allowedModifiers = DeclarationModifiers.Const |
                               DeclarationModifiers.ConstExpr |
                               DeclarationModifiers.LowLevel |
                               DeclarationModifiers.Static;

        var result = ModifierHelpers.CreateAndCheckNonTypeMemberModifiers(
            modifiers,
            false,
            DeclarationModifiers.None,
            allowedModifiers,
            location,
            diagnostics,
            out var hasErrors
        );

        if (hasErrors)
            return result;

        var isConst = (result & DeclarationModifiers.Const) != 0;
        var isConstExpr = (result & DeclarationModifiers.ConstExpr) != 0;

        // TODO Any other error checking needed here?
        if (isConst && isConstExpr)
            diagnostics.Push(Error.ConflictingModifiers(location, "const", "constexpr"));

        return result;
    }

    private void ComputeParameters() {
        if (!_lazyParameters.IsDefault)
            return;

        var diagnostics = BelteDiagnosticQueue.GetInstance();

        var parameters = ParameterHelpers.MakeParameters(
            withTemplateParametersBinder,
            this,
            syntax.parameterList.parameters,
            diagnostics,
            allowRef: !isPure,
            addRefConstModifier: false,
            allowConst: true
        ).Cast<SourceParameterSymbol, ParameterSymbol>();

        lock (_declarationDiagnostics) {
            if (!_lazyParameters.IsDefault) {
                diagnostics.Free();
                return;
            }

            _declarationDiagnostics.PushRange(diagnostics);
            diagnostics.Free();
            _lazyParameters = parameters;
        }
    }

    private ImmutableArray<SourceMethodTemplateParameterSymbol> MakeTemplateParameters(
        BelteDiagnosticQueue diagnostics) {
        var result = ArrayBuilder<SourceMethodTemplateParameterSymbol>.GetInstance();
        var parameters = syntax.templateParameterList?.parameters ?? default;

        for (var ordinal = 0; ordinal < parameters.Count; ordinal++) {
            var parameter = parameters[ordinal];
            var identifier = parameter.identifier;
            var location = identifier.location;
            var name = identifier.valueText ?? "";

            foreach (var @param in result) {
                if (name == @param.name) {
                    diagnostics.Push(Error.DuplicateTemplateParameter(location, name));
                    break;
                }
            }

            var enclosingTemplateParameter = containingSymbol.FindEnclosingTemplateParameter(name);

            if (enclosingTemplateParameter is not null) {
                if (enclosingTemplateParameter.containingSymbol.kind == SymbolKind.Method) {
                    diagnostics.Push(Warning.TemplateParameterSameAsOuterMethod(
                        location,
                        name,
                        enclosingTemplateParameter.containingSymbol
                    ));
                } else {
                    diagnostics.Push(Warning.TemplateParameterSameAsOuter(
                        location,
                        name,
                        enclosingTemplateParameter.containingSymbol
                    ));
                }
            }

            var templateParameter = new SourceMethodTemplateParameterSymbol(
                this,
                name,
                ordinal,
                new SyntaxReference(parameter)
            );

            result.Add(templateParameter);
        }

        return result.ToImmutableAndFree();
    }

    internal override int CalculateLocalSyntaxOffset(int localPosition, SyntaxTree localTree) {
        throw ExceptionUtilities.Unreachable();
    }

    private void TemplateChecks(BelteDiagnosticQueue diagnostics) {
        foreach (var templateParameter in templateParameters) {
            if (templateParameter.underlyingType.specialType != SpecialType.Type) {
                diagnostics.Push(Error.Unsupported.NonTypeTemplateFunction(templateParameter.location));
                break;
            }
        }
    }

    public override int GetHashCode() {
        return syntax.GetHashCode();
    }

    internal sealed override bool Equals(Symbol symbol, TypeCompareKind compareKind) {
        if ((object)this == symbol)
            return true;

        var localFunction = symbol as LocalFunctionSymbol;
        return localFunction?.syntax == syntax;
    }
}
