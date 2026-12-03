using System.Collections.Immutable;
using Buckle.CodeAnalysis.Syntax;
using Buckle.Diagnostics;

namespace Buckle.CodeAnalysis.Symbols;

internal sealed class SourceMethodTemplateParameterSymbol : SourceTemplateParameterSymbolBase {
    private readonly SourceMethodSymbol _owner;

    internal SourceMethodTemplateParameterSymbol(
        SourceMethodSymbol owner,
        string name,
        int ordinal,
        SyntaxReference syntaxReference)
        : base(name, ordinal, syntaxReference) {
        _owner = owner;
    }

    internal override void AddDeclarationDiagnostics(BelteDiagnosticQueue diagnostics)
        => _owner.AddDeclarationDiagnostics(diagnostics);

    internal override TemplateParameterKind templateParameterKind => TemplateParameterKind.Method;

    internal override Symbol containingSymbol => _owner;

    internal override bool allowsRefLikeType {
        get {
            var constraints = GetConstraintKinds();
            return (constraints & TypeParameterConstraintKinds.AllowByRefLike) != 0;
        }
    }

    internal override bool hasNotNullConstraint {
        get {
            var constraints = GetConstraintKinds();
            return (constraints & TypeParameterConstraintKinds.NotNull) != 0;
        }
    }

    internal override bool hasValueTypeConstraint {
        get {
            var constraints = GetConstraintKinds();
            return (constraints & TypeParameterConstraintKinds.ValueType) != 0;
        }
    }

    internal override bool hasReferenceTypeConstraint {
        get {
            var constraints = GetConstraintKinds();
            return (constraints & TypeParameterConstraintKinds.ReferenceType) != 0;
        }
    }

    internal override bool hasDefaultConstraint {
        get {
            var constraints = GetConstraintKinds();
            return (constraints & TypeParameterConstraintKinds.Default) != 0;
        }
    }

    internal override bool hasConstructorConstraint {
        get {
            var constraints = GetConstraintKinds();
            return (constraints & TypeParameterConstraintKinds.Constructor) != 0;
        }
    }

    internal override bool isValueTypeFromConstraintTypes {
        get {
            var constraints = GetConstraintKinds();
            return (constraints & TypeParameterConstraintKinds.ValueType) != 0;
        }
    }

    internal override bool isReferenceTypeFromConstraintTypes {
        get {
            var constraints = GetConstraintKinds();
            return (constraints & TypeParameterConstraintKinds.ReferenceType) != 0;
        }
    }

    internal override bool hasDefaultFromConstraintTypes {
        get {
            var constraints = GetConstraintKinds();
            return (constraints & TypeParameterConstraintKinds.Default) != 0;
        }
    }

    internal override bool hasConstructorFromConstraintTypes {
        get {
            var constraints = GetConstraintKinds();
            return (constraints & TypeParameterConstraintKinds.Constructor) != 0;
        }
    }

    private protected override ImmutableArray<TemplateParameterSymbol> _containerTemplateParameters
        => _owner.templateParameters;

    private protected override TypeParameterBounds ResolveBounds(
        ConsList<TemplateParameterSymbol> inProgress,
        BelteDiagnosticQueue diagnostics) {
        var allTypeConstraints = _owner.GetTypeParameterConstraintTypes();
        var constraintTypes = allTypeConstraints.IsEmpty ? [] : allTypeConstraints[ordinal];
        var allMethodConstraints = _owner.GetTypeParameterConstraintMethods();
        var constraintMethods = allMethodConstraints.IsEmpty ? [] : allMethodConstraints[ordinal];

        if (constraintTypes.IsEmpty &&
            constraintMethods.IsEmpty &&
            GetConstraintKinds() == TypeParameterConstraintKinds.None) {
            return null;
        }

        return ConstraintsHelpers.ResolveBounds(
            this,
            containingAssembly.corLibrary,
            inProgress.Prepend(this),
            constraintTypes,
            constraintMethods,
            false,
            declaringCompilation,
            diagnostics,
            syntaxReference.location
        );
    }

    private TypeParameterConstraintKinds GetConstraintKinds() {
        var constraints = _owner.GetTypeParameterConstraintKinds();
        return constraints.IsEmpty ? TypeParameterConstraintKinds.None : constraints[ordinal];
    }
}
