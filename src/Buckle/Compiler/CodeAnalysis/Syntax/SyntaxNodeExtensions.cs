using System;
using System.Diagnostics;
using Buckle.CodeAnalysis.Symbols;
using Buckle.Utilities;
using Microsoft.CodeAnalysis.PooledObjects;

namespace Buckle.CodeAnalysis.Syntax;

internal static class SyntaxNodeExtensions {
    internal static void VisitRankSpecifiers<TArg>(
        this TypeSyntax type,
        Action<ArrayRankSpecifierSyntax, TArg> action, in TArg argument) {
        var stack = ArrayBuilder<SyntaxNode>.GetInstance();
        stack.Push(type);

        while (stack.Count > 0) {
            var current = stack.Pop();

            if (current is ArrayRankSpecifierSyntax rankSpecifier) {
                action(rankSpecifier, argument);
                continue;
            } else if (current is ArgumentSyntax syntax) {
                if (syntax.expression is TypeSyntax t)
                    type = t;
                else
                    continue;
            } else if (current is OmittedArgumentSyntax) {
                continue;
            } else {
                type = (TypeSyntax)current;
            }

            switch (type.kind) {
                case SyntaxKind.ArrayType:
                    var arrayTypeSyntax = (ArrayTypeSyntax)type;

                    for (var i = arrayTypeSyntax.rankSpecifiers.Count - 1; i >= 0; i--)
                        stack.Push(arrayTypeSyntax.rankSpecifiers[i]);

                    stack.Push(arrayTypeSyntax.elementType);
                    break;
                case SyntaxKind.NonNullableType:
                    var nonNullableTypeSyntax = (NonNullableTypeSyntax)type;
                    stack.Push(nonNullableTypeSyntax.type);
                    break;
                case SyntaxKind.NullableType:
                    var nullableTypeSyntax = (NullableTypeSyntax)type;
                    stack.Push(nullableTypeSyntax.type);
                    break;
                case SyntaxKind.TemplateSpecializedType:
                    var templateTypeSyntax = (TemplateSpecializedTypeSyntax)type;
                    stack.Push(templateTypeSyntax.type);
                    break;
                case SyntaxKind.PointerType:
                    var pointerTypeSyntax = (PointerTypeSyntax)type;
                    stack.Push(pointerTypeSyntax.elementType);
                    break;
                case SyntaxKind.ReferenceType:
                    var referenceTypeSyntax = (ReferenceTypeSyntax)type;
                    stack.Push(referenceTypeSyntax.type);
                    break;
                case SyntaxKind.TupleType:
                    var tupleTypeSyntax = (TupleTypeSyntax)type;

                    for (var i = tupleTypeSyntax.elements.Count - 1; i >= 0; i--)
                        stack.Push(tupleTypeSyntax.elements[i].type);

                    break;
                case SyntaxKind.AnonymousEnumType:
                    var enumTypeSyntax = (AnonymousEnumTypeSyntax)type;

                    if (enumTypeSyntax.baseType is { } baseType)
                        stack.Push(baseType);

                    break;
                case SyntaxKind.FunctionPointerType:
                    var functionPointerTypeSyntax = (FunctionPointerSyntax)type;

                    for (var i = functionPointerTypeSyntax.parameterList.parameters.Count - 1; i >= 0; i--) {
                        var paramType = functionPointerTypeSyntax.parameterList.parameters[i].type;
                        stack.Push(paramType);
                    }

                    break;
                case SyntaxKind.FunctionType:
                    var functionTypeSyntax = (FunctionTypeSyntax)type;

                    for (var i = functionTypeSyntax.parameterList.parameters.Count - 1; i >= 0; i--) {
                        var paramType = functionTypeSyntax.parameterList.parameters[i].type;
                        stack.Push(paramType);
                    }

                    break;
                case SyntaxKind.TemplateName:
                    var templateNameSyntax = (TemplateNameSyntax)type;

                    for (var i = templateNameSyntax.templateArgumentList.arguments.Count - 1; i >= 0; i--)
                        stack.Push(templateNameSyntax.templateArgumentList.arguments[i]);

                    break;
                case SyntaxKind.QualifiedName:
                    var qualifiedNameSyntax = (QualifiedNameSyntax)type;
                    stack.Push(qualifiedNameSyntax.right);
                    stack.Push(qualifiedNameSyntax.left);
                    break;
                case SyntaxKind.IdentifierName:
                case SyntaxKind.EmptyName:
                    break;
                default:
                    throw ExceptionUtilities.UnexpectedValue(type.kind);
            }
        }

        stack.Free();
    }

    internal static BelteSyntaxNode GetContainingDeconstruction(this ExpressionSyntax expr) {
        var kind = expr.kind;

        if (kind != SyntaxKind.DeclarationExpression && kind != SyntaxKind.IdentifierName)
            return null;

        while (true) {
            var parent = expr.parent;

            if (parent is null)
                return null;

            switch (parent.kind) {
                case SyntaxKind.AssignmentExpression:
                    if (((AssignmentExpressionSyntax)parent).left == expr)
                        return parent;

                    return null;
                // TODO Support this?
                // case SyntaxKind.ForEachVariableStatement:
                //     if ((object)((ForEachVariableStatementSyntax)parent).Variable == expr) {
                //         return parent;
                //     }
                //     return null;
                default:
                    return null;
            }
        }
    }

    internal static TypeSyntax SkipRef(this TypeSyntax syntax, out RefKind refKind) {
        if (syntax.kind == SyntaxKind.ReferenceType) {
            var refType = (ReferenceTypeSyntax)syntax;
            refKind = refType.constOrFinalKeyword is null
                ? RefKind.Ref
                : refType.constOrFinalKeyword.kind == SyntaxKind.ConstKeyword
                    ? RefKind.RefConst
                    : RefKind.RefFinal;

            return refType.type;
        }

        refKind = RefKind.None;
        return syntax;
    }

    internal static TypeSyntax SkipNullable(this TypeSyntax syntax) {
        switch (syntax) {
            case NullableTypeSyntax n:
                Debug.Assert(n.type.kind is not SyntaxKind.NullableType and not SyntaxKind.NonNullableType);
                return n.type;
            case NonNullableTypeSyntax nn:
                Debug.Assert(nn.type.kind is not SyntaxKind.NullableType and not SyntaxKind.NonNullableType);
                return nn.type;
            default:
                return syntax;
        }
    }

    internal static SyntaxNode SkipExtern(this SyntaxNode node) {
        if (node.kind == SyntaxKind.ExternBlockDeclaration)
            return SkipExtern(node.parent);

        return node;
    }

    internal static RefKind GetRefKind(this TypeSyntax syntax) {
        syntax.SkipRef(out var refKind);
        return refKind;
    }

    internal static ExpressionSyntax UnwrapRefExpression(this ExpressionSyntax syntax, out RefKind refKind) {
        if (syntax is not ReferenceExpressionSyntax { expression: var expression }) {
            refKind = RefKind.None;
            return syntax;
        }

        refKind = RefKind.Ref;
        return expression;
    }

    internal static SyntaxNode ModifyingRefTypeOrSelf(this SyntaxNode syntax) {
        var parentNode = syntax.parent;

        if (parentNode is ReferenceTypeSyntax refType && refType.type == syntax)
            syntax = refType;

        return syntax;
    }

    internal static bool IsVerbatimIdentifier(this SyntaxToken token) {
        return token.kind == SyntaxKind.IdentifierToken && token.text.Length > 0 && token.text[0] == '@';
    }

    internal static bool IsOutVarDeclaration(this DeclarationExpressionSyntax p) {
        return p.parent?.kind == SyntaxKind.Argument
            && ((ArgumentSyntax)p.parent).refKindKeyword.kind == SyntaxKind.OutKeyword;
    }

    internal static MemberDeclarationSyntax FirstMember(this CompilationUnitSyntax compilationUnit) {
        foreach (var element in compilationUnit.elements) {
            if (element is MemberDeclarationSyntax member)
                return member;
        }

        throw ExceptionUtilities.Unreachable();
    }

    internal static MemberDeclarationSyntax FirstMember(this FileScopedNamespaceDeclarationSyntax fileScopedNamespace) {
        foreach (var element in fileScopedNamespace.elements) {
            if (element is MemberDeclarationSyntax member)
                return member;
        }

        throw ExceptionUtilities.Unreachable();
    }

    internal static TNode WithAnnotations<TNode>(
        this TNode node,
        params SyntaxAnnotation[] annotations)
        where TNode : BelteSyntaxNode {
        return (TNode)node.green.SetAnnotations(annotations).CreateRed();
    }

    internal static SyntaxNode WithCompoundLocation(this SyntaxNode node, SyntaxNode secondaryLocation) {
        return SyntaxReplacer.Replace(
            node,
            nodes: node.DescendantNodesAndSelf(),
            computeReplacementNode: (_, r)
                => r.WithoutAnnotations("Location").WithAdditionalAnnotationsInternal(
                    [new SyntaxAnnotation(
                        "Location",
                        secondaryLocation
                    )]
                ),
            tokens: node.DescendantTokens(),
            computeReplacementToken: (_, r)
                => r.WithoutAnnotations("Location").WithAdditionalAnnotations(
                    new SyntaxAnnotation(
                        "Location",
                        secondaryLocation
                    )
                ),
            trivia: node.DescendantTrivia(),
            computeReplacementTrivia: (_, r)
                => r.WithoutAnnotations("Location").WithAdditionalAnnotations(
                    new SyntaxAnnotation(
                        "Location",
                        secondaryLocation
                    )
                )
        );
    }

    internal static ExpressionSyntax SkipParens(this ExpressionSyntax expression) {
        while (expression.kind == SyntaxKind.ParenthesizedExpression)
            expression = ((ParenthesisExpressionSyntax)expression).expression;

        return expression;
    }
}
