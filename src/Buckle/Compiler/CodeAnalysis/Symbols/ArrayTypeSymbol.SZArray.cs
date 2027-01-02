using System.Collections.Immutable;

namespace Buckle.CodeAnalysis.Symbols;

internal abstract partial class ArrayTypeSymbol {
    private sealed class SZArray : ArrayTypeSymbol {
        private readonly ImmutableArray<NamedTypeSymbol> _interfaces;

        internal SZArray(
            TypeWithAnnotations elementType,
            NamedTypeSymbol array,
            ImmutableArray<NamedTypeSymbol> constructedInterfaces)
            : base(elementType, array) {
            _interfaces = constructedInterfaces;
        }

        internal override int rank => 1;

        internal override bool isSZArray => true;

        internal override bool hasDefaultSizesAndLowerBounds => true;

        private protected override ArrayTypeSymbol WithElementTypeCore(TypeWithAnnotations newElementType) {
            var newInterfaces = _interfaces.SelectAsArray(
                (i, t) => i.originalDefinition.Construct([new TypeOrConstant(t)]),
                newElementType.type
            );

            return new SZArray(newElementType, baseType, newInterfaces);
        }

        internal override ImmutableArray<NamedTypeSymbol> Interfaces(ConsList<TypeSymbol> basesBeingResolved = null) {
            return _interfaces;
        }
    }
}
