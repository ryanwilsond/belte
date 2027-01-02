using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Buckle.CodeAnalysis.Syntax;
using Buckle.CodeAnalysis.Text;
using Buckle.Utilities;

namespace Buckle.CodeAnalysis.Symbols;

/// <summary>
/// An array type symbol.
/// </summary>
internal abstract partial class ArrayTypeSymbol : TypeSymbol {
    private ArrayTypeSymbol(TypeWithAnnotations elementType, NamedTypeSymbol array) {
        elementTypeWithAnnotations = elementType;
        baseType = array;
    }

    internal static ArrayTypeSymbol CreateArray(
        AssemblySymbol declaringAssembly,
        TypeWithAnnotations elementType,
        int rank = 1) {
        if (rank == 1)
            return CreateSZArray(declaringAssembly, elementType);

        return CreateMDArray(declaringAssembly, elementType, rank, default, default);
    }

    internal static ArrayTypeSymbol CreateMDArray(
        TypeWithAnnotations elementType,
        int rank,
        ImmutableArray<int> sizes,
        ImmutableArray<int> lowerBounds,
        NamedTypeSymbol array) {
        if (sizes.IsDefaultOrEmpty && lowerBounds.IsDefault)
            return new MDArrayNoSizesOrBounds(elementType, rank, array);

        return new MDArrayWithSizesAndBounds(elementType, rank, sizes, lowerBounds, array);
    }

    internal static ArrayTypeSymbol CreateMDArray(
        AssemblySymbol declaringAssembly,
        TypeWithAnnotations elementType,
        int rank,
        ImmutableArray<int> sizes,
        ImmutableArray<int> lowerBounds) {
        return CreateMDArray(
            elementType,
            rank,
            sizes,
            lowerBounds,
            declaringAssembly.corLibrary.GetSpecialType(SpecialType.Array)
        );
    }

    internal static ArrayTypeSymbol CreateSZArray(TypeWithAnnotations elementType, NamedTypeSymbol array) {
        return new SZArray(elementType, array, GetSZArrayInterfaces(elementType, array.containingAssembly));
    }

    internal static ArrayTypeSymbol CreateSZArray(
        TypeWithAnnotations elementType,
        NamedTypeSymbol array,
        ImmutableArray<NamedTypeSymbol> constructedInterfaces) {
        return new SZArray(elementType, array, constructedInterfaces);
    }

    internal static ArrayTypeSymbol CreateSZArray(AssemblySymbol declaringAssembly, TypeWithAnnotations elementType) {
        return new SZArray(
            elementType,
            declaringAssembly.corLibrary.GetSpecialType(SpecialType.Array),
            GetSZArrayInterfaces(elementType, declaringAssembly)
        );
    }

    internal static ArrayTypeSymbol FromFatArray(AssemblySymbol declaringAssembly, NamedTypeSymbol fatArray) {
        return CreateSZArray(declaringAssembly, fatArray.templateArguments[0].type);
    }

    public override SymbolKind kind => SymbolKind.ArrayType;

    public override TypeKind typeKind => TypeKind.Array;

    public override bool isReferenceType => true;

    public override SpecialType specialType => SpecialType.None;

    public override bool isValueType => false;

    internal override Symbol containingSymbol => null;

    internal override SyntaxReference syntaxReference => null;

    internal override TextLocation location => null;

    internal abstract int rank { get; }

    internal abstract bool isSZArray { get; }

    internal abstract bool hasDefaultSizesAndLowerBounds { get; }

    internal virtual ImmutableArray<int> sizes => [];

    internal virtual ImmutableArray<int> lowerBounds => [];

    internal TypeWithAnnotations elementTypeWithAnnotations { get; }

    internal TypeSymbol elementType => elementTypeWithAnnotations.type;

    internal override NamedTypeSymbol baseType { get; }

    internal override ImmutableArray<Symbol> GetMembers() {
        return [];
    }

    internal override ImmutableArray<Symbol> GetMembers(string name) {
        return [];
    }

    internal override ImmutableArray<NamedTypeSymbol> GetTypeMembers() {
        return [];
    }

    internal override ImmutableArray<NamedTypeSymbol> GetTypeMembers(ReadOnlyMemory<char> name) {
        return [];
    }

    internal override Accessibility declaredAccessibility => Accessibility.NotApplicable;

    internal override bool isStatic => false;

    internal override bool isAbstract => false;

    internal override bool isSealed => false;

    internal sealed override bool isRefLikeType => false;

    internal override void Accept(SymbolVisitor visitor) {
        visitor.VisitArrayType(this);
    }

    internal override bool ApplyNullableTransforms(
        byte defaultTransformFlag,
        ImmutableArray<byte> transforms,
        ref int position,
        out TypeSymbol result,
        bool isBelteMode) {
        var oldElementType = elementTypeWithAnnotations;

        if (!oldElementType.ApplyNullableTransforms(
                defaultTransformFlag,
                transforms,
                ref position,
                out var newElementType,
                isBelteMode)) {
            result = this;
            return false;
        }

        result = WithElementType(newElementType);
        return true;
    }

    internal ArrayTypeSymbol WithElementType(TypeWithAnnotations elementTypeWithAnnotations) {
        return this.elementTypeWithAnnotations.IsSameAs(elementTypeWithAnnotations)
            ? this
            : WithElementTypeCore(elementTypeWithAnnotations);
    }

    private protected abstract ArrayTypeSymbol WithElementTypeCore(TypeWithAnnotations elementTypeWithAnnotations);

    internal override TResult Accept<TArgument, TResult>(
        SymbolVisitor<TArgument, TResult> visitor,
        TArgument argument) {
        return visitor.VisitArrayType(this, argument);
    }

    internal bool HasSameShapeAs(ArrayTypeSymbol other) {
        return rank == other.rank && isSZArray == other.isSZArray;
    }

    internal bool HasSameSizesAndLowerBoundsAs(ArrayTypeSymbol other) {
        if (sizes.SequenceEqual(other.sizes)) {
            var thisLowerBounds = lowerBounds;

            if (thisLowerBounds.IsDefault)
                return other.lowerBounds.IsDefault;

            var otherLowerBounds = other.lowerBounds;

            return !otherLowerBounds.IsDefault && thisLowerBounds.SequenceEqual(otherLowerBounds);
        }

        return false;
    }

    internal sealed override IEnumerable<(MethodSymbol Body, MethodSymbol Implemented)> SynthesizedInterfaceMethodImpls() {
        return SpecializedCollections.EmptyEnumerable<(MethodSymbol Body, MethodSymbol Implemented)>();
    }

    private static ImmutableArray<NamedTypeSymbol> GetSZArrayInterfaces(
        TypeWithAnnotations elementType,
        AssemblySymbol declaringAssembly) {
        // TODO Array interfaces
        // var constructedInterfaces = ArrayBuilder<NamedTypeSymbol>.GetInstance();

        // var iListOfT = declaringAssembly.GetSpecialType(SpecialType.System_Collections_Generic_IList_T);

        // if (!iListOfT.IsErrorType())
        //     constructedInterfaces.Add(new ConstructedNamedTypeSymbol(iListOfT, [new TypeOrConstant(elementType)]));

        // var iReadOnlyListOfT = declaringAssembly.GetSpecialType(
        //     SpecialType.System_Collections_Generic_IReadOnlyList_T
        // );

        // if (!iReadOnlyListOfT.IsErrorType()) {
        //     constructedInterfaces.Add(
        //         new ConstructedNamedTypeSymbol(iReadOnlyListOfT, [new TypeOrConstant(elementType)])
        //     );
        // }

        // return constructedInterfaces.ToImmutableAndFree();
        return [];
    }

    internal override bool Equals(TypeSymbol other, TypeCompareKind compareKind) {
        return Equals(other as ArrayTypeSymbol, compareKind);
    }

    private bool Equals(ArrayTypeSymbol other, TypeCompareKind compareKind) {
        if (ReferenceEquals(this, other))
            return true;

        if ((object)other is null || !other.HasSameShapeAs(this) ||
            !other.elementTypeWithAnnotations.Equals(elementTypeWithAnnotations, compareKind)) {
            return false;
        }

        if ((compareKind & TypeCompareKind.IgnoreArraySizesAndLowerBounds) == 0 && !HasSameSizesAndLowerBoundsAs(other))
            return false;

        return true;
    }

    public override int GetHashCode() {
        var hash = 0;
        TypeSymbol current = this;

        while (current.typeKind == TypeKind.Array) {
            var cur = (ArrayTypeSymbol)current;
            hash = Hash.Combine(cur.rank, hash);
            current = cur.elementType;
        }

        return Hash.Combine(current, hash);
    }
}
