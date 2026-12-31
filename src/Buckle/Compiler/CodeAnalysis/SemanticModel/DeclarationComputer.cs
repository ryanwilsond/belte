using System.Collections.Immutable;
using System.Diagnostics;
using System.Threading;
using Buckle.CodeAnalysis.Symbols;
using Buckle.CodeAnalysis.Syntax;

namespace Buckle.CodeAnalysis;

internal class DeclarationComputer {
    internal static DeclarationInfo GetDeclarationInfo(
        SemanticModel model,
        SyntaxNode node,
        bool getSymbol,
        ArrayBuilder2<SyntaxNode> executableCodeBlocks,
        CancellationToken cancellationToken) {
        var declaredSymbol = GetDeclaredSymbol(model, node, getSymbol, cancellationToken);
        return GetDeclarationInfo(node, declaredSymbol, executableCodeBlocks);
    }

    internal static DeclarationInfo GetDeclarationInfo(
        SyntaxNode node,
        ISymbol declaredSymbol,
        ArrayBuilder2<SyntaxNode> executableCodeBlocks) {
        var codeBlocks = ImmutableArray<SyntaxNode>.Empty;

        if (executableCodeBlocks is not null) {
            executableCodeBlocks.RemoveAll(c => c is null);
            codeBlocks = executableCodeBlocks.ToImmutable();
        }

        return new DeclarationInfo(node, codeBlocks, declaredSymbol);
    }

    internal static DeclarationInfo GetDeclarationInfo(
        SemanticModel model,
        SyntaxNode node,
        bool getSymbol,
        CancellationToken cancellationToken) {
        return GetDeclarationInfo(model, node, getSymbol, (ArrayBuilder2<SyntaxNode>)null, cancellationToken);
    }

    internal static DeclarationInfo GetDeclarationInfo(
        SemanticModel model,
        SyntaxNode node,
        bool getSymbol,
        SyntaxNode executableCodeBlock,
        CancellationToken cancellationToken) {
        var builder = ArrayBuilder2<SyntaxNode>.GetInstance();
        builder.Add(executableCodeBlock);

        var result = GetDeclarationInfo(model, node, getSymbol, builder, cancellationToken);

        builder.Free();
        return result;
    }

    internal static DeclarationInfo GetDeclarationInfo(
        SemanticModel model,
        SyntaxNode node,
        bool getSymbol,
        CancellationToken cancellationToken,
        params SyntaxNode[] executableCodeBlocks) {
        var builder = ArrayBuilder2<SyntaxNode>.GetInstance();
        builder.AddRange(executableCodeBlocks);

        var result = GetDeclarationInfo(model, node, getSymbol, builder, cancellationToken);

        builder.Free();
        return result;
    }

    private static ISymbol GetDeclaredSymbol(
        SemanticModel model,
        SyntaxNode node,
        bool getSymbol,
        CancellationToken cancellationToken) {
        if (!getSymbol)
            return null;

        var declaredSymbol = model.GetDeclaredSymbol(node, cancellationToken);

        if (declaredSymbol is INamespaceSymbol namespaceSymbol && namespaceSymbol.constituentNamespaces.Length > 1) {
            var assemblyToScope = model.compilation.assembly;
            var assemblyScopedNamespaceSymbol = namespaceSymbol.constituentNamespaces
                .FirstOrDefault(
#pragma warning disable CS0252
                    static (ns, assemblyToScope) => ns.containingAssembly == assemblyToScope, assemblyToScope
#pragma warning restore CS0252
                );

            if (assemblyScopedNamespaceSymbol is not null) {
                Debug.Assert(assemblyScopedNamespaceSymbol.constituentNamespaces.Length == 1);
                declaredSymbol = assemblyScopedNamespaceSymbol;
            }
        }

        return declaredSymbol;
    }
}
