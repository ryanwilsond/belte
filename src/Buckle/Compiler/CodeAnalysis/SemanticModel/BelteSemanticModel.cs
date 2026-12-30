using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Buckle.CodeAnalysis.Binding;
using Buckle.CodeAnalysis.Symbols;
using Buckle.CodeAnalysis.Syntax;
using Buckle.CodeAnalysis.Text;
using Buckle.Diagnostics;
using Buckle.Utilities;
using Microsoft.CodeAnalysis.PooledObjects;

namespace Buckle.CodeAnalysis;

internal abstract partial class BelteSemanticModel : SemanticModel {
    internal new abstract Compilation compilation { get; }

    internal new abstract BelteSyntaxNode root { get; }

    private protected sealed override Compilation _compilationCore => compilation;

    private protected sealed override SemanticModel _parentModelCore => parentModel;

    private protected sealed override SyntaxTree _syntaxTreeCore => syntaxTree;

    private protected sealed override SyntaxNode _rootCore => root;

    internal new abstract BelteSemanticModel parentModel { get; }

    internal new abstract SyntaxTree syntaxTree { get; }

    internal static bool CanGetSemanticInfo(
        BelteSyntaxNode node,
        bool allowNamedArgumentName = false,
        bool isSpeculative = false) {
        if (!isSpeculative && IsInStructuredTriviaOtherThanNameAttribute(node))
            return false;

        switch (node.kind) {
            case SyntaxKind.IdentifierName:
                if (!isSpeculative && node.parent is not null && node.parent.kind == SyntaxKind.NameEquals &&
                    node.parent.parent.kind == SyntaxKind.UsingDirective) {
                    return false;
                }

                goto default;
            case SyntaxKind.OmittedArgument:
            case SyntaxKind.ReferenceExpression:
            case SyntaxKind.ReferenceType:
                return false;
            default:
                if (node.isFabricated)
                    return false;

                return
                    (node is ExpressionSyntax &&
                        (isSpeculative || allowNamedArgumentName || !SyntaxFacts.IsNamedArgumentName(node))) ||
                    (node is ConstructorInitializerSyntax) ||
                    (node is AttributeSyntax); ;
        }
    }

    internal abstract SymbolInfo GetSymbolInfoWorker(
        BelteSyntaxNode node,
        SymbolInfoOptions options,
        CancellationToken cancellationToken = default);

    internal abstract BelteTypeInfo GetTypeInfoWorker(
        BelteSyntaxNode node,
        CancellationToken cancellationToken = default);

    internal abstract BoundExpression GetSpeculativelyBoundExpression(
        int position,
        ExpressionSyntax expression,
        SpeculativeBindingOption bindingOption,
        out Binder binder);

    internal abstract ImmutableArray<Symbol> GetMemberGroupWorker(
        BelteSyntaxNode node,
        SymbolInfoOptions options,
        CancellationToken cancellationToken = default);

    internal abstract Optional<object> GetConstantValueWorker(
        BelteSyntaxNode node,
        CancellationToken cancellationToken = default);

    internal Binder GetSpeculativeBinder(
        int position,
        ExpressionSyntax expression,
        SpeculativeBindingOption bindingOption) {
        position = CheckAndAdjustPosition(position);

        if (bindingOption == SpeculativeBindingOption.BindAsTypeOrNamespace) {
            if (!(expression is TypeSyntax))
                return null;
        }

        var binder = GetEnclosingBinder(position);

        if (binder is null)
            return null;

        if (bindingOption == SpeculativeBindingOption.BindAsTypeOrNamespace && IsInTypeofExpression(position))
            binder = new TypeofBinder(expression, binder);

        // binder = new WithNullableContextBinder(SyntaxTree, position, binder);

        return new ExecutableCodeBinder(expression, binder.containingMember, binder).GetBinder(expression);
    }

    private Binder GetSpeculativeBinderForAttribute(int position, AttributeSyntax attribute) {
        position = CheckAndAdjustPositionForSpeculativeAttribute(position);

        var binder = GetEnclosingBinder(position);

        if (binder is null)
            return null;

        return new ExecutableCodeBinder(attribute, binder.containingMember, binder).GetBinder(attribute);
    }

    private static BoundExpression GetSpeculativelyBoundExpressionHelper(
        Binder binder,
        ExpressionSyntax expression,
        SpeculativeBindingOption bindingOption) {

        BoundExpression boundNode;

        if (bindingOption == SpeculativeBindingOption.BindAsTypeOrNamespace)
            boundNode = binder.BindNamespaceOrType(expression, BelteDiagnosticQueue.Discarded);
        else
            boundNode = binder.BindExpression(expression, BelteDiagnosticQueue.Discarded);

        return boundNode;
    }

    private protected BoundExpression GetSpeculativelyBoundExpressionWithoutNullability(
        int position,
        ExpressionSyntax expression,
        SpeculativeBindingOption bindingOption,
        out Binder binder) {
        if (expression is null)
            throw new ArgumentNullException(nameof(expression));

        expression = SyntaxFactory.GetStandaloneExpression(expression);

        binder = GetSpeculativeBinder(position, expression, bindingOption);

        if (binder is null)
            return null;

        var boundNode = GetSpeculativelyBoundExpressionHelper(binder, expression, bindingOption);
        return boundNode;
    }

    private BoundAttribute GetSpeculativelyBoundAttribute(int position, AttributeSyntax attribute, out Binder binder) {
        if (attribute is null)
            throw new ArgumentNullException(nameof(attribute));

        binder = GetSpeculativeBinderForAttribute(position, attribute);

        if (binder is null)
            return null;

        var attributeType = (NamedTypeSymbol)binder.BindType(attribute.name, BelteDiagnosticQueue.Discarded, out _)
            .type;

        var boundNode = new ExecutableCodeBinder(attribute, binder.containingMember, binder)
            .BindAttribute(attribute, attributeType, attributedMember: null, BelteDiagnosticQueue.Discarded);

        return boundNode;
    }

    private int CheckAndAdjustPositionForSpeculativeAttribute(int position) {
        position = CheckAndAdjustPosition(position);

        var token = root.FindToken(position);

        if (position == 0 && position != token.span.start)
            return position;

        var node = (BelteSyntaxNode)token.parent;

        if (position == node.span.start) {
            if (node is TypeDeclarationSyntax typeDecl)
                position = typeDecl.openBrace.span.start;

            var methodDecl = node.FirstAncestorOrSelf<MethodDeclarationSyntax>();

            if (methodDecl?.span?.start == position)
                position = methodDecl.identifier.span.start;
        }

        return position;
    }

    private protected override IOperation GetOperationCore(SyntaxNode node, CancellationToken cancellationToken) {
        var bnode = (BelteSyntaxNode)node;
        CheckSyntaxNode(bnode);
        return GetOperationWorker(bnode, cancellationToken);
    }

    internal virtual IOperation GetOperationWorker(BelteSyntaxNode node, CancellationToken cancellationToken) {
        return null;
    }

    internal SymbolInfo GetSymbolInfo(ExpressionSyntax expression, CancellationToken cancellationToken = default) {
        CheckSyntaxNode(expression);

        if (!CanGetSemanticInfo(expression, allowNamedArgumentName: true)) {
            return SymbolInfo.None;
        } else if (SyntaxFacts.IsNamedArgumentName(expression)) {
            return GetNamedArgumentSymbolInfo((IdentifierNameSyntax)expression, cancellationToken);
        } else if (IsDeclarationExpressionType(expression, out var parent)) {
            return GetSymbolInfoFromSymbolOrNone(TypeFromVariable(parent.identifier, cancellationToken));
        } else if (expression is DeclarationExpressionSyntax declaration) {
            if (declaration.identifier.kind != SyntaxKind.IdentifierToken)
                return SymbolInfo.None;

            var symbol = GetDeclaredSymbol(declaration.identifier, cancellationToken);

            if (symbol is null)
                return SymbolInfo.None;

            return new SymbolInfo(symbol);
        }

        return GetSymbolInfoWorker(expression, SymbolInfoOptions.DefaultOptions, cancellationToken);
    }

    private static bool IsDeclarationExpressionType(SyntaxNode node, out DeclarationExpressionSyntax parent) {
        parent = node.ModifyingRefTypeOrSelf().parent as DeclarationExpressionSyntax;
        return node == parent?.type.SkipRef(out _);
    }

    private static SymbolInfo GetSymbolInfoFromSymbolOrNone(ITypeSymbol type) {
        if (type?.kind != SymbolKind.ErrorType)
            return new SymbolInfo(type);

        return SymbolInfo.None;
    }

    private ITypeSymbol TypeFromVariable(SyntaxToken identifier, CancellationToken cancellationToken) {
        var variable = GetDeclaredSymbol(identifier, cancellationToken);

        switch (variable) {
            case IDataContainerSymbol local:
                return local.type;
            case IFieldSymbol field:
                return field.type;
        }

        return default;
    }

    internal SymbolInfo GetSymbolInfo(
        ConstructorInitializerSyntax constructorInitializer,
        CancellationToken cancellationToken = default) {
        CheckSyntaxNode(constructorInitializer);

        return CanGetSemanticInfo(constructorInitializer)
            ? GetSymbolInfoWorker(constructorInitializer, SymbolInfoOptions.DefaultOptions, cancellationToken)
            : SymbolInfo.None;
    }

    internal SymbolInfo GetSymbolInfo(AttributeSyntax attributeSyntax, CancellationToken cancellationToken = default) {
        CheckSyntaxNode(attributeSyntax);

        return CanGetSemanticInfo(attributeSyntax)
            ? GetSymbolInfoWorker(attributeSyntax, SymbolInfoOptions.DefaultOptions, cancellationToken)
            : SymbolInfo.None;
    }

    internal SymbolInfo GetSpeculativeSymbolInfo(
        int position,
        ExpressionSyntax expression,
        SpeculativeBindingOption bindingOption) {
        if (!CanGetSemanticInfo(expression, isSpeculative: true))
            return SymbolInfo.None;

        BoundNode boundNode = GetSpeculativelyBoundExpression(
            position,
            expression,
            bindingOption,
            out var binder
        );

        if (boundNode is null)
            return SymbolInfo.None;

        var symbolInfo = GetSymbolInfoForNode(
            SymbolInfoOptions.DefaultOptions,
            boundNode,
            boundNode,
            boundNodeForSyntacticParent: null,
            binderOpt: binder
        );

        return symbolInfo;
    }

    internal SymbolInfo GetSpeculativeSymbolInfo(int position, AttributeSyntax attribute) {
        BoundNode boundNode = GetSpeculativelyBoundAttribute(position, attribute, out var binder);

        if (boundNode is null)
            return SymbolInfo.None;

        var symbolInfo = GetSymbolInfoForNode(
            SymbolInfoOptions.DefaultOptions,
            boundNode,
            boundNode,
            boundNodeForSyntacticParent: null,
            binderOpt: binder
        );

        return symbolInfo;
    }

    internal SymbolInfo GetSpeculativeSymbolInfo(int position, ConstructorInitializerSyntax constructorInitializer) {
        position = CheckAndAdjustPosition(position);
        ArgumentNullException.ThrowIfNull(constructorInitializer);

        var existingConstructorInitializer = root.FindToken(position).parent
            .AncestorsAndSelf()
            .OfType<ConstructorInitializerSyntax>()
            .FirstOrDefault();

        if (existingConstructorInitializer is null)
            return SymbolInfo.None;

        var memberModel = GetMemberModel(existingConstructorInitializer);

        if (memberModel is null)
            return SymbolInfo.None;

        var binder = memberModel.GetEnclosingBinder(position);

        if (binder is not null) {
            binder = new ExecutableCodeBinder(constructorInitializer, binder.containingMember, binder);

            var bnode = binder.BindConstructorInitializer(
                constructorInitializer,
                BelteDiagnosticQueue.Discarded
            );

            var binfo = GetSymbolInfoFromBoundConstructorInitializer(memberModel, binder, bnode);
            return binfo;
        } else {
            return SymbolInfo.None;
        }
    }

    private static SymbolInfo GetSymbolInfoFromBoundConstructorInitializer(
        MemberSemanticModel memberModel,
        Binder binder,
        BoundExpressionStatement bnode) {
        var expression = bnode.expression;
        return memberModel.GetSymbolInfoForNode(
            SymbolInfoOptions.DefaultOptions,
            expression,
            expression,
            boundNodeForSyntacticParent: null,
            binderOpt: binder
        );
    }

    internal TypeInfo GetTypeInfo(
        ConstructorInitializerSyntax constructorInitializer,
        CancellationToken cancellationToken = default) {
        CheckSyntaxNode(constructorInitializer);

        return CanGetSemanticInfo(constructorInitializer)
            ? GetTypeInfoWorker(constructorInitializer, cancellationToken)
            : BelteTypeInfo.None;
    }

    internal TypeInfo GetTypeInfo(PatternSyntax pattern, CancellationToken cancellationToken = default) {
        CheckSyntaxNode(pattern);
        return GetTypeInfoWorker(pattern, cancellationToken);
    }

    internal TypeInfo GetTypeInfo(ExpressionSyntax expression, CancellationToken cancellationToken = default) {
        CheckSyntaxNode(expression);

        if (!CanGetSemanticInfo(expression)) {
            return BelteTypeInfo.None;
        } else if (IsDeclarationExpressionType(expression, out var parent)) {
            switch (parent.identifier.kind) {
                case SyntaxKind.IdentifierToken:
                    var declarationType = TypeFromVariable(parent.identifier, cancellationToken);
                    var declarationTypeSymbol = (TypeSymbol)declarationType;
                    return new BelteTypeInfo(declarationTypeSymbol, declarationTypeSymbol, Conversion.Identity);
            }
        }

        return GetTypeInfoWorker(expression, cancellationToken);
    }

    internal TypeInfo GetTypeInfo(AttributeSyntax attributeSyntax, CancellationToken cancellationToken = default) {
        CheckSyntaxNode(attributeSyntax);

        return CanGetSemanticInfo(attributeSyntax)
            ? GetTypeInfoWorker(attributeSyntax, cancellationToken)
            : BelteTypeInfo.None;
    }

    internal Conversion GetConversion(SyntaxNode expression, CancellationToken cancellationToken = default) {
        var csnode = (BelteSyntaxNode)expression;

        CheckSyntaxNode(csnode);

        var info = CanGetSemanticInfo(csnode)
            ? GetTypeInfoWorker(csnode, cancellationToken)
            : BelteTypeInfo.None;

        return info.implicitConversion;
    }

    internal TypeInfo GetSpeculativeTypeInfo(
        int position,
        ExpressionSyntax expression,
        SpeculativeBindingOption bindingOption) {
        return GetSpeculativeTypeInfoWorker(position, expression, bindingOption);
    }

    internal BelteTypeInfo GetSpeculativeTypeInfoWorker(
        int position,
        ExpressionSyntax expression,
        SpeculativeBindingOption bindingOption) {
        if (!CanGetSemanticInfo(expression, isSpeculative: true))
            return BelteTypeInfo.None;

        BoundNode boundNode = GetSpeculativelyBoundExpression(position, expression, bindingOption, out _);

        if (boundNode is null)
            return BelteTypeInfo.None;

        var typeInfo = GetTypeInfoForNode(boundNode, boundNode, boundNodeForSyntacticParent: null);

        return typeInfo;
    }

    internal Conversion GetSpeculativeConversion(
        int position,
        ExpressionSyntax expression,
        SpeculativeBindingOption bindingOption) {
        var info = GetSpeculativeTypeInfoWorker(position, expression, bindingOption);
        return info.implicitConversion;
    }

    internal ImmutableArray<ISymbol> GetMemberGroup(
        ExpressionSyntax expression,
        CancellationToken cancellationToken = default) {
        CheckSyntaxNode(expression);

        return CanGetSemanticInfo(expression)
            ? GetMemberGroupWorker(expression, SymbolInfoOptions.DefaultOptions, cancellationToken)
                .GetPublicSymbols()
            : ImmutableArray<ISymbol>.Empty;
    }

    internal ImmutableArray<ISymbol> GetMemberGroup(
        AttributeSyntax attribute,
        CancellationToken cancellationToken = default) {
        CheckSyntaxNode(attribute);

        return CanGetSemanticInfo(attribute)
            ? GetMemberGroupWorker(attribute, SymbolInfoOptions.DefaultOptions, cancellationToken)
                .GetPublicSymbols()
            : ImmutableArray<ISymbol>.Empty;
    }

    internal ImmutableArray<ISymbol> GetMemberGroup(
        ConstructorInitializerSyntax initializer,
        CancellationToken cancellationToken = default) {
        CheckSyntaxNode(initializer);

        return CanGetSemanticInfo(initializer)
            ? GetMemberGroupWorker(initializer, SymbolInfoOptions.DefaultOptions, cancellationToken)
                .GetPublicSymbols()
            : ImmutableArray<ISymbol>.Empty;
    }

    internal Optional<object> GetConstantValue(
        ExpressionSyntax expression,
        CancellationToken cancellationToken = default) {
        CheckSyntaxNode(expression);

        return CanGetSemanticInfo(expression)
            ? GetConstantValueWorker(expression, cancellationToken)
            : default;
    }

    internal IAliasSymbol GetAliasInfo(IdentifierNameSyntax nameSyntax, CancellationToken cancellationToken = default) {
        CheckSyntaxNode(nameSyntax);

        if (!CanGetSemanticInfo(nameSyntax))
            return null;

        var info = GetSymbolInfoWorker(
            nameSyntax,
            SymbolInfoOptions.PreferTypeToConstructors | SymbolInfoOptions.PreserveAliases,
            cancellationToken
        );

        return info.symbol as IAliasSymbol;
    }

    internal IAliasSymbol GetSpeculativeAliasInfo(
        int position,
        IdentifierNameSyntax nameSyntax,
        SpeculativeBindingOption bindingOption) {
        BoundNode boundNode = GetSpeculativelyBoundExpression(position, nameSyntax, bindingOption, out var binder);

        if (boundNode is null)
            return null;

        var symbolInfo = GetSymbolInfoForNode(
            SymbolInfoOptions.PreferTypeToConstructors | SymbolInfoOptions.PreserveAliases,
            boundNode,
            boundNode,
            boundNodeForSyntacticParent: null,
            binderOpt: binder
        );

        return symbolInfo.symbol as IAliasSymbol;
    }

    internal Binder GetEnclosingBinder(int position) {
        var result = GetEnclosingBinderInternal(position);
        return result;
    }

    internal abstract Binder GetEnclosingBinderInternal(int position);

    internal abstract MemberSemanticModel GetMemberModel(SyntaxNode node);

    internal bool IsInTree(SyntaxNode node) {
        return node.syntaxTree == syntaxTree;
    }

    private static bool IsInStructuredTriviaOtherThanNameAttribute(BelteSyntaxNode node) {
        while (node is not null) {
            if (node.isStructuredTrivia)
                return true;
            else
                node = node.parentOrStructuredTriviaParent;
        }

        return false;
    }

    private protected int CheckAndAdjustPosition(int position) {
        return CheckAndAdjustPosition(position, out _);
    }

    private protected int CheckAndAdjustPosition(int position, out SyntaxToken token) {
        var fullStart = root.position;
        var fullEnd = root.fullSpan.end;
        var atEOF = position == fullEnd && position == syntaxTree.GetRoot().fullSpan.end;

        if ((fullStart <= position && position < fullEnd) || atEOF) {
            // TODO ?
            // token = (atEOF ? (BelteSyntaxNode)this.syntaxTree.GetRoot() : root).FindTokenIncludingCrefAndNameAttributes(position);
            token = (atEOF ? (BelteSyntaxNode)syntaxTree.GetRoot() : root).FindToken(position);

            if (position < token.span.start)
                token = token.GetPreviousToken();

            return Math.Max(token.span.start, fullStart);
        } else if (fullStart == fullEnd && position == fullEnd) {
            token = default;
            return fullStart;
        }

        throw new ArgumentOutOfRangeException(nameof(position), position, "PositionIsNotWithinSyntax");
    }

    private protected int GetAdjustedNodePosition(SyntaxNode node) {
        var fullSpan = root.fullSpan;
        var position = node.span.start;

        var firstToken = node.GetFirstToken(includeZeroWidth: false);

        if (firstToken.node is not null) {
            var betterPosition = firstToken.span.start;

            if (betterPosition < node.span.end)
                position = betterPosition;
        }

        if (fullSpan.length == 0) {
            return position;
        } else if (position == fullSpan.end) {
            return CheckAndAdjustPosition(position - 1);
        } else if (node.isFabricated ||
            node.containsDiagnostics ||
            node.width == 0 ||
            node.IsPartOfStructuredTrivia()) {
            return CheckAndAdjustPosition(position);
        } else {
            return position;
        }
    }

    private protected void CheckSyntaxNode(BelteSyntaxNode syntax) {
        ArgumentNullException.ThrowIfNull(syntax);

        if (!IsInTree(syntax))
            throw new ArgumentException("SyntaxNodeIsNotWithinSynt");
    }

    private void CheckModelAndSyntaxNodeToSpeculate(BelteSyntaxNode syntax) {
        ArgumentNullException.ThrowIfNull(syntax);

        if (isSpeculativeSemanticModel)
            throw new InvalidOperationException("ChainingSpeculativeModelIsNotSupported");

        if (compilation.ContainsSyntaxTree(syntax.syntaxTree))
            throw new ArgumentException("SpeculatedSyntaxNodeCannotBelongToCurrentCompilation");
    }

    internal ImmutableArray<ISymbol> LookupSymbols(
        int position,
        NamespaceOrTypeSymbol container = null,
        string name = null) {
        var options = LookupOptions.Default;
        return LookupSymbolsInternal(position, container, name, options, useBaseReferenceAccessibility: false);
    }

    internal new ImmutableArray<ISymbol> LookupBaseMembers(int position, string name = null) {
        return LookupSymbolsInternal(
            position,
            container: null,
            name: name,
            options: LookupOptions.Default,
            useBaseReferenceAccessibility: true
        );
    }

    internal ImmutableArray<ISymbol> LookupStaticMembers(
        int position,
        NamespaceOrTypeSymbol container = null,
        string name = null) {
        return LookupSymbolsInternal(
            position,
            container,
            name,
            LookupOptions.MustNotBeInstance,
            useBaseReferenceAccessibility: false
        );
    }

    internal ImmutableArray<ISymbol> LookupNamespacesAndTypes(
        int position,
        NamespaceOrTypeSymbol container = null,
        string name = null) {
        return LookupSymbolsInternal(
            position,
            container,
            name,
            LookupOptions.NamespacesOrTypesOnly,
            useBaseReferenceAccessibility: false
        );
    }

    internal new ImmutableArray<ISymbol> LookupLabels(int position, string name = null) {
        // TODO
        throw new NotImplementedException();
        // return LookupSymbolsInternal(
        //     position,
        //     container: null,
        //     name: name,
        //     options: LookupOptions.LabelsOnly,
        //     useBaseReferenceAccessibility: false
        // );
    }

    private ImmutableArray<ISymbol> LookupSymbolsInternal(
        int position,
        NamespaceOrTypeSymbol container,
        string name,
        LookupOptions options,
        bool useBaseReferenceAccessibility) {
        if (useBaseReferenceAccessibility)
            options |= LookupOptions.UseBaseReferenceAccessibility;

        // TODO
        // options.ThrowIfInvalid();

        position = CheckAndAdjustPosition(position, out var token);

        var binder = GetEnclosingBinder(position);

        if (binder is null)
            return ImmutableArray<ISymbol>.Empty;

        if (useBaseReferenceAccessibility) {
            TypeSymbol containingType = binder.containingType;
            TypeSymbol baseType = null;

            if (containingType is null || (object)(baseType = containingType.baseType) is null) {
                throw new ArgumentException(
                    "Not a valid position for a call to LookupBaseMembers (must be in a type with a base type)",
                    nameof(position)
                );
            }

            container = baseType;
        }

        var info = LookupSymbolsInfo.GetInstance();
        info.filterName = name;

        if (container is null)
            binder.AddLookupSymbolsInfo(info, options);
        else
            binder.AddMemberLookupSymbolsInfo(info, container, options, binder);

        var results = ArrayBuilder<ISymbol>.GetInstance(info.Count);

        if (name is null) {
            foreach (var foundName in info.names)
                AppendSymbolsWithName(results, foundName, binder, container, options, info);
        } else {
            AppendSymbolsWithName(results, name, binder, container, options, info);
        }

        info.Free();

        if (name is null)
            results.RemoveWhere(static (symbol, _, _) => !symbol.canBeReferencedByName, arg: default(VoidResult));

        return results.ToImmutableAndFree();
    }

    private void AppendSymbolsWithName(
        ArrayBuilder<ISymbol> results,
        string name,
        Binder binder,
        NamespaceOrTypeSymbol container,
        LookupOptions options,
        LookupSymbolsInfo info) {

        if (info.TryGetAritiesAndUniqueSymbol(name, out var arities, out var uniqueSymbol)) {
            if (uniqueSymbol is not null) {
                results.Add(RemapSymbolIfNecessary(uniqueSymbol));
            } else {
                if (arities is not null) {
                    foreach (var arity in arities)
                        AppendSymbolsWithNameAndArity(results, name, arity, binder, container, options);
                } else {
                    AppendSymbolsWithNameAndArity(results, name, 0, binder, container, options);
                }
            }
        }
    }

    private void AppendSymbolsWithNameAndArity(
        ArrayBuilder<ISymbol> results,
        string name,
        int arity,
        Binder binder,
        NamespaceOrTypeSymbol container,
        LookupOptions options) {
        var lookupResult = LookupResult.GetInstance();

        binder.LookupSymbolsSimpleName(
            lookupResult,
            container,
            name,
            arity,
            basesBeingResolved: null,
            options: options,
            errorLocation: null,
            diagnose: false
        );

        if (lookupResult.isMultiViable) {
            if (lookupResult.symbols.Any(
                t => t.kind == SymbolKind.NamedType || t.kind == SymbolKind.Namespace || t.kind == SymbolKind.ErrorType
                )) {
                var singleSymbol = binder.ResultSymbol(
                    lookupResult,
                    name,
                    arity,
                    root,
                    BelteDiagnosticQueue.Discarded,
                    out var wasError,
                    container,
                    options
                );

                if (!wasError) {
                    results.Add(RemapSymbolIfNecessary(singleSymbol));
                } else {
                    foreach (var symbol in lookupResult.symbols)
                        results.Add(RemapSymbolIfNecessary(symbol));
                }
            } else {
                foreach (var symbol in lookupResult.symbols)
                    results.Add(RemapSymbolIfNecessary(symbol));
            }
        }

        lookupResult.Free();
    }

    private Symbol RemapSymbolIfNecessary(Symbol symbol) {
        switch (symbol) {
            case DataContainerSymbol _:
            case ParameterSymbol _:
            case MethodSymbol { methodKind: MethodKind.Lambda }:
                return RemapSymbolIfNecessaryCore(symbol);
            default:
                return symbol;
        }
    }

    internal abstract Symbol RemapSymbolIfNecessaryCore(Symbol symbol);

    internal bool IsAccessible(int position, Symbol symbol) {
        position = CheckAndAdjustPosition(position);
        ArgumentNullException.ThrowIfNull(symbol);

        var binder = GetEnclosingBinder(position);

        if (binder is not null)
            return binder.IsAccessible(symbol, null);

        return false;
    }

    private bool IsInTypeofExpression(int position) {
        var token = root.FindToken(position);
        var curr = token.parent;

        while (curr != root) {
            if (curr.kind == SyntaxKind.TypeOfExpression)
                return true;

            curr = curr.parentOrStructuredTriviaParent;
        }

        return false;
    }

    internal SymbolInfo GetSymbolInfoForNode(
        SymbolInfoOptions options,
        BoundNode lowestBoundNode,
        BoundNode highestBoundNode,
        BoundNode boundNodeForSyntacticParent,
        Binder binderOpt) {
        BoundExpression boundExpr;

        switch (lowestBoundNode) {
            case BoundExpression boundExpr2:
                boundExpr = boundExpr2;
                break;
            default:
                return SymbolInfo.None;
        }

        var symbols = GetSemanticSymbols(
            boundExpr,
            boundNodeForSyntacticParent,
            binderOpt,
            options,
            out var resultKind,
            out _
        );

        if (highestBoundNode is BoundExpression highestBoundExpr) {
            var highestSymbols = GetSemanticSymbols(
                highestBoundExpr,
                boundNodeForSyntacticParent,
                binderOpt,
                options,
                out var highestResultKind,
                out _
            );

            if ((symbols.Count != 1 ||
                resultKind == LookupResultKind.OverloadResolutionFailure) && highestSymbols.Count > 0) {
                symbols = highestSymbols;
                resultKind = highestResultKind;
            } else if (highestResultKind != LookupResultKind.Empty && highestResultKind < resultKind) {
                resultKind = highestResultKind;
                // } else if (highestBoundExpr.kind == BoundKind.TypeOrValueExpression) {
                //     symbols = highestSymbols;
                //     resultKind = highestResultKind;
                //     isDynamic = highestIsDynamic;
            } else if (highestBoundExpr.kind == BoundKind.UnaryOperator) {
                if (IsUserDefinedTrueOrFalse((BoundUnaryOperator)highestBoundExpr)) {
                    symbols = highestSymbols;
                    resultKind = highestResultKind;
                }
            }
        }

        if (resultKind == LookupResultKind.Empty) {
            return SymbolInfoFactory.Create([], LookupResultKind.Empty, isDynamic: false);
        } else {
            var builder = ArrayBuilder<Symbol>.GetInstance(symbols.Count);

            foreach (var symbol in symbols)
                AddUnwrappingErrorTypes(builder, symbol);

            symbols = builder.ToOneOrManyAndFree();
        }

        if ((options & SymbolInfoOptions.ResolveAliases) != 0)
            symbols = UnwrapAliases(symbols);

        if (resultKind == LookupResultKind.Viable && symbols.Count > 1)
            resultKind = LookupResultKind.OverloadResolutionFailure;

        return SymbolInfoFactory.Create(symbols, resultKind, isDynamic: false);
    }

    private static void AddUnwrappingErrorTypes(ArrayBuilder<Symbol> builder, Symbol s) {
        var originalErrorSymbol = s.originalDefinition as ErrorTypeSymbol;

        if (originalErrorSymbol is not null)
            builder.AddRange(originalErrorSymbol.candidateSymbols);
        else
            builder.Add(s);
    }

    private static bool IsUserDefinedTrueOrFalse(BoundUnaryOperator @operator) {
        var operatorKind = @operator.operatorKind;
        return operatorKind == UnaryOperatorKind.UserDefinedTrue || operatorKind == UnaryOperatorKind.UserDefinedFalse;
    }

    internal BelteTypeInfo GetTypeInfoForNode(
        BoundNode lowestBoundNode,
        BoundNode highestBoundNode,
        BoundNode boundNodeForSyntacticParent) {
        var pattern = lowestBoundNode as BoundPattern ?? highestBoundNode as BoundPattern;

        if (pattern is not null) {
            return new BelteTypeInfo(
                pattern.inputType,
                pattern.narrowedType,
                compilation.conversions.ClassifyBuiltInConversion(
                    pattern.inputType,
                    pattern.narrowedType,
                    isChecked: false
                )
            );
        }

        var highestBoundExpr = highestBoundNode as BoundExpression;

        if (lowestBoundNode is BoundExpression boundExpr &&
            !(boundNodeForSyntacticParent is not null &&
              boundNodeForSyntacticParent.syntax.kind == SyntaxKind.ObjectCreationExpression &&
              ((ObjectCreationExpressionSyntax)boundNodeForSyntacticParent.syntax).type == boundExpr.syntax)) {
            TypeSymbol type = null;

            if (boundExpr.HasExpressionType()) {
                type = boundExpr.type;

                switch (boundExpr) {
                    case BoundDataContainerExpression local: {
                            if (type is ExtendedErrorTypeSymbol extended && extended.variableUsedBeforeDeclaration)
                                type = local.dataContainer.type;

                            break;
                        }
                    case BoundConvertedTupleLiteral { sourceTuple: BoundTupleLiteral original }: {
                            type = original.type;
                            break;
                        }
                }
            }

            var highestBoundExprKind = highestBoundExpr?.kind ?? BoundKind.NopStatement;
            TypeSymbol convertedType;
            Conversion conversion;

            if (highestBoundExprKind == BoundKind.Lambda) {
                var lambda = (BoundLambda)highestBoundExpr;
                convertedType = lambda.type;
                type = null;
                // TODO Lambda
                throw ExceptionUtilities.Unreachable();
                // conversion = new Conversion(ConversionKind.AnonymousFunction, lambda.Symbol, false);
            } else if (highestBoundExpr is BoundCastExpression { conversion.isTupleLiteralConversion: true }) {
                var tupleLiteralConversion = (BoundCastExpression)highestBoundExpr;
                if (tupleLiteralConversion.operand.kind == BoundKind.ConvertedTupleLiteral) {
                    var convertedTuple = (BoundConvertedTupleLiteral)tupleLiteralConversion.operand;
                    type = convertedTuple.sourceTuple.type;
                } else {
                    type = tupleLiteralConversion.operand.type;
                }

                convertedType = tupleLiteralConversion.type;
                conversion = tupleLiteralConversion.conversion;
                // } else if (boundExpr is BoundConditionalOperator { wasTargetTyped: true } cond) {
                //     if (highestBoundExpr is BoundConversion { ConversionKind: ConversionKind.ConditionalExpression }) {
                //         // There was an implicit cast.
                //         type = cond.NaturalTypeOpt;
                //         convertedType = cond.Type;
                //         convertedNullability = nullability;
                //         conversion = Conversion.MakeConditionalExpression(ImmutableArray<Conversion>.Empty);
                //     } else {
                //         // There was an explicit cast on top of this.
                //         type = cond.NaturalTypeOpt;
                //         (convertedType, convertedNullability) = (type, nullability);
                //         conversion = Conversion.Identity;
                //     }
            } else if (boundExpr is BoundInitializerList convertedCollection) {
                type = null;

                if (highestBoundExpr is BoundCastExpression {
                    conversion.kind: ConversionKind.ListExpression or ConversionKind.None,
                    conversion: var convertedCollectionConversion
                }) {
                    convertedType = highestBoundExpr.type;
                    conversion = convertedCollectionConversion;
                } else if (highestBoundExpr is BoundCastExpression {
                    conversion.kind: ConversionKind.ImplicitNullable,
                    conversion.underlyingConversions: [{ kind: ConversionKind.ListExpression }]
                } boundConversion) {
                    convertedType = highestBoundExpr.type;
                    conversion = boundConversion.conversion;
                } else {
                    convertedType = null;
                    conversion = Conversion.Identity;
                }
            } else if (highestBoundExpr is not null &&
                highestBoundExpr != boundExpr &&
                highestBoundExpr.HasExpressionType()) {
                convertedType = highestBoundExpr.type;

                if (highestBoundExprKind != BoundKind.CastExpression) {
                    conversion = Conversion.Identity;
                } else if (((BoundCastExpression)highestBoundExpr).operand.kind != BoundKind.CastExpression) {
                    conversion = highestBoundExpr.GetConversion();

                    // TODO Lambda
                    // if (conversion.kind == ConversionKind.AnonymousFunction) {
                    //     // See comment above: anonymous functions do not have a type
                    //     type = null;
                    //     nullability = default;
                    // }
                } else {
                    var binder = GetEnclosingBinder(boundExpr.syntax.span.start);
                    conversion = binder.conversions.ClassifyConversionFromExpression(
                        boundExpr,
                        convertedType,
                        isChecked: ((BoundCastExpression)highestBoundExpr).isChecked
                    );
                }
            } else if (boundExpr is BoundCastExpression {
                conversion.kind: ConversionKind.MethodGroup,
                conversion: var exprConversion,
                type: { typeKind: TypeKind.FunctionPointer }
            }) {
                convertedType = type;
                conversion = exprConversion;
                type = null;
            } else {
                convertedType = type;
                conversion = Conversion.Identity;
            }

            return new BelteTypeInfo(type, convertedType, conversion);
        }

        return BelteTypeInfo.None;
    }

    internal ImmutableArray<Symbol> GetMemberGroupForNode(
        SymbolInfoOptions options,
        BoundNode lowestBoundNode,
        BoundNode boundNodeForSyntacticParent,
        Binder binderOpt) {
        if (lowestBoundNode is BoundExpression boundExpr) {
            GetSemanticSymbols(boundExpr, boundNodeForSyntacticParent, binderOpt, options, out _, out var memberGroup);
            return memberGroup;
        }

        return [];
    }

    internal static SymbolInfo GetSymbolInfoForSymbol(Symbol symbol, SymbolInfoOptions options) {
        Debug.Assert(symbol is not null);

        var unwrapped = UnwrapAlias(symbol);
        var originalErrorSymbol = unwrapped is TypeSymbol type ? type.originalDefinition as ErrorTypeSymbol : null;

        if (originalErrorSymbol is not null) {
            var symbols = OneOrMany<Symbol>.Empty;
            var resultKind = originalErrorSymbol.resultKind;

            if (resultKind != LookupResultKind.Empty)
                symbols = OneOrMany.Create(originalErrorSymbol.candidateSymbols);

            if ((options & SymbolInfoOptions.ResolveAliases) != 0)
                symbols = UnwrapAliases(symbols);

            return SymbolInfoFactory.Create(symbols, resultKind, isDynamic: false);
        } else {
            var symbolToReturn = ((options & SymbolInfoOptions.ResolveAliases) != 0) ? unwrapped : symbol;
            return new SymbolInfo(symbolToReturn);
        }
    }

    internal static BelteTypeInfo GetTypeInfoForSymbol(Symbol symbol) {
        Debug.Assert(symbol is not null);

        var type = UnwrapAlias(symbol) as TypeSymbol;
        return new BelteTypeInfo(type, type, Conversion.Identity);
    }

    protected static Symbol UnwrapAlias(Symbol symbol) {
        return symbol is AliasSymbol aliasSym ? aliasSym.target : symbol;
    }

    protected static OneOrMany<Symbol> UnwrapAliases(OneOrMany<Symbol> symbols) {
        var anyAliases = false;

        foreach (var symbol in symbols) {
            if (symbol.kind == SymbolKind.Alias)
                anyAliases = true;
        }

        if (!anyAliases)
            return symbols;

        var builder = ArrayBuilder<Symbol>.GetInstance();

        foreach (var symbol in symbols)
            AddUnwrappingErrorTypes(builder, UnwrapAlias(symbol));

        return builder.ToOneOrManyAndFree();
    }

    internal virtual BoundNode Bind(Binder binder, BelteSyntaxNode node, BelteDiagnosticQueue diagnostics) {
        switch (node) {
            case ExpressionSyntax expression:
                var parent = expression.parent;

                // TODO Labels
                // return parent.kind == SyntaxKind.GotoStatement
                //     ? binder.BindLabel(expression, diagnostics)
                //     : binder.BindNamespaceOrTypeOrExpression(expression, diagnostics);
                return binder.BindNamespaceOrTypeOrExpression(expression, diagnostics);
            case StatementSyntax statement:
                return binder.BindStatement(statement, diagnostics);
            case GlobalStatementSyntax globalStatement:
                // TODO
                throw ExceptionUtilities.Unreachable();
                // var bound = binder.BindStatement(globalStatement.Statement, diagnostics);
                // return new BoundGlobalStatementInitializer(node, bound);
        }

        return null;
    }

    internal virtual ControlFlowAnalysis AnalyzeControlFlow(
        StatementSyntax firstStatement,
        StatementSyntax lastStatement) {
        throw new NotSupportedException();
    }

    internal virtual ControlFlowAnalysis AnalyzeControlFlow(StatementSyntax statement) {
        return AnalyzeControlFlow(statement, statement);
    }

    internal virtual DataFlowAnalysis AnalyzeDataFlow(ConstructorInitializerSyntax constructorInitializer) {
        throw new NotSupportedException();
    }

    internal virtual DataFlowAnalysis AnalyzeDataFlow(ExpressionSyntax expression) {
        throw new NotSupportedException();
    }

    internal virtual DataFlowAnalysis AnalyzeDataFlow(StatementSyntax firstStatement, StatementSyntax lastStatement) {
        throw new NotSupportedException();
    }

    internal virtual DataFlowAnalysis AnalyzeDataFlow(StatementSyntax statement) {
        return AnalyzeDataFlow(statement, statement);
    }

    /*
    TODO
    internal bool TryGetSpeculativeSemanticModelForMethodBody(
        int position,
        BaseMethodDeclarationSyntax method,
        out SemanticModel speculativeModel) {
        CheckModelAndSyntaxNodeToSpeculate(method);

        var result = TryGetSpeculativeSemanticModelForMethodBodyCore(
            (SyntaxTreeSemanticModel)this,
            position,
            method,
            out var speculativeSyntaxTreeModel
        );

        speculativeModel = speculativeSyntaxTreeModel;
        return result;
    }

    internal abstract bool TryGetSpeculativeSemanticModelForMethodBodyCore(
        SyntaxTreeSemanticModel parentModel,
        int position,
        BaseMethodDeclarationSyntax method,
        out PublicSemanticModel speculativeModel);

    internal bool TryGetSpeculativeSemanticModelForMethodBody(
        int position,
        AccessorDeclarationSyntax accessor,
        out SemanticModel speculativeModel) {
        CheckModelAndSyntaxNodeToSpeculate(accessor);

        var result = TryGetSpeculativeSemanticModelForMethodBodyCore(
            (SyntaxTreeSemanticModel)this,
            position,
            accessor,
            out var speculativeSyntaxTreeModel
        );

        speculativeModel = speculativeSyntaxTreeModel;
        return result;
    }

    internal abstract bool TryGetSpeculativeSemanticModelForMethodBodyCore(
        SyntaxTreeSemanticModel parentModel,
        int position,
        AccessorDeclarationSyntax accessor,
        out PublicSemanticModel speculativeModel);

    internal bool TryGetSpeculativeSemanticModel(
        int position,
        TypeSyntax type,
        out SemanticModel speculativeModel,
        SpeculativeBindingOption bindingOption = SpeculativeBindingOption.BindAsExpression) {
        CheckModelAndSyntaxNodeToSpeculate(type);

        var result = TryGetSpeculativeSemanticModelCore(
            (SyntaxTreeSemanticModel)this,
            position,
            type,
            bindingOption,
            out var speculativeSyntaxTreeModel
        );

        speculativeModel = speculativeSyntaxTreeModel;
        return result;
    }

    internal abstract bool TryGetSpeculativeSemanticModelCore(
        SyntaxTreeSemanticModel parentModel,
        int position,
        TypeSyntax type,
        SpeculativeBindingOption bindingOption,
        out PublicSemanticModel speculativeModel);

    internal bool TryGetSpeculativeSemanticModel(
        int position,
        StatementSyntax statement,
        out SemanticModel speculativeModel) {
        CheckModelAndSyntaxNodeToSpeculate(statement);

        var result = TryGetSpeculativeSemanticModelCore(
            (SyntaxTreeSemanticModel)this,
            position,
            statement,
            out var speculativeSyntaxTreeModel
        );

        speculativeModel = speculativeSyntaxTreeModel;
        return result;
    }

    internal abstract bool TryGetSpeculativeSemanticModelCore(
        SyntaxTreeSemanticModel parentModel,
        int position,
        StatementSyntax statement,
        out PublicSemanticModel speculativeModel);

    internal bool TryGetSpeculativeSemanticModel(
        int position,
        EqualsValueClauseSyntax initializer,
        out SemanticModel speculativeModel) {
        CheckModelAndSyntaxNodeToSpeculate(initializer);

        var result = TryGetSpeculativeSemanticModelCore(
            (SyntaxTreeSemanticModel)this,
            position,
            initializer,
            out var speculativeSyntaxTreeModel
        );

        speculativeModel = speculativeSyntaxTreeModel;
        return result;
    }

    internal abstract bool TryGetSpeculativeSemanticModelCore(
        SyntaxTreeSemanticModel parentModel,
        int position,
        EqualsValueClauseSyntax initializer,
        out PublicSemanticModel speculativeModel);

    internal bool TryGetSpeculativeSemanticModel(
        int position,
        ArrowExpressionClauseSyntax expressionBody,
        out SemanticModel speculativeModel) {
        CheckModelAndSyntaxNodeToSpeculate(expressionBody);

        var result = TryGetSpeculativeSemanticModelCore(
            (SyntaxTreeSemanticModel)this,
            position,
            expressionBody,
            out var speculativeSyntaxTreeModel
        );

        speculativeModel = speculativeSyntaxTreeModel;
        return result;
    }

    internal abstract bool TryGetSpeculativeSemanticModelCore(
        SyntaxTreeSemanticModel parentModel,
        int position,
        ArrowExpressionClauseSyntax expressionBody,
        out PublicSemanticModel speculativeModel);

    internal bool TryGetSpeculativeSemanticModel(
        int position,
        ConstructorInitializerSyntax constructorInitializer,
        out SemanticModel speculativeModel) {
        CheckModelAndSyntaxNodeToSpeculate(constructorInitializer);

        var result = TryGetSpeculativeSemanticModelCore(
            (SyntaxTreeSemanticModel)this,
            position,
            constructorInitializer,
            out var speculativeSyntaxTreeModel
        );

        speculativeModel = speculativeSyntaxTreeModel;
        return result;
    }

    internal abstract bool TryGetSpeculativeSemanticModelCore(
        SyntaxTreeSemanticModel parentModel,
        int position,
        ConstructorInitializerSyntax constructorInitializer,
        out PublicSemanticModel speculativeModel);

    internal bool TryGetSpeculativeSemanticModel(
        int position,
        AttributeSyntax attribute,
        out SemanticModel speculativeModel) {
        CheckModelAndSyntaxNodeToSpeculate(attribute);

        var binder = GetSpeculativeBinderForAttribute(position, attribute);

        if (binder is null) {
            speculativeModel = null;
            return false;
        }

        var attributeType = (NamedTypeSymbol)binder.BindType(
            attribute.name,
            BelteDiagnosticQueue.Discarded,
            out var aliasOpt
        ).type;

        speculativeModel = ((SyntaxTreeSemanticModel)this).CreateSpeculativeAttributeSemanticModel(
            position,
            attribute,
            binder,
            aliasOpt,
            attributeType
        );

        return true;
    }
    */

    internal abstract Conversion ClassifyConversion(
        ExpressionSyntax expression,
        ITypeSymbol destination,
        bool isExplicitInSource = false);

    internal Conversion ClassifyConversion(
        int position,
        ExpressionSyntax expression,
        ITypeSymbol destination,
        bool isExplicitInSource = false) {
        ArgumentNullException.ThrowIfNull(destination);

        var cdestination = destination as TypeSymbol;

        if (expression.kind == SyntaxKind.DeclarationExpression)
            return Conversion.None;

        if (isExplicitInSource)
            return ClassifyConversionForCast(position, expression, cdestination);

        position = CheckAndAdjustPosition(position);
        var binder = GetEnclosingBinder(position);

        if (binder is not null) {
            var bnode = binder.BindExpression(expression, BelteDiagnosticQueue.Discarded);

            if (bnode is not null && !cdestination.IsErrorType()) {
                return binder.conversions.ClassifyConversionFromExpression(
                    bnode,
                    cdestination,
                    isChecked: binder.checkOverflow
                );
            }
        }

        return Conversion.None;
    }

    internal abstract Conversion ClassifyConversionForCast(ExpressionSyntax expression, TypeSymbol destination);

    internal Conversion ClassifyConversionForCast(int position, ExpressionSyntax expression, TypeSymbol destination) {
        ArgumentNullException.ThrowIfNull(destination);

        position = CheckAndAdjustPosition(position);
        var binder = GetEnclosingBinder(position);

        if (binder is not null) {
            var bnode = binder.BindExpression(expression, BelteDiagnosticQueue.Discarded);

            if (bnode is not null && !destination.IsErrorType()) {
                return binder.conversions.ClassifyConversionFromExpression(
                    bnode,
                    destination,
                    isChecked: binder.checkOverflow
                );
            }
        }

        return Conversion.None;
    }

    internal abstract ISymbol GetDeclaredSymbol(
        MemberDeclarationSyntax declarationSyntax,
        CancellationToken cancellationToken = default);

    internal abstract IMethodSymbol GetDeclaredSymbol(
        LocalFunctionStatementSyntax declarationSyntax,
        CancellationToken cancellationToken = default);

    internal abstract IMethodSymbol GetDeclaredSymbol(
        CompilationUnitSyntax declarationSyntax,
        CancellationToken cancellationToken = default);

    internal abstract INamespaceSymbol GetDeclaredSymbol(
        NamespaceDeclarationSyntax declarationSyntax,
        CancellationToken cancellationToken = default);

    internal abstract INamespaceSymbol GetDeclaredSymbol(
        FileScopedNamespaceDeclarationSyntax declarationSyntax,
        CancellationToken cancellationToken = default);

    internal abstract INamedTypeSymbol GetDeclaredSymbol(
        TypeDeclarationSyntax declarationSyntax,
        CancellationToken cancellationToken = default);

    internal abstract IFieldSymbol GetDeclaredSymbol(
        EnumMemberDeclarationSyntax declarationSyntax,
        CancellationToken cancellationToken = default);

    internal abstract IMethodSymbol GetDeclaredSymbol(
        BaseMethodDeclarationSyntax declarationSyntax,
        CancellationToken cancellationToken = default);

    internal abstract ISymbol GetDeclaredSymbol(
        ArgumentSyntax declaratorSyntax,
        CancellationToken cancellationToken = default);

    internal abstract ISymbol GetDeclaredSymbol(
        VariableDeclarationSyntax declarationSyntax,
        CancellationToken cancellationToken = default);

    internal abstract ISymbol GetDeclaredSymbol(
        SyntaxToken declarationSyntax,
        CancellationToken cancellationToken = default);

    internal abstract ILabelSymbol GetDeclaredSymbol(
        SwitchLabelSyntax declarationSyntax,
        CancellationToken cancellationToken = default);

    internal abstract IAliasSymbol GetDeclaredSymbol(
        UsingDirectiveSyntax declarationSyntax,
        CancellationToken cancellationToken = default);

    internal abstract IParameterSymbol GetDeclaredSymbol(
        ParameterSyntax declarationSyntax,
        CancellationToken cancellationToken = default);

    internal abstract ImmutableArray<ISymbol> GetDeclaredSymbols(
        FieldDeclarationSyntax declarationSyntax,
        CancellationToken cancellationToken = default);

    private protected ParameterSymbol GetParameterSymbol(
        ImmutableArray<ParameterSymbol> parameters,
        ParameterSyntax parameter,
        CancellationToken cancellationToken = default) {
        foreach (var symbol in parameters) {
            cancellationToken.ThrowIfCancellationRequested();

            foreach (var location in symbol.locations) {
                cancellationToken.ThrowIfCancellationRequested();

                if (location.tree == syntaxTree && parameter.span.Contains(location.span))
                    return symbol;
            }
        }

        return null;
    }

    internal abstract ITemplateParameterSymbol GetDeclaredSymbolT(
        ParameterSyntax templateParameter,
        CancellationToken cancellationToken = default);

    internal BinderFlags GetSemanticModelBinderFlags() {
        return ignoresAccessibility
            ? BinderFlags.SemanticModel | BinderFlags.IgnoreAccessibility
            : BinderFlags.SemanticModel;
    }

    internal IDataContainerSymbol GetDeclaredSymbol(ForEachStatementSyntax forEachStatement) {
        var enclosingBinder = GetEnclosingBinder(GetAdjustedNodePosition(forEachStatement));

        if (enclosingBinder is null)
            return null;

        var foreachBinder = enclosingBinder.GetBinder(forEachStatement);

        if (foreachBinder is null)
            return null;

        var local = foreachBinder.GetDeclaredLocalsForScope(forEachStatement).FirstOrDefault();

        return local is SourceDataContainerSymbol { declarationKind: DataContainerDeclarationKind.ForEachLocal }
            sourceLocal
                ? GetAdjustedLocalSymbol(sourceLocal)
                : local;
    }

    internal abstract DataContainerSymbol GetAdjustedLocalSymbol(SourceDataContainerSymbol originalSymbol);

    internal IDataContainerSymbol GetDeclaredSymbol(CatchClauseDeclarationSyntax catchDeclaration) {
        var catchClause = catchDeclaration.parent;
        Debug.Assert(catchClause.kind == SyntaxKind.CatchClause);

        var enclosingBinder = GetEnclosingBinder(GetAdjustedNodePosition(catchClause));

        if (enclosingBinder is null)
            return null;

        var catchBinder = enclosingBinder.GetBinder(catchClause);

        if (catchBinder is null)
            return null;

        catchBinder = enclosingBinder.GetBinder(catchClause);
        var local = catchBinder.GetDeclaredLocalsForScope(catchClause).FirstOrDefault();

        return (local is not null && local.declarationKind == DataContainerDeclarationKind.CatchVariable)
            ? local
            : null;
    }

    private OneOrMany<Symbol> GetSemanticSymbols(
        BoundExpression boundNode,
        BoundNode boundNodeForSyntacticParent,
        Binder binderOpt,
        SymbolInfoOptions options,
        out LookupResultKind resultKind,
        out ImmutableArray<Symbol> memberGroup) {
        memberGroup = [];
        var symbols = OneOrMany<Symbol>.Empty;
        resultKind = LookupResultKind.Viable;

        switch (boundNode.kind) {
            case BoundKind.MethodGroup:
                symbols = GetMethodGroupSemanticSymbols(
                    (BoundMethodGroup)boundNode,
                    boundNodeForSyntacticParent,
                    binderOpt,
                    out resultKind,
                    out memberGroup
                );

                break;
            case BoundKind.PropertyGroup:
                symbols = GetPropertyGroupSemanticSymbols(
                    (BoundPropertyGroup)boundNode,
                    boundNodeForSyntacticParent,
                    binderOpt,
                    out resultKind,
                    out memberGroup
                );

                break;
            case BoundKind.ErrorExpression: {
                    var expr = (BoundErrorExpression)boundNode;
                    resultKind = expr.resultKind;

                    if (expr.syntax.kind is SyntaxKind.ObjectCreationExpression) {
                        if (resultKind == LookupResultKind.NotCreatable) {
                            return OneOrMany.Create(expr.symbols);
                        }

                        memberGroup = expr.symbols;
                    }

                    return OneOrMany.Create(expr.symbols);
                }
            case BoundKind.TypeExpression: {
                    var boundType = (BoundTypeExpression)boundNode;

                    if (boundNodeForSyntacticParent is not null &&
                       boundNodeForSyntacticParent.syntax.kind == SyntaxKind.ObjectCreationExpression &&
                       ((ObjectCreationExpressionSyntax)boundNodeForSyntacticParent.syntax).type == boundType.syntax &&
                       boundNodeForSyntacticParent.kind == BoundKind.ErrorExpression &&
                       ((BoundErrorExpression)boundNodeForSyntacticParent).resultKind == LookupResultKind.NotCreatable) {
                        resultKind = LookupResultKind.NotCreatable;
                    }

                    var typeSymbol = boundType.alias ?? (Symbol)boundType.type;

                    if (typeSymbol.originalDefinition is ErrorTypeSymbol originalErrorType) {
                        resultKind = originalErrorType.resultKind;
                        symbols = OneOrMany.Create(originalErrorType.candidateSymbols);
                    } else {
                        symbols = OneOrMany.Create(typeSymbol);
                    }
                }

                break;
            case BoundKind.CallExpression: {
                    var call = (BoundCallExpression)boundNode;

                    if (call.method is not null) {
                        symbols = CreateReducedExtensionMethodIfPossible(call);
                        resultKind = call.resultKind;
                    }
                }

                break;
            case BoundKind.FunctionPointerCallExpression: {
                    var invocation = (BoundFunctionPointerCallExpression)boundNode;
                    symbols = OneOrMany.Create<Symbol>(invocation.functionPointer);
                    resultKind = invocation.resultKind;
                    break;
                }
            case BoundKind.UnconvertedAddressOfOperator: {
                    symbols = GetMethodGroupSemanticSymbols(
                        ((BoundUnconvertedAddressOfOperator)boundNode).operand,
                        boundNodeForSyntacticParent,
                        binderOpt,
                        out resultKind,
                        methodGroup: out _
                    );

                    break;
                }
            case BoundKind.IndexerAccessExpression: {
                    var indexerAccess = (BoundIndexerAccessExpression)boundNode;
                    Debug.Assert(indexerAccess.index is not null);

                    resultKind = indexerAccess.resultKind;

                    symbols = OneOrMany.Create<Symbol>(indexerAccess.method);
                }

                break;
            case BoundKind.CastExpression:
                var conversion = (BoundCastExpression)boundNode;

                if (conversion.conversion.kind.IsUserDefinedConversion())
                    // TODO Need to update all uses of GetSymbolsAndResultKind to use a bound nodes stored original candidate set
                    // we currently don't store the candidate set
                    GetSymbolsAndResultKind(conversion, conversion.conversion.method, [conversion.conversion.method], out symbols, out resultKind);
                else
                    goto default;

                break;
            case BoundKind.BinaryOperator:
                GetSymbolsAndResultKind((BoundBinaryOperator)boundNode, ref resultKind, ref symbols);
                break;
            case BoundKind.UnaryOperator:
                GetSymbolsAndResultKind((BoundUnaryOperator)boundNode, ref resultKind, ref symbols);
                break;
            case BoundKind.CompoundAssignmentOperator:
                GetSymbolsAndResultKind((BoundCompoundAssignmentOperator)boundNode, ref resultKind, ref symbols);
                break;
            case BoundKind.IncrementOperator:
                GetSymbolsAndResultKind((BoundIncrementOperator)boundNode, ref resultKind, ref symbols);
                break;
            case BoundKind.ConditionalOperator:
                var conditional = (BoundConditionalOperator)boundNode;
                Debug.Assert(conditional.expressionSymbol is null);
                goto default;
            case BoundKind.Attribute: {
                    Debug.Assert(boundNodeForSyntacticParent is null);
                    var attribute = (BoundAttribute)boundNode;
                    resultKind = attribute.resultKind;

                    var namedType = (NamedTypeSymbol)attribute.type;

                    if (namedType.IsErrorType()) {
                        Debug.Assert(resultKind != LookupResultKind.Viable);
                        var errorType = (ErrorTypeSymbol)namedType;
                        var candidateSymbols = errorType.candidateSymbols;

                        if (candidateSymbols.Length == 1 && candidateSymbols[0] is NamedTypeSymbol symbol) {
                            namedType = symbol;
                        } else {
                            symbols = OneOrMany.Create(candidateSymbols);
                            break;
                        }
                    }

                    AdjustSymbolsForObjectCreation(
                        attribute,
                        namedType,
                        attribute.constructor,
                        binderOpt,
                        ref resultKind,
                        ref symbols,
                        ref memberGroup
                    );
                }

                break;
            case BoundKind.ObjectCreationExpression:
                var boundObjectCreation = (BoundObjectCreationExpression)boundNode;

                if (boundObjectCreation.constructor is not null) {
                    symbols = OneOrMany.Create<Symbol>(boundObjectCreation.constructor);
                }

                memberGroup = [boundObjectCreation.constructor];
                break;
            case BoundKind.ThisExpression:
            case BoundKind.BaseExpression: {
                    var binder = binderOpt ?? GetEnclosingBinder(GetAdjustedNodePosition(boundNode.syntax));
                    var containingType = binder.containingType;
                    var containingMember = binder.containingMember;

                    var thisParam = GetThisParameter(boundNode.type, containingType, containingMember, out resultKind);
                    symbols = thisParam is not null ? OneOrMany.Create<Symbol>(thisParam) : OneOrMany<Symbol>.Empty;
                }

                break;
            default: {
                    if (boundNode.expressionSymbol is Symbol symbol) {
                        symbols = OneOrMany.Create(symbol);
                        resultKind = boundNode.resultKind;
                    }
                }

                break;
        }

        if (boundNodeForSyntacticParent is not null && (options & SymbolInfoOptions.PreferConstructorsToType) != 0) {
            AdjustSymbolsForObjectCreation(
                boundNode,
                boundNodeForSyntacticParent,
                binderOpt,
                ref resultKind,
                ref symbols,
                ref memberGroup
            );
        }

        return symbols;
    }

    private static ParameterSymbol GetThisParameter(
        TypeSymbol typeOfThis,
        NamedTypeSymbol containingType,
        Symbol containingMember,
        out LookupResultKind resultKind) {
        if (containingMember is null || containingType is null) {
            resultKind = LookupResultKind.NotReferencable;
            return new ThisParameterSymbol(containingMember as MethodSymbol, typeOfThis);
        }

        ParameterSymbol thisParam;

        switch (containingMember.kind) {
            case SymbolKind.Method:
            case SymbolKind.Field:
            case SymbolKind.Property:
                if (containingMember.isStatic) {
                    resultKind = LookupResultKind.StaticInstanceMismatch;
                    thisParam = new ThisParameterSymbol(containingMember as MethodSymbol, containingType);
                } else {
                    if ((object)typeOfThis == ErrorTypeSymbol.UnknownResultType) {
                        thisParam = new ThisParameterSymbol(containingMember as MethodSymbol, containingType);
                        resultKind = LookupResultKind.NotReferencable;
                    } else {
                        switch (containingMember.kind) {
                            case SymbolKind.Method:
                                resultKind = LookupResultKind.Viable;
                                thisParam = containingMember.EnclosingThisSymbol();
                                break;
                            case SymbolKind.Field:
                            case SymbolKind.Property:
                                resultKind = LookupResultKind.NotReferencable;
                                thisParam = containingMember.EnclosingThisSymbol()
                                    ?? new ThisParameterSymbol(null, containingType);

                                break;
                            default:
                                throw ExceptionUtilities.UnexpectedValue(containingMember.kind);
                        }
                    }
                }

                break;
            default:
                thisParam = new ThisParameterSymbol(containingMember as MethodSymbol, typeOfThis);
                resultKind = LookupResultKind.NotReferencable;
                break;
        }

        return thisParam;
    }

    private static void GetSymbolsAndResultKind(
        BoundUnaryOperator unaryOperator,
        ref LookupResultKind resultKind,
        ref OneOrMany<Symbol> symbols) {
        var operandType = unaryOperator.operatorKind.OperandTypes();

        if (operandType == 0 ||
            operandType == UnaryOperatorKind.UserDefined ||
            unaryOperator.resultKind != LookupResultKind.Viable) {
            GetSymbolsAndResultKind(
                unaryOperator,
                unaryOperator.method,
                [unaryOperator.method],
                out symbols,
                out resultKind
            );
        } else {
            Debug.Assert(unaryOperator.method is null);
            var op = unaryOperator.operatorKind.Operator();

            symbols = OneOrMany.Create<Symbol>(
                new SynthesizedIntrinsicOperatorSymbol(
                    unaryOperator.operand.type.StrippedType(),
                    OperatorFacts.GetUnaryOperatorNameFromKind(
                        op
                    // isChecked: unaryOperator.operatorKind.IsChecked()
                    ),
                    unaryOperator.type.StrippedType()
                )
            );

            resultKind = unaryOperator.resultKind;
        }
    }

    private static void GetSymbolsAndResultKind(
        BoundIncrementOperator increment,
        ref LookupResultKind resultKind,
        ref OneOrMany<Symbol> symbols) {
        var operandType = increment.operatorKind.OperandTypes();

        if (operandType == 0 ||
            operandType == UnaryOperatorKind.UserDefined ||
            increment.resultKind != LookupResultKind.Viable) {
            GetSymbolsAndResultKind(increment, increment.method, [increment.method], out symbols, out resultKind);
        } else {
            Debug.Assert(increment.method is null);
            var op = increment.operatorKind.Operator();
            var opType = increment.operand.type.StrippedType();

            symbols = OneOrMany.Create<Symbol>(
                new SynthesizedIntrinsicOperatorSymbol(
                    opType,
                    OperatorFacts.GetUnaryOperatorNameFromKind(op/*, isChecked: increment.operatorKind.IsChecked()*/),
                    opType
                )
            );

            resultKind = increment.resultKind;
        }
    }

    private static void GetSymbolsAndResultKind(
        BoundBinaryOperator binaryOperator,
        ref LookupResultKind resultKind,
        ref OneOrMany<Symbol> symbols) {
        var operandType = binaryOperator.operatorKind.OperandTypes();
        var op = binaryOperator.operatorKind.Operator();

        if (operandType == 0 ||
            operandType == BinaryOperatorKind.UserDefined ||
            binaryOperator.resultKind != LookupResultKind.Viable ||
            binaryOperator.operatorKind.IsConditional()) {
            GetSymbolsAndResultKind(
                binaryOperator,
                binaryOperator.method,
                [binaryOperator.method],
                out symbols,
                out resultKind
            );
        } else {
            Debug.Assert(binaryOperator.method is null);

            if ((op == BinaryOperatorKind.Equal || op == BinaryOperatorKind.NotEqual) &&
                ((binaryOperator.left.IsLiteralNull() && binaryOperator.right.type.IsNullableType()) ||
                 (binaryOperator.right.IsLiteralNull() && binaryOperator.left.type.IsNullableType())) &&
                binaryOperator.type.specialType == SpecialType.Bool) {
                var objectType = binaryOperator.type.containingAssembly.GetSpecialType(SpecialType.Object);

                symbols = OneOrMany.Create<Symbol>(
                    new SynthesizedIntrinsicOperatorSymbol(
                        objectType,
                        OperatorFacts.GetBinaryOperatorNameFromKind(
                            op
                        // isChecked: binaryOperator.operatorKind.IsChecked()
                        ),
                        objectType,
                        binaryOperator.type
                    )
                );
            } else {
                symbols = OneOrMany.Create(GetIntrinsicOperatorSymbol(
                    op,
                    binaryOperator.left.type,
                    binaryOperator.right.type,
                    binaryOperator.type,
                    binaryOperator.operatorKind.IsChecked())
                );
            }

            resultKind = binaryOperator.resultKind;
        }
    }

    private static Symbol GetIntrinsicOperatorSymbol(
        BinaryOperatorKind op,
        TypeSymbol leftType,
        TypeSymbol rightType,
        TypeSymbol returnType,
        bool isChecked) {
        leftType = leftType.StrippedType();
        rightType = rightType.StrippedType();
        returnType = returnType.StrippedType();

        return new SynthesizedIntrinsicOperatorSymbol(
            leftType,
            OperatorFacts.GetBinaryOperatorNameFromKind(op/*, isChecked*/),
            rightType,
            returnType
        );
    }

    private static void GetSymbolsAndResultKind(
        BoundCompoundAssignmentOperator compoundAssignment,
        ref LookupResultKind resultKind,
        ref OneOrMany<Symbol> symbols) {
        var operandType = compoundAssignment.op.kind.OperandTypes();
        var op = compoundAssignment.op.kind.Operator();

        if (operandType == 0 ||
            operandType == BinaryOperatorKind.UserDefined ||
            compoundAssignment.resultKind != LookupResultKind.Viable) {
            GetSymbolsAndResultKind(
                compoundAssignment,
                compoundAssignment.op.method,
                [compoundAssignment.op.method],
                out symbols,
                out resultKind
            );
        } else {
            Debug.Assert(compoundAssignment.op.method is null);

            symbols = OneOrMany.Create(
                GetIntrinsicOperatorSymbol(
                    op,
                    compoundAssignment.op.leftType,
                    compoundAssignment.op.rightType,
                    compoundAssignment.op.returnType,
                    compoundAssignment.op.kind.IsChecked()
                )
            );

            resultKind = compoundAssignment.resultKind;
        }
    }

    private static void GetSymbolsAndResultKind(
        BoundExpression node,
        Symbol symbolOpt,
        ImmutableArray<MethodSymbol> originalCandidates,
        out OneOrMany<Symbol> symbols,
        out LookupResultKind resultKind) {
        if (symbolOpt is not null) {
            symbols = OneOrMany.Create(symbolOpt);
            resultKind = node.resultKind;
        } else if (!originalCandidates.IsDefault) {
            symbols = StaticCast<Symbol>.From(OneOrMany.Create(originalCandidates));
            resultKind = node.resultKind;
        } else {
            symbols = OneOrMany<Symbol>.Empty;
            resultKind = LookupResultKind.Empty;
        }
    }

    private void AdjustSymbolsForObjectCreation(
        BoundExpression boundNode,
        BoundNode boundNodeForSyntacticParent,
        Binder binderOpt,
        ref LookupResultKind resultKind,
        ref OneOrMany<Symbol> symbols,
        ref ImmutableArray<Symbol> memberGroup) {
        NamedTypeSymbol typeSymbol = null;
        MethodSymbol constructor = null;

        var parentSyntax = boundNodeForSyntacticParent.syntax;

        if (parentSyntax is not null &&
            parentSyntax == boundNode.syntax.parent &&
            parentSyntax.kind == SyntaxKind.Attribute && ((AttributeSyntax)parentSyntax).name == boundNode.syntax) {
            var unwrappedSymbols = UnwrapAliases(symbols);

            switch (boundNodeForSyntacticParent.kind) {
                case BoundKind.Attribute:
                    var boundAttribute = (BoundAttribute)boundNodeForSyntacticParent;

                    if (unwrappedSymbols.Count == 1 && unwrappedSymbols[0].kind == SymbolKind.NamedType) {
                        Debug.Assert(resultKind != LookupResultKind.Viable ||
                            TypeSymbol.Equals((TypeSymbol)unwrappedSymbols[0], boundAttribute.type.GetNonErrorGuess(), TypeCompareKind.ConsiderEverything));

                        typeSymbol = (NamedTypeSymbol)unwrappedSymbols[0];
                        constructor = boundAttribute.constructor;
                        resultKind = resultKind.WorseResultKind(boundAttribute.resultKind);
                    }

                    break;
                case BoundKind.ErrorExpression:
                    var boundBadExpression = (BoundErrorExpression)boundNodeForSyntacticParent;

                    if (unwrappedSymbols.Count == 1) {
                        resultKind = resultKind.WorseResultKind(boundBadExpression.resultKind);
                        typeSymbol = unwrappedSymbols[0] as NamedTypeSymbol;
                    }

                    break;
                default:
                    throw ExceptionUtilities.UnexpectedValue(boundNodeForSyntacticParent.kind);
            }

            AdjustSymbolsForObjectCreation(boundNode, typeSymbol, constructor, binderOpt, ref resultKind, ref symbols, ref memberGroup);
        }
    }

    private void AdjustSymbolsForObjectCreation(
        BoundNode lowestBoundNode,
        NamedTypeSymbol typeSymbolOpt,
        MethodSymbol constructorOpt,
        Binder binderOpt,
        ref LookupResultKind resultKind,
        ref OneOrMany<Symbol> symbols,
        ref ImmutableArray<Symbol> memberGroup) {
        Debug.Assert(lowestBoundNode is not null);
        Debug.Assert(binderOpt is not null || IsInTree(lowestBoundNode.syntax));

        if (typeSymbolOpt is not null) {
            Debug.Assert(lowestBoundNode.syntax is not null);

            var binder = binderOpt ?? GetEnclosingBinder(GetAdjustedNodePosition(lowestBoundNode.syntax));
            ImmutableArray<MethodSymbol> candidateConstructors;

            if (binder is not null) {
                var instanceConstructors = typeSymbolOpt.instanceConstructors;

                candidateConstructors = binder.FilterInaccessibleConstructors(
                    instanceConstructors,
                    allowProtectedConstructorsOfBaseType: false
                );

                if (constructorOpt is null
                        ? !candidateConstructors.Any()
                        : !candidateConstructors.Contains(constructorOpt)) {
                    Debug.Assert(resultKind != LookupResultKind.Viable);
                    candidateConstructors = instanceConstructors;
                }
            } else {
                candidateConstructors = [];
            }

            if (constructorOpt is not null) {
                Debug.Assert(candidateConstructors.Contains(constructorOpt));
                symbols = OneOrMany.Create<Symbol>(constructorOpt);
            } else if (candidateConstructors.Length > 0) {
                symbols = StaticCast<Symbol>.From(OneOrMany.Create(candidateConstructors));
                Debug.Assert(resultKind != LookupResultKind.Viable);
                resultKind = resultKind.WorseResultKind(LookupResultKind.OverloadResolutionFailure);
            }

            memberGroup = candidateConstructors.Cast<MethodSymbol, Symbol>();
        }
    }

    private static ImmutableArray<MethodSymbol> FilterOverriddenOrHiddenMethods(ImmutableArray<MethodSymbol> methods) {
        if (methods.Length <= 1)
            return methods;

        var hiddenSymbols = new HashSet<Symbol>();

        foreach (var method in methods) {
            var overriddenOrHiddenMembers = method.overriddenOrHiddenMembers;

            foreach (var overridden in overriddenOrHiddenMembers.overriddenMembers)
                hiddenSymbols.Add(overridden);

            foreach (var hidden in overriddenOrHiddenMembers.hiddenMembers)
                hiddenSymbols.Add(hidden);
        }

        return methods.WhereAsArray((m, hiddenSymbols) => !hiddenSymbols.Contains(m), hiddenSymbols);
    }

    private OneOrMany<Symbol> GetMethodGroupSemanticSymbols(
        BoundMethodGroup boundNode,
        BoundNode boundNodeForSyntacticParent,
        Binder binderOpt,
        out LookupResultKind resultKind,
        out ImmutableArray<Symbol> methodGroup) {
        Debug.Assert(binderOpt is not null || IsInTree(boundNode.syntax));

        var symbols = OneOrMany<Symbol>.Empty;

        resultKind = boundNode.resultKind;

        if (resultKind == LookupResultKind.Empty)
            resultKind = LookupResultKind.Viable;

        var binder = binderOpt ?? GetEnclosingBinder(GetAdjustedNodePosition(boundNode.syntax));
        methodGroup = GetReducedAndFilteredMethodGroupSymbols(binder, boundNode).Cast<MethodSymbol, Symbol>();

        if (boundNodeForSyntacticParent is not null) {
            switch (boundNodeForSyntacticParent.kind) {
                case BoundKind.CallExpression:
                    var call = (BoundCallExpression)boundNodeForSyntacticParent;

                    if (call.syntax is CallExpressionSyntax invocation &&
                        invocation.expression.SkipParens() == ((ExpressionSyntax)boundNode.syntax).SkipParens() &&
                        call.method is not null) {
                        symbols = CreateReducedExtensionMethodIfPossible(call);
                        resultKind = LookupResultKind.Viable;
                    }

                    break;
                case BoundKind.CastExpression:
                    var conversion = (BoundCastExpression)boundNodeForSyntacticParent;

                    var method = conversion.conversion.method;

                    if (method is not null) {
                        Debug.Assert(conversion.conversion.kind == ConversionKind.MethodGroup);
                        symbols = OneOrMany.Create((Symbol)method);
                        resultKind = conversion.resultKind;
                    } else {
                        goto default;
                    }

                    break;
                case BoundKind.ErrorExpression:
                    var myMethodGroup = methodGroup;

                    symbols = OneOrMany.Create(
                        ((BoundErrorExpression)boundNodeForSyntacticParent).symbols
                            .WhereAsArray((sym, myMethodGroup) => myMethodGroup.Contains(sym), myMethodGroup)
                    );

                    if (symbols.Any())
                        resultKind = ((BoundErrorExpression)boundNodeForSyntacticParent).resultKind;

                    break;
                default:
                    symbols = OneOrMany.Create(methodGroup);

                    if (symbols.Count > 0)
                        resultKind = resultKind.WorseResultKind(LookupResultKind.OverloadResolutionFailure);

                    break;
            }
        } else if (methodGroup.Length == 1 && !boundNode.hasAnyErrors) {
            symbols = OneOrMany.Create(methodGroup);

            if (symbols.Count > 0)
                resultKind = resultKind.WorseResultKind(LookupResultKind.OverloadResolutionFailure);
        }

        if (!symbols.Any()) {
            symbols = OneOrMany.Create(methodGroup);

            if (resultKind > LookupResultKind.OverloadResolutionFailure)
                resultKind = LookupResultKind.OverloadResolutionFailure;
        }

        return symbols;
    }

    private OneOrMany<Symbol> GetPropertyGroupSemanticSymbols(
        BoundPropertyGroup boundNode,
        BoundNode boundNodeForSyntacticParent,
        Binder binderOpt,
        out LookupResultKind resultKind,
        out ImmutableArray<Symbol> propertyGroup) {
        Debug.Assert(binderOpt != null || IsInTree(boundNode.syntax));

        var symbols = OneOrMany<Symbol>.Empty;

        resultKind = boundNode.resultKind;

        if (resultKind == LookupResultKind.Empty)
            resultKind = LookupResultKind.Viable;

        propertyGroup = boundNode.properties.Cast<PropertySymbol, Symbol>();

        if (boundNodeForSyntacticParent is not null) {
            switch (boundNodeForSyntacticParent.kind) {
                case BoundKind.IndexerAccessExpression:
                    var indexer = (BoundIndexerAccessExpression)boundNodeForSyntacticParent;

                    if (indexer.syntax is IndexExpressionSyntax elementAccess &&
                        elementAccess.expression == boundNode.syntax && indexer.method is not null) {
                        symbols = OneOrMany.Create<Symbol>(indexer.method);
                        resultKind = LookupResultKind.Viable;
                    }

                    break;
                case BoundKind.ErrorExpression:
                    var myPropertyGroup = propertyGroup;

                    symbols = OneOrMany.Create(
                        ((BoundErrorExpression)boundNodeForSyntacticParent).symbols
                            .WhereAsArray((sym, myPropertyGroup) => myPropertyGroup.Contains(sym), myPropertyGroup)
                    );

                    if (symbols.Any())
                        resultKind = ((BoundErrorExpression)boundNodeForSyntacticParent).resultKind;

                    break;
            }
        } else if (propertyGroup.Length == 1 && !boundNode.hasAnyErrors) {
            symbols = OneOrMany.Create(propertyGroup);
        }

        if (!symbols.Any()) {
            symbols = OneOrMany.Create(propertyGroup);

            if (resultKind > LookupResultKind.OverloadResolutionFailure)
                resultKind = LookupResultKind.OverloadResolutionFailure;
        }

        return symbols;
    }

    private SymbolInfo GetNamedArgumentSymbolInfo(
        IdentifierNameSyntax identifierNameSyntax,
        CancellationToken cancellationToken) {
        Debug.Assert(SyntaxFacts.IsNamedArgumentName(identifierNameSyntax));

        var argumentName = identifierNameSyntax.identifier.valueText;

        if (argumentName.Length == 0)
            return SymbolInfo.None;

        var parent3 = identifierNameSyntax.parent.parent.parent;

        if (parent3.kind == SyntaxKind.TupleExpression) {
            var tupleArgument = (ArgumentSyntax)identifierNameSyntax.parent.parent;
            var tupleElement = GetDeclaredSymbol(tupleArgument, cancellationToken);
            return tupleElement is null ? SymbolInfo.None : new SymbolInfo(tupleElement);
        }

        var containingInvocation = parent3.parent;
        var containingInvocationInfo = GetSymbolInfoWorker(
            containingInvocation,
            SymbolInfoOptions.PreferConstructorsToType | SymbolInfoOptions.ResolveAliases,
            cancellationToken
        );

        if (containingInvocationInfo.symbol is not null) {
            var param = FindNamedParameter(((Symbol)containingInvocationInfo.symbol).GetParameters(), argumentName);
            return param is null ? SymbolInfo.None : new SymbolInfo(param);
        } else {
            var symbols = ArrayBuilder<ISymbol>.GetInstance();

            foreach (var invocationSym in containingInvocationInfo.candidateSymbols) {
                switch (invocationSym.kind) {
                    case SymbolKind.Method:
                    case SymbolKind.Property:
                        break;
                    default:
                        continue;
                }

                var param = FindNamedParameter(((Symbol)invocationSym).GetParameters(), argumentName);

                if (param is not null)
                    symbols.Add(param);
            }

            if (symbols.Count == 0) {
                symbols.Free();
                return SymbolInfo.None;
            } else {
                return new SymbolInfo(symbols.ToImmutableAndFree(), containingInvocationInfo.candidateReason);
            }
        }
    }

    private static ParameterSymbol FindNamedParameter(ImmutableArray<ParameterSymbol> parameters, string argumentName) {
        foreach (var param in parameters) {
            if (param.name == argumentName)
                return param;
        }

        return null;
    }

    internal static ImmutableArray<MethodSymbol> GetReducedAndFilteredMethodGroupSymbols(
        Binder binder,
        BoundMethodGroup node) {
        var methods = ArrayBuilder<MethodSymbol>.GetInstance();
        var filteredMethods = ArrayBuilder<MethodSymbol>.GetInstance();
        var resultKind = LookupResultKind.Empty;
        var templateArguments = node.templateArguments;

        if (node.methods.Any()) {
            var nonHiddenMethods = FilterOverriddenOrHiddenMethods(node.methods);
            Debug.Assert(nonHiddenMethods.Any());

            foreach (var method in nonHiddenMethods) {
                MergeReducedAndFilteredMethodGroupSymbol(
                    methods,
                    filteredMethods,
                    new SingleLookupResult(node.resultKind, method, node.lookupError),
                    templateArguments,
                    null,
                    ref resultKind,
                    binder.compilation
                );
            }
        } else {
            var otherSymbol = node.lookupSymbol;

            if ((otherSymbol is not null) && (otherSymbol.kind == SymbolKind.Method)) {
                MergeReducedAndFilteredMethodGroupSymbol(
                    methods,
                    filteredMethods,
                    new SingleLookupResult(node.resultKind, otherSymbol, node.lookupError),
                    templateArguments,
                    null,
                    ref resultKind,
                    binder.compilation
                );
            }
        }

        var receiver = node.receiver;
        var name = node.name;

        methods.Free();
        return filteredMethods.ToImmutableAndFree();
    }

    private static bool AddReducedAndFilteredMethodGroupSymbol(
        ArrayBuilder<MethodSymbol> methods,
        ArrayBuilder<MethodSymbol> filteredMethods,
        MethodSymbol method,
        ImmutableArray<TypeOrConstant> templateArguments,
        TypeSymbol receiverType,
        Compilation compilation) {
        MethodSymbol constructedMethod;
        if (!templateArguments.IsDefaultOrEmpty && method.arity == templateArguments.Length) {
            constructedMethod = method.Construct(templateArguments);
            Debug.Assert(constructedMethod is not null);
        } else {
            constructedMethod = method;
        }

        if (receiverType is not null) {
            // TODO extension methods
            // constructedMethod = constructedMethod.ReduceExtensionMethod(receiverType, compilation);

            if (constructedMethod is null) {
                return false;
            }
        }

        if (filteredMethods.Contains(constructedMethod))
            return false;

        methods.Add(method);
        filteredMethods.Add(constructedMethod);
        return true;
    }

    private static void MergeReducedAndFilteredMethodGroupSymbol(
        ArrayBuilder<MethodSymbol> methods,
        ArrayBuilder<MethodSymbol> filteredMethods,
        SingleLookupResult singleResult,
        ImmutableArray<TypeOrConstant> templateArguments,
        TypeSymbol receiverType,
        ref LookupResultKind resultKind,
        Compilation compilation) {
        if (singleResult.symbol is null)
            return;

        Debug.Assert(singleResult.symbol.kind == SymbolKind.Method);

        var singleKind = singleResult.kind;

        if (resultKind > singleKind) {
            return;
        } else if (resultKind < singleKind) {
            methods.Clear();
            filteredMethods.Clear();
            resultKind = LookupResultKind.Empty;
        }

        var method = (MethodSymbol)singleResult.symbol;

        if (AddReducedAndFilteredMethodGroupSymbol(
                methods,
                filteredMethods,
                method,
                templateArguments,
                receiverType,
                compilation)) {
            Debug.Assert(methods.Count > 0);

            if (resultKind < singleKind)
                resultKind = singleKind;
        }

        Debug.Assert(methods.Count == 0 == (resultKind == LookupResultKind.Empty));
        Debug.Assert(methods.Count == filteredMethods.Count);
    }

    private static OneOrMany<MethodSymbol> CreateReducedExtensionMethodsFromOriginalsIfNecessary(
        BoundCallExpression call,
        Compilation compilation) {
        // TODO
        // var methods = call.originalMethodsOpt;
        // TypeSymbol extensionThisType = null;
        // Debug.Assert(!methods.IsDefault);

        // if (call.InvokedAsExtensionMethod) {
        //     if (call.ReceiverOpt is not null) {
        //         extensionThisType = call.ReceiverOpt.Type;
        //     } else {
        //         extensionThisType = call.Arguments[0].Type;
        //     }

        //     Debug.Assert((object)extensionThisType != null);
        // }

        var methodBuilder = ArrayBuilder<MethodSymbol>.GetInstance();
        var filteredMethodBuilder = ArrayBuilder<MethodSymbol>.GetInstance();

        // foreach (var method in FilterOverriddenOrHiddenMethods(methods)) {
        //     AddReducedAndFilteredMethodGroupSymbol(
        //         methodBuilder,
        //         filteredMethodBuilder,
        //         method,
        //         default,
        //         extensionThisType,
        //         compilation
        //     );
        // }

        methodBuilder.Free();
        return filteredMethodBuilder.ToOneOrManyAndFree();
    }

    private OneOrMany<Symbol> CreateReducedExtensionMethodIfPossible(BoundCallExpression call) {
        var method = call.method;
        Debug.Assert(method is not null);
        return OneOrMany.Create<Symbol>(method);
    }

    internal ISymbol GetEnclosingSymbol(int position) {
        position = CheckAndAdjustPosition(position);
        var binder = GetEnclosingBinder(position);
        return binder?.containingMember;
    }

    private SymbolInfo GetSymbolInfoFromNode(SyntaxNode node, CancellationToken cancellationToken) {
        switch (node) {
            case null:
                throw new ArgumentNullException(nameof(node));
            case ExpressionSyntax expression:
                return GetSymbolInfo(expression, cancellationToken);
            case ConstructorInitializerSyntax initializer:
                return GetSymbolInfo(initializer, cancellationToken);
            case AttributeSyntax attribute:
                return GetSymbolInfo(attribute, cancellationToken);
        }

        return SymbolInfo.None;
    }

    private TypeInfo GetTypeInfoFromNode(SyntaxNode node, CancellationToken cancellationToken) {
        switch (node) {
            case null:
                throw new ArgumentNullException(nameof(node));
            case ExpressionSyntax expression:
                return GetTypeInfo(expression, cancellationToken);
            case ConstructorInitializerSyntax initializer:
                return GetTypeInfo(initializer, cancellationToken);
            case AttributeSyntax attribute:
                return GetTypeInfo(attribute, cancellationToken);
        }

        return BelteTypeInfo.None;
    }

    private ImmutableArray<ISymbol> GetMemberGroupFromNode(SyntaxNode node, CancellationToken cancellationToken) {
        switch (node) {
            case null:
                throw new ArgumentNullException(nameof(node));
            case ExpressionSyntax expression:
                return GetMemberGroup(expression, cancellationToken);
            case ConstructorInitializerSyntax initializer:
                return GetMemberGroup(initializer, cancellationToken);
            case AttributeSyntax attribute:
                return GetMemberGroup(attribute, cancellationToken);
        }

        return ImmutableArray<ISymbol>.Empty;
    }

    private protected sealed override ImmutableArray<ISymbol> GetMemberGroupCore(SyntaxNode node, CancellationToken cancellationToken) {
        var methodGroup = GetMemberGroupFromNode(node, cancellationToken);
        return StaticCast<ISymbol>.From(methodGroup);
    }

    private protected sealed override SymbolInfo GetSpeculativeSymbolInfoCore(
        int position,
        SyntaxNode node,
        SpeculativeBindingOption bindingOption) {
        switch (node) {
            case ExpressionSyntax expression:
                return GetSpeculativeSymbolInfo(position, expression, bindingOption);
            case ConstructorInitializerSyntax initializer:
                return GetSpeculativeSymbolInfo(position, initializer);
            case AttributeSyntax attribute:
                return GetSpeculativeSymbolInfo(position, attribute);
        }

        return SymbolInfo.None;
    }

    private protected sealed override TypeInfo GetSpeculativeTypeInfoCore(
        int position,
        SyntaxNode node,
        SpeculativeBindingOption bindingOption) {
        return node is ExpressionSyntax expression
            ? GetSpeculativeTypeInfo(position, expression, bindingOption)
            : BelteTypeInfo.None;
    }

    private protected sealed override IAliasSymbol GetSpeculativeAliasInfoCore(
        int position,
        SyntaxNode nameSyntax,
        SpeculativeBindingOption bindingOption) {
        return nameSyntax is IdentifierNameSyntax identifier
            ? GetSpeculativeAliasInfo(position, identifier, bindingOption)
            : null;
    }

    private protected sealed override SymbolInfo GetSymbolInfoCore(
        SyntaxNode node,
        CancellationToken cancellationToken) {
        return GetSymbolInfoFromNode(node, cancellationToken);
    }

    private protected sealed override TypeInfo GetTypeInfoCore(SyntaxNode node, CancellationToken cancellationToken) {
        return GetTypeInfoFromNode(node, cancellationToken);
    }

    private protected sealed override IAliasSymbol GetAliasInfoCore(
        SyntaxNode node,
        CancellationToken cancellationToken) {
        return node is IdentifierNameSyntax nameSyntax ? GetAliasInfo(nameSyntax, cancellationToken) : null;
    }

    private protected sealed override PreprocessingSymbolInfo GetPreprocessingSymbolInfoCore(SyntaxNode node) {
        return node is IdentifierNameSyntax nameSyntax
            ? GetPreprocessingSymbolInfo(nameSyntax)
            : PreprocessingSymbolInfo.None;
    }

    private protected sealed override ISymbol GetDeclaredSymbolCore(
        SyntaxNode node,
        CancellationToken cancellationToken) {
        cancellationToken.ThrowIfCancellationRequested();

        switch (node) {
            case TypeDeclarationSyntax type:
                return GetDeclaredSymbol(type, cancellationToken);
            case MemberDeclarationSyntax member:
                return GetDeclaredSymbol(member, cancellationToken);
        }

        switch (node.kind) {
            case SyntaxKind.LocalFunctionStatement:
                return GetDeclaredSymbol((LocalFunctionStatementSyntax)node, cancellationToken);
            case SyntaxKind.CaseSwitchLabel:
            case SyntaxKind.DefaultSwitchLabel:
                return GetDeclaredSymbol((SwitchLabelSyntax)node, cancellationToken);
            case SyntaxKind.Argument:
                return GetDeclaredSymbol((ArgumentSyntax)node, cancellationToken);
            case SyntaxKind.VariableDeclaration:
                return GetDeclaredSymbol((VariableDeclarationSyntax)node, cancellationToken);
            case SyntaxKind.NamespaceDeclaration:
                return GetDeclaredSymbol((NamespaceDeclarationSyntax)node, cancellationToken);
            case SyntaxKind.FileScopedNamespaceDeclaration:
                return GetDeclaredSymbol((FileScopedNamespaceDeclarationSyntax)node, cancellationToken);
            case SyntaxKind.Parameter:
                return GetDeclaredSymbol((ParameterSyntax)node, cancellationToken);
            case SyntaxKind.UsingDirective:
                var usingDirective = (UsingDirectiveSyntax)node;

                if (usingDirective.alias is null)
                    break;

                return GetDeclaredSymbol(usingDirective, cancellationToken);
            case SyntaxKind.ForEachStatement:
                return GetDeclaredSymbol((ForEachStatementSyntax)node);
            case SyntaxKind.CompilationUnit:
                return GetDeclaredSymbol((CompilationUnitSyntax)node, cancellationToken);
        }

        return null;
    }

    private protected sealed override ImmutableArray<ISymbol> GetDeclaredSymbolsCore(
        SyntaxNode declaration,
        CancellationToken cancellationToken = default) {
        cancellationToken.ThrowIfCancellationRequested();

        if (declaration is FieldDeclarationSyntax field)
            return GetDeclaredSymbols(field, cancellationToken);

        if (declaration is TypeDeclarationSyntax typeDeclaration) {
            var namedType = GetDeclaredSymbol(typeDeclaration, cancellationToken);
            return [namedType];
        }

        var symbol = GetDeclaredSymbolCore(declaration, cancellationToken);

        return symbol is not null
            ? ImmutableArray.Create(symbol)
            : [];
    }

    internal override void ComputeDeclarationsInSpan(
        TextSpan span,
        bool getSymbol,
        ArrayBuilder2<DeclarationInfo> builder,
        CancellationToken cancellationToken) {
        BelteDeclarationComputer.ComputeDeclarationsInSpan(this, span, getSymbol, builder, cancellationToken);
    }

    internal override void ComputeDeclarationsInNode(
        SyntaxNode node,
        ISymbol associatedSymbol,
        bool getSymbol,
        ArrayBuilder2<DeclarationInfo> builder,
        CancellationToken cancellationToken,
        int? levelsToCompute = null) {
        BelteDeclarationComputer.ComputeDeclarationsInNode(
            this,
            associatedSymbol,
            node,
            getSymbol,
            builder,
            cancellationToken,
            levelsToCompute
        );
    }

    internal abstract override Func<SyntaxNode, bool> GetSyntaxNodesToAnalyzeFilter(
        SyntaxNode declaredNode,
        ISymbol declaredSymbol);

    internal abstract override bool ShouldSkipSyntaxNodeAnalysis(SyntaxNode node, ISymbol containingSymbol);

    protected internal override SyntaxNode GetTopmostNodeForDiagnosticAnalysis(
        ISymbol symbol,
        SyntaxNode declaringSyntax) {
        switch (symbol.kind) {
            case SymbolKind.Field:
                var fieldDecl = declaringSyntax.FirstAncestorOrSelf<FieldDeclarationSyntax>();

                if (fieldDecl is not null)
                    return fieldDecl;

                break;
        }

        return declaringSyntax;
    }

    private protected sealed override ImmutableArray<ISymbol> LookupSymbolsCore(
        int position,
        INamespaceOrTypeSymbol container,
        string name,
        bool includeReducedExtensionMethods) {
        return LookupSymbols(
            position,
            container as NamespaceOrTypeSymbol,
            name,
            includeReducedExtensionMethods
        );
    }

    private protected sealed override ImmutableArray<ISymbol> LookupBaseMembersCore(int position, string name) {
        return LookupBaseMembers(position, name);
    }

    private protected sealed override ImmutableArray<ISymbol> LookupStaticMembersCore(
        int position,
        INamespaceOrTypeSymbol container,
        string name) {
        return LookupStaticMembers(position, container as NamespaceOrTypeSymbol, name);
    }

    private protected sealed override ImmutableArray<ISymbol> LookupNamespacesAndTypesCore(
        int position,
        INamespaceOrTypeSymbol container,
        string name) {
        return LookupNamespacesAndTypes(position, container as NamespaceOrTypeSymbol, name);
    }

    private protected sealed override ImmutableArray<ISymbol> LookupLabelsCore(int position, string name) {
        return LookupLabels(position, name);
    }

    private protected sealed override Optional<object> GetConstantValueCore(
        SyntaxNode node,
        CancellationToken cancellationToken) {
        ArgumentNullException.ThrowIfNull(node);

        return node is ExpressionSyntax expression
            ? GetConstantValue(expression, cancellationToken)
            : default;
    }

    private protected sealed override ISymbol GetEnclosingSymbolCore(
        int position,
        CancellationToken cancellationToken) {
        return GetEnclosingSymbol(position);
    }

    private protected sealed override bool IsAccessibleCore(int position, ISymbol symbol) {
        return IsAccessible(position, symbol as Symbol);
    }
}
