using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Linq;
using System.Runtime.CompilerServices;
using Buckle.CodeAnalysis.Binding;
using Buckle.CodeAnalysis.CodeGeneration;
using Buckle.CodeAnalysis.Syntax;
using Buckle.Utilities;
using Microsoft.CodeAnalysis.PooledObjects;

namespace Buckle.CodeAnalysis.Symbols;

internal abstract partial class NamedTypeSymbol : TypeSymbol, INamedTypeSymbol, ISymbolWithTemplates {
    private protected bool _hasNoBaseCycles;

    internal NamedTypeSymbol(TupleExtraData tupleData = null) {
        _lazyTupleData = tupleData;
    }

    public abstract override string name { get; }

    public override string metadataName
        => mangleName ? MetadataHelpers.ComposeSuffixedMetadataName(name, arity) : name;

    public override SymbolKind kind => SymbolKind.NamedType;

    public abstract ImmutableArray<TemplateParameterSymbol> templateParameters { get; }

    public abstract ImmutableArray<BoundExpression> templateConstraints { get; }

    public abstract ImmutableArray<TypeOrConstant> templateArguments { get; }

    public virtual TemplateMap templateSubstitution { get; } = null;

    public abstract int arity { get; }

    public override bool isReferenceType {
        get {
            var kind = typeKind;
            bool result;

            if (kind == TypeKind.Primitive)
                result = specialType.IsReferenceType();
            else if (specialType == SpecialType.Nullable)
                result = GetNullableUnderlyingType().isReferenceType;
            else
                result = kind is not TypeKind.Enum and not TypeKind.Struct and not TypeKind.Error;

            return result;
        }
    }

    public override bool isValueType {
        get {
            var kind = typeKind;
            bool result;

            if (kind == TypeKind.Primitive)
                result = specialType.IsValueType();
            else if (specialType == SpecialType.Nullable)
                result = GetNullableUnderlyingType().isValueType;
            else
                result = kind is TypeKind.Struct or TypeKind.Enum;

            return result;
        }
    }

    public bool isTemplateType {
        get {
            for (var current = this; !ReferenceEquals(current, null); current = current.containingType) {
                if (current.templateArguments.Length != 0)
                    return true;
            }

            return false;
        }
    }

    internal virtual FieldSymbol fixedElementField => null;

    internal abstract bool mangleName { get; }

    internal abstract IEnumerable<string> memberNames { get; }

    internal abstract NamedTypeSymbol constructedFrom { get; }

    internal abstract override Accessibility declaredAccessibility { get; }

    internal ImmutableArray<MethodSymbol> instanceConstructors => GetConstructors(true, false);

    internal ImmutableArray<MethodSymbol> staticConstructors => GetConstructors(false, true);

    internal virtual bool isUnboundTemplateType => false;

    internal new virtual NamedTypeSymbol originalDefinition => this;

    private protected sealed override TypeSymbol _originalTypeSymbolDefinition => originalDefinition;

    internal abstract override ImmutableArray<Symbol> GetMembers();

    internal abstract override ImmutableArray<Symbol> GetMembers(string name);

    internal abstract override ImmutableArray<NamedTypeSymbol> GetTypeMembers();

    internal abstract override ImmutableArray<NamedTypeSymbol> GetTypeMembers(ReadOnlyMemory<char> name);

    internal abstract NamedTypeSymbol GetDeclaredBaseType(ConsList<TypeSymbol> basesBeingResolved);

    internal bool knownToHaveNoDeclaredBaseCycles => _hasNoBaseCycles;

    internal virtual NamedTypeSymbol enumUnderlyingType => null;

    internal virtual bool isLowLevel => false;

    internal virtual bool isUnionStruct => false;

    internal virtual bool enumFlagsAttribute => false;

    internal virtual bool knownCircularStruct => false;

    internal virtual int? explicitAlignment => null;

    internal virtual bool isImplicitClass => false;

    internal virtual bool isKnownToBeImmutable => false;

    internal abstract bool isInterface { get; }

    internal bool isConditional {
        get {
            if (GetAppliedConditionalSymbols().Any())
                return true;

            var baseType = this.baseType;
            return baseType is not null && baseType.isConditional;
        }
    }

    internal override void Accept(SymbolVisitor visitor) {
        visitor.VisitNamedType(this);
    }

    internal override TResult Accept<TArgument, TResult>(
        SymbolVisitor<TArgument, TResult> visitor,
        TArgument argument) {
        return visitor.VisitNamedType(this, argument);
    }

    internal abstract ImmutableArray<string> GetAppliedConditionalSymbols();

    internal abstract ImmutableArray<NamedTypeSymbol> GetDeclaredInterfaces(ConsList<TypeSymbol> basesBeingResolved);

    internal abstract AttributeUsageInfo GetAttributeUsageInfo();

    internal abstract ImmutableArray<Symbol> GetEarlyAttributeDecodingMembers(string name);

    internal abstract ImmutableArray<Symbol> GetEarlyAttributeDecodingMembers();

    internal abstract bool HasEntryTypeAttribute();

    internal virtual ImmutableArray<BoundExpression> GetTemplateConstraintsNoComplete() {
        return templateConstraints;
    }

    internal virtual NamedTypeSymbol AsMember(NamedTypeSymbol newOwner) {
        return newOwner.isDefinition
            ? this
            : new SubstitutedNestedTypeSymbol((SubstitutedNamedTypeSymbol)newOwner, this);
    }

    internal ImmutableArray<TypeOrConstant> GetTemplateParametersAsTemplateArguments() {
        return TemplateMap.TemplateParametersAsTypeOrConstants(templateParameters);
    }

    internal NamedTypeSymbol ConstructIfGeneric(ImmutableArray<TypeOrConstant> templateArguments) {
        return templateParameters.IsEmpty ? this : Construct(templateArguments, unbound: false);
    }

    internal void SetKnownToHaveNoDeclaredBaseCycles() {
        _hasNoBaseCycles = true;
    }

    internal int AllTemplateArgumentsCount() {
        var count = templateArguments.Length;
        var outer = containingType;

        if (outer is not null)
            count += outer.AllTemplateArgumentsCount();

        return count;
    }

    internal void AddOperators(string name, ArrayBuilder<MethodSymbol> operators) {
        var candidates = GetSimpleNonTypeMembers(name);

        if (candidates.IsEmpty)
            return;

        foreach (var candidate in candidates) {
            if (candidate is MethodSymbol { methodKind: MethodKind.Operator } method)
                operators.Add(method);
        }
    }

    internal void AddLiteralOperators(string name, ArrayBuilder<MethodSymbol> operators) {
        var candidates = GetSimpleNonTypeMembers(name);

        if (candidates.IsEmpty)
            return;

        foreach (var candidate in candidates) {
            if (candidate is MethodSymbol { methodKind: MethodKind.Literal } method)
                operators.Add(method);
        }
    }

    internal new TemplateParameterSymbol FindEnclosingTemplateParameter(string name) {
        var allTemplateParameters = ArrayBuilder<TemplateParameterSymbol>.GetInstance();
        GetAllTemplateParameters(allTemplateParameters);

        TemplateParameterSymbol result = null;

        foreach (var enclosingTemplateParameter in allTemplateParameters) {
            if (name == enclosingTemplateParameter.name) {
                result = enclosingTemplateParameter;
                break;
            }
        }

        allTemplateParameters.Free();
        return result;
    }

    internal virtual ImmutableArray<Symbol> GetSimpleNonTypeMembers(string name) {
        return GetMembers(name);
    }

    private protected ImmutableArray<NamedTypeSymbol> CalculateInterfacesToEmit() {
        var builder = ArrayBuilder<NamedTypeSymbol>.GetInstance();
        HashSet<NamedTypeSymbol> seen = null;
        InterfacesVisit(this, builder, ref seen);
        return builder.ToImmutableAndFree();
    }

    private static void InterfacesVisit(
        NamedTypeSymbol namedType,
        ArrayBuilder<NamedTypeSymbol> builder,
        ref HashSet<NamedTypeSymbol> seen) {
        foreach (var @interface in namedType.Interfaces()) {
            seen ??= new HashSet<NamedTypeSymbol>(SymbolEqualityComparer.CLRSignature);

            if (seen.Add(@interface)) {
                builder.Add(@interface);
                InterfacesVisit(@interface, builder, ref seen);
            }
        }
    }

    internal ImmutableArray<MethodSymbol> GetOperators(string name) {
        var candidates = GetSimpleNonTypeMembers(name);

        if (candidates.IsEmpty)
            return [];

        var operators = ArrayBuilder<MethodSymbol>.GetInstance(candidates.Length);

        foreach (var candidate in candidates) {
            if (candidate is MethodSymbol { methodKind: MethodKind.Operator or MethodKind.Conversion } method)
                operators.Add(method);
        }

        return operators.ToImmutableAndFree();
    }

    internal void GetAllTypeArguments(ref TemporaryArray<TypeSymbol> builder) {
        var outer = containingType;
        outer?.GetAllTypeArguments(ref builder);

        foreach (var argument in templateArguments) {
            Debug.Assert(argument.isType);
            builder.Add(argument.type.type);
        }
    }

    internal void GetAllTemplateArguments(ArrayBuilder<TypeOrConstant> builder) {
        containingType?.GetAllTemplateArguments(builder);
        builder.AddRange(templateArguments);
    }

    internal void GetAllTemplateParameters(ArrayBuilder<TemplateParameterSymbol> result) {
        containingType?.GetAllTemplateParameters(result);
        result.AddRange(templateParameters);
    }

    internal ImmutableArray<TemplateParameterSymbol> GetAllTemplateParameters() {
        if (containingType is null)
            return templateParameters;

        var builder = ArrayBuilder<TemplateParameterSymbol>.GetInstance();
        GetAllTemplateParameters(builder);
        return builder.ToImmutableAndFree();
    }

    internal static readonly Func<TypeOrConstant, bool> TypeOrConstantIsNullFunction = type
        => type.isType && type.type.type is null;

    internal NamedTypeSymbol Construct(ImmutableArray<TypeOrConstant> templateArguments, bool unbound = false) {
        if (!ReferenceEquals(this, constructedFrom))
            throw new InvalidOperationException("Cannot create constructed from constructed");

        if (arity == 0)
            throw new InvalidOperationException("Cannot create constructed from non-template");

        if (templateArguments.IsDefault)
            throw new ArgumentNullException(nameof(templateArguments));

        if (templateArguments.Any(TypeOrConstantIsNullFunction))
            throw new ArgumentException("Type argument cannot be null", nameof(templateArguments));

        if (templateArguments.Length != arity)
            throw new ArgumentException("Wrong number of template arguments", nameof(templateArguments));

        if (ConstructedNamedTypeSymbol.TemplateParametersMatchTemplateArguments(templateParameters, templateArguments))
            return this;

        return ConstructCore(templateArguments, unbound);
    }

    private protected virtual NamedTypeSymbol ConstructCore(
        ImmutableArray<TypeOrConstant> templateArguments,
        bool unbound) {
        return new ConstructedNamedTypeSymbol(this, templateArguments, unbound);
    }

    private protected bool CheckHasStructDefault() {
        if (knownCircularStruct)
            return true;

        foreach (var member in GetMembers()) {
            if (member is FieldSymbol f && !f.isStatic && f.originalDefinition is not PEFieldSymbol) {
                if (!f.type.hasDefault)
                    return false;
            }
        }

        return true;
    }

    private protected bool CheckKnownToBeImmutable() {
        if (baseType?.IsKnownToBeImmutable() == false)
            return false;

        foreach (var member in GetMembers()) {
            if (member is FieldSymbol f && !f.isStatic) {
                if (!f.isConst && !f.isConstExpr)
                    return false;
            }
        }

        return true;
    }

    internal override bool ApplyNullableTransforms(
        byte defaultTransformFlag,
        ImmutableArray<byte> transforms,
        ref int position,
        out TypeSymbol result,
        bool isBelteMode) {
        if (!isTemplateType) {
            result = this;
            return true;
        }

        var allTypeArguments = ArrayBuilder<TypeOrConstant>.GetInstance();
        GetAllTemplateArguments(allTypeArguments);

        var haveChanges = false;

        for (var i = 0; i < allTypeArguments.Count; i++) {
            var oldTypeArgument = allTypeArguments[i].type;

            if (!oldTypeArgument.ApplyNullableTransforms(
                    defaultTransformFlag,
                    transforms,
                    ref position,
                    out var newTypeArgument,
                    isBelteMode)) {
                allTypeArguments.Free();
                result = this;
                return false;
            } else if (!oldTypeArgument.IsSameAs(newTypeArgument)) {
                // in `class A<type T>`, `type` is non-nullable even though its a reference type
                allTypeArguments[i] = new TypeOrConstant(
                    oldTypeArgument.type.IsTemplateParameter()
                        ? new TypeWithAnnotations(newTypeArgument.nullableUnderlyingTypeOrSelf)
                        : newTypeArgument
                );

                haveChanges = true;
            }
        }

        result = haveChanges ? WithTypeArguments(allTypeArguments.ToImmutable()) : this;
        allTypeArguments.Free();
        return true;
    }

    internal static int IsTupleElementNameReserved(string name) {
        // ? Belte doesn't actually care about any of this, but we enforce it anyways for .NET compatibility
        if (IsElementNameForbidden(name))
            return 0;

        return MatchesCanonicalTupleElementName(name);

        static bool IsElementNameForbidden(string name) {
            switch (name) {
                case "CompareTo":
                case WellKnownMemberNames.Deconstruct:
                case "Equals":
                case "GetHashCode":
                case "Rest":
                case "ToString":
                    return true;

                default:
                    return false;
            }
        }
    }

    internal static int MatchesCanonicalTupleElementName(string name) {
        if (name.StartsWith("Item", StringComparison.Ordinal)) {
            var tail = name.Substring("Item".Length);

            if (int.TryParse(tail, out var number)) {
                if (number > 0 && string.Equals(name, TupleMemberName(number), StringComparison.Ordinal))
                    return number;
            }
        }

        return -1;
    }

    internal static string TupleMemberName(int position) {
        return "Item" + position;
    }

    internal DeclarationModifiers MemberDefaultAccessibility(
        SymbolKind memberKind,
        DeclarationModifiers? fallback = null) {
        switch (memberKind) {
            case SymbolKind.Method:
                if (this is NamedTypeTemplateParameterProxy)
                    return DeclarationModifiers.Public;

                goto case SymbolKind.Field;
            case SymbolKind.Field:
            case SymbolKind.Property:
                return (IsStructType() || this.IsFileScoped())
                    ? DeclarationModifiers.Public
                    : fallback ?? DeclarationModifiers.Private;
            default:
                throw ExceptionUtilities.UnexpectedValue(memberKind);
        }
    }

    internal bool MemberDefaultToPublic(SymbolKind memberKind) {
        switch (memberKind) {
            case SymbolKind.Method:
            case SymbolKind.Field:
            case SymbolKind.Property:
                return this.IsFileScoped();
            default:
                throw ExceptionUtilities.UnexpectedValue(memberKind);
        }
    }

    internal NamedTypeSymbol WithTypeArguments(ImmutableArray<TypeOrConstant> allTypeArguments) {
        var definition = originalDefinition;
        var substitution = new TemplateMap(definition.GetAllTemplateParameters(), allTypeArguments);
        return substitution.SubstituteNamedType(definition);
    }

    internal NamedTypeSymbol AsUnboundTemplateType() {
        if (!isTemplateType)
            throw new InvalidOperationException();

        var original = originalDefinition;
        var n = original.arity;
        var originalContainingType = original.containingType;

        var constructedFrom = (originalContainingType is null)
            ? original
            : original.AsMember(
                originalContainingType.isTemplateType
                    ? originalContainingType.AsUnboundTemplateType()
                    : originalContainingType
                );

        if (n == 0)
            return constructedFrom;

        var templateArguments = UnboundArgumentErrorTypeSymbol.CreateTemplateArguments(
            constructedFrom.templateParameters,
            n,
            null /* TODO error */
        );

        return constructedFrom.Construct(templateArguments, true);
    }

    internal bool IsAccessibleViaInheritance(NamedTypeSymbol subType) {
        var originalSuperType = originalDefinition;

        for (var current = subType; current is not null; current = current.baseType) {
            if (ReferenceEquals(current.originalDefinition, originalSuperType))
                return true;
        }

        if (originalSuperType.isInterface) {
            foreach (var current in subType.allInterfaces) {
                if (ReferenceEquals(current.originalDefinition, originalSuperType))
                    return true;
            }
        }

        return false;
    }

    internal int ComputeHashCode() {
        if (WasConstructedForAnnotations(this))
            return originalDefinition.GetHashCode();

        var code = originalDefinition.GetHashCode();
        code = Hash.Combine(containingType, code);

        if ((object)constructedFrom != this) {
            foreach (var arg in templateArguments)
                code = Hash.Combine(arg, code);
        }

        if (code == 0)
            code++;

        return code;

        static bool WasConstructedForAnnotations(NamedTypeSymbol type) {
            do {
                var typeArguments = type.templateArguments;
                var typeParameters = type.originalDefinition.templateParameters;

                for (var i = 0; i < typeArguments.Length; i++) {
                    if (typeArguments[i].isConstant)
                        return false;

                    if (!typeParameters[i].Equals(
                            typeArguments[i].type.type.originalDefinition,
                            TypeCompareKind.ConsiderEverything)) {
                        return false;
                    }
                }

                type = type.containingType;
            } while (type is not null && !type.isDefinition);

            return true;
        }
    }

    internal override bool Equals(TypeSymbol other, TypeCompareKind compareKind) {
        var @this = this;

        if ((compareKind & TypeCompareKind.RuntimeTypeComparison) != 0 &&
            this.IsNullableType() != other.IsNullableType()) {
            var strippedThis = isReferenceType ? StrippedType() : this;
            var strippedOther = other.isReferenceType ? StrippedType() : other;

            if (strippedThis is NamedTypeSymbol namedThis && strippedOther is NamedTypeSymbol namedOther) {
                @this = namedThis;
                other = namedOther;
            } else {
                return strippedThis.Equals(strippedOther, compareKind);
            }
        }

        if ((object)other == @this)
            return true;

        if (other is null)
            return false;

        var otherAsType = other as NamedTypeSymbol;

        if (other is null)
            return false;

        var thisOriginalDefinition = originalDefinition;
        var otherOriginalDefinition = other.originalDefinition;

        var thisIsOriginalDefinition = (object)@this == thisOriginalDefinition;
        var otherIsOriginalDefinition = (object)other == otherOriginalDefinition;

        if (thisIsOriginalDefinition && otherIsOriginalDefinition) {
            if (!thisOriginalDefinition.specialType.IsNumeric())
                return false;

            return CodeGenerator.NormalizeNumericType(thisOriginalDefinition.specialType) ==
                CodeGenerator.NormalizeNumericType(otherOriginalDefinition.specialType);
        }

        if ((thisIsOriginalDefinition || otherIsOriginalDefinition) &&
            (compareKind & (TypeCompareKind.IgnoreArraySizesAndLowerBounds | TypeCompareKind.IgnoreTupleNames)) == 0 &&
            @this is not PETemplateType && other is not PETemplateType) {
            return false;
        }

        if (!Equals(thisOriginalDefinition, otherOriginalDefinition, compareKind))
            return false;

        return EqualsComplicatedCases(otherAsType, compareKind);
    }

    public override int GetHashCode() {
        if (specialType == SpecialType.Object)
            return (int)SpecialType.Object;

        return RuntimeHelpers.GetHashCode(originalDefinition);
    }

    private ImmutableArray<MethodSymbol> GetConstructors(bool includeInstance, bool includeStatic) {
        var instanceCandidates = includeInstance ? GetMembers(WellKnownMemberNames.InstanceConstructorName) : [];
        var staticCandidates = includeStatic ? GetMembers(WellKnownMemberNames.StaticConstructorName) : [];

        if (instanceCandidates.IsEmpty && staticCandidates.IsEmpty)
            return [];

        var constructors = ArrayBuilder<MethodSymbol>.GetInstance();

        foreach (var candidate in instanceCandidates) {
            if (candidate is MethodSymbol method)
                constructors.Add(method);
        }

        foreach (var candidate in staticCandidates) {
            if (candidate is MethodSymbol method)
                constructors.Add(method);
        }

        return constructors.ToImmutableAndFree();
    }

    private bool EqualsComplicatedCases(NamedTypeSymbol other, TypeCompareKind compareKind) {
        if (containingType is not null &&
            !containingType.Equals(other.containingType, compareKind)) {
            return false;
        }

        var thisIsNotConstructed = ReferenceEquals(constructedFrom, this);
        var otherIsNotConstructed = ReferenceEquals(other.constructedFrom, other);

        if (thisIsNotConstructed && otherIsNotConstructed)
            return true;

        if (isUnboundTemplateType != other.isUnboundTemplateType)
            return false;

        if ((thisIsNotConstructed || otherIsNotConstructed) &&
            (compareKind & (TypeCompareKind.IgnoreArraySizesAndLowerBounds | TypeCompareKind.IgnoreTupleNames)) == 0) {
            return false;
        }

        var thisTemplateArguments = templateArguments;
        var otherTemplateArguments = other.templateArguments;
        var count = thisTemplateArguments.Length;

        for (var i = 0; i < count; i++) {
            var templateArgument = thisTemplateArguments[i];
            var otherTemplateArgument = otherTemplateArguments[i];

            if (!templateArgument.Equals(otherTemplateArgument, compareKind))
                return false;
        }

        if (isTupleType && !TupleNamesEquals(other, compareKind))
            return false;

        return true;

        bool TupleNamesEquals(NamedTypeSymbol other, TypeCompareKind comparison) {
            if ((comparison & TypeCompareKind.IgnoreTupleNames) == 0) {
                var elementNames = tupleElementNames;
                var otherElementNames = other.tupleElementNames;

                return elementNames.IsDefault
                    ? otherElementNames.IsDefault
                    : !otherElementNames.IsDefault && elementNames.SequenceEqual(otherElementNames);
            }

            return true;
        }
    }

    ImmutableArray<IMethodSymbol> INamedTypeSymbol.constructors
        => GetConstructors(true, true).Cast<MethodSymbol, IMethodSymbol>();

    bool ISymbolWithTemplates.TryGetConstraintsSyntax(out TemplateConstraintClauseListSyntax syntax) {
        if (syntaxReference?.node is TypeDeclarationSyntax t) {
            syntax = t.constraintClauseList;
            return syntax is not null;
        }

        syntax = null;
        return false;
    }
}
