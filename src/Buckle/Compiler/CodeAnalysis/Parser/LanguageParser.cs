using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using Buckle.CodeAnalysis.Text;
using Buckle.Diagnostics;
using Buckle.Utilities;
using Diagnostics;

namespace Buckle.CodeAnalysis.Syntax.InternalSyntax;

/// <summary>
/// Lexes and parses text into a tree of SyntaxNodes, in doing so performing syntax checking.
/// Can optionally reuse SyntaxNodes from an old tree to speed up the parsing process.
/// </summary>
internal sealed partial class LanguageParser : SyntaxParser {
    private const int LastTerminator = (int)TerminatorState.IsNamespaceMemberStartOrStop;

    private readonly SyntaxListPool _pool = new SyntaxListPool();

    private int _recursionDepth;
    private bool _expectParenthesis;
    private TerminatorState _terminatorState;
    private ParserContext _context;
    private Stack<SyntaxKind> _bracketStack;

    /// <summary>
    /// Creates a new <see cref="LanguageParser" />, requiring a fully initialized <see cref="Lexer" />.
    /// </summary>
    internal LanguageParser(Lexer lexer) : this(lexer, null, null) { }

    /// <summary>
    /// Creates a new <see cref="LanguageParser" />, requiring a fully initialized <see cref="Lexer" />.
    /// In addition, incremental parsing is enabled by passing in the previous tree and all changes.
    /// </summary>
    internal LanguageParser(Lexer lexer, SyntaxNode oldTree, IEnumerable<TextChangeRange> changes)
        : base(lexer, LexerMode.Syntax, oldTree, changes, true) {
        _expectParenthesis = false;
        _bracketStack = new Stack<SyntaxKind>();
    }

    private bool _isIncrementalAndFactoryContextMatches {
        get {
            if (!_isIncremental)
                return false;

            var current = currentNode;
            return current is not null;
        }
    }

    /// <summary>
    /// Parses the entirety of a single file.
    /// </summary>
    /// <returns>The parsed file.</returns>
    internal CompilationUnitSyntax ParseCompilationUnit() {
        return ParseWithStackGuard(
            static @this => @this.ParseCompilationUnitCore(),
            static @this => SyntaxFactory.CompilationUnit(
                SyntaxFactory.List<AttributeListSyntax>(),
                SyntaxFactory.List<NamespaceElementSyntax>(),
                SyntaxFactory.Token(SyntaxKind.EndOfFileToken)
            )
        );
    }

    internal CompilationUnitSyntax ParseCompilationUnitCore() {
        // TODO How do we distinguish compilation attributes from attributes of the first member?
        // var attributeLists = ParseAttributeLists();
        var elements = ParseNamespaceBody(isGlobal: true);
        var endOfFile = Match(SyntaxKind.EndOfFileToken);
        return SyntaxFactory.CompilationUnit(SyntaxFactory.List<AttributeListSyntax>(), elements, endOfFile);
    }

    internal NameSyntax ParseName() {
        return ParseWithStackGuard(
            static @this => @this.ParseQualifiedName(),
            static @this => SyntaxFactory.EmptyName()
        );
    }

    internal TNode ParseWithStackGuard<TNode>(
        Func<LanguageParser, TNode> parseFunc,
        Func<LanguageParser, TNode> createEmptyNodeFunc) where TNode : BelteSyntaxNode {
        Debug.Assert(_recursionDepth == 0);

        try {
            return parseFunc(this);
        } catch (InsufficientExecutionStackException) {
            return CreateForGlobalFailure(_lexer.position, createEmptyNodeFunc(this));
        }
    }

    private TNode CreateForGlobalFailure<TNode>(int position, TNode node) where TNode : BelteSyntaxNode {
        var builder = new SyntaxListBuilder(1);
        builder.Add(SyntaxFactory.Token(SyntaxKind.BadToken, _lexer.text.ToString()));
        var fileAsTrivia = SyntaxFactory.SkippedTokensTrivia(builder.ToList<SyntaxToken>());
        node = AddLeadingSkippedSyntax(node, fileAsTrivia);
        ForceEndOfFile();
        return AddDiagnostic(node, Error.InsufficientStack(), position, 0);
    }

    private new ResetPoint GetResetPoint() {
        return new ResetPoint(base.GetResetPoint(), _terminatorState, _context, new Stack<SyntaxKind>(_bracketStack));
    }

    private void Reset(ResetPoint resetPoint) {
        _terminatorState = resetPoint.terminatorState;
        _context = resetPoint.context;
        _bracketStack = resetPoint.bracketStack;
        Reset(resetPoint.baseResetPoint);
    }

    private SyntaxToken Match(SyntaxKind kind, SyntaxKind? nextWanted = null) {
        if (nextWanted is null && _expectParenthesis)
            nextWanted = SyntaxKind.CloseParenToken;

        return base.Match(kind, nextWanted);
    }

    private SyntaxToken Match(SyntaxKind kind, SyntaxKind nextWanted, SyntaxKind nextWantedAlternative) {
        return base.Match(kind, nextWanted, nextWantedAlternative);
    }

    private IdentifierNameSyntax CreateMissingIdentifierName() {
        return SyntaxFactory.IdentifierName(SyntaxFactory.Missing(SyntaxKind.IdentifierToken));
    }

    private bool IsTerminator() {
        if (currentToken.kind == SyntaxKind.EndOfFileToken)
            return true;

        if (_bracketStack.Count > 0 && _bracketStack.Peek() == currentToken.kind)
            return true;

        for (var i = 1; i < LastTerminator; i <<= 1) {
            switch (_terminatorState & (TerminatorState)i) {
                case TerminatorState.IsEndOfTemplateParameterList when IsEndOfTemplateParameterList():
                case TerminatorState.IsEndOfTemplateArgumentList when IsEndOfTemplateArgumentList():
                case TerminatorState.IsAttributeListTerminator when IsAttributeListTerminator():
                case TerminatorState.IsPossibleMemberStartOrStop when IsPossibleMemberStartOrStop():
                case TerminatorState.IsNamespaceMemberStartOrStop when IsNamespaceMemberStartOrStop():
                    return true;
            }
        }

        return false;
    }

    private bool IsNamespaceMemberStartOrStop()
        => IsPossibleNamespaceMemberDeclaration() || currentToken.kind == SyntaxKind.CloseBraceToken;

    private bool IsEndOfTemplateParameterList() => currentToken.kind == SyntaxKind.GreaterThanToken;

    private bool IsEndOfTemplateArgumentList() => currentToken.kind == SyntaxKind.GreaterThanToken;

    private bool IsAttributeListTerminator()
        => currentToken.kind == SyntaxKind.CloseBracketToken || IsPossibleAttributeDeclaration();

    private bool IsPossibleMemberStartOrStop()
        => IsPossibleMemberStart() || currentToken.kind == SyntaxKind.CloseBraceToken;

    private bool IsPossibleMemberStart() => CanStartMember(currentToken.kind);

    private bool IsPossibleNamespaceMemberDeclaration() {
        switch (currentToken.kind) {
            case SyntaxKind.UsingKeyword:
            case SyntaxKind.ForwardKeyword:
            case SyntaxKind.NamespaceKeyword:
                return true;
            default:
                return IsPossibleStartOfTypeDeclaration(currentToken.kind);
        }
    }

    private static bool IsPossibleStartOfTypeDeclaration(SyntaxKind kind) {
        return IsTypeModifierOrTypeKeyword(kind) || kind == SyntaxKind.OpenBracketToken;
    }

    private static bool IsTypeModifierOrTypeKeyword(SyntaxKind kind) {
        switch (kind) {
            case SyntaxKind.EnumKeyword:
            case SyntaxKind.ClassKeyword:
            case SyntaxKind.InterfaceKeyword:
            case SyntaxKind.UnionKeyword:
            case SyntaxKind.StructKeyword:
            case SyntaxKind.AbstractKeyword:
            case SyntaxKind.NewKeyword:
            case SyntaxKind.PrivateKeyword:
            case SyntaxKind.ProtectedKeyword:
            case SyntaxKind.PublicKeyword:
            case SyntaxKind.InternalKeyword:
            case SyntaxKind.SealedKeyword:
            case SyntaxKind.StaticKeyword:
            case SyntaxKind.LowlevelKeyword:
                return true;
            default:
                return false;
        }
    }

    private static bool CanStartMember(SyntaxKind kind) {
        switch (kind) {
            case SyntaxKind.AbstractKeyword:
            case SyntaxKind.ClassKeyword:
            case SyntaxKind.InterfaceKeyword:
            case SyntaxKind.ConstKeyword:
            case SyntaxKind.EnumKeyword:
            case SyntaxKind.ExternKeyword:
            case SyntaxKind.NewKeyword:
            case SyntaxKind.OverrideKeyword:
            case SyntaxKind.PrivateKeyword:
            case SyntaxKind.ProtectedKeyword:
            case SyntaxKind.PublicKeyword:
            case SyntaxKind.InternalKeyword:
            case SyntaxKind.PropertyKeyword:
            case SyntaxKind.ConstexprKeyword:
            case SyntaxKind.FinalKeyword:
            case SyntaxKind.SealedKeyword:
            case SyntaxKind.StaticKeyword:
            case SyntaxKind.StructKeyword:
            case SyntaxKind.UnionKeyword:
            case SyntaxKind.LowlevelKeyword:
            case SyntaxKind.VirtualKeyword:
            case SyntaxKind.IdentifierToken:
            case SyntaxKind.OpenBracketToken:
            case SyntaxKind.ImplicitKeyword:
            case SyntaxKind.ExplicitKeyword:
            case SyntaxKind.OpenParenToken:
            case SyntaxKind.RefKeyword:
            case SyntaxKind.ConstructorKeyword:
            case SyntaxKind.FinalizerKeyword:
            case SyntaxKind.DestructorKeyword:
                return true;
            default:
                return false;
        }
    }

    private bool IsPossibleAttributeDeclaration() {
        if (currentToken.kind != SyntaxKind.OpenBracketToken)
            return false;

        // TODO This could be tuned better but we don't expect to see nearly any attributes currently

        return true;
    }

    private bool PeekIsUsingDirective() {
        if (currentToken.kind == SyntaxKind.UsingKeyword)
            return true;

        if (currentToken.kind == SyntaxKind.GlobalKeyword && Peek(1).kind == SyntaxKind.UsingKeyword)
            return true;

        return false;
    }

    private UsingDirectiveSyntax ParseUsingDirective() {
        if (_isIncrementalAndFactoryContextMatches && _currentNodeKind == SyntaxKind.UsingDirective)
            return (UsingDirectiveSyntax)EatNode();

        var globalKeyword = EatIfMatch(SyntaxKind.GlobalKeyword);
        var keyword = Match(SyntaxKind.UsingKeyword);
        var staticKeyword = EatIfMatch(SyntaxKind.StaticKeyword);
        var alias = IsNamedAssignment() ? ParseNameEquals() : null;
        var namespaceOrType = alias is null ? ParseQualifiedName() : ParseType(allowNoFollowUp: true);
        var semicolon = EatToken(SyntaxKind.SemicolonToken);
        return SyntaxFactory.UsingDirective(globalKeyword, keyword, staticKeyword, alias, namespaceOrType, semicolon);
    }

    private ForwardDirectiveSyntax ParseForwardDirective() {
        if (_isIncrementalAndFactoryContextMatches && _currentNodeKind == SyntaxKind.ForwardDirective)
            return (ForwardDirectiveSyntax)EatNode();

        var keyword = Match(SyntaxKind.ForwardKeyword);
        var staticKeyword = EatIfMatch(SyntaxKind.StaticKeyword);
        var alias = IsNamedAssignment() ? ParseNameEquals() : null;
        var namespaceOrType = alias is null ? ParseQualifiedName() : ParseType(allowNoFollowUp: true);
        var semicolon = EatToken(SyntaxKind.SemicolonToken);
        return SyntaxFactory.ForwardDirective(keyword, staticKeyword, alias, namespaceOrType, semicolon);
    }

    private bool IsNamedAssignment() {
        return currentToken.kind == SyntaxKind.IdentifierToken && Peek(1).kind == SyntaxKind.EqualsToken;
    }

    private NameEqualsSyntax ParseNameEquals() {
        var identifier = ParseIdentifierName();
        var equals = EatToken();
        return SyntaxFactory.NameEquals(identifier, equals);
    }

    private SyntaxList<NamespaceElementSyntax> ParseNamespaceBody(
        SyntaxKind closeKind = SyntaxKind.EndOfFileToken,
        bool isGlobal = false) {
        var elements = _pool.Allocate<NamespaceElementSyntax>();

        var seenAfterDirectives = false;

        var savedTerminatorState = _terminatorState;
        _terminatorState |= TerminatorState.IsNamespaceMemberStartOrStop;

        // TODO Instead of using a making progress checker, we could manually handle bogus tokens for better recovery
        // TODO like we do with type members
        var lastTokenPosition = -1;

        while (IsMakingProgress(ref lastTokenPosition)) {
            var kind = currentToken.kind;

            if (PeekIsUsingDirective()) {
                var usingDirective = ParseUsingDirective();

                if (seenAfterDirectives && (usingDirective.alias is null || usingDirective.globalKeyword is not null))
                    usingDirective = AddDiagnostic(usingDirective, Error.DirectiveAfterMembers());

                elements.Add(usingDirective);
            } else if (currentToken.kind == SyntaxKind.ForwardKeyword) {
                var forwardDirective = ParseForwardDirective();

                if (seenAfterDirectives && forwardDirective.alias is null)
                    forwardDirective = AddDiagnostic(forwardDirective, Error.DirectiveAfterMembers());

                elements.Add(forwardDirective);
            } else if (kind == SyntaxKind.EndOfFileToken || kind == closeKind) {
                break;
            } else {
                seenAfterDirectives = true;
                var member = ParseMember(allowGlobalStatements: isGlobal);
                elements.Add(member);
            }
        }

        _terminatorState = savedTerminatorState;
        return _pool.ToListAndFree(elements);
    }

    private SyntaxList<MemberDeclarationSyntax> ParseTypeMembers(ref SyntaxToken previousToken) {
        var members = _pool.Allocate<MemberDeclarationSyntax>();

        while (true) {
            var kind = currentToken.kind;

            if (CanStartMember(kind)) {
                var savedTerminatorState = _terminatorState;
                _terminatorState |= TerminatorState.IsPossibleMemberStartOrStop;

                var member = ParseMember(allowGlobalStatements: false);
                members.Add(member);

                _terminatorState = savedTerminatorState;
            } else if (kind is SyntaxKind.CloseBraceToken or SyntaxKind.EndOfFileToken) {
                break;
            } else {
                SkipBadMemberListTokens(ref previousToken, members);
            }
        }

        return _pool.ToListAndFree(members);
    }

    private void SkipBadMemberListTokens(ref SyntaxToken previousToken, SyntaxListBuilder members) {
        if (members.Count > 0) {
            var tmp = members[^1];
            SkipBadMemberListTokens(ref tmp);
            members[^1] = tmp;
        } else {
            GreenNode tmp = previousToken;
            SkipBadMemberListTokens(ref tmp);
            previousToken = (SyntaxToken)tmp;
        }
    }

    private void SkipBadMemberListTokens(ref GreenNode previousNode) {
        var curlyCount = 0;
        var tokens = _pool.Allocate();

        var done = false;

        var token = EatToken();
        token = AddDiagnostic(token, Error.InvalidMemberDeclarationToken(token.text));
        tokens.Add(token);

        while (!done) {
            var kind = currentToken.kind;

            if (CanStartMember(kind)) {
                done = true;
                continue;
            }

            switch (kind) {
                case SyntaxKind.OpenBraceToken:
                    curlyCount++;
                    break;
                case SyntaxKind.CloseBraceToken:
                    if (curlyCount-- == 0) {
                        done = true;
                        continue;
                    }

                    break;
                case SyntaxKind.EndOfFileToken:
                    done = true;
                    continue;
                default:
                    break;
            }

            tokens.Add(EatToken());
        }

        previousNode = AddTrailingSkippedSyntax(
            (BelteSyntaxNode)previousNode,
            _pool.ToTokenListAndFree(tokens).node
        );
    }

    private bool TryParseMember(bool allowGlobalStatements, out MemberDeclarationSyntax member) {
        if (currentToken.kind == SyntaxKind.BadToken) {
            member = null;
            return false;
        }

        member = ParseMember(allowGlobalStatements);
        return true;
    }

    private MemberDeclarationSyntax ParseMember(bool allowGlobalStatements = false) {
        _recursionDepth++;
        StackGuard.EnsureSufficientExecutionStack(_recursionDepth);
        var result = ParseMemberCore(allowGlobalStatements);
        _recursionDepth--;
        return result;
    }

    private MemberDeclarationSyntax ParseMemberCore(bool allowGlobalStatements = false) {
        if (_isIncrementalAndFactoryContextMatches &&
            CanReuseMemberDeclaration(_currentNodeKind, allowGlobalStatements)) {
            return (MemberDeclarationSyntax)EatNode();
        }

        var attributeLists = ParseAttributeLists();

        if (allowGlobalStatements) {
            // Check for modifiers that could also be a statement start
            if (currentToken.kind == SyntaxKind.NewKeyword && Peek(1).kind == SyntaxKind.OpenParenToken)
                return ParseGlobalStatement(attributeLists, null);
        }

        var modifiers = ParseModifiers();
        var anyModifiers = modifiers.Count > 0;

        var inStructOrClassOrInterface = (_context & (ParserContext.InClassDefinition |
                                                      ParserContext.InStructDefinition |
                                                      ParserContext.InInterfaceDefinition)) != 0;

        if (inStructOrClassOrInterface) {
            if (currentToken.kind == SyntaxKind.ConstructorKeyword)
                return ParseConstructorDeclaration(attributeLists, modifiers);

            if (currentToken.kind == SyntaxKind.DestructorKeyword)
                return ParseDestructorDeclaration(attributeLists, modifiers);

            if (currentToken.kind == SyntaxKind.FinalizerKeyword)
                return ParseFinalizerDeclaration(attributeLists, modifiers);

            if (currentToken.contextualKind is SyntaxKind.ImplicitKeyword or SyntaxKind.ExplicitKeyword)
                return ParseConversionDeclaration(attributeLists, modifiers);

            if (currentToken.contextualKind == SyntaxKind.PropertyKeyword)
                return ParsePropertyDeclaration(attributeLists, modifiers);

            if (anyModifiers && modifiers.last.kind == SyntaxKind.ExternKeyword &&
                currentToken.kind == SyntaxKind.OpenBraceToken) {
                var newModifiersBuilder = _pool.Allocate<SyntaxToken>();

                for (var i = 0; i < modifiers.Count - 1; i++)
                    newModifiersBuilder.Add(modifiers[i]);

                var newModifiers = _pool.ToListAndFree(newModifiersBuilder);

                return ParseExternBlockDeclaration(attributeLists, newModifiers, modifiers.last);
            }
        }

        switch (currentToken.kind) {
            case SyntaxKind.NamespaceKeyword:
                return ParseNamespaceDeclaration(attributeLists, modifiers);
            case SyntaxKind.StructKeyword:
                return ParseStructDeclaration(attributeLists, modifiers);
            case SyntaxKind.ClassKeyword:
                return ParseClassDeclaration(attributeLists, modifiers);
            case SyntaxKind.InterfaceKeyword:
                return ParseInterfaceDeclaration(attributeLists, modifiers);
            case SyntaxKind.EnumKeyword:
                var offset = 1;

                if (Peek(1).contextualKind == SyntaxKind.FlagsKeyword)
                    offset++;

                if (Peek(offset).kind == SyntaxKind.IdentifierToken)
                    return ParseEnumDeclaration(attributeLists, modifiers);

                break;
            case SyntaxKind.UnionKeyword:
                return ParseUnionDeclaration(attributeLists, modifiers);
        }

        if (anyModifiers || !allowGlobalStatements) {
            // Any modifiers removes the possibility of a global statement that doesn't start with a type
            // We still get a reset point because in the case of a global statement it needs to handle the type
            var globalResetPoint = GetResetPoint();
            var type = ParseType();

            if (currentToken.contextualKind == SyntaxKind.OperatorKeyword)
                return ParseOperatorDeclaration(attributeLists, modifiers, type);

            var operatorResetPoint = GetResetPoint();
            var (explicitInterfaceSpecifier, operatorToken) = ParseOperatorMemberName();
            Reset(operatorResetPoint);

            if (explicitInterfaceSpecifier?.containsDiagnosticsNoDirectives == false &&
                operatorToken?.containsDiagnosticsNoDirectives == false) {
                return ParseOperatorDeclaration(attributeLists, modifiers, type);
            }

            if (currentToken.contextualKind == SyntaxKind.LiteralKeyword)
                return ParseLiteralOperatorDeclaration(attributeLists, modifiers, type);

            if (PeekIsPostReturnFunction()) {
                return allowGlobalStatements
                    ? SyntaxFactory.GlobalStatement(null, null,
                        ParseLocalFunctionDeclaration(attributeLists, modifiers, type))
                    : ParseMethodDeclaration(attributeLists, modifiers, type);
            }

            if (allowGlobalStatements) {
                Reset(globalResetPoint);
                return ParseGlobalStatement(attributeLists, modifiers);
            } else {
                return ParseFieldDeclaration(attributeLists, modifiers, type);
            }
        }

        var resetPoint = GetResetPoint();
        var returnType = ParseType();

        if (returnType.kind != SyntaxKind.EmptyName && !returnType.containsDiagnosticsNoDirectives) {
            if (currentToken.contextualKind == SyntaxKind.OperatorKeyword)
                return ParseOperatorDeclaration(attributeLists, modifiers, returnType);

            if (PeekIsPostReturnFunction()) {
                return allowGlobalStatements
                    ? SyntaxFactory.GlobalStatement(null, null,
                        ParseLocalFunctionDeclaration(attributeLists, modifiers, returnType))
                    : ParseMethodDeclaration(attributeLists, modifiers, returnType);
            }
        }

        Reset(resetPoint);

        if (allowGlobalStatements)
            return ParseGlobalStatement(attributeLists, modifiers);
        else
            return ParseFieldDeclaration(attributeLists, modifiers);
    }

    private MemberDeclarationSyntax ParseExternBlockDeclaration(
        SyntaxList<AttributeListSyntax> attributeLists,
        SyntaxList<SyntaxToken> modifiers,
        SyntaxToken externKeyword) {
        var openBrace = MatchOpenBrace();
        var members = ParseTypeMembers(ref openBrace);
        var closeBrace = MatchCloseBrace();

        return SyntaxFactory.ExternBlockDeclaration(
            attributeLists,
            modifiers,
            externKeyword,
            openBrace,
            members,
            closeBrace
        );
    }

    private bool PeekIsPostReturnFunction() {
        if (currentToken.kind == SyntaxKind.IdentifierToken) {
            var innerResetPoint = GetResetPoint();
            ParseMemberName();

            if (currentToken.kind == SyntaxKind.OpenParenToken ||
                ScanPossibleTemplateParameterList(out _, out _) == ScanTypeFlags.TemplateTypeOrMethod) {
                Reset(innerResetPoint);
                return true;
            }

            Reset(innerResetPoint);
        }

        return false;
    }

    private bool PeekIsPostTypeLocalDeclaration() {
        if (currentToken.kind == SyntaxKind.IdentifierToken) {
            if (Peek(1).kind is SyntaxKind.EqualsToken or SyntaxKind.SemicolonToken or SyntaxKind.OpenBracketToken)
                return true;
        }

        return false;
    }

    private bool CanReuseMemberDeclaration(SyntaxKind kind, bool isGlobal) {
        switch (kind) {
            case SyntaxKind.ClassDeclaration:
            case SyntaxKind.FileScopedClassDeclaration:
            case SyntaxKind.StructDeclaration:
            case SyntaxKind.UnionDeclaration:
            case SyntaxKind.EnumDeclaration:
            case SyntaxKind.PropertyDeclaration:
            case SyntaxKind.InterfaceDeclaration:
            case SyntaxKind.OperatorDeclaration:
            case SyntaxKind.LiteralOperatorDeclaration:
            case SyntaxKind.ConstructorDeclaration:
            case SyntaxKind.DestructorDeclaration:
            case SyntaxKind.NamespaceDeclaration:
            case SyntaxKind.FileScopedNamespaceDeclaration:
            case SyntaxKind.ExternBlockDeclaration:
                return true;
            case SyntaxKind.FieldDeclaration:
            case SyntaxKind.MethodDeclaration:
                if (!isGlobal)
                    return true;

                return currentNode?.parent is Syntax.CompilationUnitSyntax;
            case SyntaxKind.GlobalStatement:
                return isGlobal;
            default:
                return false;
        }
    }

    private BaseNamespaceDeclarationSyntax ParseNamespaceDeclaration(
        SyntaxList<AttributeListSyntax> attributeLists,
        SyntaxList<SyntaxToken> modifiers) {
        _recursionDepth++;
        StackGuard.EnsureSufficientExecutionStack(_recursionDepth);
        var result = ParseNamespaceDeclarationCore(attributeLists, modifiers);
        _recursionDepth--;
        return result;
    }

    private BaseNamespaceDeclarationSyntax ParseNamespaceDeclarationCore(
        SyntaxList<AttributeListSyntax> attributeLists,
        SyntaxList<SyntaxToken> modifiers) {
        var keyword = EatToken();
        var identifier = ParseQualifiedName();

        if (currentToken.kind == SyntaxKind.SemicolonToken) {
            var semicolon = EatToken();
            var elements = ParseNamespaceBody();

            return SyntaxFactory.FileScopedNamespaceDeclaration(
                attributeLists,
                modifiers,
                keyword,
                identifier,
                semicolon,
                elements
            );
        } else {
            var openBrace = MatchOpenBrace();
            var elements = ParseNamespaceBody(SyntaxKind.CloseBraceToken);
            var closeBrace = MatchCloseBrace();

            return SyntaxFactory.NamespaceDeclaration(
                attributeLists,
                modifiers,
                keyword,
                identifier,
                openBrace,
                elements,
                closeBrace
            );
        }
    }

    private MemberDeclarationSyntax ParseStructDeclaration(
        SyntaxList<AttributeListSyntax> attributeLists,
        SyntaxList<SyntaxToken> modifiers) {
        var keyword = EatToken();
        var packedArgument = ParsePackedArgument();
        var identifier = Match(SyntaxKind.IdentifierToken, SyntaxKind.OpenBraceToken);
        var templateParameterList = currentToken.kind == SyntaxKind.LessThanToken
            ? ParseTemplateParameterList()
            : null;
        var interfaceList = currentToken.kind == SyntaxKind.ImplementsKeyword
            ? ParseInterfaceList()
            : null;
        var constraintClauseList = currentToken.kind == SyntaxKind.WhereKeyword
            ? ParseTemplateConstraintClauseList()
            : null;

        var openBrace = MatchOpenBrace();
        var saved = _context;
        _context |= ParserContext.InStructDefinition;
        var members = ParseTypeMembers(ref openBrace);
        _context = saved;
        var closeBrace = MatchCloseBrace();

        return SyntaxFactory.StructDeclaration(
            attributeLists,
            modifiers,
            keyword,
            packedArgument,
            identifier,
            templateParameterList,
            interfaceList,
            constraintClauseList,
            openBrace,
            members,
            closeBrace
        );
    }

    private PackedArgumentSyntax ParsePackedArgument() {
        // TODO Accept any compile-time constant expression instead of only numeric literals here?

        if (currentToken.contextualKind != SyntaxKind.PackedKeyword)
            return null;

        var keyword = ConvertToKeyword(EatToken());
        SyntaxToken openParenthesis = null;
        SyntaxToken alignment = null;
        SyntaxToken closeParenthesis = null;

        if (currentToken.kind == SyntaxKind.OpenParenToken) {
            openParenthesis = EatToken();
            alignment = Match(SyntaxKind.NumericLiteralToken, SyntaxKind.CloseParenToken);
            closeParenthesis = Match(SyntaxKind.CloseParenToken, SyntaxKind.IdentifierToken);
        }

        return SyntaxFactory.PackedArgument(keyword, openParenthesis, alignment, closeParenthesis);
    }

    private MemberDeclarationSyntax ParseUnionDeclaration(
        SyntaxList<AttributeListSyntax> attributeLists,
        SyntaxList<SyntaxToken> modifiers,
        bool allowIdentifier = true) {
        var keyword = EatToken();
        var identifier = allowIdentifier ? EatIfMatch(SyntaxKind.IdentifierToken) : null;
        var isAnonymous = identifier is null;

        var templateParameterList = (!isAnonymous && currentToken.kind == SyntaxKind.LessThanToken)
            ? ParseTemplateParameterList()
            : null;
        var constraintClauseList = (!isAnonymous && currentToken.kind == SyntaxKind.WhereKeyword)
            ? ParseTemplateConstraintClauseList()
            : null;

        var openBrace = MatchOpenBrace();
        var saved = _context;
        _context |= ParserContext.InStructDefinition;
        var members = ParseFieldList();
        _context = saved;
        var closeBrace = MatchCloseBrace();

        return SyntaxFactory.UnionDeclaration(
            attributeLists,
            modifiers,
            keyword,
            identifier,
            templateParameterList,
            constraintClauseList,
            openBrace,
            members,
            closeBrace
        );
    }

    private MemberDeclarationSyntax ParseEnumDeclaration(
        SyntaxList<AttributeListSyntax> attributeLists,
        SyntaxList<SyntaxToken> modifiers) {
        var keyword = EatToken();
        var flagsKeyword = currentToken.contextualKind == SyntaxKind.FlagsKeyword ? ConvertToKeyword(EatToken()) : null;
        var identifier = Match(SyntaxKind.IdentifierToken, SyntaxKind.OpenBraceToken);
        var baseType = currentToken.kind == SyntaxKind.ExtendsKeyword
            ? ParseBaseType()
            : null;

        var openBrace = MatchOpenBrace();
        var members = ParseEnumMembers();
        var closeBrace = MatchCloseBrace();

        return SyntaxFactory.EnumDeclaration(
            attributeLists,
            modifiers,
            keyword,
            flagsKeyword,
            identifier,
            null,
            baseType,
            null,
            openBrace,
            members,
            closeBrace
        );
    }

    private SyntaxList<MemberDeclarationSyntax> ParseEnumMembers(bool allowMethods = true) {
        var members = _pool.Allocate<MemberDeclarationSyntax>();
        var lastTokenPosition = -1;

        while (currentToken.kind is not SyntaxKind.CloseBraceToken and not SyntaxKind.EndOfFileToken &&
            IsMakingProgress(ref lastTokenPosition)) {
            var member = ParseEnumMember(allowMethods, out var definitivelyLastMember);
            members.Add(member);

            if (definitivelyLastMember)
                break;
        }

        return _pool.ToListAndFree(members);
    }

    private MemberDeclarationSyntax ParseEnumMember(bool allowMethods, out bool definitivelyLastMember) {
        definitivelyLastMember = false;

        if (_isIncrementalAndFactoryContextMatches &&
            _currentNodeKind is SyntaxKind.EnumMemberDeclaration or SyntaxKind.MethodDeclaration) {
            return (MemberDeclarationSyntax)EatNode();
        }

        var attributeLists = ParseAttributeLists();
        var modifiers = ParseModifiers();

        if (allowMethods) {
            var resetPoint = GetResetPoint();
            var returnType = ParseType();

            if (returnType.kind != SyntaxKind.EmptyName && !returnType.containsDiagnosticsNoDirectives) {
                if (PeekIsPostReturnFunction())
                    return ParseMethodDeclaration(attributeLists, modifiers, returnType);
            }

            Reset(resetPoint);
        }

        var identifier = Match(SyntaxKind.IdentifierToken, SyntaxKind.EqualsToken, SyntaxKind.CommaToken);
        var equalsValue = currentToken.kind == SyntaxKind.EqualsToken ? ParseEqualsValueClause() : null;

        SyntaxToken comma = null;

        if (currentToken.kind == SyntaxKind.CommaToken)
            comma = EatToken();
        else
            definitivelyLastMember = true;

        return SyntaxFactory.EnumMemberDeclaration(attributeLists, modifiers, identifier, equalsValue, comma);
    }

    private MemberDeclarationSyntax ParseClassDeclaration(
        SyntaxList<AttributeListSyntax> attributeLists,
        SyntaxList<SyntaxToken> modifiers) {
        var keyword = EatToken();
        var identifier = Match(SyntaxKind.IdentifierToken, SyntaxKind.OpenBraceToken);
        var templateParameterList = currentToken.kind == SyntaxKind.LessThanToken
            ? ParseTemplateParameterList()
            : null;
        var baseType = currentToken.kind == SyntaxKind.ExtendsKeyword
            ? ParseBaseType()
            : null;
        var interfaceList = currentToken.kind == SyntaxKind.ImplementsKeyword
            ? ParseInterfaceList()
            : null;
        var constraintClauseList = currentToken.kind == SyntaxKind.WhereKeyword
            ? ParseTemplateConstraintClauseList()
            : null;

        if (currentToken.kind == SyntaxKind.SemicolonToken) {
            var semicolon = EatToken();
            var saved = _context;
            _context |= ParserContext.InClassDefinition;
            var members = ParseTypeMembers(ref semicolon);
            _context = saved;

            return SyntaxFactory.FileScopedClassDeclaration(
                attributeLists,
                modifiers,
                keyword,
                identifier,
                templateParameterList,
                baseType,
                interfaceList,
                constraintClauseList,
                semicolon,
                null,
                members,
                null
            );
        } else {
            var openBrace = MatchOpenBrace();
            var saved = _context;
            _context |= ParserContext.InClassDefinition;
            var members = ParseTypeMembers(ref openBrace);
            _context = saved;
            var closeBrace = MatchCloseBrace();

            return SyntaxFactory.ClassDeclaration(
                attributeLists,
                modifiers,
                keyword,
                identifier,
                templateParameterList,
                baseType,
                interfaceList,
                constraintClauseList,
                openBrace,
                members,
                closeBrace
            );
        }
    }

    private InterfaceDeclarationSyntax ParseInterfaceDeclaration(
        SyntaxList<AttributeListSyntax> attributeLists,
        SyntaxList<SyntaxToken> modifiers) {
        var keyword = EatToken();
        var identifier = Match(SyntaxKind.IdentifierToken, SyntaxKind.OpenBraceToken);
        var templateParameterList = currentToken.kind == SyntaxKind.LessThanToken
            ? ParseTemplateParameterList()
            : null;
        var interfaceList = currentToken.kind == SyntaxKind.ImplementsKeyword
            ? ParseInterfaceList()
            : null;
        var constraintClauseList = currentToken.kind == SyntaxKind.WhereKeyword
            ? ParseTemplateConstraintClauseList()
            : null;

        var openBrace = MatchOpenBrace();
        var saved = _context;
        _context |= ParserContext.InInterfaceDefinition;
        var members = ParseTypeMembers(ref openBrace);
        _context = saved;
        var closeBrace = MatchCloseBrace();

        return SyntaxFactory.InterfaceDeclaration(
            attributeLists,
            modifiers,
            keyword,
            identifier,
            templateParameterList,
            interfaceList,
            constraintClauseList,
            openBrace,
            members,
            closeBrace
        );
    }

    private BaseTypeSyntax ParseBaseType() {
        var extendsKeyword = Match(SyntaxKind.ExtendsKeyword, SyntaxKind.IdentifierToken, SyntaxKind.GlobalKeyword);
        var baseType = ParseType(allowNoFollowUp: true);
        return SyntaxFactory.BaseType(extendsKeyword, baseType);
    }

    private InterfaceListSyntax ParseInterfaceList() {
        var keyword = Match(SyntaxKind.ImplementsKeyword, SyntaxKind.IdentifierToken, SyntaxKind.GlobalKeyword);
        var interfaces = ParseTypeList();
        return SyntaxFactory.InterfaceList(keyword, interfaces);
    }

    private SeparatedSyntaxList<TypeSyntax> ParseTypeList() {
        var nodesAndSeparators = _pool.Allocate<BelteSyntaxNode>();
        nodesAndSeparators.Add(ParseType(allowNoFollowUp: true));

        while (currentToken.kind == SyntaxKind.CommaToken) {
            nodesAndSeparators.Add(EatToken());
            nodesAndSeparators.Add(ParseType(allowNoFollowUp: true));
        }

        return _pool.ToSeparatedListAndFree<TypeSyntax>(nodesAndSeparators);
    }

    private TemplateConstraintClauseListSyntax ParseTemplateConstraintClauseList() {
        var whereKeyword = Match(SyntaxKind.WhereKeyword, SyntaxKind.OpenBraceToken);
        var openBrace = MatchOpenBrace();
        var constraintClauses = _pool.Allocate<TemplateConstraintClauseSyntax>();

        var lastTokenPosition = -1;

        while (IsMakingProgress(ref lastTokenPosition)) {
            if (currentToken.kind is not SyntaxKind.CloseBraceToken and not SyntaxKind.EndOfFileToken) {
                var constraintClause = ParseTemplateConstraintClause();
                constraintClauses.Add(constraintClause);
            }
        }

        var closeBrace = MatchCloseBrace();

        return SyntaxFactory.TemplateConstraintClauseList(
            whereKeyword,
            openBrace,
            _pool.ToListAndFree(constraintClauses),
            closeBrace
        );
    }

    private TemplateConstraintClauseSyntax ParseTemplateConstraintClause() {
        TemplateExtendsConstraintClauseSyntax extendsConstraint = null;
        TemplateImplementsConstraintClauseSyntax implementsConstraint = null;
        TemplateIsConstraintClauseSyntax isConstraint = null;
        TemplateSimpleHasConstraintClauseSyntax simpleHasConstraint = null;
        TemplateComplexHasConstraintClauseSyntax complexHasConstraint = null;
        ExpressionStatementSyntax expressionConstraint = null;

        if (Peek(1).kind == SyntaxKind.ExtendsKeyword)
            extendsConstraint = ParseTemplateExtendsConstraintClause();
        else if (Peek(1).kind == SyntaxKind.ImplementsKeyword)
            implementsConstraint = ParseTemplateImplementsConstraintClause();
        else if (Peek(1).kind == SyntaxKind.IsKeyword)
            isConstraint = ParseTemplateIsConstraintClause();
        else if (Peek(1).contextualKind == SyntaxKind.HasKeyword)
            (simpleHasConstraint, complexHasConstraint) = ParseTemplateHasConstraintClause();
        else
            expressionConstraint = (ExpressionStatementSyntax)ParseExpressionStatement();

        return SyntaxFactory.TemplateConstraintClause(
            extendsConstraint,
            implementsConstraint,
            isConstraint,
            simpleHasConstraint,
            complexHasConstraint,
            expressionConstraint
        );
    }

    private TemplateExtendsConstraintClauseSyntax ParseTemplateExtendsConstraintClause() {
        var name = ParseIdentifierName();
        var extendsKeyword = Match(SyntaxKind.ExtendsKeyword, SyntaxKind.IdentifierToken, SyntaxKind.GlobalKeyword);
        var type = ParseType(allowNoFollowUp: true);
        var semicolon = EatToken(SyntaxKind.SemicolonToken);
        return SyntaxFactory.TemplateExtendsConstraintClause(name, extendsKeyword, type, semicolon);
    }

    private TemplateImplementsConstraintClauseSyntax ParseTemplateImplementsConstraintClause() {
        var name = ParseIdentifierName();

        var implementsKeyword = Match(
            SyntaxKind.ImplementsKeyword,
            SyntaxKind.IdentifierToken,
            SyntaxKind.GlobalKeyword
        );

        var types = ParseTypeList();
        var semicolon = EatToken(SyntaxKind.SemicolonToken);

        return SyntaxFactory.TemplateImplementsConstraintClause(name, implementsKeyword, types, semicolon);
    }

    private TemplateIsConstraintClauseSyntax ParseTemplateIsConstraintClause() {
        var name = ParseIdentifierName();
        var isKeyword = Match(SyntaxKind.IsKeyword);

        SyntaxToken keyword;

        if (currentToken.contextualKind == SyntaxKind.NotnullKeyword)
            keyword = ConvertToKeyword(EatToken());
        else if (currentToken.kind == SyntaxKind.ClassKeyword)
            keyword = EatToken();
        else
            keyword = Match(SyntaxKind.StructKeyword);

        var semicolon = EatToken(SyntaxKind.SemicolonToken);
        return SyntaxFactory.TemplateIsConstraintClause(name, isKeyword, keyword, semicolon);
    }

    private (TemplateSimpleHasConstraintClauseSyntax, TemplateComplexHasConstraintClauseSyntax) ParseTemplateHasConstraintClause() {
        var name = ParseIdentifierName();

        var hasKeyword = Match(
            SyntaxKind.HasKeyword,
            SyntaxKind.DefaultKeyword,
            SyntaxKind.ConstructorKeyword,
            contextual: true
        );

        if (currentToken.kind == SyntaxKind.DefaultKeyword ||
            (currentToken.kind == SyntaxKind.ConstructorKeyword && Peek(1).kind != SyntaxKind.OpenParenToken)) {
            var keyword = EatToken();
            var semicolon = EatToken(SyntaxKind.SemicolonToken);
            return (SyntaxFactory.TemplateSimpleHasConstraintClause(name, hasKeyword, keyword, semicolon), null);
        } else {
            var signature = ParseMethodSignatureForHas();
            // Signature includes the semicolon
            return (null, SyntaxFactory.TemplateComplexHasConstraintClause(name, hasKeyword, signature));
        }
    }

    private BaseMethodDeclarationSyntax ParseMethodSignatureForHas() {
        var attributeLists = ParseAttributeLists();
        var modifiers = ParseModifiers();

        if (currentToken.kind == SyntaxKind.ConstructorKeyword) {
            return ParseConstructorDeclaration(
                attributeLists,
                modifiers,
                allowBody: false,
                requireParameterNames: false
            );
        }

        if (currentToken.kind == SyntaxKind.DestructorKeyword)
            return ParseDestructorDeclaration(attributeLists, modifiers, allowBody: false);

        if (currentToken.kind == SyntaxKind.FinalizerKeyword)
            return ParseFinalizerDeclaration(attributeLists, modifiers, allowBody: false);

        if (currentToken.contextualKind is SyntaxKind.ImplicitKeyword or SyntaxKind.ExplicitKeyword) {
            return ParseConversionDeclaration(
                attributeLists,
                modifiers,
                allowBody: false,
                requireParameterNames: false
            );
        }

        var returnType = ParseType();

        if (currentToken.contextualKind == SyntaxKind.OperatorKeyword) {
            return ParseOperatorDeclaration(
                attributeLists,
                modifiers,
                returnType,
                allowBody: false,
                requireParameterNames: false
            );
        }

        if (currentToken.contextualKind == SyntaxKind.LiteralKeyword) {
            return ParseLiteralOperatorDeclaration(
                attributeLists,
                modifiers,
                returnType,
                allowBody: false,
                requireParameterNames: false
            );
        }

        return ParseMethodDeclaration(
            attributeLists,
            modifiers,
            returnType,
            allowBody: false,
            requireParameterNames: false
        );
    }

    private ConstructorDeclarationSyntax ParseConstructorDeclaration(
        SyntaxList<AttributeListSyntax> attributeLists,
        SyntaxList<SyntaxToken> modifiers,
        bool allowBody = true,
        bool requireParameterNames = true) {
        var constructorKeyword = EatToken();
        var parameterList = ParseParameterList(requireParameterNames);
        var implicitKeyword = currentToken.contextualKind == SyntaxKind.ImplicitKeyword
            ? ConvertToKeyword(EatToken())
            : null;
        var specifierList = ParseSpecifierList();
        var constructorInitializer = currentToken.kind == SyntaxKind.ColonToken ? ParseConstructorInitializer() : null;
        var (body, semicolon) = allowBody ? ParseMethodBodyOrSemicolon() : (null, EatToken(SyntaxKind.SemicolonToken));

        return SyntaxFactory.ConstructorDeclaration(
            attributeLists,
            modifiers,
            constructorKeyword,
            parameterList,
            implicitKeyword,
            specifierList,
            constructorInitializer,
            body,
            semicolon
        );
    }

    private DestructorDeclarationSyntax ParseDestructorDeclaration(
        SyntaxList<AttributeListSyntax> attributeLists,
        SyntaxList<SyntaxToken> modifiers,
        bool allowBody = true) {
        var destructorKeyword = EatToken();

        var parameterList = SyntaxFactory.ParameterList(
            EatToken(SyntaxKind.OpenParenToken),
            default,
            Match(SyntaxKind.CloseParenToken, SyntaxKind.OpenBraceToken)
        );

        var specifierList = ParseSpecifierList();

        var (body, semicolon) = allowBody ? ParseMethodBodyOrSemicolon() : (null, EatToken(SyntaxKind.SemicolonToken));

        return SyntaxFactory.DestructorDeclaration(
            attributeLists,
            modifiers,
            destructorKeyword,
            parameterList,
            null,
            specifierList,
            body,
            semicolon
        );
    }

    private FinalizerDeclarationSyntax ParseFinalizerDeclaration(
        SyntaxList<AttributeListSyntax> attributeLists,
        SyntaxList<SyntaxToken> modifiers,
        bool allowBody = true) {
        var finalizerKeyword = EatToken();

        var parameterList = SyntaxFactory.ParameterList(
            EatToken(SyntaxKind.OpenParenToken),
            default,
            Match(SyntaxKind.CloseParenToken, SyntaxKind.OpenBraceToken)
        );

        var specifierList = ParseSpecifierList();

        var (body, semicolon) = allowBody ? ParseMethodBodyOrSemicolon() : (null, EatToken(SyntaxKind.SemicolonToken));

        return SyntaxFactory.FinalizerDeclaration(
            attributeLists,
            modifiers,
            finalizerKeyword,
            parameterList,
            null,
            specifierList,
            body,
            semicolon
        );
    }

    private ConstructorInitializerSyntax ParseConstructorInitializer() {
        var colon = Match(SyntaxKind.ColonToken, SyntaxKind.ThisKeyword, SyntaxKind.BaseKeyword);
        var thisOrBaseKeyword = MatchTwo(SyntaxKind.ThisKeyword, SyntaxKind.BaseKeyword);
        var argumentList = ParseArgumentList();

        return SyntaxFactory.ConstructorInitializer(colon, thisOrBaseKeyword, argumentList);
    }

    private MethodDeclarationSyntax ParseMethodDeclaration(
        SyntaxList<AttributeListSyntax> attributeLists,
        SyntaxList<SyntaxToken> modifiers,
        TypeSyntax returnType,
        bool allowBody = true,
        bool requireParameterNames = true) {
        var (explicitInterfaceSpecifier, identifier) = ParseMemberName(SyntaxKind.OpenParenToken);
        var templateParameterList = currentToken.kind == SyntaxKind.LessThanToken
            ? ParseTemplateParameterList()
            : null;
        var parameterList = ParseParameterList(requireParameterNames);
        var implicitKeyword = currentToken.contextualKind == SyntaxKind.ImplicitKeyword
            ? ConvertToKeyword(EatToken())
            : null;
        var specifierList = ParseSpecifierList();
        var constraintClauseList = currentToken.kind == SyntaxKind.WhereKeyword
            ? ParseTemplateConstraintClauseList()
            : null;
        var initClause = currentToken.contextualKind == SyntaxKind.InitializesKeyword
            ? ParseInitConstraintClause()
            : null;

        var (body, semicolon) = allowBody ? ParseMethodBodyOrSemicolon() : (null, EatToken(SyntaxKind.SemicolonToken));

        var stateClause = currentToken.contextualKind == SyntaxKind.StateKeyword ? ParseStateClause() : null;
        var reverseClause = currentToken.kind == SyntaxKind.ReverseKeyword ? ParseReverseClause() : null;

        return SyntaxFactory.MethodDeclaration(
            attributeLists,
            modifiers,
            returnType,
            explicitInterfaceSpecifier,
            identifier,
            templateParameterList,
            parameterList,
            implicitKeyword,
            specifierList,
            constraintClauseList,
            initClause,
            body,
            semicolon,
            stateClause,
            reverseClause
        );
    }

    private (BlockStatementSyntax, SyntaxToken) ParseMethodBodyOrSemicolon() {
        BlockStatementSyntax body = null;
        SyntaxToken semicolon = null;

        if (currentToken.kind == SyntaxKind.SemicolonToken)
            semicolon = EatToken();
        else
            body = ParseBlockStatement();

        return (body, semicolon);
    }

    private SyntaxList<SyntaxToken> ParseSpecifierList() {
        var specifiers = _pool.Allocate<SyntaxToken>();

        while (true) {
            if (IsContextualSpecifier(currentToken.contextualKind))
                specifiers.Add(ConvertToKeyword(EatToken()));
            else
                break;
        }

        return _pool.ToListAndFree(specifiers);
    }

    private bool IsContextualSpecifier(SyntaxKind syntaxKind) {
        switch (syntaxKind) {
            case SyntaxKind.NoallocKeyword:
            case SyntaxKind.NothrowKeyword:
            case SyntaxKind.MemoizeKeyword:
            case SyntaxKind.PureKeyword:
            case SyntaxKind.ExpandKeyword:
                return true;
            default:
                return false;
        }
    }

    private (ExplicitInterfaceSpecifierSyntax, SyntaxToken) ParseMemberName(
        SyntaxKind? nextWanted = null,
        SyntaxKind? nextWantedAlternative = null) {
        if (currentToken.kind != SyntaxKind.IdentifierToken) {
            var identifier = Match(SyntaxKind.IdentifierToken, nextWanted, nextWantedAlternative);
            return (null, identifier);
        }

        // TODO Allow any other kinds of names?
        var name = ParseSimpleName();

        if (name is IdentifierNameSyntax identifierName && currentToken.kind != SyntaxKind.PeriodToken)
            return (null, identifierName.identifier);

        var period = Match(SyntaxKind.PeriodToken, SyntaxKind.IdentifierToken);
        var actualIdentifier = Match(SyntaxKind.IdentifierToken, nextWanted, nextWantedAlternative);

        return (SyntaxFactory.ExplicitInterfaceSpecifier(name, period), actualIdentifier);
    }

    private (ExplicitInterfaceSpecifierSyntax, SyntaxToken) ParseOperatorMemberName(
        SyntaxKind? nextWanted = null,
        SyntaxKind? nextWantedAlternative = null) {
        if (currentToken.contextualKind == SyntaxKind.OperatorKeyword) {
            // Allow `operator.operator` where the first one is the interface name
            // Allow `operator<type>.operator` where the first one is the interface name
            // Don't allow operator<type> operator as that is more likely a misshapen template
            if (Peek(1).kind == SyntaxKind.LessThanToken ||
                (Peek(1).kind == SyntaxKind.PeriodToken && Peek(2).contextualKind == SyntaxKind.OperatorKeyword)) {
                NameSyntax specifierIdentifier;
                var resetPoint = GetResetPoint();

                if (Peek(1).kind == SyntaxKind.PeriodToken)
                    specifierIdentifier = SyntaxFactory.IdentifierName(EatToken());
                else
                    specifierIdentifier = ParseSimpleName();

                if (currentToken.kind == SyntaxKind.PeriodToken) {
                    var explicitInterfaceSpecifier = SyntaxFactory.ExplicitInterfaceSpecifier(
                        specifierIdentifier,
                        EatToken()
                    );

                    var operatorKeyword = Match(
                        SyntaxKind.OperatorKeyword,
                        nextWanted,
                        nextWantedAlternative,
                        contextual: true
                    );

                    return (explicitInterfaceSpecifier, operatorKeyword);
                } else {
                    Reset(resetPoint);
                }
            }

            return (null, ConvertToKeyword(EatToken()));
        }

        if (currentToken.kind != SyntaxKind.IdentifierToken) {
            var operatorKeyword = Match(SyntaxKind.OperatorKeyword, nextWanted, contextual: true);
            return (null, operatorKeyword);
        }

        // TODO Allow any other kinds of names?
        var name = ParseSimpleName();
        var period = Match(SyntaxKind.PeriodToken, SyntaxKind.IdentifierToken);
        var actualKeyword = Match(SyntaxKind.OperatorKeyword, nextWanted, contextual: true);

        return (SyntaxFactory.ExplicitInterfaceSpecifier(name, period), actualKeyword);
    }

    private InitConstraintClauseSyntax ParseInitConstraintClause() {
        var keyword = ConvertToKeyword(EatToken());
        var openParenthesis = MatchOpenParen();
        var names = ParseIdentifierList();
        var closeParenthesis = MatchCloseParen();
        return SyntaxFactory.InitConstraintClause(keyword, openParenthesis, names, closeParenthesis);
    }

    private SeparatedSyntaxList<IdentifierNameSyntax> ParseIdentifierList() {
        var nodesAndSeparators = _pool.Allocate<BelteSyntaxNode>();
        nodesAndSeparators.Add(ParseIdentifierName());

        while (currentToken.kind == SyntaxKind.CommaToken) {
            nodesAndSeparators.Add(EatToken());
            nodesAndSeparators.Add(ParseIdentifierName());
        }

        return _pool.ToSeparatedListAndFree<IdentifierNameSyntax>(nodesAndSeparators);
    }

    private StateClauseSyntax ParseStateClause() {
        var keyword = ConvertToKeyword(EatToken());
        var openParenthesis = MatchOpenParen();
        var type = ParseType(allowRef: false);
        var closeParenthesis = MatchCloseParen();
        var body = ParseBlockStatement();
        return SyntaxFactory.StateClause(keyword, openParenthesis, type, closeParenthesis, body);
    }

    private ReverseClauseSyntax ParseReverseClause() {
        var keyword = EatToken();

        SyntaxToken openParenthesis = null;
        TypeSyntax type = null;
        SyntaxToken identifier = null;
        SyntaxToken closeParenthesis = null;

        if (currentToken.kind == SyntaxKind.OpenParenToken) {
            openParenthesis = MatchOpenParen();

            // TODO Error recovery in cases like `reverse ()` or `reverse (a {` could be better
            if (currentToken.kind == SyntaxKind.IdentifierToken && Peek(1).kind == SyntaxKind.CloseParenToken) {
                identifier = EatToken();
                closeParenthesis = MatchCloseParen();
            } else {
                type = ParseType();
                identifier = Match(SyntaxKind.IdentifierToken, SyntaxKind.CloseParenToken);
                closeParenthesis = MatchCloseParen();
            }
        }

        var body = ParseBlockStatement();

        return SyntaxFactory.ReverseClause(keyword, openParenthesis, type, identifier, closeParenthesis, body);
    }

    private LiteralOperatorDeclarationSyntax ParseLiteralOperatorDeclaration(
        SyntaxList<AttributeListSyntax> attributeLists,
        SyntaxList<SyntaxToken> modifiers,
        TypeSyntax returnType,
        bool allowBody = true,
        bool requireParameterNames = true) {
        var literalKeyword = Match(SyntaxKind.LiteralKeyword, contextual: true);
        var suffix = Match(SyntaxKind.IdentifierToken);
        var parameterList = ParseParameterList(requireParameterNames);
        var specifierList = ParseSpecifierList();
        var (body, semicolon) = allowBody ? ParseMethodBodyOrSemicolon() : (null, EatToken(SyntaxKind.SemicolonToken));

        return SyntaxFactory.LiteralOperatorDeclaration(
            attributeLists,
            modifiers,
            returnType,
            literalKeyword,
            suffix,
            parameterList,
            null,
            specifierList,
            body,
            semicolon
        );
    }

    private OperatorDeclarationSyntax ParseOperatorDeclaration(
        SyntaxList<AttributeListSyntax> attributeLists,
        SyntaxList<SyntaxToken> modifiers,
        TypeSyntax returnType,
        bool allowBody = true,
        bool requireParameterNames = true) {
        var (explicitInterfaceSpecifier, operatorKeyword) = ParseOperatorMemberName();

        TemplateParameterListSyntax templateParameterList = null;

        // Treat `operator <(` as the operator `<` with the beginning of the parameter list
        if (currentToken.kind == SyntaxKind.LessThanToken &&
            Peek(1).kind is not SyntaxKind.OpenParenToken and not SyntaxKind.LessThanToken) {
            templateParameterList = ParseTemplateParameterList();
        }

        var operatorToken = ParseOperatorDeclarationToken();
        var opKind = operatorToken.kind;

        var rightOperatorToken = operatorToken.kind == SyntaxKind.OpenBracketToken
            ? Match(SyntaxKind.CloseBracketToken, SyntaxKind.OpenParenToken)
            : null;

        var parameterList = ParseParameterList(requireParameterNames);

        var specifierList = ParseSpecifierList();

        var constraintClauseList = currentToken.kind == SyntaxKind.WhereKeyword
            ? ParseTemplateConstraintClauseList()
            : null;

        var (body, semicolon) = allowBody ? ParseMethodBodyOrSemicolon() : (null, EatToken(SyntaxKind.SemicolonToken));

        switch (parameterList.parameters.Count) {
            case 1:
                if (!operatorToken.isFabricated && !SyntaxFacts.IsOverloadableUnaryOperator(opKind) &&
                    !SyntaxFacts.IsOverloadableMethod(operatorToken) &&
                    !SyntaxFacts.IsOverloadableCompoundAssignmentOperator(opKind)) {
                    operatorToken = AddDiagnostic(
                        operatorToken,
                        Error.ExpectedOverloadableUnaryOperator()
                    );
                }

                break;
            case 2:
                if (!operatorToken.isFabricated && !SyntaxFacts.IsOverloadableBinaryOperator(opKind)) {
                    operatorToken = AddDiagnostic(
                        operatorToken,
                        Error.ExpectedOverloadableBinaryOperator()
                    );
                }

                break;
            default:
                if (operatorToken.isFabricated) {
                    operatorToken = AddDiagnostic(
                        operatorToken,
                        Error.ExpectedOverloadableOperator()
                    );
                } else if (SyntaxFacts.IsOverloadableBinaryOperator(opKind)) {
                    operatorToken = AddDiagnostic(
                        operatorToken,
                        Error.IncorrectBinaryOperatorArgs(SyntaxFacts.GetText(opKind))
                    );
                } else if (SyntaxFacts.IsOverloadableUnaryOperator(opKind) ||
                    SyntaxFacts.IsOverloadableMethod(operatorToken)) {
                    if (opKind is not (SyntaxKind.PlusPlusToken or SyntaxKind.MinusMinusToken) ||
                        parameterList.parameters.Count != 0) {
                        operatorToken = AddDiagnostic(
                            operatorToken,
                            Error.IncorrectUnaryOperatorArgs(SyntaxFacts.GetText(opKind) ?? operatorToken.text)
                        );
                    }
                } else if (SyntaxFacts.IsOverloadableCompoundAssignmentOperator(opKind)) {
                    operatorToken = AddDiagnostic(
                        operatorToken,
                        Error.IncorrectCompoundOperatorArgs(SyntaxFacts.GetText(opKind))
                    );
                } else {
                    operatorToken = AddDiagnostic(
                        operatorToken,
                        Error.ExpectedOverloadableOperator()
                    );
                }

                break;
        }

        return SyntaxFactory.OperatorDeclaration(
            attributeLists,
            modifiers,
            returnType,
            explicitInterfaceSpecifier,
            operatorKeyword,
            templateParameterList,
            operatorToken,
            rightOperatorToken,
            parameterList,
            null,
            specifierList,
            constraintClauseList,
            body,
            semicolon
        );
    }

    private SyntaxToken ParseOperatorDeclarationToken() {
        var tokensToCombine = 1;
        var combinedTokenKind = currentToken.kind;

        if (currentToken.kind == SyntaxKind.GreaterThanToken &&
            Peek(1).kind is SyntaxKind.GreaterThanToken or SyntaxKind.GreaterThanEqualsToken &&
            NoTriviaBetween(currentToken, Peek(1))) {
            if (Peek(1).kind == SyntaxKind.GreaterThanToken) {
                if (Peek(2).kind is SyntaxKind.GreaterThanToken or SyntaxKind.GreaterThanEqualsToken &&
                    NoTriviaBetween(Peek(1), Peek(2))) {
                    if (Peek(2).kind == SyntaxKind.GreaterThanToken) {
                        tokensToCombine = 3;
                        combinedTokenKind = SyntaxKind.GreaterThanGreaterThanGreaterThanToken;
                    }
                } else {
                    tokensToCombine = 2;
                    combinedTokenKind = SyntaxKind.GreaterThanGreaterThanToken;
                }
            }
        } else if (currentToken.kind == SyntaxKind.AsteriskToken &&
            Peek(1).kind == SyntaxKind.AsteriskToken &&
            NoTriviaBetween(currentToken, Peek(1))) {
            tokensToCombine = 2;
            combinedTokenKind = SyntaxKind.AsteriskAsteriskToken;
        }

        var operatorToken = EatToken();

        if (tokensToCombine == 2) {
            var operatorToken2 = EatToken();

            operatorToken = SyntaxFactory.Token(
                operatorToken.GetLeadingTrivia(),
                combinedTokenKind,
                operatorToken2.GetTrailingTrivia()
            );
        } else if (tokensToCombine == 3) {
            EatToken();
            var operatorToken2 = EatToken();

            operatorToken = SyntaxFactory.Token(
                operatorToken.GetLeadingTrivia(),
                combinedTokenKind,
                operatorToken2.GetTrailingTrivia()
            );
        } else if (tokensToCombine != 1) {
            throw ExceptionUtilities.Unreachable();
        }

        return operatorToken;
    }

    private ConversionDeclarationSyntax ParseConversionDeclaration(
        SyntaxList<AttributeListSyntax> attributeLists,
        SyntaxList<SyntaxToken> modifiers,
        bool allowBody = true,
        bool requireParameterNames = true) {
        var implicitOrExplicitKeyword = MatchTwo(
            SyntaxKind.ImplicitKeyword,
            SyntaxKind.ExplicitKeyword,
            contextual: true
        );

        var (explicitInterfaceSpecifier, operatorKeyword) = ParseOperatorMemberName(
            SyntaxKind.IdentifierToken,
            SyntaxKind.LessThanToken
        );

        var templateParameterList = currentToken.kind == SyntaxKind.LessThanToken
            ? ParseTemplateParameterList()
            : null;

        var type = ParseType(false);
        var parameterList = ParseParameterList(requireParameterNames);

        var specifierList = ParseSpecifierList();

        var constraintClauseList = currentToken.kind == SyntaxKind.WhereKeyword
            ? ParseTemplateConstraintClauseList()
            : null;

        var (body, semicolon) = allowBody ? ParseMethodBodyOrSemicolon() : (null, EatToken(SyntaxKind.SemicolonToken));

        if (parameterList.parameters.Count != 1) {
            operatorKeyword = AddDiagnostic(
                operatorKeyword,
                Error.ExpectedOverloadableUnaryOperator()
            );
        }

        return SyntaxFactory.ConversionDeclaration(
            attributeLists,
            modifiers,
            implicitOrExplicitKeyword,
            explicitInterfaceSpecifier,
            operatorKeyword,
            templateParameterList,
            type,
            parameterList,
            null,
            specifierList,
            constraintClauseList,
            body,
            semicolon
        );
    }

    private PropertyDeclarationSyntax ParsePropertyDeclaration(
        SyntaxList<AttributeListSyntax> attributeLists,
        SyntaxList<SyntaxToken> modifiers) {
        var propertyKeyword = ConvertToKeyword(EatToken());
        var type = ParseType();
        var (explicitInterfaceSpecifier, identifier) = ParseMemberName(
            SyntaxKind.OpenBraceToken,
            SyntaxKind.EqualsGreaterThanToken
        );

        AccessorListSyntax accessorList;
        ArrowExpressionClauseSyntax arrowExpressionClause;
        EqualsValueClauseSyntax initializer;
        SyntaxToken semicolon;

        var saved = _context;
        _context |= ParserContext.InPropertyAccessor;

        if (currentToken.kind == SyntaxKind.EqualsGreaterThanToken) {
            arrowExpressionClause = ParseArrowExpressionClause();
            semicolon = EatToken(SyntaxKind.SemicolonToken);
            initializer = null;
            accessorList = null;
        } else {
            accessorList = ParseAccessorList();
            arrowExpressionClause = null;

            if (currentToken.kind == SyntaxKind.EqualsToken) {
                initializer = ParseEqualsValueClause();
                semicolon = EatToken(SyntaxKind.SemicolonToken);
            } else {
                initializer = null;
                semicolon = null;
            }
        }

        _context = saved;

        return SyntaxFactory.PropertyDeclaration(
            attributeLists,
            modifiers,
            propertyKeyword,
            type,
            explicitInterfaceSpecifier,
            identifier,
            accessorList,
            arrowExpressionClause,
            initializer,
            semicolon
        );
    }

    private ArrowExpressionClauseSyntax ParseArrowExpressionClause() {
        var arrow = EatToken();
        var expression = ParseExpression();
        return SyntaxFactory.ArrowExpressionClause(arrow, expression);
    }

    private AccessorListSyntax ParseAccessorList() {
        var openBrace = MatchOpenBrace();

        var builder = _pool.Allocate<AccessorDeclarationSyntax>();

        while (true) {
            if (currentToken.kind == SyntaxKind.CloseBraceToken) {
                break;
            } else if (IsPossibleAccessor()) {
                var acc = ParseAccessorDeclaration();
                builder.Add(acc);
            } else if (SkipBadAccessorListTokens(ref openBrace, builder, Error.GetOrSetExpected())) {
                break;
            }
        }

        var closeBrace = MatchCloseBrace();

        return SyntaxFactory.AccessorList(openBrace, _pool.ToListAndFree(builder), closeBrace);
    }

    private AccessorDeclarationSyntax ParseAccessorDeclaration() {
        if (_isIncrementalAndFactoryContextMatches && currentNode.kind == SyntaxKind.AccessorDeclaration)
            return (AccessorDeclarationSyntax)EatNode();

        var attributeLists = ParseAttributeLists();
        var modifiers = ParseModifiers();

        var keyword = MatchTwo(SyntaxKind.GetKeyword, SyntaxKind.SetKeyword, contextual: true);

        BlockStatementSyntax body;
        ArrowExpressionClauseSyntax arrowExpressionClause;
        SyntaxToken semicolon;

        if (currentToken.kind == SyntaxKind.EqualsGreaterThanToken) {
            arrowExpressionClause = ParseArrowExpressionClause();
            semicolon = EatToken(SyntaxKind.SemicolonToken);
            body = null;
        } else {
            body = ParseBlockStatement();
            arrowExpressionClause = null;
            semicolon = null;
        }

        return SyntaxFactory.AccessorDeclaration(
            attributeLists,
            modifiers,
            keyword,
            body,
            arrowExpressionClause,
            semicolon
        );
    }

    private bool IsPossibleAccessor() {
        return currentToken.kind == SyntaxKind.IdentifierToken
            || IsPossibleAttributeDeclaration()
            || IsAccessorKind(currentToken.contextualKind)
            || currentToken.kind == SyntaxKind.OpenBraceToken
            || currentToken.kind == SyntaxKind.SemicolonToken;
    }

    private bool SkipBadAccessorListTokens(
        ref SyntaxToken openBrace,
        SyntaxListBuilder<AccessorDeclarationSyntax> list,
        Diagnostic error) {
        return SkipBadListTokensWithError(
            ref openBrace,
            list,
            static p => p.currentToken.kind != SyntaxKind.CloseBraceToken && !p.IsPossibleAccessor(),
            static p => p.IsTerminator(),
            error
        );
    }

    private bool SkipBadListTokensWithError<T, TNode>(
        ref T startToken,
        SyntaxListBuilder<TNode> list,
        Func<LanguageParser, bool> isNotExpectedFunction,
        Func<LanguageParser, bool> abortFunction,
        Diagnostic error)
        where T : BelteSyntaxNode
        where TNode : BelteSyntaxNode {
        var action = SkipBadListTokensWithErrorHelper(
            list,
            isNotExpectedFunction,
            abortFunction,
            error,
            out var trailingTrivia
        );

        if (trailingTrivia is not null)
            startToken = AddTrailingSkippedSyntax(startToken, trailingTrivia);

        return action;
    }

    private bool SkipBadListTokensWithErrorHelper<TNode>(
        SyntaxListBuilder<TNode> list,
        Func<LanguageParser, bool> isNotExpectedFunction,
        Func<LanguageParser, bool> abortFunction,
        Diagnostic error,
        out GreenNode trailingTrivia) where TNode : BelteSyntaxNode {
        if (list.Count == 0) {
            return SkipBadTokensWithError(isNotExpectedFunction, abortFunction, error, out trailingTrivia);
        } else {
            var action = SkipBadTokensWithError(
                isNotExpectedFunction,
                abortFunction,
                error,
                out var lastItemTrailingTrivia
            );

            if (lastItemTrailingTrivia is not null)
                AddTrailingSkippedSyntax(list, lastItemTrailingTrivia);

            trailingTrivia = null;
            return action;
        }
    }

    private bool SkipBadTokensWithError(
        Func<LanguageParser, bool> isNotExpectedFunction,
        Func<LanguageParser, bool> abortFunction,
        Diagnostic error,
        out GreenNode trailingTrivia) {
        var nodes = _pool.Allocate();
        var first = true;
        var action = false;

        while (isNotExpectedFunction(this)) {
            if (abortFunction(this)) {
                action = true;
                break;
            }

            var token = (first && !currentToken.containsDiagnostics)
                ? EatTokenWithPrejudice(error)
                : EatToken();

            first = false;
            nodes.Add(token);
        }

        trailingTrivia = _pool.ToTokenListAndFree(nodes).node;
        return action;
    }

    private bool IsAccessorKind(SyntaxKind kind) {
        return kind is SyntaxKind.GetKeyword or SyntaxKind.SetKeyword;
    }

    private StatementSyntax ParseLocalFunctionDeclaration(
        SyntaxList<AttributeListSyntax> attributeLists,
        SyntaxList<SyntaxToken> modifiers,
        TypeSyntax returnType) {
        var identifier = Match(SyntaxKind.IdentifierToken, SyntaxKind.OpenParenToken, SyntaxKind.LessThanToken);
        var templateParameterList = currentToken.kind == SyntaxKind.LessThanToken
            ? ParseTemplateParameterList()
            : null;
        var parameterList = ParseParameterList();
        var implicitKeyword = currentToken.contextualKind == SyntaxKind.ImplicitKeyword
            ? ConvertToKeyword(EatToken())
            : null;
        var specifierList = ParseSpecifierList();
        var constraintClauseList = currentToken.kind == SyntaxKind.WhereKeyword
            ? ParseTemplateConstraintClauseList()
            : null;
        var body = ParseBlockStatement();

        return SyntaxFactory.LocalFunctionStatement(
            attributeLists,
            modifiers,
            returnType,
            identifier,
            templateParameterList,
            parameterList,
            implicitKeyword,
            specifierList,
            constraintClauseList,
            body
        );
    }

    private DeclarationModifiers GetModifier(SyntaxToken token) {
        return token.kind switch {
            SyntaxKind.StaticKeyword => DeclarationModifiers.Static,
            SyntaxKind.ConstKeyword => DeclarationModifiers.Const,
            SyntaxKind.ConstexprKeyword => DeclarationModifiers.ConstExpr,
            SyntaxKind.LowlevelKeyword => DeclarationModifiers.LowLevel,
            SyntaxKind.PublicKeyword => DeclarationModifiers.Public,
            SyntaxKind.InternalKeyword => DeclarationModifiers.Internal,
            SyntaxKind.PrivateKeyword => DeclarationModifiers.Private,
            SyntaxKind.ProtectedKeyword => DeclarationModifiers.Protected,
            SyntaxKind.SealedKeyword => DeclarationModifiers.Sealed,
            SyntaxKind.AbstractKeyword => DeclarationModifiers.Abstract,
            SyntaxKind.VirtualKeyword => DeclarationModifiers.Virtual,
            SyntaxKind.OverrideKeyword => DeclarationModifiers.Override,
            SyntaxKind.NewKeyword => DeclarationModifiers.New,
            SyntaxKind.RefKeyword => DeclarationModifiers.Ref,
            SyntaxKind.ExternKeyword => DeclarationModifiers.Extern,
            SyntaxKind.PinnedKeyword => DeclarationModifiers.Pinned,
            SyntaxKind.OutKeyword => DeclarationModifiers.Out,
            SyntaxKind.FinalKeyword => DeclarationModifiers.Final,
            _ => DeclarationModifiers.None,
        };
    }

    private SyntaxList<SyntaxToken> ParseModifiers() {
        var modifiers = _pool.Allocate<SyntaxToken>();

        while (true) {
            var modifier = GetModifier(currentToken);

            if (modifier is DeclarationModifiers.None or
                            DeclarationModifiers.Ref or
                            DeclarationModifiers.Out) {
                break;
            }

            if (modifier == DeclarationModifiers.Internal &&
                Peek(1).kind is SyntaxKind.PipeToken or SyntaxKind.AmpersandToken &&
                Peek(2).kind == SyntaxKind.ProtectedKeyword) {
                modifiers.Add(EatToken());
                modifiers.Add(EatToken());
                modifiers.Add(EatToken());
            } else {
                modifiers.Add(EatToken());
            }
        }

        return _pool.ToListAndFree(modifiers);
    }

    private SyntaxList<SyntaxToken> ParseParameterModifiers() {
        var modifiers = _pool.Allocate<SyntaxToken>();

        while (true) {
            var modifier = GetModifier(currentToken);

            if (modifier is not DeclarationModifiers.Ref and not
                                DeclarationModifiers.Const and not
                                DeclarationModifiers.Final and not
                                DeclarationModifiers.Out and not
                                DeclarationModifiers.ConstExpr) {
                break;
            }

            modifiers.Add(EatToken());
        }

        return _pool.ToListAndFree(modifiers);
    }

    private ParameterListSyntax ParseParameterList(bool requireParameterNames = true) {
        if (_isIncrementalAndFactoryContextMatches && CanReuseParameterList(currentNode as Syntax.ParameterListSyntax))
            return (ParameterListSyntax)EatNode();

        var openParenthesis = MatchOpenParen();
        var parameters = ParseParameters(requireParameterNames: requireParameterNames);
        var closeParenthesis = MatchCloseParen();

        return SyntaxFactory.ParameterList(openParenthesis, parameters, closeParenthesis);
    }

    private static bool CanReuseParameterList(Syntax.ParameterListSyntax list) {
        if (list is null)
            return false;

        if (list.openParenthesis.isFabricated)
            return false;

        if (list.closeParenthesis.isFabricated)
            return false;

        foreach (var parameter in list.parameters) {
            if (!CanReuseParameter(parameter))
                return false;
        }

        return true;
    }

    private static bool CanReuseParameter(Syntax.ParameterSyntax parameter) {
        if (parameter is null)
            return false;

        if (parameter.defaultValue is not null)
            return false;

        return true;
    }

    private static bool CanReuseBracketedParameterList(Syntax.TemplateParameterListSyntax list) {
        if (list is null)
            return false;

        if (list.openAngleBracket.isFabricated)
            return false;

        if (list.closeAngleBracket.isFabricated)
            return false;

        foreach (var parameter in list.parameters) {
            if (!CanReuseParameter(parameter))
                return false;
        }

        return true;
    }

    private FunctionPointerParameterListSyntax ParseFunctionPointerParameterList() {
        var openParenthesis = MatchOpenParen();
        var parameters = ParseFunctionPointerParameters();
        var closeParenthesis = MatchCloseParen();
        return SyntaxFactory.FunctionPointerParameterList(openParenthesis, parameters, closeParenthesis);
    }

    private TemplateParameterListSyntax ParseTemplateParameterList() {
        if (_isIncrementalAndFactoryContextMatches &&
            CanReuseBracketedParameterList(currentNode as Syntax.TemplateParameterListSyntax)) {
            return (TemplateParameterListSyntax)EatNode();
        }

        var openAngleBracket = Match(SyntaxKind.LessThanToken, SyntaxKind.OpenParenToken);

        _bracketStack.Push(SyntaxKind.GreaterThanToken);
        var saved = _terminatorState;
        _terminatorState |= TerminatorState.IsEndOfTemplateParameterList;
        var parameters = ParseParameters(allowDollarToken: true);
        _terminatorState = saved;
        _bracketStack.Pop();

        var closeAngleBracket = Match(SyntaxKind.GreaterThanToken);

        return SyntaxFactory.TemplateParameterList(openAngleBracket, parameters, closeAngleBracket);
    }

    private SeparatedSyntaxList<ParameterSyntax> ParseParameters(
        bool allowDollarToken = false,
        bool requireParameterNames = true) {
        var nodesAndSeparators = _pool.Allocate<BelteSyntaxNode>();
        var parseNextParameter = true;

        while (parseNextParameter &&
            currentToken.kind != SyntaxKind.CloseParenToken &&
            currentToken.kind != SyntaxKind.EndOfFileToken) {
            var expression = ParseParameter(allowDollarToken, requireParameterNames);
            nodesAndSeparators.Add(expression);

            if (currentToken.kind == SyntaxKind.CommaToken) {
                var comma = EatToken();
                nodesAndSeparators.Add(comma);
            } else {
                parseNextParameter = false;
            }
        }

        return _pool.ToSeparatedListAndFree<ParameterSyntax>(nodesAndSeparators);
    }

    private SeparatedSyntaxList<FunctionPointerParameterSyntax> ParseFunctionPointerParameters() {
        var nodesAndSeparators = _pool.Allocate<BelteSyntaxNode>();
        var parseNextParameter = true;

        while (parseNextParameter &&
            currentToken.kind != SyntaxKind.CloseParenToken &&
            currentToken.kind != SyntaxKind.EndOfFileToken) {
            var expression = ParseFunctionPointerParameter();
            nodesAndSeparators.Add(expression);

            if (currentToken.kind == SyntaxKind.CommaToken) {
                var comma = EatToken();
                nodesAndSeparators.Add(comma);
            } else {
                parseNextParameter = false;
            }
        }

        return _pool.ToSeparatedListAndFree<FunctionPointerParameterSyntax>(nodesAndSeparators);
    }

    private ParameterSyntax ParseParameter(bool allowDollarToken = false, bool requireParameterName = true) {
        if (_isIncrementalAndFactoryContextMatches && CanReuseParameter(currentNode as Syntax.ParameterSyntax))
            return (ParameterSyntax)EatNode();

        var attributes = ParseAttributeLists();
        var modifiers = ParseParameterModifiers();
        var type = ParseType(false);
        var dollar = allowDollarToken ? EatIfMatch(SyntaxKind.DollarToken) : null;

        var identifier = !requireParameterName && currentToken.kind != SyntaxKind.IdentifierToken
            ? null
            : Match(SyntaxKind.IdentifierToken, SyntaxKind.EqualsToken);

        var defaultValue = currentToken.kind == SyntaxKind.EqualsToken
            ? ParseEqualsValueClause()
            : null;

        return SyntaxFactory.Parameter(attributes, modifiers, type, dollar, identifier, defaultValue);
    }

    private FunctionPointerParameterSyntax ParseFunctionPointerParameter() {
        var attributes = ParseAttributeLists();
        var modifiers = ParseParameterModifiers();
        var type = ParseType(false);
        var identifier = EatIfMatch(SyntaxKind.IdentifierToken);

        return SyntaxFactory.FunctionPointerParameter(attributes, modifiers, type, identifier);
    }

    private SyntaxList<MemberDeclarationSyntax> ParseFieldList() {
        var fieldDeclarations = _pool.Allocate<MemberDeclarationSyntax>();

        while (currentToken.kind is not SyntaxKind.CloseBraceToken and not SyntaxKind.EndOfFileToken) {
            var attributeLists = ParseAttributeLists();
            var modifiers = ParseModifiers();

            var field = currentToken.kind == SyntaxKind.UnionKeyword
                ? ParseUnionDeclaration(attributeLists, modifiers, allowIdentifier: false)
                : ParseFieldDeclaration(attributeLists, modifiers);

            fieldDeclarations.Add(field);
        }

        return _pool.ToListAndFree(fieldDeclarations);
    }

    private FieldDeclarationSyntax ParseFieldDeclaration(
        SyntaxList<AttributeListSyntax> attributeLists,
        SyntaxList<SyntaxToken> modifiers,
        TypeSyntax type = null) {
        var declaration = ParseVariableDeclaration(type);
        var semicolon = EatToken(SyntaxKind.SemicolonToken);
        return SyntaxFactory.FieldDeclaration(attributeLists, modifiers, declaration, semicolon);
    }

    private MemberDeclarationSyntax ParseGlobalStatement(
        SyntaxList<AttributeListSyntax> attributeLists,
        SyntaxList<SyntaxToken> modifiers) {
        var statement = ParseStatementCore(
            attributeLists,
            modifiers,
            out var consumedAttributeLists,
            out var consumedModifiers
        );

        if (consumedAttributeLists)
            attributeLists = null;

        if (consumedModifiers)
            modifiers = null;

        return SyntaxFactory.GlobalStatement(attributeLists, modifiers, statement);
    }

    private VariableDeclarationSyntax ParseVariableDeclaration(TypeSyntax type = null) {
        type ??= ParseType();
        var identifier = Match(SyntaxKind.IdentifierToken, SyntaxKind.EqualsToken, SyntaxKind.OpenBracketToken);
        BracketedArgumentListSyntax argumentList = null;

        if (currentToken.kind == SyntaxKind.OpenBracketToken)
            argumentList = ParseBracketedArgumentList();

        var initializer = currentToken.kind == SyntaxKind.EqualsToken
            ? ParseEqualsValueClause()
            : null;

        return SyntaxFactory.VariableDeclaration(type, identifier, argumentList, initializer);
    }

    private EqualsValueClauseSyntax ParseEqualsValueClause() {
        var equals = EatToken();
        var value = ParseExpression();
        return SyntaxFactory.EqualsValueClause(equals, value);
    }

    private StatementSyntax ParseStatement() {
        return ParseStatementCore(null, null, out _, out _);
    }

    private StatementSyntax ParseStatementCore(
        SyntaxList<AttributeListSyntax> attributeLists,
        SyntaxList<SyntaxToken> modifiers,
        out bool consumedAttributeLists,
        out bool consumedModifiers) {
        if (CanReuseStatement(attributeLists)) {
            var reused = (StatementSyntax)EatNode();
            consumedAttributeLists = true;
            consumedModifiers = reused.kind == SyntaxKind.BlockStatement;
            return reused;
        }

        var saved = _context;
        _context |= ParserContext.InStatement;

        var statement = ParseStatementInternal(
            attributeLists,
            modifiers,
            out consumedAttributeLists,
            out consumedModifiers
        );

        _context = saved;

        return statement;

        bool CanReuseStatement(SyntaxList<AttributeListSyntax> attributes) {
            return _isIncrementalAndFactoryContextMatches &&
                   currentNode is Syntax.StatementSyntax &&
                   attributes?.Count == 0;
        }
    }

    private StatementSyntax ParseStatementInternal(
        SyntaxList<AttributeListSyntax> attributeLists,
        SyntaxList<SyntaxToken> modifiers,
        out bool consumedAttributeLists,
        out bool consumedModifiers) {
        consumedAttributeLists = false;
        consumedModifiers = false;

        try {
            _recursionDepth++;
            StackGuard.EnsureSufficientExecutionStack(_recursionDepth);

            if (currentToken.kind == SyntaxKind.LowlevelKeyword && Peek(1).kind == SyntaxKind.OpenBraceToken)
                modifiers ??= ParseModifiers();

            switch (currentToken.kind) {
                case SyntaxKind.OpenBraceToken:
                    consumedModifiers = true;
                    return ParseBlockStatement(modifiers);
                case SyntaxKind.SemicolonToken:
                    return ParseEmptyStatement();
                case SyntaxKind.IfKeyword:
                    return ParseIfOrNullBindingStatement();
                case SyntaxKind.WhileKeyword:
                    return ParseWhileStatement();
                case SyntaxKind.ForKeyword:
                    return ParseForStatement();
                case SyntaxKind.DoKeyword:
                    return ParseDoWhileStatement();
                case SyntaxKind.TryKeyword:
                    return ParseTryStatement();
                case SyntaxKind.BreakKeyword:
                    return ParseBreakStatement();
                case SyntaxKind.ContinueKeyword:
                    return ParseContinueStatement();
                case SyntaxKind.UnreachableKeyword:
                    return ParseUnreachableStatement();
                case SyntaxKind.ReturnKeyword:
                    return ParseReturnStatement();
                case SyntaxKind.SwitchKeyword:
                    return ParseSwitchStatement();
                case SyntaxKind.GotoKeyword:
                    return ParseGotoStatement();
                case SyntaxKind.WithKeyword:
                    return ParseWithStatement();
                case SyntaxKind.ILKeyword:
                    return ParseInlineILStatement();
                case SyntaxKind.DeferKeyword:
                    return ParseDeferStatement();
                case SyntaxKind.ReverseKeyword:
                    return ParseReverseOrReverseDeferStatement();
                case SyntaxKind.CommitKeyword:
                    return ParseCommitStatement();
                case SyntaxKind.CheckedKeyword:
                    if (Peek(1).kind == SyntaxKind.OpenParenToken)
                        return ParseExpressionStatement();

                    return ParseCheckedStatement();
                case SyntaxKind.DollarToken:
                    if (Peek(1).contextualKind == SyntaxKind.InsertKeyword)
                        return ParseInsertStatement();

                    break;
            }

            var resetPoint = GetResetPoint();

            attributeLists ??= ParseAttributeLists();

            if ((modifiers is null || !modifiers.Any()) && currentToken.kind == SyntaxKind.ScopedKeyword) {
                consumedAttributeLists = true;
                return ParseScopedStatementOrLocalDeclaration(attributeLists);
            }

            modifiers ??= ParseModifiers();
            var type = ParseType();

            if (!type.containsDiagnosticsNoDirectives) {
                if (type.kind != SyntaxKind.EmptyName && PeekIsPostReturnFunction()) {
                    consumedAttributeLists = true;
                    consumedModifiers = true;
                    return ParseLocalFunctionDeclaration(attributeLists, modifiers, type);
                } else if ((type.kind != SyntaxKind.EmptyName ||
                    modifiers?.Any(SyntaxKind.ConstKeyword) == true ||
                    modifiers?.Any(SyntaxKind.ConstexprKeyword) == true ||
                    modifiers?.Any(SyntaxKind.FinalKeyword) == true) && PeekIsPostTypeLocalDeclaration()) {
                    consumedAttributeLists = true;
                    consumedModifiers = true;
                    return ParseLocalDeclarationStatement(attributeLists, modifiers, type);
                }

                // TODO This could be further tuned
                if (currentToken.kind != SyntaxKind.SemicolonToken &&
                    !IsPossibleExpression(allowBinaryAndAssignment: true)) {
                    consumedAttributeLists = true;
                    consumedModifiers = true;
                    return ParseLocalDeclarationStatement(attributeLists, modifiers, type);
                }
            }

            Reset(resetPoint);

            return ParseExpressionStatement();
        } finally {
            _recursionDepth--;
        }
    }

    private StatementSyntax ParseScopedStatementOrLocalDeclaration(SyntaxList<AttributeListSyntax> attributeLists) {
        var scopedKeyword = EatToken();

        if (currentToken.kind == SyntaxKind.OpenParenToken) {
            var openParenthesis = MatchOpenParen();
            var declaration = ParseVariableDeclaration();
            var closeParenthesis = MatchCloseParen();
            var body = ParseStatement();

            return SyntaxFactory.ScopedStatement(
                attributeLists,
                scopedKeyword,
                openParenthesis,
                declaration,
                closeParenthesis,
                body
            );
        } else {
            var modifiers = ParseModifiers();
            var declaration = ParseVariableDeclaration();
            var semicolon = EatToken(SyntaxKind.SemicolonToken);

            return SyntaxFactory.LocalDeclarationStatement(
                attributeLists,
                scopedKeyword,
                modifiers,
                declaration,
                semicolon
            );
        }
    }

    private StatementSyntax ParseInsertStatement() {
        var dollar = EatToken();
        var insertKeyword = ConvertToKeyword(EatToken());
        var openParen = MatchOpenParen();
        var expression = ParseExpression();
        var closeParen = MatchCloseParen();
        var semicolon = EatToken(SyntaxKind.SemicolonToken);
        return SyntaxFactory.InsertStatement(dollar, insertKeyword, openParen, expression, closeParen, semicolon);
    }

    private StatementSyntax ParseLocalDeclarationStatement(
        SyntaxList<AttributeListSyntax> attributeLists,
        SyntaxList<SyntaxToken> modifiers,
        TypeSyntax type) {
        var declaration = ParseVariableDeclaration(type);
        var semicolon = EatToken(SyntaxKind.SemicolonToken);

        return SyntaxFactory.LocalDeclarationStatement(attributeLists, modifiers, declaration, semicolon);
    }

    private StatementSyntax ParseInlineILStatement() {
        var ilKeyword = EatToken();

        var noVerifyKeyword = currentToken.contextualKind == SyntaxKind.NoVerifyKeyword
            ? ConvertToKeyword(EatToken())
            : null;

        var openBrace = MatchOpenBrace();
        var instructions = ParseILInstructions();
        var closeBrace = MatchCloseBrace();

        return SyntaxFactory.InlineILStatement(ilKeyword, noVerifyKeyword, openBrace, instructions, closeBrace);
    }

    private SyntaxList<ILInstructionSyntax> ParseILInstructions() {
        var instructions = _pool.Allocate<ILInstructionSyntax>();

        var lastTokenPosition = -1;

        while (currentToken.kind is not SyntaxKind.EndOfFileToken and not SyntaxKind.CloseBraceToken &&
            IsMakingProgress(ref lastTokenPosition)) {
            var instruction = ParseILInstruction();
            instructions.Add(instruction);
        }

        return _pool.ToListAndFree(instructions);
    }

    private ILInstructionSyntax ParseILInstruction() {
        var opCode = Match(SyntaxKind.IdentifierToken);
        SyntaxToken periodOne = null;
        SyntaxToken opCodeSuffixOne = null;
        SyntaxToken periodTwo = null;
        SyntaxToken opCodeSuffixTwo = null;
        SyntaxToken periodThree = null;
        SyntaxToken opCodeSuffixThree = null;

        if (currentToken.kind == SyntaxKind.PeriodToken) {
            periodOne = EatToken();
            opCodeSuffixOne = MatchTwo(SyntaxKind.NumericLiteralToken, SyntaxKind.IdentifierToken);
        }

        if (currentToken.kind == SyntaxKind.PeriodToken) {
            periodTwo = EatToken();
            opCodeSuffixTwo = MatchTwo(SyntaxKind.NumericLiteralToken, SyntaxKind.IdentifierToken);
        }

        if (currentToken.kind == SyntaxKind.PeriodToken) {
            periodThree = EatToken();
            opCodeSuffixThree = MatchTwo(SyntaxKind.NumericLiteralToken, SyntaxKind.IdentifierToken);
        }

        var literal = currentToken.kind is SyntaxKind.NumericLiteralToken or SyntaxKind.StringLiteralToken
            ? EatToken()
            : null;

        TypeSyntax symbol = null;

        if (literal is null) {
            var resetPoint = GetResetPoint();

            var type = ParseType(allowRef: false, allowNoFollowUp: true);

            if (type.kind != SyntaxKind.EmptyName && !type.containsDiagnosticsNoDirectives) {
                symbol = type;
            } else {
                Reset(resetPoint);

                if (currentToken.kind is SyntaxKind.GlobalKeyword or SyntaxKind.IdentifierToken)
                    symbol = ParseLastCaseName();
            }
        }

        SyntaxToken colon = null;
        FunctionPointerParameterListSyntax parameterList = null;

        if (symbol is not null && currentToken.kind == SyntaxKind.ColonToken) {
            colon = EatToken();
            parameterList = ParseFunctionPointerParameterList();
        }

        var semicolon = EatToken(SyntaxKind.SemicolonToken);

        return SyntaxFactory.ILInstruction(
            opCode,
            periodOne,
            opCodeSuffixOne,
            periodTwo,
            opCodeSuffixTwo,
            periodThree,
            opCodeSuffixThree,
            literal,
            symbol,
            colon,
            parameterList,
            semicolon
        );
    }

    private StatementSyntax ParseTryStatement() {
        var keyword = EatToken();
        var body = ParseBlockStatement();
        var catchClause = ParseCatchClause();
        var finallyClause = ParseFinallyClause();

        if (catchClause is null && finallyClause is null) {
            body = AddDiagnostic(
                body,
                Error.NoCatchOrFinally(),
                body.GetSlotOffset(2) + body.closeBrace.GetLeadingTriviaWidth(),
                body.closeBrace.width
            );
        }

        return SyntaxFactory.TryStatement(keyword, body, catchClause, finallyClause);
    }

    private CatchClauseSyntax ParseCatchClause() {
        if (currentToken.kind != SyntaxKind.CatchKeyword)
            return null;

        var keyword = EatToken();
        var declaration = currentToken.kind == SyntaxKind.OpenParenToken ? ParseCatchClauseDeclaration() : null;
        var body = ParseBlockStatement();

        return SyntaxFactory.CatchClause(keyword, declaration, body);
    }

    private CatchClauseDeclarationSyntax ParseCatchClauseDeclaration() {
        var openParen = MatchOpenParen();
        var type = ParseType(allowRef: false);
        var identifier = EatIfMatch(SyntaxKind.IdentifierToken);
        var closeParen = MatchCloseParen();
        return SyntaxFactory.CatchClauseDeclaration(openParen, type, identifier, closeParen);
    }

    private FinallyClauseSyntax ParseFinallyClause() {
        if (currentToken.kind != SyntaxKind.FinallyKeyword)
            return null;

        var keyword = EatToken();
        var body = ParseBlockStatement();

        return SyntaxFactory.FinallyClause(keyword, body);
    }

    private StatementSyntax ParseReturnStatement() {
        var keyword = EatToken();
        var expression = currentToken.kind != SyntaxKind.SemicolonToken ? ParseExpression() : null;
        var semicolon = EatToken(SyntaxKind.SemicolonToken);

        if (semicolon.kind != SyntaxKind.SemicolonToken)
            throw ExceptionUtilities.Unreachable();

        return SyntaxFactory.ReturnStatement(keyword, expression, semicolon);
    }

    private StatementSyntax ParseGotoStatement() {
        var keyword = EatToken();
        var caseOrDefaultKeyword = MatchTwo(SyntaxKind.CaseKeyword, SyntaxKind.DefaultKeyword);
        var expression = caseOrDefaultKeyword.kind == SyntaxKind.CaseKeyword ? ParseExpression() : null;
        var semicolon = EatToken(SyntaxKind.SemicolonToken);

        return SyntaxFactory.GotoStatement(keyword, caseOrDefaultKeyword, expression, semicolon);
    }

    private StatementSyntax ParseSwitchStatement() {
        var keyword = EatToken();
        var openParenthesis = MatchOpenParen();
        var expression = ParseExpression();
        var closeParenthesis = MatchCloseParen();
        var openBrace = MatchOpenBrace();
        var sections = ParseSwitchSections();
        var closeBrace = MatchCloseBrace();

        return SyntaxFactory.SwitchStatement(
            keyword,
            openParenthesis,
            expression,
            closeParenthesis,
            openBrace,
            sections,
            closeBrace
        );
    }

    private SyntaxList<SwitchSectionSyntax> ParseSwitchSections() {
        var statements = _pool.Allocate<SwitchSectionSyntax>();

        var lastTokenPosition = -1;

        while (currentToken.kind is not SyntaxKind.EndOfFileToken and not SyntaxKind.CloseBraceToken &&
            IsMakingProgress(ref lastTokenPosition)) {
            var statement = ParseSwitchSection();
            statements.Add(statement);
        }

        return _pool.ToListAndFree(statements);
    }

    private SwitchSectionSyntax ParseSwitchSection() {
        var labels = ParseSwitchLabels();
        BelteSyntaxNode tmp = labels[^1];
        var statements = ParseStatements(ref tmp, SyntaxKind.CaseKeyword, SyntaxKind.DefaultKeyword);
        labels[^1] = (SwitchLabelSyntax)tmp;
        return SyntaxFactory.SwitchSection(_pool.ToListAndFree(labels), statements);
    }

    private SyntaxListBuilder<SwitchLabelSyntax> ParseSwitchLabels() {
        var labels = _pool.Allocate<SwitchLabelSyntax>();

        var lastTokenPosition = -1;

        if (currentToken.kind != SyntaxKind.EndOfFileToken && IsMakingProgress(ref lastTokenPosition)) do {
            var label = ParseSwitchLabel();
            labels.Add(label);
        } while (currentToken.kind is SyntaxKind.CaseKeyword or SyntaxKind.DefaultKeyword &&
            IsMakingProgress(ref lastTokenPosition));

        return labels;
    }

    private SwitchLabelSyntax ParseSwitchLabel() {
        if (currentToken.kind == SyntaxKind.DefaultKeyword)
            return ParseDefaultSwitchLabel();

        var keyword = Match(SyntaxKind.CaseKeyword);
        var firstExpression = ParseExpression();

        if (currentToken.kind == SyntaxKind.CommaToken)
            return ParseMultiCaseSwitchLabel(keyword, firstExpression);

        var colon = Match(SyntaxKind.ColonToken);
        return SyntaxFactory.CaseSwitchLabel(keyword, firstExpression, colon);
    }

    private SwitchLabelSyntax ParseDefaultSwitchLabel() {
        var keyword = EatToken();
        var colon = Match(SyntaxKind.ColonToken);
        return SyntaxFactory.DefaultSwitchLabel(keyword, colon);
    }

    private SwitchLabelSyntax ParseMultiCaseSwitchLabel(SyntaxToken keyword, ExpressionSyntax firstExpression) {
        var firstComma = EatToken();
        var nodesAndSeparators = _pool.Allocate<BelteSyntaxNode>();
        var parseNextItem = true;

        nodesAndSeparators.Add(firstExpression);
        nodesAndSeparators.Add(firstComma);

        while (parseNextItem && currentToken.kind is not SyntaxKind.EndOfFileToken and not SyntaxKind.ColonToken) {
            var expression = ParseExpression();
            nodesAndSeparators.Add(expression);

            if (currentToken.kind == SyntaxKind.CommaToken) {
                var comma = EatToken();
                nodesAndSeparators.Add(comma);
            } else {
                parseNextItem = false;
            }
        }

        var separatedSyntaxList = _pool.ToSeparatedListAndFree<ExpressionSyntax>(nodesAndSeparators);
        var colon = Match(SyntaxKind.ColonToken);

        return SyntaxFactory.MultiCaseSwitchLabel(keyword, separatedSyntaxList, colon);
    }

    private StatementSyntax ParseContinueStatement() {
        var keyword = EatToken();
        var semicolon = EatToken(SyntaxKind.SemicolonToken);
        return SyntaxFactory.ContinueStatement(keyword, semicolon);
    }

    private StatementSyntax ParseCommitStatement() {
        var keyword = EatToken();
        var semicolon = EatToken(SyntaxKind.SemicolonToken);
        return SyntaxFactory.CommitStatement(keyword, semicolon);
    }

    private StatementSyntax ParseCheckedStatement() {
        var keyword = EatToken();
        var body = ParseBlockStatement();
        return SyntaxFactory.CheckedStatement(keyword, body);
    }

    private StatementSyntax ParseBreakStatement() {
        var keyword = EatToken();
        var semicolon = EatToken(SyntaxKind.SemicolonToken);
        return SyntaxFactory.BreakStatement(keyword, semicolon);
    }

    private StatementSyntax ParseUnreachableStatement() {
        var keyword = EatToken();
        SyntaxToken openParen = null;
        ExpressionSyntax value = null;
        SyntaxToken closeParen = null;

        if (currentToken.kind == SyntaxKind.OpenParenToken) {
            openParen = EatToken();
            value = ParseExpression();
            closeParen = Match(SyntaxKind.CloseParenToken);
        }

        var semicolon = EatToken(SyntaxKind.SemicolonToken);

        return SyntaxFactory.UnreachableStatement(keyword, openParen, value, closeParen, semicolon);
    }

    private StatementSyntax ParseDoWhileStatement() {
        var doKeyword = EatToken();
        var body = ParseStatement();
        var whileKeyword = Match(SyntaxKind.WhileKeyword, SyntaxKind.OpenParenToken);
        var openParenthesis = MatchOpenParen();
        var condition = ParseNonAssignmentExpression();
        var closeParenthesis = MatchCloseParen();
        var semicolon = EatToken(SyntaxKind.SemicolonToken);

        return SyntaxFactory.DoWhileStatement(
            doKeyword, body, whileKeyword, openParenthesis, condition, closeParenthesis, semicolon
        );
    }

    private StatementSyntax ParseWhileStatement() {
        var keyword = EatToken();
        var openParenthesis = MatchOpenParen();
        var condition = ParseNonAssignmentExpression();
        var closeParenthesis = MatchCloseParen();
        var body = ParseStatement();

        return SyntaxFactory.WhileStatement(keyword, openParenthesis, condition, closeParenthesis, body);
    }

    private SyntaxToken MatchOpenParen() {
        var openParenthesis = MatchOrEat(SyntaxKind.OpenParenToken);
        _bracketStack.Push(SyntaxKind.CloseParenToken);
        return openParenthesis;
    }

    private SyntaxToken MatchCloseParen() {
        _bracketStack.Pop();
        return MatchOrEat(SyntaxKind.CloseParenToken);
    }

    private SyntaxToken MatchOpenBrace() {
        var openBrace = MatchOrEat(SyntaxKind.OpenBraceToken);
        _bracketStack.Push(SyntaxKind.CloseBraceToken);
        return openBrace;
    }

    private SyntaxToken MatchCloseBrace() {
        _bracketStack.Pop();
        return MatchOrEat(SyntaxKind.CloseBraceToken);
    }

    private SyntaxToken MatchOrEat(SyntaxKind kind) {
        if (currentToken.kind == kind)
            return EatToken();

        if (Peek(1).kind == kind)
            return Match(kind);

        return EatToken(kind);
    }

    private StatementSyntax ParseForStatement() {
        if (PeekIsForEachStatement())
            return ParseForEachStatement();

        var keyword = EatToken();
        var openParenthesis = MatchOpenParen();

        var initializer = ParseStatement();
        var condition = currentToken.kind == SyntaxKind.SemicolonToken ? null : ParseNonAssignmentExpression();
        var semicolon = EatToken(SyntaxKind.SemicolonToken);

        ExpressionSyntax step = null;

        if (currentToken.kind != SyntaxKind.CloseParenToken)
            step = ParseExpression();

        var closeParenthesis = MatchCloseParen();
        var body = ParseStatement();

        return SyntaxFactory.ForStatement(
            keyword,
            openParenthesis,
            initializer,
            condition,
            semicolon,
            step,
            closeParenthesis,
            unrollKeyword: null,
            body
        );
    }

    private bool PeekIsForEachStatement() {
        var offset = 0;

        if (Peek(offset++).kind != SyntaxKind.ForKeyword)
            return false;

        if (Peek(offset).kind == SyntaxKind.OpenParenToken)
            offset++;

        if (Peek(offset).kind == SyntaxKind.ConstKeyword)
            offset++;

        if (Peek(offset++).kind != SyntaxKind.IdentifierToken)
            return false;

        if (Peek(offset).kind == SyntaxKind.CommaToken)
            offset++;

        if (Peek(offset).kind == SyntaxKind.IdentifierToken)
            offset++;

        if (Peek(offset).kind != SyntaxKind.InKeyword)
            return false;

        return true;
    }

    private StatementSyntax ParseForEachStatement() {
        var keyword = EatToken();
        var openParenthesis = MatchOpenParen();
        var modifier = EatIfMatch(SyntaxKind.ConstKeyword);
        var valueIdentifier = Match(SyntaxKind.IdentifierToken, SyntaxKind.InKeyword, SyntaxKind.CommaToken);

        SyntaxToken comma = null;
        SyntaxToken indexIdentifier = null;

        if (currentToken.kind == SyntaxKind.CommaToken) {
            comma = EatToken();
            indexIdentifier = Match(SyntaxKind.IdentifierToken, SyntaxKind.InKeyword);
        }

        var inKeyword = Match(SyntaxKind.InKeyword);

        var saved = _context;
        _context |= ParserContext.InForEach;
        var expression = ParseExpression();
        _context = saved;

        var closeParenthesis = MatchCloseParen();
        var unrollKeyword = currentToken.contextualKind == SyntaxKind.UnrollKeyword
            ? ConvertToKeyword(EatToken())
            : null;
        var body = ParseStatement();

        return SyntaxFactory.ForEachStatement(
            keyword,
            openParenthesis,
            modifier,
            valueIdentifier,
            comma,
            indexIdentifier,
            inKeyword,
            expression,
            closeParenthesis,
            unrollKeyword,
            body
        );
    }

    private StatementSyntax ParseIfOrNullBindingStatement() {
        var keyword = EatToken();
        var openParenthesis = MatchOpenParen();

        var saved = _context;
        _context |= ParserContext.InIfCondition;

        var condition = ParseExpression();

        _context = saved;

        SyntaxToken minusGreaterThan = null;
        SyntaxToken modifier = null;
        SyntaxToken target = null;
        SyntaxToken exclamation = null;

        if (currentToken.kind == SyntaxKind.MinusGreaterThanToken) {
            minusGreaterThan = EatToken();
            modifier = EatIfMatch(SyntaxKind.ConstKeyword);
            target = Match(SyntaxKind.IdentifierToken, SyntaxKind.ExclamationToken);
            exclamation = Match(SyntaxKind.ExclamationToken, SyntaxKind.CloseParenToken);
        }

        var closeParenthesis = MatchCloseParen();
        var then = ParseStatement();

        // Not allow nested if statements with else clause without braces; prevents ambiguous else statements
        // * See BU0023
        var nestedIf = false;
        var inner = then;
        var offset = 0;

        while (inner.kind is SyntaxKind.IfStatement or SyntaxKind.NullBindingStatement) {
            nestedIf = true;
            var innerIf = (BaseIfStatementSyntax)inner;
            offset += innerIf.GetSlotOffset(inner.kind == SyntaxKind.IfStatement ? 4 : 7);

            if (innerIf.elseClause is not null && innerIf.then.kind != SyntaxKind.BlockStatement) {
                var elseOffset = offset + innerIf.then.fullWidth + innerIf.elseClause.GetLeadingTriviaWidth();

                then = AddDiagnostic(
                    then,
                    Error.AmbiguousElse(),
                    elseOffset,
                    innerIf.elseClause.keyword.width
                );
            }

            if (innerIf.then.kind is SyntaxKind.IfStatement or SyntaxKind.NullBindingStatement)
                inner = innerIf.then;
            else
                break;
        }

        var elseClause = ParseElseClause();

        if (elseClause is not null && then.kind != SyntaxKind.BlockStatement && nestedIf) {
            elseClause = AddDiagnostic(
                elseClause,
                Error.AmbiguousElse(),
                elseClause.keyword.GetLeadingTriviaWidth(),
                elseClause.keyword.width
            );
        }

        if (minusGreaterThan is null)
            return SyntaxFactory.IfStatement(keyword, openParenthesis, condition, closeParenthesis, then, elseClause);

        return SyntaxFactory.NullBindingStatement(
            keyword,
            openParenthesis,
            condition,
            minusGreaterThan,
            modifier,
            target,
            exclamation,
            closeParenthesis,
            then,
            elseClause
        );
    }

    private ElseClauseSyntax ParseElseClause() {
        if (currentToken.kind != SyntaxKind.ElseKeyword)
            return null;

        var keyword = Match(SyntaxKind.ElseKeyword);
        var statement = ParseStatement();

        return SyntaxFactory.ElseClause(keyword, statement);
    }

    private WithStatementSyntax ParseWithStatement() {
        var keyword = EatToken();
        var openParenthesis = MatchOpenParen();
        var expressions = ParseAssignmentExpressionList();
        var closeParenthesis = MatchCloseParen();

        var tryKeyword = EatIfMatch(SyntaxKind.TryKeyword);

        var body = ParseStatement();

        return SyntaxFactory.WithStatement(
            keyword,
            openParenthesis,
            expressions,
            closeParenthesis,
            tryKeyword,
            body
        );
    }

    private DeferStatementSyntax ParseDeferStatement() {
        var keyword = EatToken();
        var statement = ParseStatement();
        return SyntaxFactory.DeferStatement(keyword, statement);
    }

    private StatementSyntax ParseReverseOrReverseDeferStatement() {
        var keyword = EatToken();

        if (currentToken.kind == SyntaxKind.DeferKeyword) {
            var deferKeyword = EatToken();
            var expression = ParseExpression();
            var semicolon = EatToken(SyntaxKind.SemicolonToken);
            return SyntaxFactory.ReverseDeferStatement(keyword, deferKeyword, expression, semicolon);
        } else {
            var identifier = Match(SyntaxKind.IdentifierToken, SyntaxKind.SemicolonToken);
            var semicolon = EatToken(SyntaxKind.SemicolonToken);
            return SyntaxFactory.ReverseStatement(keyword, identifier, semicolon);
        }
    }

    private SeparatedSyntaxList<ExpressionSyntax> ParseAssignmentExpressionList() {
        var nodesAndSeparators = _pool.Allocate<BelteSyntaxNode>();
        var parseNextItem = true;

        while (parseNextItem && currentToken.kind is not SyntaxKind.EndOfFileToken and not SyntaxKind.CloseParenToken) {
            var expression = ParseAssignmentExpression();
            nodesAndSeparators.Add(expression);

            if (currentToken.kind == SyntaxKind.CommaToken) {
                var comma = EatToken();
                nodesAndSeparators.Add(comma);
            } else {
                parseNextItem = false;
            }
        }

        return _pool.ToSeparatedListAndFree<ExpressionSyntax>(nodesAndSeparators);
    }

    private StatementSyntax ParseExpressionStatement() {
        var diagnosticCount = currentToken.GetDiagnostics().Length;
        var expression = ParseExpression(allowEmpty: true);
        var nextDiagnosticCount = currentToken.GetDiagnostics().Length;
        var semicolon = EatToken(SyntaxKind.SemicolonToken);

        if (nextDiagnosticCount > diagnosticCount && semicolon.containsDiagnosticsNoDirectives) {
            var diagnostics = semicolon.GetDiagnostics();

            if (!semicolon.isFabricated) {
                semicolon = semicolon.WithDiagnosticsGreen(diagnostics);
            } else {
                var length = diagnostics.Length - 1;
                var result = new Diagnostic[length];
                Array.Copy(diagnostics, result, length);
                semicolon = semicolon.WithDiagnosticsGreen(result);
            }
        }

        return SyntaxFactory.ExpressionStatement(expression, semicolon);
    }

    private BlockStatementSyntax ParseBlockStatement(SyntaxList<SyntaxToken> modifiers = null) {
        if (_isIncrementalAndFactoryContextMatches && _currentNodeKind == SyntaxKind.BlockStatement)
            return (BlockStatementSyntax)EatNode();

        BelteSyntaxNode openBrace = MatchOpenBrace();
        var statements = ParseStatements(ref openBrace, SyntaxKind.CloseBraceToken);
        var closeBrace = MatchCloseBrace();
        return SyntaxFactory.BlockStatement(modifiers, (SyntaxToken)openBrace, statements, closeBrace);
    }

    private SyntaxList<StatementSyntax> ParseStatements(
        ref BelteSyntaxNode previousNode,
        params SyntaxKind[] endDelimiters) {
        var statements = _pool.Allocate<StatementSyntax>();

        var lastTokenPosition = -1;

        while (currentToken.kind != SyntaxKind.EndOfFileToken &&
            !endDelimiters.Contains(currentToken.kind) &&
            IsMakingProgress(ref lastTokenPosition)) {
            if (IsPossibleStatement()) {
                var statement = ParseStatement();
                statements.Add(statement);
                continue;
            }

            var shouldAbort = SkipBadStatementListTokens(statements, endDelimiters[0], out var trailingTrivia);

            if (trailingTrivia is not null)
                previousNode = AddTrailingSkippedSyntax(previousNode, trailingTrivia);

            if (shouldAbort)
                break;
        }

        return _pool.ToListAndFree(statements);
    }

    private bool SkipBadStatementListTokens(
        SyntaxListBuilder<StatementSyntax> statements,
        SyntaxKind expected,
        out GreenNode trailingTrivia) {
        return SkipBadListTokensWithExpectedKindHelper(
            statements,
            static p => !p.IsPossibleStatement(),
            static (p, _) => p.currentToken.kind == SyntaxKind.CloseBraceToken,
            expected,
            closeKind: SyntaxKind.None,
            out trailingTrivia
        );
    }

    private bool SkipBadListTokensWithExpectedKindHelper(
        SyntaxListBuilder list,
        Func<LanguageParser, bool> isNotExpectedFunction,
        Func<LanguageParser, SyntaxKind, bool> abortFunction,
        SyntaxKind expected,
        SyntaxKind closeKind,
        out GreenNode trailingTrivia) {
        if (list.Count == 0) {
            return SkipBadTokensWithExpectedKind(
                isNotExpectedFunction,
                abortFunction,
                expected,
                closeKind,
                out trailingTrivia
            );
        } else {
            var action = SkipBadTokensWithExpectedKind(
                isNotExpectedFunction,
                abortFunction,
                expected,
                closeKind,
                out var lastItemTrailingTrivia
            );

            if (lastItemTrailingTrivia is not null)
                AddTrailingSkippedSyntax(list, lastItemTrailingTrivia);

            trailingTrivia = null;
            return action;
        }
    }

    private bool SkipBadTokensWithExpectedKind(
        Func<LanguageParser, bool> isNotExpectedFunction,
        Func<LanguageParser, SyntaxKind, bool> abortFunction,
        SyntaxKind expected,
        SyntaxKind closeKind,
        out GreenNode trailingTrivia) {
        var nodes = _pool.Allocate();
        var first = true;
        var shouldAbort = false;

        while (isNotExpectedFunction(this)) {
            if (abortFunction(this, closeKind) || IsTerminator()) {
                shouldAbort = true;
                break;
            }

            var token = (first && !currentToken.containsDiagnostics) ? EatToken(expected) : EatToken();
            first = false;
            nodes.Add(token);
        }

        trailingTrivia = nodes.ToListNode();
        return shouldAbort;
    }

    private bool IsPossibleStatement() {
        switch (currentToken.kind) {
            // Statement starts
            case SyntaxKind.OpenBraceToken:
            case SyntaxKind.SemicolonToken:
            case SyntaxKind.IfKeyword:
            case SyntaxKind.WhileKeyword:
            case SyntaxKind.ForKeyword:
            case SyntaxKind.DoKeyword:
            case SyntaxKind.TryKeyword:
            case SyntaxKind.BreakKeyword:
            case SyntaxKind.ContinueKeyword:
            case SyntaxKind.UnreachableKeyword:
            case SyntaxKind.ReturnKeyword:
            case SyntaxKind.SwitchKeyword:
            case SyntaxKind.GotoKeyword:
            case SyntaxKind.WithKeyword:
            case SyntaxKind.ILKeyword:
            case SyntaxKind.DeferKeyword:
            case SyntaxKind.ScopedKeyword:
            case SyntaxKind.ReverseKeyword:
            case SyntaxKind.CommitKeyword:
            case SyntaxKind.CheckedKeyword:
                return true;
            // Attribute/Modifier starts for local declarations/functions
            case SyntaxKind.StaticKeyword:
            case SyntaxKind.ConstKeyword:
            case SyntaxKind.ConstexprKeyword:
            case SyntaxKind.LowlevelKeyword:
            case SyntaxKind.PinnedKeyword:
            case SyntaxKind.FinalKeyword:
                return true;
        }

        return IsPossibleExpression();
    }

    private bool IsPossibleExpression(bool allowBinaryAndAssignment = false) {
        var kind = currentToken.kind;

        switch (kind) {
            case SyntaxKind.OpenParenToken:
            case SyntaxKind.GraveToken:
            case SyntaxKind.TrueKeyword:
            case SyntaxKind.FalseKeyword:
            case SyntaxKind.LowlevelKeyword:
            case SyntaxKind.DefaultKeyword:
            case SyntaxKind.NumericLiteralToken:
            case SyntaxKind.ExtendedLiteralToken:
            case SyntaxKind.StringLiteralToken:
            case SyntaxKind.CStringLiteralToken:
            case SyntaxKind.CWStringLiteralToken:
            case SyntaxKind.InterpolatedStringLiteralToken:
            case SyntaxKind.MultilineStringLiteralToken:
            case SyntaxKind.CharacterLiteralToken:
            case SyntaxKind.NullKeyword:
            case SyntaxKind.NullptrKeyword:
            case SyntaxKind.TypeOfKeyword:
            case SyntaxKind.BindsKeyword:
            case SyntaxKind.NameOfKeyword:
            case SyntaxKind.SizeOfKeyword:
            case SyntaxKind.StackAllocKeyword:
            case SyntaxKind.NewKeyword:
            case SyntaxKind.WithKeyword:
            case SyntaxKind.ReversibleKeyword:
            case SyntaxKind.ThisKeyword:
            case SyntaxKind.BaseKeyword:
            case SyntaxKind.ThrowKeyword:
            case SyntaxKind.RefKeyword:
            case SyntaxKind.ColonColonToken:
            case SyntaxKind.PeriodToken:
            case SyntaxKind.IdentifierToken:
            case SyntaxKind.GlobalKeyword:
            case SyntaxKind.CheckedKeyword:
                return true;
            default:
                return SyntaxFacts.GetUnaryPrecedence(kind) != 0 ||
                       SyntaxFacts.GetPrimaryPrecedence(kind) != 0 ||
                       (allowBinaryAndAssignment && SyntaxFacts.GetBinaryPrecedence(kind) != 0) ||
                       (allowBinaryAndAssignment && SyntaxFacts.GetTernaryPrecedence(kind) != 0) ||
                       (allowBinaryAndAssignment && SyntaxFacts.IsAssignmentOperatorToken(kind));
        }
    }

    private ExpressionSyntax ParseAssignmentExpression(bool insideCascade = false) {
        var left = ParseOperatorExpression(insideCascade ? SyntaxKind.PeriodPeriodToken.GetPrimaryPrecedence() + 1 : 0);

        if (SyntaxFacts.IsAssignmentOperatorToken(currentToken.kind)) {
            var operatorToken = EatToken();
            var right = ParseAssignmentOrLambdaExpression(insideCascade);
            left = SyntaxFactory.AssignmentExpression(left, operatorToken, right);
        }

        return left;
    }

    private bool TryParseOperatorToken(out SyntaxToken token) {
        var kind = currentToken.kind;

        if (SyntaxFacts.IsAssignmentOperatorToken(kind)) {
            token = EatToken();
            return true;
        }

        // TODO This logic is correct, but we actually handle >>= and >>>= in the lexer
        // TODO We need to determine whether or not we want a >> token followed by = but treated separately
        if (currentToken.kind == SyntaxKind.GreaterThanToken &&
            Peek(1) is SyntaxToken { kind: SyntaxKind.GreaterThanToken or SyntaxKind.GreaterThanEqualsToken } token2 &&
            NoTriviaBetween(currentToken, token2)) {
            if (token2.kind == SyntaxKind.GreaterThanToken &&
                Peek(2) is SyntaxToken { kind: SyntaxKind.GreaterThanEqualsToken } token3 &&
                NoTriviaBetween(token2, token3)) {
                var operatorToken1 = EatToken();
                EatToken();

                token = SyntaxFactory.Token(
                    operatorToken1.GetLeadingTrivia(),
                    SyntaxKind.GreaterThanGreaterThanGreaterThanEqualsToken,
                    EatToken().GetTrailingTrivia()
                );

                return true;
            } else {
                token = SyntaxFactory.Token(
                    EatToken().GetLeadingTrivia(),
                    SyntaxKind.GreaterThanGreaterThanEqualsToken,
                    EatToken().GetTrailingTrivia()
                );

                return true;
            }
        }

        token = null;
        return false;
    }

    private ExpressionSyntax ParseAssignmentOrLambdaExpression(bool insideCascade = false) {
        if (!insideCascade && TryParseLambdaExpression(out var expression))
            return expression;

        return ParseAssignmentExpression(insideCascade);
    }

    private bool TryParseLambdaExpression(out ExpressionSyntax expression) {
        expression = null;

        if (currentToken.kind == SyntaxKind.IdentifierToken && Peek(1).kind == SyntaxKind.EqualsGreaterThanToken) {
            expression = ParseSimpleLambdaExpression();
            return true;
        }

        if (!IsPossibleLambda())
            return false;

        var resetPoint = GetResetPoint();

        TypeSyntax returnType = null;

        if (currentToken.kind != SyntaxKind.OpenParenToken) {
            returnType = ParseType();

            if (returnType.containsDiagnosticsNoDirectives || currentToken.kind != SyntaxKind.OpenParenToken) {
                Reset(resetPoint);
                return false;
            }
        }

        var parameterList = ParseParameterList();

        if (!parameterList.containsDiagnosticsNoDirectives && currentToken.kind == SyntaxKind.EqualsGreaterThanToken) {
            expression = ParseParenthesizedLambdaExpression(returnType, parameterList);
            return true;
        }

        Reset(resetPoint);

        return false;
    }

    private bool IsPossibleLambda() {
        // TODO scanning lambdas efficiently
        return false;
    }

    private ExpressionSyntax ParseSimpleLambdaExpression() {
        var parameter = EatToken();
        var arrowToken = EatToken();

        ExpressionSyntax expressionBody = null;
        BlockStatementSyntax blockBody = null;

        if (currentToken.kind == SyntaxKind.OpenBraceToken)
            blockBody = ParseBlockStatement();
        else
            expressionBody = ParseExpression();

        return SyntaxFactory.SimpleLambdaExpression(null, null, parameter, arrowToken, blockBody, expressionBody);
    }

    private ExpressionSyntax ParseParenthesizedLambdaExpression(
        TypeSyntax returnType,
        ParameterListSyntax parameterList) {
        var arrowToken = EatToken();

        ExpressionSyntax expressionBody = null;
        BlockStatementSyntax blockBody = null;

        if (currentToken.kind == SyntaxKind.OpenBraceToken)
            blockBody = ParseBlockStatement();
        else
            expressionBody = ParseExpression();

        return SyntaxFactory.ParenthesizedLambdaExpression(
            null,
            null,
            returnType,
            parameterList,
            arrowToken,
            blockBody,
            expressionBody
        );
    }


    private ExpressionSyntax ParseNonAssignmentExpression() {
        var saved = _context;
        _context |= ParserContext.InExpression;
        _expectParenthesis = true;

        if (!TryParseLambdaExpression(out var value))
            value = ParseOperatorExpression();

        _expectParenthesis = false;
        _context = saved;
        return value;
    }

    private ExpressionSyntax ParseExpression(bool allowEmpty = false) {
        var saved = _context;
        _context |= ParserContext.InExpression;
        var expression = ParseAssignmentOrLambdaExpression();
        _context = saved;
        return expression;
    }

    private ExpressionSyntax ParseDeclarationOrExpression() {
        var saved = _context;
        _context |= ParserContext.InExpression;

        var resetPoint = GetResetPoint();
        var type = ParseType(allowRef: false);

        ExpressionSyntax expression;

        if (type.kind != SyntaxKind.EmptyName && !type.containsDiagnosticsNoDirectives &&
            currentToken.kind == SyntaxKind.IdentifierToken) {
            var identifier = EatToken();
            expression = SyntaxFactory.DeclarationExpression(type, identifier);
        } else {
            Reset(resetPoint);
            expression = ParseAssignmentOrLambdaExpression();
        }

        _context = saved;
        return expression;
    }

    private StatementSyntax ParseEmptyStatement() {
        return SyntaxFactory.EmptyStatement(EatToken());
    }

    private static bool IsInvalidOperatorExpression(SyntaxKind kind) {
        switch (kind) {
            case SyntaxKind.BreakKeyword:
            case SyntaxKind.CaseKeyword:
            case SyntaxKind.CatchKeyword:
            case SyntaxKind.ConstKeyword:
            case SyntaxKind.ConstexprKeyword:
            case SyntaxKind.FinalKeyword:
            case SyntaxKind.ContinueKeyword:
            case SyntaxKind.DoKeyword:
            case SyntaxKind.FinallyKeyword:
            case SyntaxKind.ForKeyword:
            case SyntaxKind.GotoKeyword:
            case SyntaxKind.IfKeyword:
            case SyntaxKind.ElseKeyword:
            case SyntaxKind.ScopedKeyword:
            case SyntaxKind.ReturnKeyword:
            case SyntaxKind.SwitchKeyword:
            case SyntaxKind.DeferKeyword:
            case SyntaxKind.TryKeyword:
            case SyntaxKind.UsingKeyword:
            case SyntaxKind.ForwardKeyword:
            case SyntaxKind.WhileKeyword:
            case SyntaxKind.ReverseKeyword:
            case SyntaxKind.CommitKeyword:
            case SyntaxKind.OrKeyword:
                return true;
            default:
                return false;
        }
    }

    private ExpressionSyntax ParseOperatorExpression(int parentPrecedence = 0) {
        _recursionDepth++;
        StackGuard.EnsureSufficientExecutionStack(_recursionDepth);
        var result = ParseOperatorExpressionCore(parentPrecedence);
        _recursionDepth--;
        return result;
    }

    private ExpressionSyntax ParseOperatorExpressionCore(int parentPrecedence = 0) {
        var kind = currentToken.kind;

        if (IsInvalidOperatorExpression(kind))
            return AddDiagnostic(CreateMissingIdentifierName(), Error.InvalidExpressionTerm(kind));

        ExpressionSyntax left;
        var unaryPrecedence = kind.GetUnaryPrecedence();

        if (unaryPrecedence != 0 && unaryPrecedence >= parentPrecedence && !IsTerminator()) {
            var operatorToken = EatToken();

            if (operatorToken.kind is SyntaxKind.PlusPlusToken or SyntaxKind.MinusMinusToken) {
                var operand = ParsePrimaryExpression(unaryPrecedence);
                left = SyntaxFactory.PrefixExpression(operatorToken, operand);
            } else if (operatorToken.kind == SyntaxKind.DollarToken) {
                left = ParseCompileTimeOperator(unaryPrecedence, operatorToken);
            } else {
                var operand = ParseOperatorExpression(unaryPrecedence);
                left = SyntaxFactory.UnaryExpression(operatorToken, operand);
            }
        } else {
            left = ParsePrimaryExpression(parentPrecedence);
        }

        while (true) {
            if (currentToken.kind == SyntaxKind.QuestionToken && !IsStartOfTernary()) {
                var operatorToken = EatToken();
                left = SyntaxFactory.PostfixExpression(left, operatorToken);
                continue;
            }

            break;
        }

        while (true) {
            var tokensToCombine = 1;
            var combinedTokenKind = currentToken.kind;
            var precedence = combinedTokenKind.GetBinaryPrecedence();

            if (currentToken.kind == SyntaxKind.GreaterThanToken &&
                Peek(1).kind is SyntaxKind.GreaterThanToken or SyntaxKind.GreaterThanEqualsToken &&
                NoTriviaBetween(currentToken, Peek(1))) {
                if (Peek(1).kind == SyntaxKind.GreaterThanToken) {
                    if (Peek(2).kind is SyntaxKind.GreaterThanToken or SyntaxKind.GreaterThanEqualsToken &&
                        NoTriviaBetween(Peek(1), Peek(2))) {
                        if (Peek(2).kind == SyntaxKind.GreaterThanToken) {
                            tokensToCombine = 3;
                            combinedTokenKind = SyntaxKind.GreaterThanGreaterThanGreaterThanToken;
                            precedence = combinedTokenKind.GetBinaryPrecedence();
                        } else {
                            // >>>=, needs to be handled by ParseAssignmentExpression or Lexer
                            break;
                        }
                    } else {
                        tokensToCombine = 2;
                        combinedTokenKind = SyntaxKind.GreaterThanGreaterThanToken;
                        precedence = combinedTokenKind.GetBinaryPrecedence();
                    }
                } else {
                    // >>=, needs to be handled by ParseAssignmentExpression or Lexer
                    break;
                }
            } else if (currentToken.kind == SyntaxKind.AsteriskToken &&
                Peek(1).kind == SyntaxKind.AsteriskToken &&
                NoTriviaBetween(currentToken, Peek(1))) {
                tokensToCombine = 2;
                combinedTokenKind = SyntaxKind.AsteriskAsteriskToken;
                precedence = combinedTokenKind.GetBinaryPrecedence();
            } else if (currentToken.kind == SyntaxKind.GreaterThanToken &&
                Peek(1).kind is SyntaxKind.LessThanToken or SyntaxKind.LessThanEqualsToken &&
                NoTriviaBetween(currentToken, Peek(1))) {
                break;
            }

            var associativity = combinedTokenKind.GetOperatorAssociativity();
            var shouldBreak = associativity == Associativity.Left
                ? precedence <= parentPrecedence
                : precedence < parentPrecedence;

            if (precedence == 0 || shouldBreak || IsTerminator())
                break;

            var operatorToken = EatToken();

            if (tokensToCombine == 2) {
                var operatorToken2 = EatToken();

                operatorToken = SyntaxFactory.Token(
                    operatorToken.GetLeadingTrivia(),
                    combinedTokenKind,
                    operatorToken2.GetTrailingTrivia()
                );
            } else if (tokensToCombine == 3) {
                EatToken();
                var operatorToken2 = EatToken();

                operatorToken = SyntaxFactory.Token(
                    operatorToken.GetLeadingTrivia(),
                    combinedTokenKind,
                    operatorToken2.GetTrailingTrivia()
                );
            } else if (tokensToCombine != 1) {
                throw ExceptionUtilities.Unreachable();
            }

            if (operatorToken.kind is SyntaxKind.IsKeyword or SyntaxKind.IsntKeyword) {
                left = ParseIsOrIsntOrIsPatternExpression(left, operatorToken);
            } else if (operatorToken.kind == SyntaxKind.AsKeyword) {
                var right = ParseType(allowRef: false, allowNoFollowUp: true, allowPointerTypes: false);
                left = SyntaxFactory.BinaryExpression(left, operatorToken, right);
            } else {
                var right = ParseOperatorExpression(precedence);
                left = SyntaxFactory.BinaryExpression(left, operatorToken, right);
            }
        }

        while (true) {
            var tokensToCombine = 1;
            var combinedTokenKind = currentToken.kind;
            var precedence = combinedTokenKind.GetTernaryPrecedence();

            if (currentToken.kind == SyntaxKind.GreaterThanToken &&
                Peek(1).kind is SyntaxKind.LessThanToken or SyntaxKind.LessThanEqualsToken &&
                NoTriviaBetween(currentToken, Peek(1))) {
                tokensToCombine = 2;
                combinedTokenKind = Peek(1).kind == SyntaxKind.LessThanToken
                    ? SyntaxKind.GreaterThanLessThanToken
                    : SyntaxKind.GreaterThanLessThanEqualsToken;
                precedence = combinedTokenKind.GetTernaryPrecedence();
            }

            if (precedence == 0 || precedence < parentPrecedence || IsTerminator())
                break;

            var leftOperatorToken = EatToken();

            if (tokensToCombine == 2) {
                var operatorToken2 = EatToken();

                leftOperatorToken = SyntaxFactory.Token(
                    leftOperatorToken.GetLeadingTrivia(),
                    combinedTokenKind,
                    operatorToken2.GetTrailingTrivia()
                );
            } else if (tokensToCombine != 1) {
                throw ExceptionUtilities.Unreachable();
            }

            if (leftOperatorToken.kind is SyntaxKind.GreaterThanLessThanToken
                                       or SyntaxKind.GreaterThanLessThanEqualsToken) {
                left = ParseClampExpression(precedence, left, leftOperatorToken);
            } else {
                var center = ParseOperatorExpression(precedence);
                var rightOperatorToken = Match(leftOperatorToken.kind.GetTernaryOperatorPair());
                var right = ParseOperatorExpression(precedence);
                left = SyntaxFactory.TernaryExpression(left, leftOperatorToken, center, rightOperatorToken, right);
            }
        }

        return left;

        bool IsStartOfTernary() {
            var resetPoint = GetResetPoint();

            var opToken = EatToken();
            ParseOperatorExpression(opToken.kind.GetTernaryPrecedence());

            if (currentToken.kind == opToken.kind.GetTernaryOperatorPair()) {
                Reset(resetPoint);
                return true;
            }

            Reset(resetPoint);
            return false;
        }
    }

    private ExpressionSyntax ParseCompileTimeOperator(int precedence, SyntaxToken operatorToken) {
        switch (currentToken.contextualKind) {
            case SyntaxKind.CodeKeyword: {
                    var codeKeyword = ConvertToKeyword(EatToken());
                    var openParen = MatchOpenParen();
                    var statement = ParseStatement();
                    var closeParen = MatchCloseParen();
                    return SyntaxFactory.CodeExpression(operatorToken, codeKeyword, openParen, statement, closeParen);
                }
            case SyntaxKind.CodestrKeyword: {
                    var codeKeyword = ConvertToKeyword(EatToken());
                    var openParen = MatchOpenParen();
                    var expression = ParseExpression();
                    var closeParen = MatchCloseParen();

                    return SyntaxFactory.CodeStrExpression(
                        operatorToken,
                        codeKeyword,
                        openParen,
                        expression,
                        closeParen
                    );
                }
            case SyntaxKind.ExecKeyword: {
                    var execKeyword = ConvertToKeyword(EatToken());
                    var openParen = MatchOpenParen();
                    var expression = ParseExpression();
                    var closeParen = MatchCloseParen();
                    return SyntaxFactory.ExecExpression(operatorToken, execKeyword, openParen, expression, closeParen);
                }
            case SyntaxKind.TypeKeyword: {
                    var typeKeyword = ConvertToKeyword(EatToken());
                    var openParen = MatchOpenParen();
                    var expression = ParseExpression();
                    var closeParen = MatchCloseParen();
                    return SyntaxFactory.TypeExpression(operatorToken, typeKeyword, openParen, expression, closeParen);
                }
            case SyntaxKind.LocationKeyword: {
                    var locationKeyword = ConvertToKeyword(EatToken());
                    return SyntaxFactory.LocationExpression(operatorToken, locationKeyword);
                }
            case SyntaxKind.ErrorKeyword:
            case SyntaxKind.WarningKeyword:
            case SyntaxKind.InfoKeyword: {
                    var severityKeyword = ConvertToKeyword(EatToken());
                    var openParen = MatchOpenParen();
                    var expression = ParseExpression();
                    var closeParen = MatchCloseParen();
                    var prefixTarget = IsPossibleExpression(allowBinaryAndAssignment: true) ? ParseExpression() : null;

                    return SyntaxFactory.DiagnosticExpression(
                        operatorToken,
                        severityKeyword,
                        openParen,
                        expression,
                        closeParen,
                        prefixTarget
                    );
                }
            default:
                var operand = ParseOperatorExpression(precedence);
                return SyntaxFactory.UnaryExpression(operatorToken, operand);
        }
    }

    private ClampExpressionSyntax ParseClampExpression(
        int precedence,
        ExpressionSyntax left,
        SyntaxToken operatorToken) {
        var openBracket = Match(SyntaxKind.OpenBracketToken);
        var lower = ParseOperatorExpression(precedence);
        var comma = Match(SyntaxKind.CommaToken);
        var upper = ParseOperatorExpression(precedence);
        var closeBracket = Match(SyntaxKind.CloseBracketToken);
        return SyntaxFactory.ClampExpression(left, operatorToken, openBracket, lower, comma, upper, closeBracket);
    }

    private ExpressionSyntax ParseIsOrIsntOrIsPatternExpression(ExpressionSyntax left, SyntaxToken operatorToken) {
        if (currentToken.kind == SyntaxKind.NullKeyword) {
            var right = ParseNullLiteral();
            return SyntaxFactory.BinaryExpression(left, operatorToken, right);
        }

        var saved = _context;
        _context |= ParserContext.InPattern;
        var type = ParseType(allowRef: false, allowNoFollowUp: true, allowPointerTypes: false);
        _context = saved;

        if (currentToken.kind == SyntaxKind.IdentifierToken && operatorToken.kind == SyntaxKind.IsKeyword) {
            var identifier = EatToken();
            var pattern = SyntaxFactory.DeclarationPattern(type, identifier);
            return SyntaxFactory.IsPatternExpression(left, operatorToken, pattern);
        }

        return SyntaxFactory.BinaryExpression(left, operatorToken, type);
    }

    private ExpressionSyntax ParsePrimaryExpressionInternal(int parentPrecedence) {
        switch (currentToken.kind) {
            case SyntaxKind.OpenParenToken:
                return ParseCastOrParenthesizedOrTupleExpression();
            case SyntaxKind.GraveToken:
                return ParseLateIdentifierName();
            case SyntaxKind.TrueKeyword:
            case SyntaxKind.FalseKeyword:
                return ParseBooleanLiteral();
            case SyntaxKind.LowlevelKeyword:
            case SyntaxKind.DefaultKeyword:
                return ParseDefaultLiteralOrExpression();
            case SyntaxKind.NumericLiteralToken:
                return ParseNumericLiteral();
            case SyntaxKind.ExtendedLiteralToken:
                return ParseExtendedLiteral();
            case SyntaxKind.StringLiteralToken:
                return ParseStringLiteral();
            case SyntaxKind.MultilineStringLiteralToken:
                return ParseMultilineStringLiteral();
            case SyntaxKind.CStringLiteralToken:
                return ParseCStringLiteral();
            case SyntaxKind.CWStringLiteralToken:
                return ParseCWStringLiteral();
            case SyntaxKind.InterpolatedStringLiteralToken:
                return ParseInterpolatedStringLiteral();
            case SyntaxKind.InterpolatedStringStartToken:
            case SyntaxKind.InterpolatedStringEndToken:
                throw ExceptionUtilities.UnexpectedValue(currentToken.kind);
            case SyntaxKind.CharacterLiteralToken:
                return ParseCharacterLiteral();
            case SyntaxKind.NullKeyword:
                return ParseNullLiteral();
            case SyntaxKind.NullptrKeyword:
                return ParseNullptrLiteral();
            case SyntaxKind.OpenBraceToken:
                return ParseInitializerListOrDictionaryExpression();
            case SyntaxKind.TypeOfKeyword:
                return ParseTypeOfExpression();
            case SyntaxKind.NameOfKeyword:
                return ParseNameOfExpression();
            case SyntaxKind.BindsKeyword:
                return ParseBindsExpression();
            case SyntaxKind.SizeOfKeyword:
                return ParseSizeOfExpression();
            case SyntaxKind.StackAllocKeyword:
                return ParseStackAllocExpression();
            case SyntaxKind.NewKeyword:
                return ParseObjectOrArrayCreationExpression();
            case SyntaxKind.ThisKeyword:
                return ParseThisExpression();
            case SyntaxKind.BaseKeyword:
                return ParseBaseExpression();
            case SyntaxKind.ThrowKeyword:
                return ParseThrowExpression();
            case SyntaxKind.RefKeyword when parentPrecedence == 0:
                return ParseReferenceExpression();
            case SyntaxKind.RefKeyword when parentPrecedence > 0:
                return AddDiagnostic(ParseReferenceExpression(), Error.InvalidExpressionTerm(SyntaxKind.RefKeyword));
            case SyntaxKind.ColonColonToken:
                return ParseAliasQualifiedName();
            case SyntaxKind.PeriodToken:
                return ParseImplicitEnumFieldExpression();
            case SyntaxKind.WithKeyword:
                return ParseWithExpression();
            case SyntaxKind.ReversibleKeyword:
                return ParseReversibleExpression();
            case SyntaxKind.CheckedKeyword:
                return ParseCheckedExpression();
            case SyntaxKind.IdentifierToken:
                return ParseFieldExpressionOrLastCaseName();
            case SyntaxKind.GlobalKeyword:
            default:
                return ParseLastCaseName();
        }
    }

    private ExpressionSyntax ParseImplicitEnumFieldExpression() {
        var period = EatToken();
        var identifier = Match(SyntaxKind.IdentifierToken);
        return SyntaxFactory.ImplicitEnumFieldExpression(period, identifier);
    }

    private WithExpressionSyntax ParseWithExpression() {
        var keyword = EatToken();
        var openParenthesis = MatchOpenParen();
        var expressions = ParseAssignmentExpressionList();
        var closeParenthesis = MatchCloseParen();
        var body = ParseExpression();

        return SyntaxFactory.WithExpression(
            keyword,
            openParenthesis,
            expressions,
            closeParenthesis,
            body
        );
    }

    private ReversibleExpressionSyntax ParseReversibleExpression() {
        var keyword = EatToken();
        var identifier = Match(SyntaxKind.IdentifierToken, SyntaxKind.ColonToken);
        var colon = Match(SyntaxKind.ColonToken);
        var expression = ParseExpression();
        return SyntaxFactory.ReversibleExpression(keyword, identifier, colon, expression);
    }

    private CheckedExpressionSyntax ParseCheckedExpression() {
        var keyword = EatToken();
        var openParen = MatchOpenParen();
        var expression = ParseExpression();
        var closeParen = MatchCloseParen();
        return SyntaxFactory.CheckedExpression(keyword, openParen, expression, closeParen);
    }

    private ExpressionSyntax ParsePrimaryExpression(int parentPrecedence = 0, ExpressionSyntax left = null) {
        left ??= ParsePrimaryExpressionInternal(parentPrecedence);

        var lastTokenPosition = -1;

        while (IsMakingProgress(ref lastTokenPosition)) {
            var startToken = currentToken;
            var precedence = currentToken.kind.GetPrimaryPrecedence();

            if (precedence == 0 || precedence <= parentPrecedence)
                break;

            if (startToken.kind == SyntaxKind.MinusGreaterThanToken && IsNullBindingContractTarget())
                return left;

            left = ParseCorrectPrimaryOperator(left);
            left = ParsePrimaryExpression(precedence, left);
        }

        return left;

        ExpressionSyntax ParseCorrectPrimaryOperator(ExpressionSyntax expression) {
            switch (currentToken.kind) {
                case SyntaxKind.OpenParenToken:
                    return ParseCallExpression(expression);
                case SyntaxKind.OpenBracketToken:
                case SyntaxKind.QuestionOpenBracketToken:
                    return ParseIndexExpression(expression);
                case SyntaxKind.PeriodToken:
                case SyntaxKind.QuestionPeriodToken:
                case SyntaxKind.MinusGreaterThanToken when !IsNullBindingContractTarget():
                    return ParseMemberAccessExpression(expression);
                case SyntaxKind.QuestionPeriodPeriodToken:
                    return ParseCascadeListExpression(expression);
                case SyntaxKind.MinusMinusToken:
                case SyntaxKind.PlusPlusToken:
                case SyntaxKind.ExclamationToken:
                case SyntaxKind.ExclamationExclamationToken:
                    return ParsePostfixExpression(expression);
                case SyntaxKind.PeriodPeriodToken:
                    if ((_context & ParserContext.InForEach) != 0) {
                        SyntaxKind combinedTokenKind;

                        if (Peek(1).kind is SyntaxKind.LessThanToken or SyntaxKind.EqualsToken &&
                            NoTriviaBetween(currentToken, Peek(1))) {
                            combinedTokenKind = Peek(1).kind == SyntaxKind.LessThanToken
                                ? SyntaxKind.PeriodPeriodLessThanToken
                                : SyntaxKind.PeriodPeriodEqualsToken;
                        } else {
                            goto case SyntaxKind.QuestionPeriodPeriodToken;
                        }

                        var operatorToken = SyntaxFactory.Token(
                            EatToken().GetLeadingTrivia(),
                            combinedTokenKind,
                            EatToken().GetTrailingTrivia()
                        );

                        return ParseRangeExpression(expression, operatorToken);
                    } else {
                        goto case SyntaxKind.QuestionPeriodPeriodToken;
                    }
                case SyntaxKind.OrKeyword:
                    return ParseOrExpression(expression);
                default:
                    return expression;
            }
        }

        bool IsNullBindingContractTarget() {
            if ((_context & ParserContext.InIfCondition) != 0) {
                var offset = 1;

                if (Peek(offset).kind == SyntaxKind.ConstKeyword)
                    offset++;

                if (Peek(offset).kind == SyntaxKind.IdentifierToken &&
                    Peek(offset + 1).kind == SyntaxKind.ExclamationToken &&
                    Peek(offset + 2).kind == SyntaxKind.CloseParenToken) {
                    return true;
                }
            }

            return false;
        }
    }

    private ScanTypeFlags ScanType() {
        return ScanType(out _);
    }

    private ScanTypeFlags ScanType(out SyntaxToken lastTokenOfType) {
        return ScanType(ParseTypeMode.Normal, out lastTokenOfType);
    }

    private ScanTypeFlags ScanType(ParseTypeMode mode, out SyntaxToken lastTokenOfType) {
        ScanTypeFlags result;

        if (currentToken.kind == SyntaxKind.RefKeyword) {
            EatToken();

            if (currentToken.kind is SyntaxKind.ConstKeyword or SyntaxKind.FinalKeyword)
                EatToken();
        }

        if (currentToken.kind == SyntaxKind.EnumKeyword) {
            EatToken();

            if (currentToken.contextualKind == SyntaxKind.FlagsKeyword)
                EatToken();

            if (currentToken.kind == SyntaxKind.ExtendsKeyword) {
                result = ScanType(mode, out lastTokenOfType);

                if (result == ScanTypeFlags.NotType)
                    return ScanTypeFlags.NotType;
            }

            if (currentToken.kind != SyntaxKind.OpenBraceToken) {
                lastTokenOfType = null;
                return ScanTypeFlags.NotType;
            }

            EatToken();
            // TODO Potentially expensive, but if we got this far it's probably a type
            // If we don't care about lastTokenOfType, we can just return MustBeType here instead of parsing further
            _ = ParseEnumMembers();

            if (currentToken.kind != SyntaxKind.CloseBraceToken) {
                lastTokenOfType = null;
                return ScanTypeFlags.NotType;
            }

            lastTokenOfType = EatToken();
            result = ScanTypeFlags.AnonymousEnumType;
        } else if (currentToken.kind is SyntaxKind.IdentifierToken or SyntaxKind.ColonColonToken) {
            bool isAlias;

            if (currentToken.kind is SyntaxKind.ColonColonToken) {
                result = ScanTypeFlags.NonTemplateTypeOrExpression;
                isAlias = true;
                lastTokenOfType = null;
            } else {
                isAlias = Peek(1).kind == SyntaxKind.ColonColonToken;
                result = ScanNamedTypePart(out lastTokenOfType);

                if (result == ScanTypeFlags.NotType)
                    return ScanTypeFlags.NotType;
            }

            for (var firstLoop = true; currentToken.kind is SyntaxKind.PeriodToken or SyntaxKind.ColonColonToken; firstLoop = false) {
                if (!firstLoop)
                    isAlias = false;

                EatToken();
                result = ScanNamedTypePart(out lastTokenOfType);

                if (result == ScanTypeFlags.NotType)
                    return ScanTypeFlags.NotType;
            }

            if (isAlias)
                result = ScanTypeFlags.AliasQualifiedName;
        } else if (currentToken.kind == SyntaxKind.OpenParenToken) {
            lastTokenOfType = EatToken();
            result = ScanTupleType(out lastTokenOfType);

            if (result == ScanTypeFlags.NotType)
                return ScanTypeFlags.NotType;
        } else {
            lastTokenOfType = null;
            return ScanTypeFlags.NotType;
        }

        var lastTokenPosition = -1;

        while (IsMakingProgress(ref lastTokenPosition)) {
            switch (currentToken.kind) {
                case SyntaxKind.ExclamationToken
                        when lastTokenOfType.kind is not SyntaxKind.ExclamationToken
                                                  and not SyntaxKind.QuestionToken
                                                  and not SyntaxKind.AsteriskToken:
                    lastTokenOfType = EatToken();
                    result = ScanTypeFlags.NonNullableType;
                    break;
                case SyntaxKind.QuestionToken
                        when lastTokenOfType.kind is not SyntaxKind.ExclamationToken
                                                  and not SyntaxKind.QuestionToken
                                                  and not SyntaxKind.AsteriskToken:
                    lastTokenOfType = EatToken();
                    result = ScanTypeFlags.NullableType;
                    break;
                case SyntaxKind.AsteriskToken:
                    switch (mode) {
                        default:
                            lastTokenOfType = EatToken();

                            if (result is ScanTypeFlags.TemplateTypeOrExpression or ScanTypeFlags.NonTemplateTypeOrExpression)
                                result = ScanTypeFlags.PointerOrMultiplication;
                            else if (result == ScanTypeFlags.TemplateTypeOrMethod)
                                result = ScanTypeFlags.MustBeType;

                            break;
                    }

                    break;
                case SyntaxKind.OpenParenToken:
                    result = ScanFunctionPointerType(out lastTokenOfType);
                    break;
                case SyntaxKind.OpenBracketToken:
                case SyntaxKind.QuestionOpenBracketToken:
                    EatToken();

                    while (currentToken.kind == SyntaxKind.CommaToken)
                        EatToken();

                    if (currentToken.kind != SyntaxKind.CloseBracketToken) {
                        lastTokenOfType = null;
                        return ScanTypeFlags.NotType;
                    }

                    lastTokenOfType = EatToken();
                    result = ScanTypeFlags.MustBeType;
                    break;
                default:
                    goto done;
            }
        }

done:
        return result;
    }

    private ScanTypeFlags ScanTupleType(out SyntaxToken lastTokenOfType) {
        var tupleElementType = ScanType(out lastTokenOfType);

        if (tupleElementType != ScanTypeFlags.NotType) {
            if (currentToken.kind == SyntaxKind.IdentifierToken)
                lastTokenOfType = EatToken();

            if (currentToken.kind == SyntaxKind.CommaToken) {
                do {
                    lastTokenOfType = EatToken();
                    tupleElementType = ScanType(out lastTokenOfType);

                    if (tupleElementType == ScanTypeFlags.NotType) {
                        lastTokenOfType = EatToken();
                        return ScanTypeFlags.NotType;
                    }

                    if (currentToken.kind == SyntaxKind.IdentifierToken)
                        lastTokenOfType = EatToken();
                } while (currentToken.kind == SyntaxKind.CommaToken);

                if (currentToken.kind == SyntaxKind.CloseParenToken) {
                    lastTokenOfType = EatToken();
                    return ScanTypeFlags.TupleType;
                }
            }
        }

        lastTokenOfType = null;
        return ScanTypeFlags.NotType;
    }

    private void ScanNamedTypePart() {
        ScanNamedTypePart(out _);
    }

    private ScanTypeFlags ScanNamedTypePart(out SyntaxToken lastTokenOfType) {
        if (currentToken.kind != SyntaxKind.IdentifierToken) {
            lastTokenOfType = null;
            return ScanTypeFlags.NotType;
        }

        lastTokenOfType = EatToken();

        if (currentToken.kind == SyntaxKind.LessThanToken)
            return ScanPossibleTemplateArgumentList(out lastTokenOfType, out _);
        else
            return ScanTypeFlags.NonTemplateTypeOrExpression;
    }

    private ScanTypeFlags ScanPossibleTemplateParameterList(
        out SyntaxToken lastTokenOfType,
        out bool isDefinitelyTemplateParameterList) {
        // TODO Do extra checks after initial fail?
        var resetPoint = GetResetPoint();

        var list = ParseTemplateParameterList();

        // Reset(resetPoint);

        if (!list.containsDiagnosticsNoDirectives) {
            isDefinitelyTemplateParameterList = true;
            lastTokenOfType = list.GetLastToken();
            return ScanTypeFlags.TemplateTypeOrMethod;
        }

        Reset(resetPoint);

        lastTokenOfType = null;
        isDefinitelyTemplateParameterList = false;
        return ScanTypeFlags.NotType;
    }

    private ScanTypeFlags ScanPossibleTemplateArgumentList(
        out SyntaxToken lastTokenOfType,
        out bool isDefinitelyTemplateArgumentList) {
        var resetPoint = GetResetPoint();

        // TODO Need the param `int offset`?
        // for (; offset > 0; offset--)
        //     EatToken();

        var list = ParseTemplateArgumentList();

        // Reset(resetPoint);

        if (!list.containsDiagnosticsNoDirectives) {
            isDefinitelyTemplateArgumentList = true;
            lastTokenOfType = list.GetLastToken();
            return ScanTypeFlags.TemplateTypeOrMethod;
        }

        Reset(resetPoint);

        lastTokenOfType = null;
        isDefinitelyTemplateArgumentList = false;
        return ScanTypeFlags.NotType;
    }

    private ScanTypeFlags ScanFunctionPointerType(out SyntaxToken lastTokenOfType) {
        var parenthesisStack = 0;
        var parenOffset = 0;

        while (Peek(parenOffset).kind != SyntaxKind.EndOfFileToken) {
            if (Peek(parenOffset).kind == SyntaxKind.OpenParenToken)
                parenthesisStack++;
            else if (Peek(parenOffset).kind == SyntaxKind.CloseParenToken)
                parenthesisStack--;

            if (Peek(parenOffset).kind == SyntaxKind.CloseParenToken && parenthesisStack == 0) {
                parenOffset++;
                break;
            } else {
                parenOffset++;
            }
        }

        if (Peek(parenOffset).kind is not SyntaxKind.AsteriskToken) {
            while (parenOffset > 0) {
                EatToken();
                parenOffset--;
            }

            lastTokenOfType = currentToken;
            return ScanTypeFlags.FunctionTypeOrCall;
        } else {
            while (parenOffset > 0) {
                EatToken();
                parenOffset--;
            }

            EatToken();

            if (currentToken.kind == SyntaxKind.TildeToken)
                EatToken();

            lastTokenOfType = currentToken;
            return ScanTypeFlags.MustBeType;
        }
    }

    private ExpressionSyntax ParseCastOrParenthesizedOrTupleExpression() {
        var resetPoint = GetResetPoint();

        if (ScanCast(out var isBitCast)) {
            Reset(resetPoint);
            return isBitCast ? ParseBitCastExpression() : ParseCastExpression();
        }

        if (currentToken.kind == SyntaxKind.IdentifierToken && Peek(1).kind == SyntaxKind.CommaToken) {
            Reset(resetPoint);
            return ParseTupleExpression(MatchOpenParen(), ParseDeclarationOrExpression());
        }

        Reset(resetPoint);

        var openParenthesis = MatchOpenParen();
        var expression = ParseExpression();

        if (currentToken.kind == SyntaxKind.CommaToken)
            return ParseTupleExpression(openParenthesis, expression);

        var closeParenthesis = MatchCloseParen();

        return SyntaxFactory.ParenthesisExpression(openParenthesis, expression, closeParenthesis);
    }

    private TupleExpressionSyntax ParseTupleExpression(SyntaxToken openParenthesis, ExpressionSyntax firstElement) {
        var nodesAndSeparators = _pool.Allocate<BelteSyntaxNode>();
        nodesAndSeparators.Add(firstElement);

        while (currentToken.kind == SyntaxKind.CommaToken) {
            nodesAndSeparators.Add(EatToken());
            nodesAndSeparators.Add(ParseDeclarationOrExpression());
        }

        if (nodesAndSeparators.Count < 2) {
            nodesAndSeparators.Add(SyntaxFactory.Missing(SyntaxKind.CommaToken));
            var missing = AddDiagnostic(CreateMissingIdentifierName(), Error.TupleTooFewElements());
            nodesAndSeparators.Add(missing);
        }

        var closeParenthesis = MatchCloseParen();
        var elements = _pool.ToSeparatedListAndFree<ExpressionSyntax>(nodesAndSeparators);

        return SyntaxFactory.TupleExpression(openParenthesis, elements, closeParenthesis);
    }

    private bool ScanCast(out bool isBitCast) {
        isBitCast = false;

        if (currentToken.kind != SyntaxKind.OpenParenToken)
            return false;

        EatToken();

        var type = ScanType();

        if (type == ScanTypeFlags.NotType)
            return false;

        if (currentToken.kind == SyntaxKind.AmpersandToken) {
            isBitCast = true;
            EatToken();
        }

        if (currentToken.kind != SyntaxKind.CloseParenToken)
            return false;

        EatToken();

        switch (type) {
            case ScanTypeFlags.PointerOrMultiplication:
            case ScanTypeFlags.NonNullableType:
            case ScanTypeFlags.NullableType:
            case ScanTypeFlags.MustBeType:
            case ScanTypeFlags.AliasQualifiedName:
            case ScanTypeFlags.AnonymousEnumType:
                return true;
            case ScanTypeFlags.FunctionTypeOrCall:
                return CanFollowCast(currentToken.kind);
            case ScanTypeFlags.TemplateTypeOrMethod:
            case ScanTypeFlags.TupleType:
                return currentToken.kind == SyntaxKind.OpenBracketToken || CanFollowCast(currentToken.kind);
            case ScanTypeFlags.TemplateTypeOrExpression:
            case ScanTypeFlags.NonTemplateTypeOrExpression:
                if (currentToken.kind == SyntaxKind.OpenBracketToken && Peek(1).kind == SyntaxKind.CloseBracketToken)
                    return true;

                return CanFollowCast(currentToken.kind);
            default:
                throw ExceptionUtilities.UnexpectedValue(type);
        }
    }

    private static bool CanFollowCast(SyntaxKind kind) {
        switch (kind) {
            case SyntaxKind.AsKeyword:
            case SyntaxKind.IsKeyword:
            case SyntaxKind.SemicolonToken:
            case SyntaxKind.CloseParenToken:
            case SyntaxKind.CloseBracketToken:
            case SyntaxKind.OpenBraceToken:
            case SyntaxKind.CloseBraceToken:
            case SyntaxKind.CommaToken:
            case SyntaxKind.EqualsToken:
            case SyntaxKind.PlusEqualsToken:
            case SyntaxKind.MinusEqualsToken:
            case SyntaxKind.AsteriskEqualsToken:
            case SyntaxKind.SlashEqualsToken:
            case SyntaxKind.PercentEqualsToken:
            case SyntaxKind.AmpersandEqualsToken:
            case SyntaxKind.CaretEqualsToken:
            case SyntaxKind.PipeEqualsToken:
            case SyntaxKind.LessThanLessThanEqualsToken:
            case SyntaxKind.GreaterThanGreaterThanEqualsToken:
            case SyntaxKind.GreaterThanGreaterThanGreaterThanEqualsToken:
            case SyntaxKind.ColonToken:
            case SyntaxKind.PipePipeToken:
            case SyntaxKind.AmpersandAmpersandToken:
            case SyntaxKind.PipeToken:
            case SyntaxKind.CaretToken:
            case SyntaxKind.EqualsEqualsToken:
            case SyntaxKind.ExclamationEqualsToken:
            case SyntaxKind.LessThanToken:
            case SyntaxKind.LessThanEqualsToken:
            case SyntaxKind.GreaterThanToken:
            case SyntaxKind.GreaterThanEqualsToken:
            case SyntaxKind.QuestionQuestionEqualsToken:
            case SyntaxKind.QuestionExclamationEqualsToken:
            case SyntaxKind.LessThanLessThanToken:
            case SyntaxKind.GreaterThanGreaterThanToken:
            case SyntaxKind.GreaterThanGreaterThanGreaterThanToken:
            case SyntaxKind.SlashToken:
            case SyntaxKind.PercentToken:
            case SyntaxKind.OpenBracketToken:
            case SyntaxKind.PeriodToken:
            case SyntaxKind.MinusGreaterThanToken:
            case SyntaxKind.QuestionQuestionToken:
            case SyntaxKind.QuestionExclamationToken:
            case SyntaxKind.PlusToken:
            case SyntaxKind.MinusToken:
            case SyntaxKind.AsteriskToken:
            case SyntaxKind.PlusPlusToken:
            case SyntaxKind.MinusMinusToken:
            case SyntaxKind.AmpersandToken:
            case SyntaxKind.EndOfFileToken:
                return false;
            default:
                return true;
        }
    }

    private static bool CanFollowFunctionType(SyntaxKind kind, bool allowNoFollowUp) {
        switch (kind) {
            case SyntaxKind.SemicolonToken when allowNoFollowUp:
            case SyntaxKind.CloseParenToken:
            case SyntaxKind.CommaToken:
            case SyntaxKind.OpenBracketToken:
            case SyntaxKind.IdentifierToken:
            case SyntaxKind.ExclamationToken:
            case SyntaxKind.QuestionToken:
                return true;
            default:
                return false;
        }
    }

    private bool CanFollowTemplateArgumentList(SyntaxKind kind) {
        var inExpression = (_context & ParserContext.InExpression) != 0;
        var inPattern = (_context & ParserContext.InPattern) != 0;

        switch (kind) {
            case SyntaxKind.IdentifierToken when !inExpression || inPattern:
            case SyntaxKind.SemicolonToken:
            case SyntaxKind.OpenParenToken:
            case SyntaxKind.CloseParenToken:
            case SyntaxKind.OpenBracketToken:
            case SyntaxKind.CloseBracketToken:
            case SyntaxKind.OpenBraceToken:
            case SyntaxKind.CloseBraceToken:
            case SyntaxKind.CommaToken:
            case SyntaxKind.ExclamationToken:
            case SyntaxKind.QuestionToken:
            case SyntaxKind.GreaterThanToken:
            case SyntaxKind.GreaterThanGreaterThanToken:
            case SyntaxKind.GreaterThanGreaterThanGreaterThanToken:
            case SyntaxKind.PeriodToken:
            case SyntaxKind.AsteriskToken:
            case SyntaxKind.EndOfFileToken:
                return true;
            default:
                return false;
        }
    }

    private ExpressionSyntax ParseCastExpression() {
        var openParenthesis = Match(SyntaxKind.OpenParenToken, SyntaxKind.IdentifierToken);
        var type = ParseType(false, false);
        var closeParenthesis = Match(SyntaxKind.CloseParenToken);

        // ? We treat casts as unary precedence so we grab a random unary operator
        // ? We can't set ParenToken as an actual unary operator because then ParseUnaryExpression grabs parens before
        // ? we can parse parenthesized expressions properly
        var expression = ParseOperatorExpression(SyntaxKind.DollarToken.GetUnaryPrecedence());

        return SyntaxFactory.CastExpression(openParenthesis, type, closeParenthesis, expression);
    }

    private ExpressionSyntax ParseBitCastExpression() {
        var openParenthesis = Match(SyntaxKind.OpenParenToken, SyntaxKind.IdentifierToken);
        var type = ParseType(false, false);
        var ampersand = Match(SyntaxKind.AmpersandToken, SyntaxKind.CloseParenToken);
        var closeParenthesis = Match(SyntaxKind.CloseParenToken);
        var expression = ParseOperatorExpression(SyntaxKind.DollarToken.GetUnaryPrecedence());
        return SyntaxFactory.BitCastExpression(openParenthesis, type, ampersand, closeParenthesis, expression);
    }

    private ExpressionSyntax ParseReferenceExpression() {
        var keyword = Match(SyntaxKind.RefKeyword);
        var expression = ParseExpression();

        return SyntaxFactory.ReferenceExpression(keyword, expression);
    }

    private ExpressionSyntax ParsePostfixExpression(ExpressionSyntax operand) {
        var operatorToken = EatToken();
        return SyntaxFactory.PostfixExpression(operand, operatorToken);
    }

    private ExpressionSyntax ParseOrExpression(ExpressionSyntax expression) {
        var orKeyword = EatToken();

        switch (currentToken.kind) {
            case SyntaxKind.ReturnKeyword:
            case SyntaxKind.ThrowKeyword:
            case SyntaxKind.BreakKeyword:
            case SyntaxKind.ContinueKeyword:
                var keyword = EatToken();
                return SyntaxFactory.OrJumpExpression(expression, orKeyword, keyword);
            default:
                var value = ParseExpression();
                return SyntaxFactory.OrValueExpression(expression, orKeyword, value);
        }
    }

    private ExpressionSyntax ParseInitializerListOrDictionaryExpression() {
        var left = MatchOpenBrace();

        var nodesAndSeparators = _pool.Allocate<BelteSyntaxNode>();

        if (currentToken.kind == SyntaxKind.CloseBraceToken) {
            return SyntaxFactory.InitializerListExpression(
                left,
                _pool.ToSeparatedListAndFree<ExpressionSyntax>(nodesAndSeparators),
                MatchCloseBrace()
            );
        }

        var firstElement = ParseExpression();

        if (TryParseInitializerDictionaryExpression(left, nodesAndSeparators, firstElement, out var dictionary))
            return dictionary;

        return ParseInitializerListExpressionContinued(left, nodesAndSeparators, firstElement);
    }

    private InitializerListExpressionSyntax ParseInitializerListExpression() {
        var leftBrace = MatchOpenBrace();
        var nodesAndSeparators = _pool.Allocate<BelteSyntaxNode>();

        if (currentToken.kind == SyntaxKind.CloseBraceToken) {
            return SyntaxFactory.InitializerListExpression(
                leftBrace,
                _pool.ToSeparatedListAndFree<ExpressionSyntax>(nodesAndSeparators),
                MatchCloseBrace()
            );
        }

        var firstElement = ParseExpression();
        return ParseInitializerListExpressionContinued(leftBrace, nodesAndSeparators, firstElement);
    }

    private InitializerListExpressionSyntax ParseInitializerListExpressionContinued(
        SyntaxToken leftBrace,
        SyntaxListBuilder<BelteSyntaxNode> nodesAndSeparators,
        ExpressionSyntax firstElement) {
        nodesAndSeparators.Add(firstElement);

        while (currentToken.kind == SyntaxKind.CommaToken) {
            nodesAndSeparators.Add(EatToken());
            nodesAndSeparators.Add(ParseExpression());
        }

        var separatedSyntaxList = _pool.ToSeparatedListAndFree<ExpressionSyntax>(nodesAndSeparators);
        var rightBrace = MatchCloseBrace();

        return SyntaxFactory.InitializerListExpression(leftBrace, separatedSyntaxList, rightBrace);
    }

    private bool TryParseInitializerDictionaryExpression(
        SyntaxToken leftBrace,
        SyntaxListBuilder<BelteSyntaxNode> nodesAndSeparators,
        ExpressionSyntax firstElement,
        out ExpressionSyntax result) {
        if (currentToken.kind != SyntaxKind.ColonToken) {
            result = null;
            return false;
        }

        result = ParseInitializerDictionaryExpressionContinued(leftBrace, nodesAndSeparators, firstElement);
        return true;
    }

    private ExpressionSyntax ParseInitializerDictionaryExpressionContinued(
        SyntaxToken leftBrace,
        SyntaxListBuilder<BelteSyntaxNode> nodesAndSeparators,
        ExpressionSyntax firstKey) {
        nodesAndSeparators.Add(ParseKeyValuePair(firstKey));

        while (currentToken.kind == SyntaxKind.CommaToken) {
            nodesAndSeparators.Add(EatToken());
            nodesAndSeparators.Add(ParseKeyValuePair());
        }

        var separatedSyntaxList = _pool.ToSeparatedListAndFree<KeyValuePairSyntax>(nodesAndSeparators);
        var rightBrace = MatchCloseBrace();

        return SyntaxFactory.InitializerDictionaryExpression(leftBrace, separatedSyntaxList, rightBrace);
    }

    private KeyValuePairSyntax ParseKeyValuePair(ExpressionSyntax key = null) {
        key ??= ParseExpression();
        var colon = Match(SyntaxKind.ColonToken);
        var value = ParseExpression();
        return SyntaxFactory.KeyValuePair(key, colon, value);
    }

    private ExpressionSyntax ParseTypeOfExpression() {
        var keyword = Match(SyntaxKind.TypeOfKeyword, SyntaxKind.OpenParenToken);
        var openParenthesis = Match(SyntaxKind.OpenParenToken, SyntaxKind.IdentifierToken);
        var type = ParseType(false);
        var closeParenthesis = Match(SyntaxKind.CloseParenToken);

        return SyntaxFactory.TypeOfExpression(keyword, openParenthesis, type, closeParenthesis);
    }

    private ExpressionSyntax ParseNameOfExpression() {
        var keyword = Match(SyntaxKind.NameOfKeyword, SyntaxKind.OpenParenToken);
        var openParenthesis = Match(SyntaxKind.OpenParenToken, SyntaxKind.IdentifierToken);
        var name = ParseQualifiedName();
        var closeParenthesis = Match(SyntaxKind.CloseParenToken);

        return SyntaxFactory.NameOfExpression(keyword, openParenthesis, name, closeParenthesis);
    }

    private ExpressionSyntax ParseBindsExpression() {
        var keyword = Match(SyntaxKind.BindsKeyword, SyntaxKind.OpenParenToken);
        var openParenthesis = MatchOpenParen();
        var expression = ParseExpression();
        var closeParenthesis = MatchCloseParen();

        return SyntaxFactory.BindsExpression(keyword, openParenthesis, expression, closeParenthesis);
    }

    private ExpressionSyntax ParseSizeOfExpression() {
        var keyword = Match(SyntaxKind.SizeOfKeyword, SyntaxKind.OpenParenToken);
        var openParenthesis = Match(SyntaxKind.OpenParenToken, SyntaxKind.IdentifierToken);
        var type = ParseType(false);
        var closeParenthesis = Match(SyntaxKind.CloseParenToken);

        return SyntaxFactory.SizeOfExpression(keyword, openParenthesis, type, closeParenthesis);
    }

    private ExpressionSyntax ParseStackAllocExpression() {
        var keyword = Match(SyntaxKind.StackAllocKeyword, SyntaxKind.IdentifierToken);
        var type = ParseType(false, allowArraySize: true);
        return SyntaxFactory.StackAllocExpression(keyword, type);
    }

    private ExpressionSyntax ParseObjectOrArrayCreationExpression() {
        var keyword = Match(SyntaxKind.NewKeyword, SyntaxKind.OpenParenToken, SyntaxKind.IdentifierToken);

        if (currentToken.kind == SyntaxKind.OpenParenToken) {
            // Tuple types are never legal here, we only check for them to enable better error reporting later
            var resetPoint = GetResetPoint();
            var tupleType = ParseType();

            if (!tupleType.containsDiagnosticsNoDirectives && currentToken.kind == SyntaxKind.OpenParenToken) {
                return ParseObjectCreationExpression(keyword, tupleType);
            } else {
                Reset(resetPoint);
                return ParseObjectCreationExpression(keyword, null);
            }
        }

        var type = ParseType(allowArraySize: true, allowFunctionType: false);

        if (IsArrayType(type))
            return ParseArrayCreationExpression(keyword, type);
        else
            return ParseObjectCreationExpression(keyword, type);

        static bool IsArrayType(TypeSyntax syntax) {
            if (syntax is ArrayTypeSyntax a)
                return true;
            else if (syntax is NonNullableTypeSyntax nn)
                return IsArrayType(nn.type);
            else if (syntax is NullableTypeSyntax n)
                return IsArrayType(n.type);
            else if (syntax is ReferenceTypeSyntax r)
                return IsArrayType(r.type);
            else
                return false;
        }
    }

    private ExpressionSyntax ParseObjectCreationExpression(SyntaxToken newKeyword, TypeSyntax type) {
        var argumentList = ParseArgumentList();
        return SyntaxFactory.ObjectCreationExpression(newKeyword, type, argumentList);
    }

    private ExpressionSyntax ParseArrayCreationExpression(SyntaxToken newKeyword, TypeSyntax type) {
        var initializer = currentToken.kind == SyntaxKind.OpenBraceToken
            ? ParseInitializerListExpression()
            : null;

        return SyntaxFactory.ArrayCreationExpression(newKeyword, type, initializer);
    }

    private ExpressionSyntax ParseThisExpression() {
        var keyword = Match(SyntaxKind.ThisKeyword);
        return SyntaxFactory.ThisExpression(keyword);
    }

    private ExpressionSyntax ParseBaseExpression() {
        var keyword = Match(SyntaxKind.BaseKeyword);
        return SyntaxFactory.BaseExpression(keyword);
    }

    private ExpressionSyntax ParseThrowExpression() {
        var keyword = Match(SyntaxKind.ThrowKeyword);
        var expression = ParseExpression();
        return SyntaxFactory.ThrowExpression(keyword, expression);
    }

    private ExpressionSyntax ParseMemberAccessExpression(ExpressionSyntax expression) {
        var operatorToken = EatToken();
        var name = ParseSimpleName();
        return SyntaxFactory.MemberAccessExpression(expression, operatorToken, name);
    }

    private ExpressionSyntax ParseRangeExpression(ExpressionSyntax expressionSyntax, SyntaxToken operatorToken) {
        var right = ParseOperatorExpression();
        return SyntaxFactory.RangeExpression(expressionSyntax, operatorToken, right);
    }

    private ExpressionSyntax ParseCascadeListExpression(ExpressionSyntax expression) {
        var cascades = ParseCascadeList();
        return SyntaxFactory.CascadeListExpression(expression, cascades);
    }

    private SyntaxList<CascadeExpressionSyntax> ParseCascadeList() {
        var nodes = _pool.Allocate<CascadeExpressionSyntax>();
        var parseNextCascade = true;

        while (parseNextCascade && currentToken.kind != SyntaxKind.EndOfFileToken) {
            if (currentToken.kind is SyntaxKind.PeriodPeriodToken or SyntaxKind.QuestionPeriodPeriodToken) {
                var cascade = ParseCascadeExpression();
                nodes.Add(cascade);
            } else {
                parseNextCascade = false;
            }
        }

        return _pool.ToListAndFree(nodes);
    }

    private CascadeExpressionSyntax ParseCascadeExpression() {
        var op = MatchTwo(SyntaxKind.PeriodPeriodToken, SyntaxKind.QuestionPeriodPeriodToken);
        var expression = ParseNonCascadeListExpression();
        return SyntaxFactory.CascadeExpression(op, expression);
    }

    private ExpressionSyntax ParseNonCascadeListExpression() {
        return ParseAssignmentExpression(true);
    }

    private ExpressionSyntax ParseIndexExpression(ExpressionSyntax expression) {
        var argumentList = ParseBracketedArgumentList();
        return SyntaxFactory.IndexExpression(expression, argumentList);
    }

    private ExpressionSyntax ParseCallExpression(ExpressionSyntax expression) {
        var argumentList = ParseArgumentList();
        return SyntaxFactory.CallExpression(expression, argumentList);
    }

    private TemplateArgumentListSyntax ParseTemplateArgumentList() {
        var openAngleBracket = Match(SyntaxKind.LessThanToken);

        _bracketStack.Push(SyntaxKind.GreaterThanToken);
        var savedTerminatorState = _terminatorState;
        var savedContext = _context;
        _terminatorState |= TerminatorState.IsEndOfTemplateArgumentList;
        _context |= ParserContext.InTemplateArgumentList;
        var arguments = ParseArguments(SyntaxKind.GreaterThanToken, allowEmpty: false);
        _terminatorState = savedTerminatorState;
        _context = savedContext;
        _bracketStack.Pop();

        var closeAngleBracket = Match(SyntaxKind.GreaterThanToken);

        return SyntaxFactory.TemplateArgumentList(openAngleBracket, arguments, closeAngleBracket);
    }

    private BracketedArgumentListSyntax ParseBracketedArgumentList() {
        if (_isIncrementalAndFactoryContextMatches && _currentNodeKind == SyntaxKind.BracketedArgumentList)
            return (BracketedArgumentListSyntax)EatNode();

        var openBracket = MatchTwo(SyntaxKind.OpenBracketToken, SyntaxKind.QuestionOpenBracketToken);
        _bracketStack.Push(SyntaxKind.CloseBracketToken);
        var arguments = ParseArguments(SyntaxKind.CloseBracketToken);
        _bracketStack.Pop();
        var closeBracket = Match(SyntaxKind.CloseBracketToken);

        return SyntaxFactory.BracketedArgumentList(openBracket, arguments, closeBracket);
    }

    private ArgumentListSyntax ParseArgumentList() {
        if (_isIncrementalAndFactoryContextMatches && _currentNodeKind == SyntaxKind.ArgumentList)
            return (ArgumentListSyntax)EatNode();

        var openParenthesis = MatchOpenParen();
        var arguments = ParseArguments(SyntaxKind.CloseParenToken);
        var closeParenthesis = MatchCloseParen();

        return SyntaxFactory.ArgumentList(openParenthesis, arguments, closeParenthesis);
    }

    private SeparatedSyntaxList<BaseArgumentSyntax> ParseArguments(SyntaxKind closeBracket, bool allowEmpty = true) {
        var nodesAndSeparators = _pool.Allocate<BelteSyntaxNode>();
        var parseNextArgument = true;

        if (currentToken.kind != closeBracket || !allowEmpty) {
            while (parseNextArgument && currentToken.kind != SyntaxKind.EndOfFileToken) {
                if (currentToken.kind != SyntaxKind.CommaToken && currentToken.kind != closeBracket) {
                    var argument = ParseArgument();
                    nodesAndSeparators.Add(argument);
                } else {
                    nodesAndSeparators.Add(
                        SyntaxFactory.OmittedArgument(SyntaxFactory.Token(SyntaxKind.OmittedArgumentToken))
                    );
                }

                if (currentToken.kind == SyntaxKind.CommaToken) {
                    var comma = EatToken();
                    nodesAndSeparators.Add(comma);
                } else {
                    parseNextArgument = false;
                }
            }
        }

        return _pool.ToSeparatedListAndFree<BaseArgumentSyntax>(nodesAndSeparators);
    }

    private ArgumentSyntax ParseArgument() {
        SyntaxToken name = null;
        SyntaxToken colon = null;
        SyntaxToken refKindKeyword = null;

        if (currentToken.kind == SyntaxKind.IdentifierToken && Peek(1).kind == SyntaxKind.ColonToken) {
            name = EatToken();
            colon = EatToken();
        }

        if (currentToken.kind is SyntaxKind.RefKeyword or SyntaxKind.OutKeyword)
            refKindKeyword = EatToken();

        ExpressionSyntax expression;

        if ((_context & ParserContext.InTemplateArgumentList) != 0) {
            var resetPoint = GetResetPoint();
            var type = ParseTemplateArgumentType();

            if (currentToken.kind is SyntaxKind.CommaToken or SyntaxKind.GreaterThanToken) {
                expression = type;
            } else {
                Reset(resetPoint);
                expression = ParseNonAssignmentExpression();
            }
        } else if (refKindKeyword?.kind == SyntaxKind.OutKeyword) {
            var resetPoint = GetResetPoint();
            var type = ParseType(allowRef: false);

            if (type.kind != SyntaxKind.EmptyName && !type.containsDiagnosticsNoDirectives &&
                currentToken.kind == SyntaxKind.IdentifierToken) {
                var identifier = EatToken();
                expression = SyntaxFactory.DeclarationExpression(type, identifier);
            } else {
                Reset(resetPoint);
                expression = ParseNonAssignmentExpression();
            }
        } else {
            expression = ParseNonAssignmentExpression();
        }

        return SyntaxFactory.Argument(name, colon, refKindKeyword, expression);
    }

    private TypeSyntax ParseTemplateArgumentType() {
        if (currentToken.contextualKind == SyntaxKind.TemplateKeyword) {
            var keyword = ConvertToKeyword(EatToken());
            var type = ParseType(allowRef: false);
            return SyntaxFactory.TemplateSpecializedType(keyword, type);
        }

        return ParseType(allowRef: false);
    }

    private SyntaxList<AttributeListSyntax> ParseAttributeLists() {
        var attributeLists = _pool.Allocate<AttributeListSyntax>();

        var savedTerminatorState = _terminatorState;
        _terminatorState |= TerminatorState.IsAttributeListTerminator;

        if (savedTerminatorState == _terminatorState)
            return null;

        while (currentToken.kind == SyntaxKind.OpenBracketToken)
            attributeLists.Add(ParseAttributeList());

        _terminatorState = savedTerminatorState;

        return _pool.ToListAndFree(attributeLists);
    }

    private AttributeListSyntax ParseAttributeList() {
        if (_isIncrementalAndFactoryContextMatches &&
            _currentNodeKind == SyntaxKind.AttributeList &&
            (_context & ParserContext.InExpression) == 0) {
            return (AttributeListSyntax)EatNode();
        }

        var openBracket = EatToken();

        var nodesAndSeparators = _pool.Allocate<BelteSyntaxNode>();
        var parseNextAttribute = true;

        while (parseNextAttribute &&
            currentToken.kind != SyntaxKind.CloseBracketToken &&
            currentToken.kind != SyntaxKind.EndOfFileToken) {
            var attribute = ParseAttribute();
            nodesAndSeparators.Add(attribute);

            if (currentToken.kind == SyntaxKind.CommaToken) {
                var comma = EatToken();
                nodesAndSeparators.Add(comma);
            } else {
                parseNextAttribute = false;
            }
        }

        var closeBracket = Match(SyntaxKind.CloseBracketToken);

        return SyntaxFactory.AttributeList(
            openBracket,
            _pool.ToSeparatedListAndFree<AttributeSyntax>(nodesAndSeparators),
            closeBracket
        );
    }

    private AttributeSyntax ParseAttribute() {
        if (_isIncrementalAndFactoryContextMatches && _currentNodeKind == SyntaxKind.Attribute)
            return (AttributeSyntax)EatNode();

        var name = ParseQualifiedName();
        var arguments = currentToken.kind == SyntaxKind.OpenParenToken ? ParseArgumentList() : null;
        return SyntaxFactory.Attribute(name, arguments);
    }

    private ExpressionSyntax ParseNullLiteral() {
        var token = Match(SyntaxKind.NullKeyword);
        return SyntaxFactory.Literal(token);
    }

    private ExpressionSyntax ParseNullptrLiteral() {
        var token = Match(SyntaxKind.NullptrKeyword);
        return SyntaxFactory.Literal(token);
    }

    private ExpressionSyntax ParseNumericLiteral() {
        var token = Match(SyntaxKind.NumericLiteralToken);
        return SyntaxFactory.Literal(token);
    }

    private ExpressionSyntax ParseExtendedLiteral() {
        var token = Match(SyntaxKind.ExtendedLiteralToken) as SyntaxToken.SyntaxLiteralExtended;
        var suffixLength = token.suffix.Length;

        var suffix = SyntaxFactory.Token(
            SyntaxKind.IdentifierToken,
            token.text[^suffixLength..],
            null,
            null,
            token.trailingTrivia.node
        );

        var literal = SyntaxFactory.Token(
            token.contextualKind,
            token.text[..^suffixLength],
            token.value,
            token.leadingTrivia.node,
            null
        );

        ExtendedLiteralExpressionSyntax extended;

        if (token.contextualKind == SyntaxKind.InterpolatedStringLiteralToken) {
            var interpolatedString = ParseInterpolatedStringLiteralCore(literal);
            extended = SyntaxFactory.ExtendedLiteralExpression(null, interpolatedString, suffix);
        } else {
            extended = SyntaxFactory.ExtendedLiteralExpression(literal, null, suffix);
        }

        var diagnostics = token.GetDiagnostics();

        if (diagnostics is not null && diagnostics.Length > 0)
            extended = extended.WithDiagnosticsGreen(diagnostics);

        return extended;
    }

    private ExpressionSyntax ParseBooleanLiteral() {
        var isTrue = currentToken.kind == SyntaxKind.TrueKeyword;
        var keyword = isTrue ? Match(SyntaxKind.TrueKeyword) : Match(SyntaxKind.FalseKeyword);
        return SyntaxFactory.Literal(keyword, isTrue);
    }

    private ExpressionSyntax ParseDefaultLiteralOrExpression() {
        var lowlevelKeyword = EatIfMatch(SyntaxKind.LowlevelKeyword);
        var defaultKeyword = Match(SyntaxKind.DefaultKeyword);

        if (currentToken.kind == SyntaxKind.OpenParenToken) {
            var openParenthesis = MatchOpenParen();
            var type = ParseType(allowRef: false);
            var closeParenthesis = MatchCloseParen();

            return SyntaxFactory.DefaultExpression(
                lowlevelKeyword,
                defaultKeyword,
                openParenthesis,
                type,
                closeParenthesis
            );
        } else {
            return SyntaxFactory.DefaultLiteralExpression(lowlevelKeyword, defaultKeyword);
        }
    }

    private ExpressionSyntax ParseStringLiteral() {
        var stringToken = Match(SyntaxKind.StringLiteralToken);
        return SyntaxFactory.Literal(stringToken);
    }

    private ExpressionSyntax ParseCStringLiteral() {
        var stringToken = Match(SyntaxKind.CStringLiteralToken);
        return SyntaxFactory.Literal(stringToken);
    }

    private ExpressionSyntax ParseCWStringLiteral() {
        var stringToken = Match(SyntaxKind.CWStringLiteralToken);
        return SyntaxFactory.Literal(stringToken);
    }

    private static readonly string[] MultilineStringSeparator = ["\r\n", "\r"];

    private ExpressionSyntax ParseMultilineStringLiteral() {
        var token = Match(SyntaxKind.MultilineStringLiteralToken);
        var lines = token.valueText.Split(MultilineStringSeparator, StringSplitOptions.None);
        var lastLine = lines[^1];

        if (lines.Length < 3 || !lastLine.IsWhiteSpace())
            return CreateStringLiteral(token, token.value);

        return ParseMultilineStringCore(
            token,
            lines,
            lastLine.Length,
            diagnose: true,
            containsStart: true,
            containsEnd: true,
            CreateStringLiteral,
            out _
        );

        static ExpressionSyntax CreateStringLiteral(SyntaxToken token, object value) {
            var stringToken = SyntaxFactory.Token(
                SyntaxKind.StringLiteralToken,
                token.text,
                value,
                token.GetLeadingTrivia(),
                token.GetTrailingTrivia(),
                token.GetDiagnostics()
            );

            return SyntaxFactory.Literal(stringToken);
        }
    }

    private TNode ParseMultilineStringCore<TNode>(
        SyntaxToken token,
        string[] lines,
        int leadingWhitespace,
        bool diagnose,
        bool containsStart,
        bool containsEnd,
        Func<SyntaxToken, object, TNode> nodeCreatorFunc,
        out bool hadError)
        where TNode : BelteSyntaxNode {
        hadError = false;

        // We preserve whatever line breaks were found during lexing
        var lineBreaks = GetTextLineBreaks(token.text, lines.Length);

        StringBuilder stringBuilder;

        // Only include the start line if its non-empty
        if (string.IsNullOrEmpty(lines[0]) && containsStart)
            stringBuilder = new StringBuilder(token.text.Length);
        else if (!containsEnd || !token.text.StartsWith(lineBreaks[0]))
            stringBuilder = new StringBuilder(lines[0] + lineBreaks[0], token.text.Length);
        else
            stringBuilder = new StringBuilder(token.text.Length);

        var failed = false;
        var offset = 3 + lines[0].Length + lineBreaks[0].Length;
        var width = 0;

        // Skip the last line if its just the quotations and whitespace
        var endIter = containsEnd ? lines.Length - 1 : lines.Length;

        for (var i = 1; i < endIter; i++) {
            var line = lines[i];
            var length = line.Length;

            if (line.TrimStart().Length + leadingWhitespace > length) {
                if (string.IsNullOrWhiteSpace(line)) {
                    if (i + 1 < endIter) {
                        var lineBreak = lineBreaks[i];
                        stringBuilder.Append(lineBreak);
                        offset = lineBreak.Length;
                    }

                    continue;
                }

                failed = true;
                width = line.Length;
                break;
            }

            stringBuilder.Append(line[leadingWhitespace..]);
            offset += length;

            if (i + 1 < endIter) {
                var lineBreak = lineBreaks[i];
                stringBuilder.Append(lineBreak);
                offset = lineBreak.Length;
            }
        }

        if (failed) {
            var fallback = nodeCreatorFunc(token, token.value);
            hadError = true;

            if (diagnose)
                return AddDiagnostic(fallback, Error.InvalidMultilineString(), offset, width);

            return fallback;
        }

        return nodeCreatorFunc(token, stringBuilder.ToString());

        static string[] GetTextLineBreaks(string text, int lineCount) {
            var lineBreaks = new string[lineCount - 1];
            var currentLine = 0;

            for (var i = 0; i < text.Length; i++) {
                if (text[i] == '\r') {
                    if (i + 1 < text.Length && text[i + 1] == '\n') {
                        lineBreaks[currentLine++] = "\r\n";
                        i++;
                    } else {
                        lineBreaks[currentLine++] = "\r";
                    }
                } else if (text[i] == '\n') {
                    lineBreaks[currentLine++] = "\n";
                }
            }

            return lineBreaks;
        }
    }

    private ExpressionSyntax ParseInterpolatedStringLiteral() {
        return ParseInterpolatedStringLiteralCore(EatToken());
    }

    private ExpressionSyntax ParseInterpolatedStringLiteralCore(SyntaxToken originalToken) {
        var originalText = originalToken.text;
        var interpolations = _pool.Allocate<InterpolatedStringContentSyntax>();

        var tempLexer = new Lexer(SourceText.From(originalText), options, allowPreprocessorDirectives: false);
        var groups = tempLexer.RereadInterpolatedString(out var hasCloseQuote, out var isCString, out var isMultiline);

        var shouldTreatAsMultiline = false;
        var leadingWhitespace = 0;

        if (isMultiline && hasCloseQuote && groups.Length > 1) {
            var lastGroups = groups[^1];

            if (lastGroups.Length == 1 && lastGroups[0].kind == SyntaxKind.StringLiteralToken) {
                var lines = lastGroups[0].text.Split(MultilineStringSeparator, StringSplitOptions.None);

                if (lines[^1].IsWhiteSpace()) {
                    shouldTreatAsMultiline = true;
                    leadingWhitespace = lines[^1].Length;
                }
            }
        }

        var diagnose = true;

        for (var i = 0; i < groups.Length; i++) {
            var group = groups[i];

            if (group.Length == 1 && group[0].kind == SyntaxKind.StringLiteralToken) {
                interpolations.Add(ParseInterpolatedStringText(
                    group[0],
                    shouldTreatAsMultiline,
                    diagnose: diagnose,
                    containsStart: i == 0,
                    containsEnd: i + 1 == groups.Length,
                    leadingWhitespace,
                    out var hadError
                ));

                if (hadError)
                    diagnose = false;
            } else {
                interpolations.Add(ParseInterpolation(group));
            }
        }

        var (startTokenWidth, endTokenWidth) = GetStartAndEndWidth(isCString, isMultiline);

        var leading = originalToken.GetLeadingTrivia();
        var openQuote = SyntaxFactory.Token(
            SyntaxKind.InterpolatedStringStartToken,
            startTokenWidth + (leading?.fullWidth ?? 0),
            originalText[0..startTokenWidth],
            null,
            leading,
            null
        );

        var trailing = originalToken.GetTrailingTrivia();
        var closeQuote = hasCloseQuote
            ? SyntaxFactory.Token(
                SyntaxKind.InterpolatedStringEndToken,
                endTokenWidth + (trailing?.fullWidth ?? 0),
                originalText[^endTokenWidth..].ToString(),
                null,
                null,
                trailing)
            : SyntaxFactory.Missing(
                SyntaxKind.InterpolatedStringEndToken,
                null,
                trailing);

        return SyntaxFactory.InterpolatedStringExpression(openQuote, _pool.ToListAndFree(interpolations), closeQuote);

        static (int, int) GetStartAndEndWidth(bool isCString, bool isMultiline) {
            var startTokenToken = 2;
            var endTokenWidth = 1;

            if (isCString)
                startTokenToken++;

            if (isMultiline) {
                startTokenToken += 2;
                endTokenWidth += 2;
            }

            return (startTokenToken, endTokenWidth);
        }
    }

    private InterpolatedStringContentSyntax ParseInterpolatedStringText(
        SyntaxToken token,
        bool shouldTreatAsMultiline,
        bool diagnose,
        bool containsStart,
        bool containsEnd,
        int leadingWhitespace,
        out bool hadError) {
        hadError = false;

        if (!shouldTreatAsMultiline)
            return SyntaxFactory.InterpolatedStringText(token);

        var lines = token.valueText.Split(MultilineStringSeparator, StringSplitOptions.None);

        return ParseMultilineStringCore(
            token,
            lines,
            leadingWhitespace,
            diagnose: diagnose,
            containsStart: containsStart,
            containsEnd: containsEnd,
            CreateStringContent,
            out hadError
        );

        static InterpolatedStringContentSyntax CreateStringContent(SyntaxToken token, object value) {
            var stringToken = SyntaxFactory.Token(
                SyntaxKind.StringLiteralToken,
                token.text,
                value,
                token.GetLeadingTrivia(),
                token.GetTrailingTrivia(),
                token.GetDiagnostics()
            );

            return SyntaxFactory.InterpolatedStringText(stringToken);
        }
    }

    private InterpolationSyntax ParseInterpolation(SyntaxToken[] tokens) {
        var openBrace = tokens[0];
        ExpressionSyntax expression = null;
        SyntaxToken closeBrace;

        if (tokens.Length == 2 && tokens[1].kind == SyntaxKind.CloseBraceToken) {
            closeBrace = tokens[1];
        } else {
            if (tokens.Length > 1) {
                var tempLexer = new Lexer(SourceText.From(tokens[1].text), options, allowPreprocessorDirectives: false);
                var tempParser = new LanguageParser(tempLexer, oldTree: null, changes: null);

                expression = tempParser.ParseExpression(true);
                var report = true;

                while (tempParser.currentToken.kind != SyntaxKind.EndOfFileToken) {
                    var unexpected = tempParser.EatToken(stallDiagnostics: true);

                    if (report) {
                        report = false;
                        expression = AddDiagnostic(
                            tempParser.WithFutureDiagnostics(tempParser.AddTrailingSkippedSyntax(expression, unexpected)),
                            Error.UnexpectedToken(unexpected.kind),
                            unexpected.GetLeadingTriviaWidth(),
                            unexpected.width
                        );
                    } else {
                        expression = tempParser.WithFutureDiagnostics(
                            tempParser.AddTrailingSkippedSyntax(expression, unexpected)
                        );
                    }
                }
            }

            if (tokens.Length == 3) {
                closeBrace = tokens[2];
            } else {
                var unexpectedToken = EatToken();

                closeBrace = AddDiagnostic(
                    AddLeadingSkippedSyntax(SyntaxFactory.Missing(SyntaxKind.CloseBraceToken), unexpectedToken),
                    GetUnexpectedTokenError(unexpectedToken.kind, SyntaxKind.CloseBraceToken),
                    unexpectedToken.GetLeadingTriviaWidth(),
                    unexpectedToken.width
                );
            }
        }

        return SyntaxFactory.Interpolation(openBrace, expression, closeBrace);
    }

    private ExpressionSyntax ParseCharacterLiteral() {
        var characterToken = Match(SyntaxKind.CharacterLiteralToken);
        return SyntaxFactory.Literal(characterToken);
    }

    private ArrayRankSpecifierSyntax ParseArrayRankSpecifier(bool allowSize) {
        var openBracket = Match(SyntaxKind.OpenBracketToken);
        var size = (allowSize && currentToken.kind != SyntaxKind.CloseBracketToken)
            ? ParseExpression()
            : null;

        var closeBracket = Match(SyntaxKind.CloseBracketToken);

        return SyntaxFactory.ArrayRankSpecifier(openBracket, size, closeBracket);
    }

    private ExpressionSyntax ParseLateIdentifierName() {
        var grave = EatToken();
        var name = ParseQualifiedName();
        return SyntaxFactory.LateIdentifierName(grave, name);
    }

    private ExpressionSyntax ParseFieldExpressionOrLastCaseName() {
        if (currentToken.contextualKind == SyntaxKind.FieldKeyword &&
            (_context & ParserContext.InPropertyAccessor) != 0) {
            var keyword = ConvertToKeyword(EatToken());
            return SyntaxFactory.FieldExpression(keyword);
        }

        return ParseLastCaseName();
    }

    private NameSyntax ParseLastCaseName() {
        if (currentToken.kind is not SyntaxKind.IdentifierToken and not SyntaxKind.GlobalKeyword) {
            _currentToken = AddDiagnostic(currentToken, Error.ExpectedToken("expression"));
            return CreateMissingIdentifierName();
        }

        return ParseAliasQualifiedName();
    }

    private SimpleNameSyntax ParseSimpleName(bool allowGlobal = false) {
        var identifierName = ParseIdentifierName(allowGlobal);

        if (identifierName.identifier.isFabricated)
            return identifierName;

        SimpleNameSyntax name = identifierName;

        if (currentToken.kind == SyntaxKind.LessThanToken) {
            var point = GetResetPoint();
            var templateArgumentList = ParseTemplateArgumentList();

            if (templateArgumentList.containsDiagnosticsNoDirectives || !CanFollowTemplateArgumentList(currentToken.kind))
                Reset(point);
            else
                name = SyntaxFactory.TemplateName(identifierName.identifier, templateArgumentList);
        }

        return name;
    }

    private IdentifierNameSyntax ParseIdentifierName(bool allowGlobal = false) {
        if (_isIncrementalAndFactoryContextMatches && _currentNodeKind == SyntaxKind.IdentifierName)
            return (IdentifierNameSyntax)EatNode();

        var identifier = (allowGlobal && currentToken.kind == SyntaxKind.GlobalKeyword)
            ? EatToken()
            : Match(SyntaxKind.IdentifierToken);

        return SyntaxFactory.IdentifierName(identifier);
    }

    private TypeSyntax ParseType(
        bool allowRef = true,
        bool allowArraySize = false,
        bool allowNoFollowUp = false,
        bool allowFunctionType = true,
        bool allowPointerTypes = true) {
        if (currentToken.kind == SyntaxKind.RefKeyword) {
            if (allowRef) {
                var refKeyword = EatToken();

                return SyntaxFactory.ReferenceType(
                    refKeyword,
                    currentToken.kind is SyntaxKind.ConstKeyword or SyntaxKind.FinalKeyword ? EatToken() : null,
                    ParseTypeCore(allowArraySize, allowNoFollowUp, allowFunctionType, allowPointerTypes)
                );
            } else {
                var unexpected = EatToken(stallDiagnostics: true);

                return AddDiagnostic(
                    WithFutureDiagnostics(
                        AddLeadingSkippedSyntax(
                            ParseTypeCore(allowArraySize, allowNoFollowUp, allowFunctionType, allowPointerTypes),
                            unexpected
                        )
                    ),
                    Error.CannotUseRef(),
                    unexpected.GetLeadingTriviaWidth(),
                    unexpected.width
                );
            }
        }

        return ParseTypeCore(allowArraySize, allowNoFollowUp, allowFunctionType, allowPointerTypes);
    }

    private AnonymousEnumTypeSyntax ParseAnonymousEnumType() {
        var keyword = EatToken();
        var flagsKeyword = currentToken.contextualKind == SyntaxKind.FlagsKeyword ? ConvertToKeyword(EatToken()) : null;
        var baseType = currentToken.kind == SyntaxKind.ExtendsKeyword
            ? ParseBaseType()
            : null;

        var openBrace = MatchOpenBrace();
        var members = ParseEnumMembers(allowMethods: false);
        var closeBrace = MatchCloseBrace();

        return SyntaxFactory.AnonymousEnumType(keyword, flagsKeyword, baseType, openBrace, members, closeBrace);
    }

    private TypeSyntax ParseTypeCore(
        bool allowArraySize,
        bool allowNoFollowUp,
        bool allowFunctionType,
        bool allowPointerTypes) {
        TypeSyntax type;

        if (currentToken.kind is SyntaxKind.ExclamationToken or SyntaxKind.OpenBracketToken or SyntaxKind.QuestionToken ||
            (!allowNoFollowUp && currentToken.kind == SyntaxKind.IdentifierToken &&
             Peek(1).kind is SyntaxKind.EqualsToken or SyntaxKind.SemicolonToken)) {
            type = SyntaxFactory.EmptyName();
        } else {
            type = ParseUnderlyingType();
        }

        var lastTokenPosition = -1;

        while (IsMakingProgress(ref lastTokenPosition)) {
            switch (currentToken.kind) {
                case SyntaxKind.ExclamationToken when CanBeNullable():
                    var exclamationToken = EatToken();
                    type = SyntaxFactory.NonNullableType(type, exclamationToken);
                    continue;
                case SyntaxKind.QuestionToken when CanBeNullable():
                    var questionToken = EatToken();
                    type = SyntaxFactory.NullableType(type, questionToken);
                    continue;
                case SyntaxKind.OpenBracketToken: {
                        var rankSpecifiers = _pool.Allocate<ArrayRankSpecifierSyntax>();

                        do {
                            rankSpecifiers.Add(ParseArrayRankSpecifier(allowArraySize));
                        } while (currentToken.kind == SyntaxKind.OpenBracketToken);

                        type = SyntaxFactory.ArrayType(type, _pool.ToListAndFree(rankSpecifiers));
                        continue;
                    }
                case SyntaxKind.QuestionOpenBracketToken: {
                        var questionOpenBracketToken = EatToken();
                        type = SyntaxFactory.NullableType(type, questionOpenBracketToken);

                        var rankSpecifiers = _pool.Allocate<ArrayRankSpecifierSyntax>();
                        var openBracket = SyntaxFactory.Token(SyntaxKind.None);
                        var size = (allowArraySize && currentToken.kind != SyntaxKind.CloseBracketToken)
                            ? ParseExpression()
                            : null;

                        var closeBracket = Match(SyntaxKind.CloseBracketToken, SyntaxKind.OpenBracketToken);

                        rankSpecifiers.Add(SyntaxFactory.ArrayRankSpecifier(openBracket, size, closeBracket));

                        while (currentToken.kind == SyntaxKind.OpenBracketToken)
                            rankSpecifiers.Add(ParseArrayRankSpecifier(allowArraySize));

                        type = SyntaxFactory.ArrayType(type, _pool.ToListAndFree(rankSpecifiers));
                        continue;
                    }
                case SyntaxKind.AsteriskToken when allowPointerTypes:
                    var asteriskToken = EatToken();
                    type = SyntaxFactory.PointerType(type, asteriskToken);
                    continue;
                case SyntaxKind.OpenParenToken: {
                        var parenthesisStack = 0;
                        var parenOffset = 0;

                        while (Peek(parenOffset).kind != SyntaxKind.EndOfFileToken) {
                            if (Peek(parenOffset).kind == SyntaxKind.OpenParenToken)
                                parenthesisStack++;
                            else if (Peek(parenOffset).kind == SyntaxKind.CloseParenToken)
                                parenthesisStack--;

                            if (Peek(parenOffset).kind == SyntaxKind.CloseParenToken && parenthesisStack == 0) {
                                parenOffset++;
                                break;
                            } else {
                                parenOffset++;
                            }
                        }

                        if (allowPointerTypes && Peek(parenOffset).kind is SyntaxKind.AsteriskToken) {
                            var paramList = ParseFunctionPointerParameterList();

                            var asterisk = Match(SyntaxKind.AsteriskToken, SyntaxKind.TildeToken);
                            SyntaxToken unmanaged = null;
                            SyntaxToken openBracket = null;
                            SyntaxToken callingConvention = null;
                            SyntaxToken closeBracket = null;

                            if (currentToken.kind == SyntaxKind.TildeToken) {
                                unmanaged = EatToken();

                                if (currentToken.kind == SyntaxKind.OpenBracketToken) {
                                    openBracket = EatToken();
                                    callingConvention = Match(SyntaxKind.IdentifierToken, SyntaxKind.CloseBracketToken);
                                    closeBracket = Match(SyntaxKind.CloseBracketToken);
                                }
                            }

                            type = SyntaxFactory.FunctionPointer(
                                type,
                                paramList,
                                asterisk,
                                unmanaged,
                                openBracket,
                                callingConvention,
                                closeBracket
                            );
                        } else if (allowFunctionType && !type.isFabricated &&
                            CanFollowFunctionType(Peek(parenOffset).kind, allowNoFollowUp)) {
                            if (!allowNoFollowUp) {
                                while (Peek(parenOffset).kind == SyntaxKind.ExclamationToken) {
                                    parenOffset++;

                                    if (!CanFollowFunctionType(Peek(parenOffset).kind, false))
                                        goto done;
                                }
                            }

                            var paramList = ParseFunctionPointerParameterList();
                            type = SyntaxFactory.FunctionType(type, paramList);
                        }
                    }
done:
                    continue;
            }
        }

        return type;

        bool CanBeNullable() {
            if (type.kind is SyntaxKind.NonNullableType or SyntaxKind.NullableType)
                return false;

            return true;
        }
    }

    private TypeSyntax ParseUnderlyingType() {
        if (currentToken.kind is SyntaxKind.IdentifierToken or SyntaxKind.GlobalKeyword)
            return ParseQualifiedName();

        if (currentToken.kind == SyntaxKind.OpenParenToken)
            return ParseTupleType();

        if (currentToken.kind == SyntaxKind.EnumKeyword)
            return ParseAnonymousEnumType();

        return AddDiagnostic(
            WithFutureDiagnostics(CreateMissingIdentifierName()),
            Error.ExpectedToken(SyntaxKind.IdentifierName),
            currentToken.GetLeadingTriviaWidth(),
            currentToken.width
        );
    }

    private TupleTypeSyntax ParseTupleType() {
        var openParenthesis = EatToken();
        var nodesAndSeparators = _pool.Allocate<BelteSyntaxNode>();

        if (currentToken.kind != SyntaxKind.CloseParenToken) {
            nodesAndSeparators.Add(ParseTupleElement());

            while (currentToken.kind == SyntaxKind.CommaToken) {
                nodesAndSeparators.Add(EatToken());
                nodesAndSeparators.Add(ParseTupleElement());
            }
        }

        if (nodesAndSeparators.Count < 2) {
            if (nodesAndSeparators.Count < 1)
                nodesAndSeparators.Add(SyntaxFactory.TupleElement(CreateMissingIdentifierName()));

            nodesAndSeparators.Add(SyntaxFactory.Missing(SyntaxKind.CommaToken));
            var missing = AddDiagnostic(CreateMissingIdentifierName(), Error.TupleTooFewElements());
            nodesAndSeparators.Add(SyntaxFactory.TupleElement(missing));
        }

        var elements = _pool.ToSeparatedListAndFree<TupleElementSyntax>(nodesAndSeparators);
        var closeParenthesis = Match(SyntaxKind.CloseParenToken);

        return SyntaxFactory.TupleType(openParenthesis, elements, closeParenthesis);
    }

    private TupleElementSyntax ParseTupleElement() {
        var type = ParseType();
        var identifier = EatIfMatch(SyntaxKind.IdentifierToken);
        return SyntaxFactory.TupleElement(type, identifier);
    }

    private NameSyntax ParseAliasQualifiedName() {
        var name = ParseSimpleName(true);
        return currentToken.kind == SyntaxKind.ColonColonToken
            ? ParseQualifiedNameRight(name, EatToken())
            : name;
    }

    private NameSyntax ParseQualifiedName() {
        var name = ParseAliasQualifiedName();

        while (currentToken.kind is SyntaxKind.PeriodToken or SyntaxKind.ColonColonToken) {
            var separator = EatToken();
            name = ParseQualifiedNameRight(name, separator);
        }

        return name;
    }

    private NameSyntax ParseQualifiedNameRight(NameSyntax left, SyntaxToken separator) {
        var right = ParseSimpleName();

        switch (separator.kind) {
            case SyntaxKind.PeriodToken:
                return SyntaxFactory.QualifiedName(left, separator, right);
            case SyntaxKind.ColonColonToken:
                if (left.kind != SyntaxKind.IdentifierName)
                    separator = AddDiagnostic(separator, Error.UnexpectedAliasName());

                if (left is not IdentifierNameSyntax identifier) {
                    separator = ConvertToMissingWithTrailingTrivia(separator, SyntaxKind.PeriodToken);
                    return SyntaxFactory.QualifiedName(left, separator, right);
                } else {
                    return WithAdditionalDiagnostics(
                        SyntaxFactory.AliasQualifiedName(identifier, separator, right),
                        left.GetDiagnostics()
                    );
                }
            default:
                throw ExceptionUtilities.Unreachable();
        }
    }
}
