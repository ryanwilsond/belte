
namespace Buckle.CodeAnalysis.Symbols;

public interface ITemplateParameterSymbol : ITypeSymbol {
    int ordinal { get; }

    TemplateParameterKind templateParameterKind { get; }

    IMethodSymbol declaringMethod { get; }

    INamedTypeSymbol declaringType { get; }

    ITypeSymbol underlyingType { get; }
}
