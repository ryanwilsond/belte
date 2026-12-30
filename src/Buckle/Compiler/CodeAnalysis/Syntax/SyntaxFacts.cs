using System;
using System.Collections.Generic;
using System.Linq;
using Buckle.CodeAnalysis.Symbols;
using Buckle.CodeAnalysis.Syntax.InternalSyntax;
using Buckle.Utilities;

namespace Buckle.CodeAnalysis.Syntax;

/// <summary>
/// Basic syntax facts references by the <see cref="LanguageParser" /> and the
/// <see cref="Lexer" />.
/// </summary>
public static class SyntaxFacts {
    /// <summary>
    /// Gets binary operator precedence of a <see cref="SyntaxKind" />.
    /// </summary>
    /// <param name="type"><see cref="SyntaxKind" />.</param>
    /// <returns>Precedence, or 0 if <paramref name="type" /> is not a binary operator.</returns>
    public static int GetBinaryPrecedence(this SyntaxKind type) {
        switch (type) {
            case SyntaxKind.AsteriskAsteriskToken:
                return 18;
            case SyntaxKind.IsKeyword:
            case SyntaxKind.IsntKeyword:
            case SyntaxKind.AsKeyword:
                return 14;
            case SyntaxKind.AsteriskToken:
            case SyntaxKind.SlashToken:
            case SyntaxKind.PercentToken:
                return 13;
            case SyntaxKind.PlusToken:
            case SyntaxKind.MinusToken:
                return 12;
            case SyntaxKind.LessThanLessThanToken:
            case SyntaxKind.GreaterThanGreaterThanToken:
            case SyntaxKind.GreaterThanGreaterThanGreaterThanToken:
                return 11;
            case SyntaxKind.AmpersandToken:
                return 10;
            case SyntaxKind.CaretToken:
                return 9;
            case SyntaxKind.PipeToken:
                return 8;
            case SyntaxKind.LessThanToken:
            case SyntaxKind.GreaterThanToken:
            case SyntaxKind.LessThanEqualsToken:
            case SyntaxKind.GreaterThanEqualsToken:
            case SyntaxKind.SlashBackslashToken:
            case SyntaxKind.BackslashSlashToken:
                return 7;
            case SyntaxKind.EqualsEqualsToken:
            case SyntaxKind.ExclamationEqualsToken:
                return 6;
            case SyntaxKind.AmpersandAmpersandToken:
                return 5;
            case SyntaxKind.PipePipeToken:
                return 4;
            case SyntaxKind.QuestionQuestionToken:
            case SyntaxKind.QuestionExclamationToken:
                return 3;
            default:
                return 0;
        }
    }

    /// <summary>
    /// Gets primary operator precedence of a <see cref="SyntaxKind" />.
    /// </summary>
    /// <param name="type"><see cref="SyntaxKind" />.</param>
    /// <returns>Precedence, or 0 if <paramref name="type" /> is not a primary operator.</returns>
    public static int GetPrimaryPrecedence(this SyntaxKind type) {
        switch (type) {
            case SyntaxKind.TypeOfKeyword:
            case SyntaxKind.NameOfKeyword:
            case SyntaxKind.SizeOfKeyword:
            case SyntaxKind.StackAllocKeyword:
            case SyntaxKind.OpenBracketToken:
            case SyntaxKind.OpenParenToken:
            case SyntaxKind.PeriodToken:
            case SyntaxKind.QuestionPeriodToken:
            case SyntaxKind.MinusGreaterThanToken:
            case SyntaxKind.QuestionOpenBracketToken:
            case SyntaxKind.PlusPlusToken:
            case SyntaxKind.MinusMinusToken:
            case SyntaxKind.ExclamationToken:
            case SyntaxKind.ExclamationExclamationToken:
            case SyntaxKind.NewKeyword:
            case SyntaxKind.OrKeyword:
                return 19;
            // ! Precedence 16 must remain unused (it is used to correctly parse cascade lists)
            case SyntaxKind.PeriodPeriodToken:
            case SyntaxKind.QuestionPeriodPeriodToken:
                return 15;
            default:
                return 0;
        }
    }

    /// <summary>
    /// Gets unary operator precedence of a <see cref="SyntaxKind" />.
    /// </summary>
    /// <param name="type"><see cref="SyntaxKind" />.</param>
    /// <returns>Precedence, or 0 if <paramref name="type" /> is not a unary operator.</returns>
    public static int GetUnaryPrecedence(this SyntaxKind type) {
        switch (type) {
            case SyntaxKind.PlusPlusToken:
            case SyntaxKind.MinusMinusToken:
            case SyntaxKind.PlusToken:
            case SyntaxKind.MinusToken:
            case SyntaxKind.ExclamationToken:
            case SyntaxKind.TildeToken:
            case SyntaxKind.AmpersandToken:
            case SyntaxKind.AsteriskToken:
            case SyntaxKind.DollarToken:
            case SyntaxKind.DollarQuestionToken:
                return 17;
            default:
                return 0;
        }
    }

    /// <summary>
    /// Gets ternary operator precedence of a <see cref="SyntaxKind" />.
    /// </summary>
    /// <param name="type"><see cref="SyntaxKind" />.</param>
    /// <returns>Precedence, or 0 if <paramref name="type" /> is not a ternary operator.</returns>
    public static int GetTernaryPrecedence(this SyntaxKind type) {
        switch (type) {
            case SyntaxKind.QuestionToken:
            case SyntaxKind.GreaterThanLessThanToken:
            case SyntaxKind.GreaterThanLessThanEqualsToken:
                return 2;
            default:
                return 0;
        }
    }

    /// <summary>
    /// Gets the right operator associated with the given left operator in a ternary operator.
    /// E.g.
    /// c ? t : f
    ///   ^----------- If given the ? token (left operator),
    ///       ^------- will return the : token (right operator).
    /// </summary>
    /// <param name="type">Left operator of the ternary operator.</param>
    /// <returns>Associated right operator, throws if given an unknown right operator.</returns>
    internal static SyntaxKind GetTernaryOperatorPair(this SyntaxKind type) {
        return type switch {
            SyntaxKind.QuestionToken => SyntaxKind.ColonToken,
            _ => throw ExceptionUtilities.UnexpectedValue(type),
        };
    }

    internal static Associativity GetOperatorAssociativity(this SyntaxKind kind) {
        switch (kind) {
            case SyntaxKind.AsteriskAsteriskToken:
                return Associativity.Right;
            default:
                return Associativity.Left;
        }
    }

    /// <summary>
    /// Attempts to get a <see cref="SyntaxKind" /> from a text representation of a keyword.
    /// </summary>
    /// <param name="text">Text representation.</param>
    /// <returns>Keyword kind, defaults to identifier if failed.</returns>
    internal static SyntaxKind GetKeywordType(string text) {
        return text switch {
            "true" => SyntaxKind.TrueKeyword,
            "false" => SyntaxKind.FalseKeyword,
            "null" => SyntaxKind.NullKeyword,
            "nullptr" => SyntaxKind.NullptrKeyword,
            "const" => SyntaxKind.ConstKeyword,
            "ref" => SyntaxKind.RefKeyword,
            "if" => SyntaxKind.IfKeyword,
            "else" => SyntaxKind.ElseKeyword,
            "while" => SyntaxKind.WhileKeyword,
            "for" => SyntaxKind.ForKeyword,
            "do" => SyntaxKind.DoKeyword,
            "break" => SyntaxKind.BreakKeyword,
            "continue" => SyntaxKind.ContinueKeyword,
            "try" => SyntaxKind.TryKeyword,
            "catch" => SyntaxKind.CatchKeyword,
            "finally" => SyntaxKind.FinallyKeyword,
            "return" => SyntaxKind.ReturnKeyword,
            "is" => SyntaxKind.IsKeyword,
            "isnt" => SyntaxKind.IsntKeyword,
            "typeof" => SyntaxKind.TypeOfKeyword,
            "nameof" => SyntaxKind.NameOfKeyword,
            "sizeof" => SyntaxKind.SizeOfKeyword,
            "struct" => SyntaxKind.StructKeyword,
            "class" => SyntaxKind.ClassKeyword,
            "new" => SyntaxKind.NewKeyword,
            "this" => SyntaxKind.ThisKeyword,
            "base" => SyntaxKind.BaseKeyword,
            "static" => SyntaxKind.StaticKeyword,
            "constexpr" => SyntaxKind.ConstexprKeyword,
            "operator" => SyntaxKind.OperatorKeyword,
            "lowlevel" => SyntaxKind.LowlevelKeyword,
            "extends" => SyntaxKind.ExtendsKeyword,
            "public" => SyntaxKind.PublicKeyword,
            "private" => SyntaxKind.PrivateKeyword,
            "protected" => SyntaxKind.ProtectedKeyword,
            "sealed" => SyntaxKind.SealedKeyword,
            "abstract" => SyntaxKind.AbstractKeyword,
            "virtual" => SyntaxKind.VirtualKeyword,
            "override" => SyntaxKind.OverrideKeyword,
            "constructor" => SyntaxKind.ConstructorKeyword,
            "as" => SyntaxKind.AsKeyword,
            "where" => SyntaxKind.WhereKeyword,
            "throw" => SyntaxKind.ThrowKeyword,
            "notnull" => SyntaxKind.NotnullKeyword,
            "using" => SyntaxKind.UsingKeyword,
            "namespace" => SyntaxKind.NamespaceKeyword,
            "global" => SyntaxKind.GlobalKeyword,
            "implicit" => SyntaxKind.ImplicitKeyword,
            "explicit" => SyntaxKind.ExplicitKeyword,
            "extern" => SyntaxKind.ExternKeyword,
            "pinned" => SyntaxKind.PinnedKeyword,
            "stackalloc" => SyntaxKind.StackAllocKeyword,
            "switch" => SyntaxKind.SwitchKeyword,
            "case" => SyntaxKind.CaseKeyword,
            "default" => SyntaxKind.DefaultKeyword,
            "goto" => SyntaxKind.GotoKeyword,
            "enum" => SyntaxKind.EnumKeyword,
            "il" => SyntaxKind.ILKeyword,
            "noverify" => SyntaxKind.NoVerifyKeyword,
            "elif" => SyntaxKind.ElifKeyword,
            "endif" => SyntaxKind.EndifKeyword,
            "define" => SyntaxKind.DefineKeyword,
            "undef" => SyntaxKind.UndefKeyword,
            "flags" => SyntaxKind.FlagsKeyword,
            "in" => SyntaxKind.InKeyword,
            "handle" => SyntaxKind.HandleKeyword,
            "out" => SyntaxKind.OutKeyword,
            "union" => SyntaxKind.UnionKeyword,
            "with" => SyntaxKind.WithKeyword,
            "destructor" => SyntaxKind.DestructorKeyword,
            "finalizer" => SyntaxKind.FinalizerKeyword,
            "defer" => SyntaxKind.DeferKeyword,
            "scoped" => SyntaxKind.ScopedKeyword,
            "final" => SyntaxKind.FinalKeyword,
            "literal" => SyntaxKind.LiteralKeyword,
            "packed" => SyntaxKind.PackedKeyword,
            "reverse" => SyntaxKind.ReverseKeyword,
            "reversible" => SyntaxKind.ReversibleKeyword,
            "state" => SyntaxKind.StateKeyword,
            "has" => SyntaxKind.HasKeyword,
            "unreachable" => SyntaxKind.UnreachableKeyword,
            "initializes" => SyntaxKind.InitializesKeyword,
            "commit" => SyntaxKind.CommitKeyword,
            "implements" => SyntaxKind.ImplementsKeyword,
            "interface" => SyntaxKind.InterfaceKeyword,
            "property" => SyntaxKind.PropertyKeyword,
            "set" => SyntaxKind.SetKeyword,
            "get" => SyntaxKind.GetKeyword,
            "field" => SyntaxKind.FieldKeyword,
            "nothrow" => SyntaxKind.NothrowKeyword,
            "noalloc" => SyntaxKind.NoallocKeyword,
            "pure" => SyntaxKind.PureKeyword,
            "memoize" => SyntaxKind.MemoizeKeyword,
            "template" => SyntaxKind.TemplateKeyword,
            "internal" => SyntaxKind.InternalKeyword,
            "or" => SyntaxKind.OrKeyword,
            "unroll" => SyntaxKind.UnrollKeyword,
            "binds" => SyntaxKind.BindsKeyword,
            "checked" => SyntaxKind.CheckedKeyword,
            "code" => SyntaxKind.CodeKeyword,
            "insert" => SyntaxKind.InsertKeyword,
            "expand" => SyntaxKind.ExpandKeyword,
            "exec" => SyntaxKind.ExecKeyword,
            "codestr" => SyntaxKind.CodestrKeyword,
            "type" => SyntaxKind.TypeKeyword,
            "location" => SyntaxKind.LocationKeyword,
            "error" => SyntaxKind.ErrorKeyword,
            "warning" => SyntaxKind.WarningKeyword,
            "info" => SyntaxKind.InfoKeyword,
            "forward" => SyntaxKind.ForwardKeyword,
            _ => SyntaxKind.IdentifierToken,
        };
    }

    internal static bool IsContextualKeyword(SyntaxKind kind) {
        switch (kind) {
            case SyntaxKind.CodeKeyword:
            case SyntaxKind.CodestrKeyword:
            case SyntaxKind.DefineKeyword:
            case SyntaxKind.ElifKeyword:
            case SyntaxKind.EndifKeyword:
            case SyntaxKind.ErrorKeyword:
            case SyntaxKind.ExecKeyword:
            case SyntaxKind.ExpandKeyword:
            case SyntaxKind.ExplicitKeyword:
            case SyntaxKind.FieldKeyword:
            case SyntaxKind.FlagsKeyword:
            case SyntaxKind.GetKeyword:
            case SyntaxKind.HandleKeyword:
            case SyntaxKind.HasKeyword:
            case SyntaxKind.ImplicitKeyword:
            case SyntaxKind.InfoKeyword:
            case SyntaxKind.InitializesKeyword:
            case SyntaxKind.InsertKeyword:
            case SyntaxKind.LiteralKeyword:
            case SyntaxKind.LocationKeyword:
            case SyntaxKind.MemoizeKeyword:
            case SyntaxKind.NoallocKeyword:
            case SyntaxKind.NothrowKeyword:
            case SyntaxKind.NotnullKeyword:
            case SyntaxKind.NoVerifyKeyword:
            case SyntaxKind.OperatorKeyword:
            case SyntaxKind.PackedKeyword:
            case SyntaxKind.PropertyKeyword:
            case SyntaxKind.PureKeyword:
            case SyntaxKind.SetKeyword:
            case SyntaxKind.StateKeyword:
            case SyntaxKind.TemplateKeyword:
            case SyntaxKind.TypeKeyword:
            case SyntaxKind.UndefKeyword:
            case SyntaxKind.UnrollKeyword:
            case SyntaxKind.WarningKeyword:
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// Gets text representation of a <see cref="SyntaxToken" /> or keyword.
    /// </summary>
    /// <param name="type"><see cref="SyntaxKind" />.</param>
    /// <returns>Text representation, default to null if not text representation exists.</returns>
    internal static string GetText(SyntaxKind type) {
        return type switch {
            SyntaxKind.PeriodToken => ".",
            SyntaxKind.PeriodPeriodToken => "..",
            SyntaxKind.QuestionPeriodPeriodToken => "?..",
            SyntaxKind.CommaToken => ",",
            SyntaxKind.PlusToken => "+",
            SyntaxKind.MinusToken => "-",
            SyntaxKind.AsteriskToken => "*",
            SyntaxKind.SlashToken => "/",
            SyntaxKind.OpenParenToken => "(",
            SyntaxKind.CloseParenToken => ")",
            SyntaxKind.EqualsToken => "=",
            SyntaxKind.TildeToken => "~",
            SyntaxKind.CaretToken => "^",
            SyntaxKind.AmpersandToken => "&",
            SyntaxKind.PipeToken => "|",
            SyntaxKind.GraveToken => "`",
            SyntaxKind.LessThanLessThanToken => "<<",
            SyntaxKind.GreaterThanGreaterThanToken => ">>",
            SyntaxKind.GreaterThanGreaterThanGreaterThanToken => ">>>",
            SyntaxKind.ExclamationToken => "!",
            SyntaxKind.ExclamationExclamationToken => "!!",
            SyntaxKind.AmpersandAmpersandToken => "&&",
            SyntaxKind.PipePipeToken => "||",
            SyntaxKind.AsteriskAsteriskToken => "**",
            SyntaxKind.PlusPlusToken => "++",
            SyntaxKind.MinusMinusToken => "--",
            SyntaxKind.OpenBraceToken => "{",
            SyntaxKind.CloseBraceToken => "}",
            SyntaxKind.OpenBracketToken => "[",
            SyntaxKind.CloseBracketToken => "]",
            SyntaxKind.SemicolonToken => ";",
            SyntaxKind.ColonToken => ":",
            SyntaxKind.ColonColonToken => "::",
            SyntaxKind.QuestionToken => "?",
            SyntaxKind.EqualsEqualsToken => "==",
            SyntaxKind.ExclamationEqualsToken => "!=",
            SyntaxKind.LessThanToken => "<",
            SyntaxKind.GreaterThanToken => ">",
            SyntaxKind.PercentToken => "%",
            SyntaxKind.QuestionQuestionToken => "??",
            SyntaxKind.QuestionExclamationToken => "?!",
            SyntaxKind.LessThanEqualsToken => "<=",
            SyntaxKind.GreaterThanEqualsToken => ">=",
            SyntaxKind.AmpersandEqualsToken => "&=",
            SyntaxKind.PipeEqualsToken => "|=",
            SyntaxKind.CaretEqualsToken => "^=",
            SyntaxKind.PlusEqualsToken => "+=",
            SyntaxKind.MinusEqualsToken => "-=",
            SyntaxKind.SlashEqualsToken => "/=",
            SyntaxKind.AsteriskEqualsToken => "*=",
            SyntaxKind.AsteriskAsteriskEqualsToken => "**=",
            SyntaxKind.GreaterThanGreaterThanEqualsToken => ">>=",
            SyntaxKind.GreaterThanGreaterThanGreaterThanEqualsToken => ">>>=",
            SyntaxKind.LessThanLessThanEqualsToken => "<<=",
            SyntaxKind.PercentEqualsToken => "%=",
            SyntaxKind.QuestionQuestionEqualsToken => "??=",
            SyntaxKind.QuestionExclamationEqualsToken => "?!=",
            SyntaxKind.QuestionPeriodToken => "?.",
            SyntaxKind.QuestionOpenBracketToken => "?[",
            SyntaxKind.HashToken => "#",
            SyntaxKind.MinusGreaterThanToken => "->",
            SyntaxKind.DollarToken => "$",
            SyntaxKind.DollarQuestionToken => "$?",
            SyntaxKind.EqualsGreaterThanToken => "=>",
            SyntaxKind.SlashBackslashToken => "/\\",
            SyntaxKind.SlashBackslashEqualsToken => "/\\=",
            SyntaxKind.BackslashSlashToken => "\\/",
            SyntaxKind.BackslashSlashEqualsToken => "\\/=",
            SyntaxKind.GreaterThanLessThanToken => "><",
            SyntaxKind.GreaterThanLessThanEqualsToken => "><=",
            SyntaxKind.PeriodPeriodLessThanToken => "..<",
            SyntaxKind.PeriodPeriodEqualsToken => "..=",
            SyntaxKind.TrueKeyword => "true",
            SyntaxKind.FalseKeyword => "false",
            SyntaxKind.NullKeyword => "null",
            SyntaxKind.NullptrKeyword => "nullptr",
            SyntaxKind.ConstKeyword => "const",
            SyntaxKind.RefKeyword => "ref",
            SyntaxKind.IfKeyword => "if",
            SyntaxKind.ElseKeyword => "else",
            SyntaxKind.WhileKeyword => "while",
            SyntaxKind.ForKeyword => "for",
            SyntaxKind.DoKeyword => "do",
            SyntaxKind.BreakKeyword => "break",
            SyntaxKind.ContinueKeyword => "continue",
            SyntaxKind.TryKeyword => "try",
            SyntaxKind.CatchKeyword => "catch",
            SyntaxKind.FinallyKeyword => "finally",
            SyntaxKind.ReturnKeyword => "return",
            SyntaxKind.IsKeyword => "is",
            SyntaxKind.IsntKeyword => "isnt",
            SyntaxKind.TypeOfKeyword => "typeof",
            SyntaxKind.NameOfKeyword => "nameof",
            SyntaxKind.SizeOfKeyword => "sizeof",
            SyntaxKind.StructKeyword => "struct",
            SyntaxKind.ClassKeyword => "class",
            SyntaxKind.NewKeyword => "new",
            SyntaxKind.ThisKeyword => "this",
            SyntaxKind.BaseKeyword => "base",
            SyntaxKind.StaticKeyword => "static",
            SyntaxKind.ConstexprKeyword => "constexpr",
            SyntaxKind.OperatorKeyword => "operator",
            SyntaxKind.LowlevelKeyword => "lowlevel",
            SyntaxKind.ExtendsKeyword => "extends",
            SyntaxKind.PublicKeyword => "public",
            SyntaxKind.PrivateKeyword => "private",
            SyntaxKind.ProtectedKeyword => "protected",
            SyntaxKind.SealedKeyword => "sealed",
            SyntaxKind.AbstractKeyword => "abstract",
            SyntaxKind.VirtualKeyword => "virtual",
            SyntaxKind.OverrideKeyword => "override",
            SyntaxKind.ConstructorKeyword => "constructor",
            SyntaxKind.AsKeyword => "as",
            SyntaxKind.WhereKeyword => "where",
            SyntaxKind.ThrowKeyword => "throw",
            SyntaxKind.NotnullKeyword => "notnull",
            SyntaxKind.UsingKeyword => "using",
            SyntaxKind.NamespaceKeyword => "namespace",
            SyntaxKind.GlobalKeyword => "global",
            SyntaxKind.ImplicitKeyword => "implicit",
            SyntaxKind.ExplicitKeyword => "explicit",
            SyntaxKind.ExternKeyword => "extern",
            SyntaxKind.PinnedKeyword => "pinned",
            SyntaxKind.StackAllocKeyword => "stackalloc",
            SyntaxKind.SwitchKeyword => "switch",
            SyntaxKind.CaseKeyword => "case",
            SyntaxKind.DefaultKeyword => "default",
            SyntaxKind.GotoKeyword => "goto",
            SyntaxKind.EnumKeyword => "enum",
            SyntaxKind.ILKeyword => "il",
            SyntaxKind.NoVerifyKeyword => "noverify",
            SyntaxKind.ElifKeyword => "elif",
            SyntaxKind.EndifKeyword => "endif",
            SyntaxKind.DefineKeyword => "define",
            SyntaxKind.UndefKeyword => "undef",
            SyntaxKind.FlagsKeyword => "flags",
            SyntaxKind.InKeyword => "in",
            SyntaxKind.HandleKeyword => "handle",
            SyntaxKind.OutKeyword => "out",
            SyntaxKind.UnionKeyword => "union",
            SyntaxKind.WithKeyword => "with",
            SyntaxKind.DestructorKeyword => "destructor",
            SyntaxKind.FinalizerKeyword => "finalizer",
            SyntaxKind.DeferKeyword => "defer",
            SyntaxKind.ScopedKeyword => "scoped",
            SyntaxKind.FinalKeyword => "final",
            SyntaxKind.LiteralKeyword => "literal",
            SyntaxKind.PackedKeyword => "packed",
            SyntaxKind.ReverseKeyword => "reverse",
            SyntaxKind.ReversibleKeyword => "reversible",
            SyntaxKind.StateKeyword => "state",
            SyntaxKind.HasKeyword => "has",
            SyntaxKind.UnreachableKeyword => "unreachable",
            SyntaxKind.InitializesKeyword => "initializes",
            SyntaxKind.CommitKeyword => "commit",
            SyntaxKind.ImplementsKeyword => "implements",
            SyntaxKind.InterfaceKeyword => "interface",
            SyntaxKind.PropertyKeyword => "property",
            SyntaxKind.SetKeyword => "set",
            SyntaxKind.GetKeyword => "get",
            SyntaxKind.FieldKeyword => "field",
            SyntaxKind.NothrowKeyword => "nothrow",
            SyntaxKind.NoallocKeyword => "noalloc",
            SyntaxKind.PureKeyword => "pure",
            SyntaxKind.MemoizeKeyword => "memoize",
            SyntaxKind.TemplateKeyword => "template",
            SyntaxKind.InternalKeyword => "internal",
            SyntaxKind.OrKeyword => "or",
            SyntaxKind.UnrollKeyword => "unroll",
            SyntaxKind.BindsKeyword => "binds",
            SyntaxKind.CheckedKeyword => "checked",
            SyntaxKind.CodeKeyword => "code",
            SyntaxKind.InsertKeyword => "insert",
            SyntaxKind.ExpandKeyword => "expand",
            SyntaxKind.ExecKeyword => "exec",
            SyntaxKind.CodestrKeyword => "codestr",
            SyntaxKind.TypeKeyword => "type",
            SyntaxKind.LocationKeyword => "location",
            SyntaxKind.ErrorKeyword => "error",
            SyntaxKind.WarningKeyword => "warning",
            SyntaxKind.InfoKeyword => "info",
            SyntaxKind.ForwardKeyword => "forward",
            _ => null,
        };
    }

    internal static string GetText(Accessibility accessibility) {
        return accessibility switch {
            Accessibility.NotApplicable => "",
            Accessibility.Private => GetText(SyntaxKind.PrivateKeyword),
            Accessibility.Protected => GetText(SyntaxKind.ProtectedKeyword),
            Accessibility.Public => GetText(SyntaxKind.PublicKeyword),
            _ => throw ExceptionUtilities.UnexpectedValue(accessibility),
        };
    }

    /// <summary>
    /// Gets base operator type of assignment operator type (e.g. += -> +).
    /// </summary>
    /// <param name="type"><see cref="SyntaxKind" />.</param>
    /// <returns>Binary operator type.</returns>
    internal static SyntaxKind GetBinaryOperatorOfAssignmentOperator(SyntaxKind type) {
        return type switch {
            SyntaxKind.PlusEqualsToken => SyntaxKind.PlusToken,
            SyntaxKind.MinusEqualsToken => SyntaxKind.MinusToken,
            SyntaxKind.AsteriskEqualsToken => SyntaxKind.AsteriskToken,
            SyntaxKind.SlashEqualsToken => SyntaxKind.SlashToken,
            SyntaxKind.AmpersandEqualsToken => SyntaxKind.AmpersandToken,
            SyntaxKind.PipeEqualsToken => SyntaxKind.PipeToken,
            SyntaxKind.CaretEqualsToken => SyntaxKind.CaretToken,
            SyntaxKind.AsteriskAsteriskEqualsToken => SyntaxKind.AsteriskAsteriskToken,
            SyntaxKind.LessThanLessThanEqualsToken => SyntaxKind.LessThanLessThanToken,
            SyntaxKind.GreaterThanGreaterThanEqualsToken => SyntaxKind.GreaterThanGreaterThanToken,
            SyntaxKind.GreaterThanGreaterThanGreaterThanEqualsToken => SyntaxKind.GreaterThanGreaterThanGreaterThanToken,
            SyntaxKind.PercentEqualsToken => SyntaxKind.PercentToken,
            SyntaxKind.QuestionQuestionEqualsToken => SyntaxKind.QuestionQuestionToken,
            SyntaxKind.QuestionExclamationEqualsToken => SyntaxKind.QuestionExclamationToken,
            SyntaxKind.SlashBackslashEqualsToken => SyntaxKind.SlashBackslashToken,
            SyntaxKind.BackslashSlashEqualsToken => SyntaxKind.BackslashSlashToken,
            _ => throw ExceptionUtilities.UnexpectedValue(type)
        };
    }

    /// <summary>
    /// Gets compound assignment operator type of binary operator type (e.g. + -> +=).
    /// </summary>
    /// <param name="type"><see cref="SyntaxKind" />.</param>
    /// <returns>Compound assignment operator type.</returns>
    internal static SyntaxKind GetAssignmentOperatorOfBinaryOperator(SyntaxKind type) {
        return type switch {
            SyntaxKind.PlusToken => SyntaxKind.PlusEqualsToken,
            SyntaxKind.MinusToken => SyntaxKind.MinusEqualsToken,
            SyntaxKind.AsteriskToken => SyntaxKind.AsteriskEqualsToken,
            SyntaxKind.SlashToken => SyntaxKind.SlashEqualsToken,
            SyntaxKind.AmpersandToken => SyntaxKind.AmpersandEqualsToken,
            SyntaxKind.PipeToken => SyntaxKind.PipeEqualsToken,
            SyntaxKind.CaretToken => SyntaxKind.CaretEqualsToken,
            SyntaxKind.AsteriskAsteriskToken => SyntaxKind.AsteriskAsteriskEqualsToken,
            SyntaxKind.LessThanLessThanToken => SyntaxKind.LessThanLessThanEqualsToken,
            SyntaxKind.GreaterThanGreaterThanToken => SyntaxKind.GreaterThanGreaterThanEqualsToken,
            SyntaxKind.GreaterThanGreaterThanGreaterThanToken => SyntaxKind.GreaterThanGreaterThanGreaterThanEqualsToken,
            SyntaxKind.PercentToken => SyntaxKind.PercentEqualsToken,
            SyntaxKind.QuestionQuestionToken => SyntaxKind.QuestionQuestionEqualsToken,
            SyntaxKind.QuestionExclamationToken => SyntaxKind.QuestionExclamationEqualsToken,
            SyntaxKind.SlashBackslashToken => SyntaxKind.SlashBackslashEqualsToken,
            SyntaxKind.BackslashSlashToken => SyntaxKind.BackslashSlashEqualsToken,
            _ => throw ExceptionUtilities.UnexpectedValue(type)
        };
    }

    /// <summary>
    /// Checks if a <see cref="SyntaxKind" /> is an overloadable unary or binary operator.
    /// </summary>
    /// <param name="type"><see cref="SyntaxKind" />.</param>
    /// <returns>If the <see cref="SyntaxKind" /> is an overloadable operator.</returns>
    internal static bool IsOverloadableOperator(this SyntaxKind type) {
        return IsOverloadableUnaryOperator(type) ||
               IsOverloadableBinaryOperator(type) ||
               IsOverloadableCompoundAssignmentOperator(type);
    }

    internal static bool IsOverloadableUnaryOperator(this SyntaxKind type) {
        return type switch {
            SyntaxKind.PlusToken => true,
            SyntaxKind.MinusToken => true,
            SyntaxKind.PlusPlusToken => true,
            SyntaxKind.MinusMinusToken => true,
            SyntaxKind.ExclamationToken => true,
            SyntaxKind.TildeToken => true,
            _ => false,
        };
    }

    internal static bool IsOverloadableBinaryOperator(this SyntaxKind type) {
        return type switch {
            SyntaxKind.AsteriskAsteriskToken => true,
            SyntaxKind.AsteriskToken => true,
            SyntaxKind.SlashToken => true,
            SyntaxKind.PercentToken => true,
            SyntaxKind.PlusToken => true,
            SyntaxKind.MinusToken => true,
            SyntaxKind.LessThanLessThanToken => true,
            SyntaxKind.GreaterThanGreaterThanToken => true,
            SyntaxKind.GreaterThanGreaterThanGreaterThanToken => true,
            SyntaxKind.AmpersandToken => true,
            SyntaxKind.CaretToken => true,
            SyntaxKind.PipeToken => true,
            SyntaxKind.OpenBracketToken => true,
            SyntaxKind.EqualsEqualsToken => true,
            SyntaxKind.ExclamationEqualsToken => true,
            SyntaxKind.LessThanToken => true,
            SyntaxKind.GreaterThanToken => true,
            SyntaxKind.LessThanEqualsToken => true,
            SyntaxKind.GreaterThanEqualsToken => true,
            SyntaxKind.SlashBackslashToken => true,
            SyntaxKind.BackslashSlashToken => true,
            _ => false,
        };
    }

    internal static bool IsOverloadableCompoundAssignmentOperator(SyntaxKind kind) {
        switch (kind) {
            case SyntaxKind.AsteriskAsteriskEqualsToken:
            case SyntaxKind.SlashBackslashEqualsToken:
            case SyntaxKind.BackslashSlashEqualsToken:
            case SyntaxKind.PlusEqualsToken:
            case SyntaxKind.MinusEqualsToken:
            case SyntaxKind.AsteriskEqualsToken:
            case SyntaxKind.SlashEqualsToken:
            case SyntaxKind.PercentEqualsToken:
            case SyntaxKind.AmpersandEqualsToken:
            case SyntaxKind.PipeEqualsToken:
            case SyntaxKind.CaretEqualsToken:
            case SyntaxKind.LessThanLessThanEqualsToken:
            case SyntaxKind.GreaterThanGreaterThanEqualsToken:
            case SyntaxKind.GreaterThanGreaterThanGreaterThanEqualsToken:
                return true;
            default:
                return false;
        }
    }

    internal static bool IsOverloadableMethod(this InternalSyntax.SyntaxToken token) {
        if (token.kind != SyntaxKind.IdentifierToken)
            return false;

        return token.text switch {
            "length" or "iter" => true,
            _ => false,
        };
    }

    /// <summary>
    /// Gets the associations operator name of an operator declaration using the operator token and parameter count.
    /// </summary>
    internal static string GetOperatorMemberName(OperatorDeclarationSyntax syntax) {
        return GetOperatorMemberNameCore(
            syntax.parameterList.parameters.Count,
            syntax.operatorToken.kind,
            syntax.operatorToken.text
        );
    }

    internal static string GetOperatorMemberName(ConversionDeclarationSyntax syntax) {
        switch (syntax.implicitOrExplicitKeyword.kind) {
            case SyntaxKind.ImplicitKeyword:
                return WellKnownMemberNames.ImplicitConversionName;
            default:
                return WellKnownMemberNames.ExplicitConversionName;
        }
    }

    internal static string GetOperatorMemberName(InternalSyntax.OperatorDeclarationSyntax syntax) {
        return GetOperatorMemberNameCore(
            syntax.parameterList.parameters.Count,
            syntax.operatorToken.kind,
            syntax.operatorToken.text
        );
    }

    internal static bool HasAnyBody(this BaseMethodDeclarationSyntax declaration) {
        return declaration.body is not null;
    }

    internal static bool IsAttributeName(SyntaxNode node) {
        var parent = node.parent;

        if (parent is null || !IsName(node.kind))
            return false;

        switch (parent.kind) {
            case SyntaxKind.QualifiedName:
                var qn = (QualifiedNameSyntax)parent;
                return qn.right == node && IsAttributeName(parent);
            case SyntaxKind.AliasQualifiedName:
                var an = (AliasQualifiedNameSyntax)parent;
                return an.name == node && IsAttributeName(parent);
        }

        return node.parent is AttributeSyntax p && p.name == node;
    }

    internal static bool IsName(SyntaxKind kind) {
        switch (kind) {
            case SyntaxKind.IdentifierName:
            case SyntaxKind.TemplateName:
            case SyntaxKind.QualifiedName:
            case SyntaxKind.AliasQualifiedName:
                return true;
            default:
                return false;
        }
    }

    internal static bool IsGuaranteedType(SyntaxKind kind) {
        switch (kind) {
            case SyntaxKind.TupleType:
            case SyntaxKind.ArrayType:
            case SyntaxKind.ReferenceType:
            case SyntaxKind.NullableType:
            case SyntaxKind.TemplateSpecializedType:
            case SyntaxKind.NonNullableType:
            case SyntaxKind.PointerType:
            case SyntaxKind.FunctionType:
            case SyntaxKind.FunctionPointerType:
                return true;
            case SyntaxKind.IdentifierName:
            case SyntaxKind.TemplateName:
            case SyntaxKind.QualifiedName:
            case SyntaxKind.AliasQualifiedName:
            default:
                return false;
        }
    }

    private static string GetOperatorMemberNameCore(int parameterCount, SyntaxKind kind, string text) {
        if (kind == SyntaxKind.IdentifierToken) {
            return text switch {
                "length" => WellKnownMemberNames.LengthOperatorName,
                "iter" => WellKnownMemberNames.IterOperatorName,
                _ => null,
            };
        }

        return kind switch {
            SyntaxKind.AsteriskAsteriskToken => WellKnownMemberNames.PowerOperatorName,
            SyntaxKind.AsteriskToken => WellKnownMemberNames.MultiplyOperatorName,
            SyntaxKind.SlashToken => WellKnownMemberNames.DivideOperatorName,
            SyntaxKind.PercentToken => WellKnownMemberNames.ModulusOperatorName,
            SyntaxKind.PlusToken when parameterCount == 1 => WellKnownMemberNames.UnaryPlusOperatorName,
            SyntaxKind.PlusToken when parameterCount != 1 => WellKnownMemberNames.AdditionOperatorName,
            SyntaxKind.MinusToken when parameterCount == 1 => WellKnownMemberNames.UnaryNegationOperatorName,
            SyntaxKind.MinusToken when parameterCount != 1 => WellKnownMemberNames.SubtractionOperatorName,
            SyntaxKind.LessThanLessThanToken => WellKnownMemberNames.LeftShiftOperatorName,
            SyntaxKind.GreaterThanGreaterThanToken => WellKnownMemberNames.RightShiftOperatorName,
            SyntaxKind.GreaterThanGreaterThanGreaterThanToken => WellKnownMemberNames.UnsignedRightShiftOperatorName,
            SyntaxKind.AmpersandToken => WellKnownMemberNames.BitwiseAndOperatorName,
            SyntaxKind.CaretToken => WellKnownMemberNames.BitwiseExclusiveOrOperatorName,
            SyntaxKind.PipeToken => WellKnownMemberNames.BitwiseOrOperatorName,
            SyntaxKind.PlusPlusToken when parameterCount == 0 => WellKnownMemberNames.IncrementAssignmentOperatorName,
            SyntaxKind.PlusPlusToken when parameterCount == 1 => WellKnownMemberNames.IncrementOperatorName,
            SyntaxKind.MinusMinusToken when parameterCount == 0 => WellKnownMemberNames.DecrementAssignmentOperatorName,
            SyntaxKind.MinusMinusToken when parameterCount == 1 => WellKnownMemberNames.DecrementOperatorName,
            SyntaxKind.ExclamationToken => WellKnownMemberNames.LogicalNotOperatorName,
            SyntaxKind.TildeToken => WellKnownMemberNames.BitwiseNotOperatorName,
            SyntaxKind.OpenBracketToken => WellKnownMemberNames.IndexOperatorName,
            SyntaxKind.QuestionOpenBracketToken => WellKnownMemberNames.IndexOperatorName,
            SyntaxKind.EqualsEqualsToken => WellKnownMemberNames.EqualityOperatorName,
            SyntaxKind.ExclamationEqualsToken => WellKnownMemberNames.InequalityOperatorName,
            SyntaxKind.LessThanToken => WellKnownMemberNames.LessThanOperatorName,
            SyntaxKind.GreaterThanToken => WellKnownMemberNames.GreaterThanOperatorName,
            SyntaxKind.LessThanEqualsToken => WellKnownMemberNames.LessThanOrEqualOperatorName,
            SyntaxKind.GreaterThanEqualsToken => WellKnownMemberNames.GreaterThanOrEqualOperatorName,
            SyntaxKind.SlashBackslashToken => WellKnownMemberNames.SlashBackslashOperatorName,
            SyntaxKind.BackslashSlashToken => WellKnownMemberNames.BackslashSlashOperatorName,
            SyntaxKind.SlashBackslashEqualsToken => WellKnownMemberNames.SlashBackslashAssignmentOperatorName,
            SyntaxKind.BackslashSlashEqualsToken => WellKnownMemberNames.BackslashSlashAssignmentOperatorName,
            SyntaxKind.AsteriskAsteriskEqualsToken => WellKnownMemberNames.PowerAssignmentOperatorName,
            SyntaxKind.PlusEqualsToken => WellKnownMemberNames.AdditionAssignmentOperatorName,
            SyntaxKind.MinusEqualsToken => WellKnownMemberNames.SubtractionAssignmentOperatorName,
            SyntaxKind.AsteriskEqualsToken => WellKnownMemberNames.MultiplicationAssignmentOperatorName,
            SyntaxKind.SlashEqualsToken => WellKnownMemberNames.DivisionAssignmentOperatorName,
            SyntaxKind.PercentEqualsToken => WellKnownMemberNames.ModulusAssignmentOperatorName,
            SyntaxKind.AmpersandEqualsToken => WellKnownMemberNames.BitwiseAndAssignmentOperatorName,
            SyntaxKind.PipeEqualsToken => WellKnownMemberNames.BitwiseOrAssignmentOperatorName,
            SyntaxKind.CaretEqualsToken => WellKnownMemberNames.ExclusiveOrAssignmentOperatorName,
            SyntaxKind.LessThanLessThanEqualsToken => WellKnownMemberNames.LeftShiftAssignmentOperatorName,
            SyntaxKind.GreaterThanGreaterThanEqualsToken => WellKnownMemberNames.RightShiftAssignmentOperatorName,
            SyntaxKind.GreaterThanGreaterThanGreaterThanEqualsToken => WellKnownMemberNames.UnsignedRightShiftAssignmentOperatorName,
            _ => null,
        };
    }

    internal static SyntaxKind GetOperatorKind(string name) {
        return name switch {
            WellKnownMemberNames.MultiplyOperatorName => SyntaxKind.AsteriskToken,
            WellKnownMemberNames.PowerOperatorName => SyntaxKind.AsteriskAsteriskToken,
            WellKnownMemberNames.DivideOperatorName => SyntaxKind.SlashToken,
            WellKnownMemberNames.ModulusOperatorName => SyntaxKind.PercentToken,
            WellKnownMemberNames.UnaryPlusOperatorName => SyntaxKind.PlusToken,
            WellKnownMemberNames.AdditionOperatorName => SyntaxKind.PlusToken,
            WellKnownMemberNames.UnaryNegationOperatorName => SyntaxKind.MinusToken,
            WellKnownMemberNames.SubtractionOperatorName => SyntaxKind.MinusToken,
            WellKnownMemberNames.LeftShiftOperatorName => SyntaxKind.LessThanLessThanToken,
            WellKnownMemberNames.RightShiftOperatorName => SyntaxKind.GreaterThanGreaterThanToken,
            WellKnownMemberNames.UnsignedRightShiftOperatorName => SyntaxKind.GreaterThanGreaterThanGreaterThanToken,
            WellKnownMemberNames.BitwiseAndOperatorName => SyntaxKind.AmpersandToken,
            WellKnownMemberNames.BitwiseExclusiveOrOperatorName => SyntaxKind.CaretToken,
            WellKnownMemberNames.BitwiseOrOperatorName => SyntaxKind.PipeToken,
            WellKnownMemberNames.IncrementOperatorName => SyntaxKind.PlusPlusToken,
            WellKnownMemberNames.DecrementOperatorName => SyntaxKind.MinusMinusToken,
            WellKnownMemberNames.LogicalNotOperatorName => SyntaxKind.ExclamationToken,
            WellKnownMemberNames.BitwiseNotOperatorName => SyntaxKind.TildeToken,
            WellKnownMemberNames.IndexOperatorName => SyntaxKind.OpenBracketToken,
            WellKnownMemberNames.EqualityOperatorName => SyntaxKind.EqualsEqualsToken,
            WellKnownMemberNames.InequalityOperatorName => SyntaxKind.ExclamationEqualsToken,
            WellKnownMemberNames.LessThanOperatorName => SyntaxKind.LessThanToken,
            WellKnownMemberNames.GreaterThanOperatorName => SyntaxKind.GreaterThanToken,
            WellKnownMemberNames.LessThanOrEqualOperatorName => SyntaxKind.LessThanEqualsToken,
            WellKnownMemberNames.GreaterThanOrEqualOperatorName => SyntaxKind.GreaterThanEqualsToken,
            WellKnownMemberNames.SlashBackslashOperatorName => SyntaxKind.SlashBackslashToken,
            WellKnownMemberNames.BackslashSlashOperatorName => SyntaxKind.BackslashSlashToken,
            WellKnownMemberNames.SlashBackslashAssignmentOperatorName => SyntaxKind.SlashBackslashEqualsToken,
            WellKnownMemberNames.BackslashSlashAssignmentOperatorName => SyntaxKind.BackslashSlashEqualsToken,
            WellKnownMemberNames.PowerAssignmentOperatorName => SyntaxKind.AsteriskAsteriskEqualsToken,
            WellKnownMemberNames.AdditionAssignmentOperatorName => SyntaxKind.PlusEqualsToken,
            WellKnownMemberNames.SubtractionAssignmentOperatorName => SyntaxKind.MinusEqualsToken,
            WellKnownMemberNames.MultiplicationAssignmentOperatorName => SyntaxKind.AsteriskEqualsToken,
            WellKnownMemberNames.DivisionAssignmentOperatorName => SyntaxKind.SlashEqualsToken,
            WellKnownMemberNames.ModulusAssignmentOperatorName => SyntaxKind.PercentEqualsToken,
            WellKnownMemberNames.BitwiseAndAssignmentOperatorName => SyntaxKind.AmpersandEqualsToken,
            WellKnownMemberNames.BitwiseOrAssignmentOperatorName => SyntaxKind.PipeEqualsToken,
            WellKnownMemberNames.ExclusiveOrAssignmentOperatorName => SyntaxKind.CaretEqualsToken,
            WellKnownMemberNames.LeftShiftAssignmentOperatorName => SyntaxKind.LessThanLessThanEqualsToken,
            WellKnownMemberNames.RightShiftAssignmentOperatorName => SyntaxKind.GreaterThanGreaterThanEqualsToken,
            WellKnownMemberNames.UnsignedRightShiftAssignmentOperatorName => SyntaxKind.GreaterThanGreaterThanGreaterThanEqualsToken,
            WellKnownMemberNames.IncrementAssignmentOperatorName => SyntaxKind.PlusPlusToken,
            WellKnownMemberNames.DecrementAssignmentOperatorName => SyntaxKind.MinusMinusToken,
            _ => SyntaxKind.None,
        };
    }

    /// <summary>
    /// Gets the arity of an operator.
    /// </summary>
    /// <param name="name">The well known operator name.</param>
    /// <returns>The arity of the operator.</returns>
    internal static int GetOperatorArity(string name) {
        return name switch {
            WellKnownMemberNames.PowerOperatorName => 2,
            WellKnownMemberNames.MultiplyOperatorName => 2,
            WellKnownMemberNames.DivideOperatorName => 2,
            WellKnownMemberNames.ModulusOperatorName => 2,
            WellKnownMemberNames.UnaryPlusOperatorName => 1,
            WellKnownMemberNames.AdditionOperatorName => 2,
            WellKnownMemberNames.UnaryNegationOperatorName => 1,
            WellKnownMemberNames.SubtractionOperatorName => 2,
            WellKnownMemberNames.LeftShiftOperatorName => 2,
            WellKnownMemberNames.RightShiftOperatorName => 2,
            WellKnownMemberNames.UnsignedRightShiftOperatorName => 2,
            WellKnownMemberNames.BitwiseAndOperatorName => 2,
            WellKnownMemberNames.BitwiseExclusiveOrOperatorName => 2,
            WellKnownMemberNames.BitwiseOrOperatorName => 2,
            WellKnownMemberNames.IncrementOperatorName => 1,
            WellKnownMemberNames.DecrementOperatorName => 1,
            WellKnownMemberNames.LogicalNotOperatorName => 1,
            WellKnownMemberNames.BitwiseNotOperatorName => 1,
            WellKnownMemberNames.IndexOperatorName => 2,
            WellKnownMemberNames.EqualityOperatorName => 2,
            WellKnownMemberNames.InequalityOperatorName => 2,
            WellKnownMemberNames.LessThanOperatorName => 2,
            WellKnownMemberNames.GreaterThanOperatorName => 2,
            WellKnownMemberNames.LessThanOrEqualOperatorName => 2,
            WellKnownMemberNames.GreaterThanOrEqualOperatorName => 2,
            WellKnownMemberNames.SlashBackslashOperatorName => 2,
            WellKnownMemberNames.BackslashSlashOperatorName => 2,
            _ => 0,
        };
    }

    /// <summary>
    /// Gets all unary operator types.
    /// </summary>
    /// <returns>Unary operator types (calling code should not depend on order).</returns>
    internal static IEnumerable<SyntaxKind> GetUnaryOperatorTypes() {
        var types = Enum.GetValues<SyntaxKind>();

        foreach (var type in types) {
            if (GetUnaryPrecedence(type) > 0)
                yield return type;
        }
    }

    /// <summary>
    /// Gets all binary operator types.
    /// </summary>
    /// <returns>Binary operator types (calling code should not depend on order).</returns>
    internal static IEnumerable<SyntaxKind> GetBinaryOperatorTypes() {
        var types = Enum.GetValues<SyntaxKind>();

        foreach (var type in types) {
            if (GetBinaryPrecedence(type) > 0)
                yield return type;
        }
    }

    private const int FirstKeyword = (int)SyntaxKind.TypeOfKeyword;
    private const int LastKeyword = (int)SyntaxKind.ForwardKeyword;

    /// <summary>
    /// Checks if a <see cref="SyntaxKind" /> is a keyword.
    /// </summary>
    /// <param name="type"><see cref="SyntaxKind" />.</param>
    /// <returns>If the <see cref="SyntaxKind" /> is a keyword.</returns>
    public static bool IsKeyword(this SyntaxKind type) {
        return (int)type >= FirstKeyword && (int)type <= LastKeyword;
    }

    private const int FirstExpression = (int)SyntaxKind.ParenthesizedExpression;
    private const int LastExpression = (int)SyntaxKind.OrValueExpression;

    public static bool IsExpression(this SyntaxKind kind) {
        if ((int)kind >= FirstExpression && (int)kind <= LastExpression)
            return true;

        switch (kind) {
            case SyntaxKind.InitializerListExpression:
            case SyntaxKind.InitializerDictionaryExpression:
                return true;
            default:
                return false;
        }
    }

    private const int FirstStatement = (int)SyntaxKind.EmptyStatement;
    private const int LastStatement = (int)SyntaxKind.NullBindingStatement;

    public static bool IsStatement(this SyntaxKind kind) {
        if ((int)kind >= FirstStatement && (int)kind <= LastStatement)
            return true;

        switch (kind) {
            case SyntaxKind.GlobalStatement:
                return true;
            default:
                return false;
        }
    }

    private const int FirstToken = (int)SyntaxKind.TildeToken;
    private const int LastToken = LastKeyword;

    /// <summary>
    /// Checks if a <see cref="SyntaxKind" /> is a <see cref="SyntaxToken" />.
    /// </summary>
    /// <param name="type"><see cref="SyntaxKind" />.</param>
    /// <returns>If the <see cref="SyntaxKind" /> is a token.</returns>
    public static bool IsToken(this SyntaxKind type) {
        if ((int)type >= FirstToken && (int)type <= LastToken)
            return true;

        switch (type) {
            case SyntaxKind.InterpolatedStringStartToken:
            case SyntaxKind.InterpolatedStringEndToken:
            case SyntaxKind.OmittedArgumentToken:
            case SyntaxKind.EndOfFileToken:
            case SyntaxKind.EndOfDirectiveToken:
                return true;
            default:
                return false;
        }
    }

    private const int FirstTrivia = (int)SyntaxKind.EndOfLineTrivia;
    private const int LastTrivia = (int)SyntaxKind.HandleDirectiveTrivia;

    /// <summary>
    /// Checks if a <see cref="SyntaxKind" /> is trivia.
    /// </summary>
    /// <param name="type"><see cref="SyntaxKind" />.</param>
    /// <returns>If the <see cref="SyntaxKind" /> is trivia.</returns>
    public static bool IsTrivia(this SyntaxKind type) {
        return (int)type >= FirstTrivia && (int)type <= LastTrivia;
    }

    internal static bool IsDirective(this SyntaxKind kind) {
        switch (kind) {
            case SyntaxKind.BadDirectiveTrivia:
            case SyntaxKind.IfDirectiveTrivia:
            case SyntaxKind.ElifDirectiveTrivia:
            case SyntaxKind.ElseDirectiveTrivia:
            case SyntaxKind.EndIfDirectiveTrivia:
            case SyntaxKind.DefineDirectiveTrivia:
            case SyntaxKind.UndefDirectiveTrivia:
            case SyntaxKind.DisabledTextTrivia:
            case SyntaxKind.ShebangDirectiveTrivia:
            case SyntaxKind.PreprocessingMessageTrivia:
            case SyntaxKind.HandleDirectiveTrivia:
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// Checks if a <see cref="SyntaxKind" /> is a comment.
    /// </summary>
    /// <param name="type"><see cref="SyntaxKind" />.</param>
    /// <returns>If the <see cref="SyntaxKind" /> is a comment.</returns>
    public static bool IsComment(this SyntaxKind type) {
        return type == SyntaxKind.SingleLineCommentTrivia || type == SyntaxKind.MultiLineCommentTrivia;
    }

    internal static bool IsTopLevelStatement(GlobalStatementSyntax syntax) {
        return syntax?.parent?.kind == SyntaxKind.CompilationUnit;
    }

    internal static bool IsInNamespaceDeclaration(int position, NamespaceDeclarationSyntax namespaceDecl) {
        return IsBetweenTokens(position, namespaceDecl.keyword, namespaceDecl.closeBrace);
    }

    internal static bool IsInNamespaceDeclaration(int position, FileScopedNamespaceDeclarationSyntax namespaceDecl) {
        return position >= namespaceDecl.span.start;
    }

    internal static bool IsSimpleProgramTopLevelStatement(GlobalStatementSyntax syntax) {
        // TODO Conider making scripts not use simple programs at all
        return IsTopLevelStatement(syntax) /*&& syntax.syntaxTree.kind == SourceCodeKind.Regular*/;
    }

    internal static bool HasReturnWithExpression(SyntaxNode node) {
        return node is not null &&
               node.DescendantNodesAndSelf(child => !IsNestedFunction(child) && child is not ExpressionSyntax)
                    .Any(n => n is ReturnStatementSyntax { expression: { } });
    }

    private static bool IsNestedFunction(SyntaxNode child) {
        return IsNestedFunction(child.kind);
    }

    private static bool IsNestedFunction(SyntaxKind kind) {
        return kind is SyntaxKind.LocalFunctionStatement;
    }

    internal static bool IsBetweenTokens(int position, SyntaxToken firstIncluded, SyntaxToken firstExcluded) {
        return position >= firstIncluded.span.start && IsBeforeToken(position, firstExcluded);
    }

    private static bool IsBeforeToken(int position, SyntaxToken firstExcluded) {
        return firstExcluded.kind == SyntaxKind.None || position < firstExcluded.span.start;
    }

    internal static bool IsNamedArgumentName(SyntaxNode node) {
        // TODO Sufficient?
        if (node.kind != SyntaxKind.IdentifierName)
            return false;

        var parent1 = node.parent;

        if (parent1 is null || parent1.kind != SyntaxKind.Argument)
            return false;

        return true;
    }

    internal static bool IsAssignmentOperatorToken(SyntaxKind kind) {
        switch (kind) {
            case SyntaxKind.PlusEqualsToken:
            case SyntaxKind.MinusEqualsToken:
            case SyntaxKind.AsteriskEqualsToken:
            case SyntaxKind.SlashEqualsToken:
            case SyntaxKind.AmpersandEqualsToken:
            case SyntaxKind.PipeEqualsToken:
            case SyntaxKind.AsteriskAsteriskEqualsToken:
            case SyntaxKind.CaretEqualsToken:
            case SyntaxKind.LessThanLessThanEqualsToken:
            case SyntaxKind.GreaterThanGreaterThanEqualsToken:
            case SyntaxKind.GreaterThanGreaterThanGreaterThanEqualsToken:
            case SyntaxKind.PercentEqualsToken:
            case SyntaxKind.QuestionQuestionEqualsToken:
            case SyntaxKind.QuestionExclamationEqualsToken:
            case SyntaxKind.SlashBackslashEqualsToken:
            case SyntaxKind.BackslashSlashEqualsToken:
            case SyntaxKind.EqualsToken:
                return true;
            default:
                return false;
        }
    }

    internal static bool IsNamespaceAliasQualifier(ExpressionSyntax node) {
        return node.parent is AliasQualifiedNameSyntax parent && parent.alias == node;
    }

    internal static bool IsInNamespaceOrTypeContext(ExpressionSyntax node) {
        if (node is not null) {
            node = SyntaxFactory.GetStandaloneExpression(node);
            var parent = node.parent;

            if (parent is not null) {
                switch (parent.kind) {
                    case SyntaxKind.UsingDirective:
                        return ((UsingDirectiveSyntax)parent).namespaceOrType == node;
                    case SyntaxKind.QualifiedName:
                        return ((QualifiedNameSyntax)parent).left == node;
                    default:
                        return IsInTypeOnlyContext(node);
                }
            }
        }

        return false;
    }

    internal static bool IsInTypeOnlyContext(ExpressionSyntax node) {
        node = SyntaxFactory.GetStandaloneExpression(node);
        var parent = node.parent;

        if (parent is not null) {
            // TODO Maybe some missing
            switch (parent.kind) {
                case SyntaxKind.Attribute:
                    return ((AttributeSyntax)parent).name == node;
                case SyntaxKind.ArrayType:
                    return ((ArrayTypeSyntax)parent).elementType == node;
                case SyntaxKind.PointerType:
                    return ((PointerTypeSyntax)parent).elementType == node;
                case SyntaxKind.FunctionPointerType:
                case SyntaxKind.FunctionType:
                    throw ExceptionUtilities.Unreachable();
                case SyntaxKind.NullableType:
                    return ((NullableTypeSyntax)parent).type == node;
                case SyntaxKind.NonNullableType:
                    return ((NullableTypeSyntax)parent).type == node;
                case SyntaxKind.CastExpression:
                    return ((CastExpressionSyntax)parent).type == node;
                case SyntaxKind.ObjectCreationExpression:
                    return ((ObjectCreationExpressionSyntax)parent).type == node;
                case SyntaxKind.StackAllocExpression:
                    return ((StackAllocExpressionSyntax)parent).type == node;
                case SyntaxKind.VariableDeclaration:
                    return ((VariableDeclarationSyntax)parent).type == node;
                case SyntaxKind.CatchClauseDeclaration:
                    return ((CatchClauseDeclarationSyntax)parent).type == node;
                case SyntaxKind.TypeOfExpression:
                    return ((TypeOfExpressionSyntax)parent).type == node;
                case SyntaxKind.SizeOfExpression:
                    return ((SizeOfExpressionSyntax)parent).type == node;
                case SyntaxKind.DefaultExpression:
                    return ((DefaultExpressionSyntax)parent).type == node;
                case SyntaxKind.ReferenceType:
                    return ((ReferenceTypeSyntax)parent).type == node;
                case SyntaxKind.Parameter:
                case SyntaxKind.FunctionPointerParameter:
                    return ((BaseParameterSyntax)parent).type == node;
                case SyntaxKind.MethodDeclaration:
                    return ((MethodDeclarationSyntax)parent).returnType == node;
                case SyntaxKind.OperatorDeclaration:
                    return ((OperatorDeclarationSyntax)parent).returnType == node;
                case SyntaxKind.ConversionDeclaration:
                    return ((ConversionDeclarationSyntax)parent).type == node;
                case SyntaxKind.LiteralOperatorDeclaration:
                    return ((LiteralOperatorDeclarationSyntax)parent).returnType == node;
                case SyntaxKind.PropertyDeclaration:
                    return ((PropertyDeclarationSyntax)parent).type == node;
                case SyntaxKind.LocalFunctionStatement:
                    return ((LocalFunctionStatementSyntax)parent).returnType == node;
                case SyntaxKind.ParenthesizedLambdaExpression:
                    return ((ParenthesizedLambdaExpressionSyntax)parent).returnType == node;
                case SyntaxKind.BaseType:
                    return true;
                case SyntaxKind.ExplicitInterfaceSpecifier:
                    return ((ExplicitInterfaceSpecifierSyntax)parent).name == node;
                case SyntaxKind.DeclarationPattern:
                    return ((DeclarationPatternSyntax)parent).type == node;
                case SyntaxKind.TupleElement:
                    return ((TupleElementSyntax)parent).type == node;
                case SyntaxKind.DeclarationExpression:
                    return ((DeclarationExpressionSyntax)parent).type == node;
                case SyntaxKind.IncompleteMember:
                    return ((IncompleteMemberSyntax)parent).type == node;
            }
        }

        return false;
    }

    internal static bool IsCalled(ExpressionSyntax node) {
        node = SyntaxFactory.GetStandaloneExpression(node);
        return node.parent is CallExpressionSyntax inv && inv.expression == node;
    }

    internal static bool IsIndexed(ExpressionSyntax node) {
        node = SyntaxFactory.GetStandaloneExpression(node);
        return node.parent is IndexExpressionSyntax indexer && indexer.expression == node;
    }
}
