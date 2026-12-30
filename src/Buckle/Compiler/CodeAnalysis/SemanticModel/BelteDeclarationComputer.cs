using System;
using System.Diagnostics;
using System.Threading;
using Buckle.CodeAnalysis.Symbols;
using Buckle.CodeAnalysis.Syntax;
using Buckle.CodeAnalysis.Text;

namespace Buckle.CodeAnalysis;

internal class BelteDeclarationComputer : DeclarationComputer {
    public static void ComputeDeclarationsInSpan(
        SemanticModel model,
        TextSpan span,
        bool getSymbol,
        ArrayBuilder2<DeclarationInfo> builder,
        CancellationToken cancellationToken) {
        ComputeDeclarations(
            model,
            associatedSymbol: null,
            model.syntaxTree.GetRoot(/*cancellationToken*/),
            (node, level) => !node.span.OverlapsWith(span) || InvalidLevel(level),
            getSymbol,
            builder,
            null,
            cancellationToken
        );
    }

    public static void ComputeDeclarationsInNode(
        SemanticModel model,
        ISymbol associatedSymbol,
        SyntaxNode node,
        bool getSymbol,
        ArrayBuilder2<DeclarationInfo> builder,
        CancellationToken cancellationToken,
        int? levelsToCompute = null) {
        ComputeDeclarations(
            model,
            associatedSymbol,
            node,
            (n, level) => InvalidLevel(level),
            getSymbol,
            builder,
            levelsToCompute,
            cancellationToken
        );
    }

    private static bool InvalidLevel(int? level) {
        return level.HasValue && level.Value <= 0;
    }

    private static int? DecrementLevel(int? level) {
        return level.HasValue ? level - 1 : level;
    }

    private static void ComputeDeclarations(
        SemanticModel model,
        ISymbol associatedSymbol,
        SyntaxNode node,
        Func<SyntaxNode, int?, bool> shouldSkip,
        bool getSymbol,
        ArrayBuilder2<DeclarationInfo> builder,
        int? levelsToCompute,
        CancellationToken cancellationToken) {
        cancellationToken.ThrowIfCancellationRequested();

        if (shouldSkip(node, levelsToCompute))
            return;

        var newLevel = DecrementLevel(levelsToCompute);

        switch (node.kind) {
            case SyntaxKind.NamespaceDeclaration:
            case SyntaxKind.FileScopedNamespaceDeclaration: {
                    var ns = (BaseNamespaceDeclarationSyntax)node;

                    foreach (var decl in ns.elements) {
                        ComputeDeclarations(
                            model,
                            associatedSymbol: null,
                            decl,
                            shouldSkip,
                            getSymbol,
                            builder,
                            newLevel,
                            cancellationToken
                        );
                    }

                    var declInfo = GetDeclarationInfo(model, node, getSymbol, cancellationToken);
                    builder.Add(declInfo);

                    var name = ns.name;
                    var nsSymbol = declInfo.declaredSymbol as INamespaceSymbol;

                    while (name.kind == SyntaxKind.QualifiedName) {
                        name = ((QualifiedNameSyntax)name).left;
                        var declaredSymbol = getSymbol ? nsSymbol?.containingNamespace : null;
                        builder.Add(new DeclarationInfo(name, [], declaredSymbol));
                        nsSymbol = declaredSymbol;
                    }

                    return;
                }
            case SyntaxKind.ClassDeclaration:
            case SyntaxKind.StructDeclaration:
            case SyntaxKind.UnionDeclaration:
            case SyntaxKind.FileScopedClassDeclaration: {
                    if (associatedSymbol is IMethodSymbol) {
                        Debug.Assert(false);
                        return;
                    }

                    goto case SyntaxKind.InterfaceDeclaration;
                }
            case SyntaxKind.InterfaceDeclaration: {
                    var t = (TypeDeclarationSyntax)node;

                    foreach (var decl in t.members) {
                        ComputeDeclarations(
                            model,
                            associatedSymbol: null,
                            decl,
                            shouldSkip,
                            getSymbol,
                            builder,
                            newLevel,
                            cancellationToken
                        );
                    }

                    var attributes = ArrayBuilder2<SyntaxNode>.GetInstance();

                    AddAttributes(t.attributeLists, attributes);
                    AddTypeParameterListAttributes(t.templateParameterList, attributes);

                    builder.Add(GetDeclarationInfo(model, node, getSymbol, attributes, cancellationToken));

                    attributes.Free();
                    return;
                }
            case SyntaxKind.EnumDeclaration: {
                    var t = (EnumDeclarationSyntax)node;

                    foreach (var decl in t.members) {
                        ComputeDeclarations(
                            model,
                            associatedSymbol: null,
                            decl,
                            shouldSkip,
                            getSymbol,
                            builder,
                            newLevel,
                            cancellationToken
                        );
                    }

                    var attributes = ArrayBuilder2<SyntaxNode>.GetInstance();
                    AddAttributes(t.attributeLists, attributes);

                    builder.Add(GetDeclarationInfo(model, node, getSymbol, attributes, cancellationToken));

                    attributes.Free();
                    return;
                }
            case SyntaxKind.EnumMemberDeclaration: {
                    var t = (EnumMemberDeclarationSyntax)node;
                    var codeBlocks = ArrayBuilder2<SyntaxNode>.GetInstance();
                    codeBlocks.Add(t.equalsValue);
                    AddAttributes(t.attributeLists, codeBlocks);

                    builder.Add(GetDeclarationInfo(model, node, getSymbol, codeBlocks, cancellationToken));

                    codeBlocks.Free();
                    return;
                }
            case SyntaxKind.FieldDeclaration: {
                    var t = (FieldDeclarationSyntax)node;
                    var attributes = ArrayBuilder2<SyntaxNode>.GetInstance();
                    AddAttributes(t.attributeLists, attributes);
                    var codeBlocks = ArrayBuilder2<SyntaxNode>.GetInstance();

                    codeBlocks.Add(t.declaration.initializer);
                    codeBlocks.AddRange(attributes);

                    builder.Add(GetDeclarationInfo(model, t.declaration, getSymbol, codeBlocks, cancellationToken));

                    attributes.Free();
                    codeBlocks.Free();
                    return;
                }

            case SyntaxKind.ArrowExpressionClause: {
                    if (node.parent is PropertyDeclarationSyntax parentProperty) {
                        builder.Add(GetExpressionBodyDeclarationInfo(
                            parentProperty,
                            (ArrowExpressionClauseSyntax)node,
                            model,
                            getSymbol,
                            cancellationToken
                        ));
                    }

                    return;
                }
            case SyntaxKind.PropertyDeclaration: {
                    var t = (PropertyDeclarationSyntax)node;

                    if (t.accessorList is not null) {
                        foreach (var decl in t.accessorList.accessors) {
                            ComputeDeclarations(
                                model,
                                associatedSymbol: null,
                                decl,
                                shouldSkip,
                                getSymbol,
                                builder,
                                newLevel,
                                cancellationToken
                            );
                        }
                    }

                    if (t.expressionBody is not null) {
                        ComputeDeclarations(
                            model,
                            associatedSymbol: null,
                            t.expressionBody,
                            shouldSkip,
                            getSymbol,
                            builder,
                            levelsToCompute,
                            cancellationToken
                        );
                    }

                    var codeBlocks = ArrayBuilder2<SyntaxNode>.GetInstance();
                    codeBlocks.Add(t.initializer);
                    AddAttributes(t.attributeLists, codeBlocks);
                    builder.Add(GetDeclarationInfo(model, node, getSymbol, codeBlocks, cancellationToken));

                    codeBlocks.Free();
                    return;
                }
            case SyntaxKind.AccessorDeclaration: {
                    var t = (AccessorDeclarationSyntax)node;
                    var blocks = ArrayBuilder2<SyntaxNode>.GetInstance();
                    blocks.AddIfNotNull(t.body);
                    blocks.AddIfNotNull(t.expressionBody);
                    AddAttributes(t.attributeLists, blocks);
                    builder.Add(GetDeclarationInfo(model, node, getSymbol, blocks, cancellationToken));

                    blocks.Free();
                    return;
                }
            case SyntaxKind.ConstructorDeclaration:
            case SyntaxKind.ConversionDeclaration:
            case SyntaxKind.LiteralOperatorDeclaration:
            case SyntaxKind.DestructorDeclaration:
            case SyntaxKind.MethodDeclaration:
            case SyntaxKind.OperatorDeclaration: {
                    var t = (BaseMethodDeclarationSyntax)node;
                    var codeBlocks = ArrayBuilder2<SyntaxNode>.GetInstance();
                    AddParameterListInitializersAndAttributes(t.parameterList, codeBlocks);
                    codeBlocks.Add(t.body);

                    if (t is ConstructorDeclarationSyntax ctorDecl && ctorDecl.constructorInitializer is not null)
                        codeBlocks.Add(ctorDecl.constructorInitializer);

                    var expressionBody = GetExpressionBodySyntax(t);

                    if (expressionBody is not null)
                        codeBlocks.Add(expressionBody);

                    AddAttributes(t.attributeLists, codeBlocks);

                    if (node is MethodDeclarationSyntax methodDecl && methodDecl.templateParameterList is not null)
                        AddTypeParameterListAttributes(methodDecl.templateParameterList, codeBlocks);

                    builder.Add(GetDeclarationInfo(model, node, getSymbol, codeBlocks, cancellationToken));

                    codeBlocks.Free();
                    return;
                }

            case SyntaxKind.CompilationUnit: {
                    var t = (CompilationUnitSyntax)node;

                    if (associatedSymbol is IMethodSymbol) {
                        var codeBlocks = ArrayBuilder2<SyntaxNode>.GetInstance();
                        codeBlocks.Add(t);

                        builder.Add(GetDeclarationInfo(model, node, getSymbol, codeBlocks, cancellationToken));

                        codeBlocks.Free();
                    } else {
                        foreach (var decl in t.elements) {
                            ComputeDeclarations(
                                model,
                                associatedSymbol: null,
                                decl,
                                shouldSkip,
                                getSymbol,
                                builder,
                                newLevel,
                                cancellationToken
                            );
                        }

                        if (t.attributeLists.Any()) {
                            var attributes = ArrayBuilder2<SyntaxNode>.GetInstance();
                            AddAttributes(t.attributeLists, attributes);

                            builder.Add(
                                GetDeclarationInfo(model, node, getSymbol: false, attributes, cancellationToken)
                            );

                            attributes.Free();
                        }
                    }

                    return;
                }
            default:
                return;
        }
    }

    private static void AddAttributes(
        SyntaxList<AttributeListSyntax> attributeLists,
        ArrayBuilder2<SyntaxNode> builder) {
        foreach (var attributeList in attributeLists) {
            foreach (var attribute in attributeList.attributes)
                builder.Add(attribute);
        }
    }

    private static void AddParameterListInitializersAndAttributes(
        ParameterListSyntax parameterList,
        ArrayBuilder2<SyntaxNode> builder) {
        if (parameterList is not null) {
            foreach (var parameter in parameterList.parameters)
                AddParameterInitializersAndAttributes(parameter, builder);
        }
    }

    private static void AddParameterInitializersAndAttributes(
        ParameterSyntax parameter,
        ArrayBuilder2<SyntaxNode> builder) {
        builder.Add(parameter.defaultValue);
        AddAttributes(parameter.attributeLists, builder);
    }

    private static void AddTypeParameterListAttributes(
        TemplateParameterListSyntax templateParameterList,
        ArrayBuilder2<SyntaxNode> builder) {
        if (templateParameterList is not null) {
            foreach (var parameter in templateParameterList.parameters)
                AddAttributes(parameter.attributeLists, builder);
        }
    }

    private static DeclarationInfo GetExpressionBodyDeclarationInfo(
        PropertyDeclarationSyntax declarationWithExpressionBody,
        ArrowExpressionClauseSyntax expressionBody,
        SemanticModel model,
        bool getSymbol,
        CancellationToken cancellationToken) {
        var declaredAccessor = getSymbol
            ? (model.GetDeclaredSymbol(declarationWithExpressionBody, cancellationToken) as IPropertySymbol)?.getMethod
            : null;

        return new DeclarationInfo(
            declaredNode: expressionBody,
            executableCodeBlocks: [expressionBody],
            declaredSymbol: declaredAccessor
        );
    }

    internal static ArrowExpressionClauseSyntax GetExpressionBodySyntax(BelteSyntaxNode node) {
        ArrowExpressionClauseSyntax arrowExpr = null;

        switch (node.kind) {
            case SyntaxKind.ArrowExpressionClause:
                arrowExpr = (ArrowExpressionClauseSyntax)node;
                break;
            case SyntaxKind.PropertyDeclaration:
                arrowExpr = ((PropertyDeclarationSyntax)node).expressionBody;
                break;
            default:
                break;
        }

        return arrowExpr;
    }
}
