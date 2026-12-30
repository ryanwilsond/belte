using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using Buckle.Utilities;

namespace Buckle.CodeAnalysis.Symbols;

internal abstract class TemplateParameterSymbol : TypeSymbol, ITemplateParameterSymbol {
    public sealed override SymbolKind kind => SymbolKind.TemplateParameter;

    public sealed override TypeKind typeKind => TypeKind.TemplateParameter;

    public sealed override bool isReferenceType {
        get {
            if (hasReferenceTypeConstraint)
                return true;

            return isReferenceTypeFromConstraintTypes;
        }
    }

    public sealed override bool isValueType {
        get {
            if (hasValueTypeConstraint)
                return true;

            return isValueTypeFromConstraintTypes;
        }
    }

    public sealed override bool hasDefault {
        get {
            if (hasDefaultConstraint)
                return true;

            return hasDefaultFromConstraintTypes;
        }
    }

    internal sealed override Accessibility declaredAccessibility => Accessibility.NotApplicable;

    internal sealed override NamedTypeSymbol baseType => null;

    internal sealed override bool isStatic => false;

    internal sealed override bool isAbstract => false;

    internal sealed override bool isSealed => false;

    internal abstract bool isCompileTimeType { get; }

    internal abstract TypeWithAnnotations underlyingType { get; }

    internal abstract TemplateParameterKind templateParameterKind { get; }

    internal abstract int ordinal { get; }

    internal abstract bool isOptional { get; }

    internal abstract bool allowsRefLikeType { get; }

    internal abstract bool hasNotNullConstraint { get; }

    internal abstract bool hasValueTypeConstraint { get; }

    internal abstract bool hasReferenceTypeConstraint { get; }

    internal abstract bool hasDefaultConstraint { get; }

    internal abstract bool hasConstructorConstraint { get; }

    internal abstract bool isValueTypeFromConstraintTypes { get; }

    internal abstract bool isReferenceTypeFromConstraintTypes { get; }

    internal abstract bool hasDefaultFromConstraintTypes { get; }

    internal abstract bool hasConstructorFromConstraintTypes { get; }

    internal abstract TypeOrConstant defaultValue { get; }

    internal new virtual TemplateParameterSymbol originalDefinition => this;

    internal MethodSymbol declaringMethod => containingSymbol as MethodSymbol;

    internal sealed override bool isRefLikeType => false;

    private protected sealed override TypeSymbol _originalTypeSymbolDefinition => originalDefinition;

    internal NamedTypeSymbol effectiveBaseClass {
        get {
            EnsureConstraintsAreResolved();
            return GetEffectiveBaseClass(ConsList<TemplateParameterSymbol>.Empty);
        }
    }

    internal ImmutableArray<NamedTypeSymbol> effectiveInterfaces {
        get {
            EnsureConstraintsAreResolved();
            return GetInterfaces(ConsList<TemplateParameterSymbol>.Empty);
        }
    }

    internal ImmutableArray<TypeWithAnnotations> constraintTypes {
        get {
            EnsureConstraintsAreResolved();
            return GetConstraintTypes(ConsList<TemplateParameterSymbol>.Empty);
        }
    }

    internal ImmutableArray<MethodSymbol> constraintMethods {
        get {
            EnsureConstraintsAreResolved();
            return GetConstraintMethods(ConsList<TemplateParameterSymbol>.Empty);
        }
    }

    internal ImmutableArray<NamedTypeSymbol> allEffectiveInterfaces => base.GetAllInterfaces();

    internal abstract ImmutableArray<TypeWithAnnotations> GetConstraintTypes(ConsList<TemplateParameterSymbol> inProgress);

    internal abstract ImmutableArray<MethodSymbol> GetConstraintMethods(ConsList<TemplateParameterSymbol> inProgress);

    internal abstract NamedTypeSymbol GetEffectiveBaseClass(ConsList<TemplateParameterSymbol> inProgress);

    internal abstract ImmutableArray<NamedTypeSymbol> GetInterfaces(ConsList<TemplateParameterSymbol> inProgress);

    // TODO Ensure this is needed
    internal abstract TypeSymbol GetDeducedBaseType(ConsList<TemplateParameterSymbol> inProgress);

    internal abstract void EnsureConstraintsAreResolved();

    private protected static void EnsureConstraintsAreResolved(ImmutableArray<TemplateParameterSymbol> templateParameters) {
        foreach (var templateParameter in templateParameters)
            _ = templateParameter.GetConstraintTypes(ConsList<TemplateParameterSymbol>.Empty);
    }

    internal sealed override ImmutableArray<Symbol> GetMembers() {
        // TODO Cache into a correct typed collection? This is a pretty rare code path though...
        return constraintMethods.CastArray<Symbol>();
    }

    internal sealed override ImmutableArray<Symbol> GetMembers(string name) {
        // TODO Cache into a dictionary? This is a pretty rare code path though...
        return constraintMethods.WhereAsArray(m => m.name == name).CastArray<Symbol>();
    }

    internal sealed override ImmutableArray<NamedTypeSymbol> GetTypeMembers() {
        return [];
    }

    internal sealed override ImmutableArray<NamedTypeSymbol> GetTypeMembers(ReadOnlyMemory<char> name) {
        return [];
    }

    internal override ImmutableArray<NamedTypeSymbol> Interfaces(ConsList<TypeSymbol> basesBeingResolved = null) {
        return [];
    }

    private protected sealed override ImmutableArray<NamedTypeSymbol> GetAllInterfaces() {
        return [];
    }

    internal override bool ApplyNullableTransforms(
        byte defaultTransformFlag,
        ImmutableArray<byte> transforms,
        ref int position,
        out TypeSymbol result,
        bool isBelteMode) {
        result = this;
        return true;
    }

    internal override void Accept(SymbolVisitor visitor) {
        visitor.VisitTemplateParameter(this);
    }

    internal override TResult Accept<TArgument, TResult>(
        SymbolVisitor<TArgument, TResult> visitor,
        TArgument argument) {
        return visitor.VisitTemplateParameter(this, argument);
    }

    internal sealed override IEnumerable<(MethodSymbol Body, MethodSymbol Implemented)> SynthesizedInterfaceMethodImpls() {
        return SpecializedCollections.EmptyEnumerable<(MethodSymbol Body, MethodSymbol Implemented)>();
    }

    internal static bool CalculateIsValueTypeFromConstraintTypes(
        ImmutableArray<TypeWithAnnotations> constraintTypes) {
        foreach (var constraintType in constraintTypes) {
            if (constraintType.type.StrippedType().isValueType)
                return true;
        }

        return false;
    }

    internal static bool CalculateHasDefaultFromConstraintTypes(
        ImmutableArray<TypeWithAnnotations> constraintTypes) {
        foreach (var constraintType in constraintTypes) {
            if (constraintType.type.hasDefault)
                return true;
        }

        return false;
    }

    internal static bool CalculateHasConstructorFromConstraintTypes(
        ImmutableArray<TypeWithAnnotations> constraintTypes) {
        foreach (var constraintType in constraintTypes) {
            if (constraintType.type is NamedTypeSymbol n) {
                var instanceConstructors = n.instanceConstructors;

                foreach (var instanceConstructor in instanceConstructors) {
                    if (instanceConstructor.parameterCount == 0)
                        return true;
                }
            }
        }

        return false;
    }

    internal static bool CalculateIsReferenceTypeFromConstraintTypes(ImmutableArray<TypeWithAnnotations> constraintTypes) {
        foreach (var constraintType in constraintTypes) {
            if (ConstraintImpliesReferenceType(constraintType.type))
                return true;
        }

        return false;
    }

    internal static bool NonTypeParameterConstraintImpliesReferenceType(TypeSymbol constraint) {
        if (!constraint.isReferenceType) {
            return false;
        } else {
            switch (constraint.typeKind) {
                case TypeKind.Interface:
                    return false;
                case TypeKind.Error:
                    return false;
            }

            if (constraint is NamedTypeSymbol named) {
                switch (named.specialType) {
                    case SpecialType.Object:
                    case SpecialType.ValueType:
                    case SpecialType.Enum:
                        return false;
                }
            }

            return true;
        }
    }

    internal override bool Equals(TypeSymbol other, TypeCompareKind compareKind) {
        if (other is NamedTypeTemplateParameterProxy proxy)
            return Equals(proxy.templateParameter, compareKind);

        return Equals(other as TemplateParameterSymbol, compareKind);
    }

    internal bool Equals(TemplateParameterSymbol other) {
        return Equals(other, TypeCompareKind.ConsiderEverything);
    }

    private bool Equals(TemplateParameterSymbol other, TypeCompareKind compareKind) {
        if (ReferenceEquals(this, other))
            return true;

        if (other is null || !ReferenceEquals(other.originalDefinition, originalDefinition))
            return false;

        if (containingSymbol.containingType is null || other.containingSymbol.containingType is null) {
            // Should only be reachable in template metadata cases
            Debug.Assert(this is PETemplateType.MetadataTemplateParameterSymbol || other is PETemplateType.MetadataTemplateParameterSymbol);
            return other.containingSymbol.Equals(containingSymbol);
        }

        return other.containingSymbol.containingType.Equals(containingSymbol.containingType, compareKind);
    }

    private static bool ConstraintImpliesReferenceType(TypeSymbol constraint) {
        if (constraint.typeKind == TypeKind.TemplateParameter)
            return ((TemplateParameterSymbol)constraint).isReferenceTypeFromConstraintTypes;

        return NonTypeParameterConstraintImpliesReferenceType(constraint);
    }

    public override int GetHashCode() {
        return Hash.Combine(containingSymbol, ordinal);
    }

    IMethodSymbol ITemplateParameterSymbol.declaringMethod => declaringMethod;

    INamedTypeSymbol ITemplateParameterSymbol.declaringType => containingType;

    int ITemplateParameterSymbol.ordinal => ordinal;

    TemplateParameterKind ITemplateParameterSymbol.templateParameterKind => templateParameterKind;

    ITypeSymbol ITemplateParameterSymbol.underlyingType => underlyingType.type;
}
