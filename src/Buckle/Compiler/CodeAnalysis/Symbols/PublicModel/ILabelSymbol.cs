namespace Buckle.CodeAnalysis.Symbols;

public interface ILabelSymbol : ISymbol {
    IMethodSymbol containingMethod { get; }
}
