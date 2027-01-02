using Buckle.Utilities;

namespace Buckle.CodeAnalysis.Symbols;

internal sealed partial class SynthesizedIntrinsicOperatorSymbol {
    private sealed class SynthesizedOperatorParameterSymbol : SynthesizedParameterSymbolBase {
        internal SynthesizedOperatorParameterSymbol(
            SynthesizedIntrinsicOperatorSymbol container,
            TypeSymbol type,
            int ordinal,
            string name)
            : base(
                container,
                new TypeWithAnnotations(type),
                ordinal,
                RefKind.None,
                ScopedKind.None,
                name,
                isConst: false
            ) { }

        internal override bool Equals(Symbol obj, TypeCompareKind compareKind) {
            if (obj == (object)this)
                return true;

            if (obj is not SynthesizedOperatorParameterSymbol other)
                return false;

            return ordinal == other.ordinal && containingSymbol.Equals(other.containingSymbol, compareKind);
        }

        public override int GetHashCode() {
            return Hash.Combine(containingSymbol, ordinal.GetHashCode());
        }
    }
}
