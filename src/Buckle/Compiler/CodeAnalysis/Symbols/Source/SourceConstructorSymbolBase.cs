using System.Collections.Immutable;
using Buckle.CodeAnalysis.Binding;
using Buckle.CodeAnalysis.Syntax;
using Buckle.CodeAnalysis.Text;
using Buckle.Diagnostics;
using Buckle.Utilities;

namespace Buckle.CodeAnalysis.Symbols;

internal abstract class SourceConstructorSymbolBase : SourceMemberMethodSymbol {
    private protected ImmutableArray<ParameterSymbol> _lazyParameters;
    private TypeWithAnnotations _lazyReturnType;

    private protected SourceConstructorSymbolBase(
        NamedTypeSymbol containingType,
        BelteSyntaxNode syntax,
        TextLocation location,
        (DeclarationModifiers declarationModifiers, Flags flags) modifiersAndFlags)
        : base(containingType, new SyntaxReference(syntax), location, modifiersAndFlags) { }

    public sealed override string name
        => isStatic ? WellKnownMemberNames.StaticConstructorName : WellKnownMemberNames.InstanceConstructorName;

    public sealed override ImmutableArray<TemplateParameterSymbol> templateParameters => [];

    public sealed override ImmutableArray<BoundExpression> templateConstraints => [];

    internal sealed override int parameterCount {
        get {
            if (_lazyParameters.IsDefault)
                return GetParameterList().parameters.Count;

            return _lazyParameters.Length;
        }
    }

    internal sealed override ImmutableArray<ParameterSymbol> parameters {
        get {
            LazyMethodChecks();
            return _lazyParameters;
        }
    }

    internal sealed override TypeWithAnnotations returnTypeWithAnnotations {
        get {
            LazyMethodChecks();
            return _lazyReturnType;
        }
    }

    private protected abstract bool _allowRef { get; }

    internal sealed override void AfterAddingTypeMembersChecks(
        ConversionsBase conversions,
        BelteDiagnosticQueue diagnostics) {
        base.AfterAddingTypeMembersChecks(conversions, diagnostics);

        var impliedConstraints = GetEnclosingTemplateConstraints();

        foreach (var parameter in parameters) {
            parameter.type.CheckAllConstraints(
                conversions,
                parameter.syntaxReference.location,
                impliedConstraints,
                diagnostics
            );
        }
    }

    internal sealed override ImmutableArray<ImmutableArray<TypeWithAnnotations>> GetTypeParameterConstraintTypes() {
        return [];
    }

    internal override ImmutableArray<ImmutableArray<MethodSymbol>> GetTypeParameterConstraintMethods() {
        return [];
    }

    internal sealed override ImmutableArray<TypeParameterConstraintKinds> GetTypeParameterConstraintKinds() {
        return [];
    }

    internal sealed override ImmutableArray<BoundExpression> GetTemplateConstraints() {
        return [];
    }

    private protected abstract ParameterListSyntax GetParameterList();

    private protected sealed override void MethodChecks(BelteDiagnosticQueue diagnostics) {
        _ = isPure;

        var syntax = (BelteSyntaxNode)syntaxReference.node;
        var binderFactory = declaringCompilation.GetBinderFactory(syntax.GetPrimarySyntaxTree());
        var parameterList = GetParameterList();

        var bodyBinder = binderFactory.GetBinder(parameterList, syntax, this).WithContainingMember(this);
        var signatureFlags = BinderFlags.SuppressConstraintChecks;

        if (isLowLevel)
            signatureFlags |= BinderFlags.LowLevelContext;

        var signatureBinder = bodyBinder.WithAdditionalFlagsAndContainingMember(signatureFlags, this);

        _lazyParameters = ParameterHelpers.MakeParameters(
            signatureBinder,
            this,
            parameterList.parameters,
            diagnostics,
            _allowRef && !isPure,
            addRefConstModifier: false,
            allowConst: true
        ).Cast<SourceParameterSymbol, ParameterSymbol>();

        _lazyReturnType = new TypeWithAnnotations(bodyBinder.compilation.GetSpecialType(SpecialType.Void));

        if (methodKind == MethodKind.StaticConstructor && (_lazyParameters.Length != 0))
            diagnostics.Push(Error.StaticConstructorParameter(location));

        CheckEffectiveAccessibility(_lazyReturnType, _lazyParameters, diagnostics);
    }

    internal sealed override OneOrMany<SyntaxList<AttributeListSyntax>> GetReturnTypeAttributeDeclarations() {
        return OneOrMany.Create(default(SyntaxList<AttributeListSyntax>));
    }

    internal sealed override int CalculateLocalSyntaxOffset(int position, SyntaxTree tree) {
        TextSpan span;

        var ctorSyntax = (SyntaxNode)syntaxReference.node;

        if (tree == ctorSyntax.syntaxTree) {
            if (IsWithinBody(position, out var offset))
                return offset;

            if (position == ctorSyntax.span.start)
                return -1;
        }

        int ctorInitializerLength;
        var ctorInitializer = GetInitializer();

        if (tree == ctorInitializer?.syntaxTree) {
            span = ctorInitializer.span;
            ctorInitializerLength = span.length;

            if (span.Contains(position))
                return -ctorInitializerLength + (position - span.start);
        } else {
            ctorInitializerLength = 0;
        }

        var containingType = (SourceNamedTypeSymbol)this.containingType;

        if (containingType.TryCalculateSyntaxOffsetOfPositionInInitializer(
            position,
            tree,
            true,
            ctorInitializerLength,
            out var syntaxOffset)) {
            return syntaxOffset;
        }

        throw ExceptionUtilities.Unreachable();
    }

    private protected abstract SyntaxNode GetInitializer();

    private protected abstract bool IsWithinBody(int position, out int offset);
}
