using System.Collections.Immutable;
using System.Diagnostics;
using Buckle.CodeAnalysis.Binding;
using Buckle.CodeAnalysis.Symbols;
using Microsoft.CodeAnalysis.PooledObjects;

namespace Buckle.CodeAnalysis;

internal static class SymbolInfoFactory {
    internal static SymbolInfo Create(ImmutableArray<Symbol> symbols, LookupResultKind resultKind, bool isDynamic) {
        return Create(OneOrMany.Create(symbols.NullToEmpty()), resultKind, isDynamic);
    }

    internal static SymbolInfo Create(OneOrMany<Symbol> symbols, LookupResultKind resultKind, bool isDynamic) {
        if (isDynamic) {
            if (symbols.Count == 1) {
                return new SymbolInfo(symbols[0], CandidateReason.LateBound);
            } else {
                return new SymbolInfo(GetPublicSymbols(symbols), CandidateReason.LateBound);
            }
        } else if (resultKind == LookupResultKind.Viable) {
            if (symbols.Count > 0) {
                Debug.Assert(symbols.Count == 1);
                return new SymbolInfo(symbols[0]);
            } else {
                return SymbolInfo.None;
            }
        } else {
            return new SymbolInfo(
                GetPublicSymbols(symbols),
                (symbols.Count > 0) ? resultKind.ToCandidateReason() : CandidateReason.None
            );
        }

        static ImmutableArray<ISymbol> GetPublicSymbols(OneOrMany<Symbol> symbols) {
            var result = ArrayBuilder<ISymbol>.GetInstance(symbols.Count);

            foreach (var symbol in symbols)
                result.Add(symbol);

            return result.ToImmutableAndFree();
        }
    }
}
