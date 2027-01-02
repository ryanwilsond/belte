using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Text;
using Buckle.CodeAnalysis.Authoring;
using Buckle.CodeAnalysis.Binding;
using Buckle.CodeAnalysis.Symbols;
using Buckle.CodeAnalysis.Syntax;
using Buckle.CodeAnalysis.Text;
using Buckle.Utilities;
using static Buckle.CodeAnalysis.Display.DisplayTextSegment;

namespace Buckle.CodeAnalysis.Display;

/// <summary>
/// Represents a piece of text with classifications for segments of text.
/// Can be multiple lines.
/// </summary>
public sealed class DisplayText {
    internal readonly List<DisplayTextSegment> segments;

    private bool _writeIndent = true;

    public DisplayText() {
        segments = [];
        indent = 0;
    }

    /// <summary>
    /// Determines the indentation to use at any given moment.
    /// Usually represented as tabs.
    /// </summary>
    internal int indent { get; set; }

    /// <summary>
    /// Converts the <see cref="DisplayText" /> into a raw string, scrapping all the Classifications.
    /// </summary>
    public override string ToString() {
        var builder = new StringBuilder();

        foreach (var segment in segments) {
            if (segment.classification == Classification.Line) {
                builder.AppendLine(segment.text);
            } else if (segment.classification == Classification.Indent) {
                builder.Append("    ");
                builder.Append(segment.text);
            } else {
                builder.Append(segment.text);
            }
        }

        return builder.ToString();
    }

    /// <summary>
    /// Returns the contents of this, and then clears this.
    /// </summary>
    /// <returns>The contents before clearing.</returns>
    public ImmutableArray<DisplayTextSegment> Flush() {
        var array = ImmutableArray.CreateRange(segments);
        segments.Clear();

        return array;
    }

    /// <summary>
    /// Appends a <see cref="DisplayTextSegment" /> to the end of this <see cref="DisplayText" />.
    /// </summary>
    /// <param name="segment"><see cref="DisplayTextSegment" /> to append.</param>
    public void Write(DisplayTextSegment segment) {
        if (_writeIndent) {
            _writeIndent = false;

            for (var i = 0; i < indent; i++)
                segments.Add(CreateIndent());
        }

        segments.Add(segment);

        if (segment.classification == Classification.Line)
            _writeIndent = true;
    }

    public void WriteLine() => Write(CreateLine());

    /// <summary>
    /// Appends multiple <see cref="DisplayTextSegment" /> to the end of this <see cref="DisplayText" />.
    /// </summary>
    /// <param name="segments"><see cref="DisplayTextSegment" />s to append.</param>
    public void Write(IEnumerable<DisplayTextSegment> segments) {
        foreach (var segment in segments)
            Write(segment);
    }

    /// <summary>
    /// Generates a <see cref="DisplayText" /> off of a single <see cref="BoundNode" />'s tree.
    /// </summary>
    /// <param name="node"><see cref="BoundNode" /> to generate a text from.</param>
    /// <return>Generated text.</return>
    internal static DisplayText DisplayNode(BoundNode node) {
        var text = new DisplayText();
        DisplayNode(text, node);
        return text;
    }

    /// <summary>
    /// Appends a <see cref="BoundNode" /> to the end of an existing <see cref="DisplayText" />.
    /// </summary>
    /// <param name="text">Existing text.</param>
    /// <param name="node"><see cref="BoundNode" /> to append.</param>
    internal static void DisplayNode(DisplayText text, BoundNode node) {
        if (node is BoundExpression be && be.constantValue is not null) {
            DisplayConstant(text, be.constantValue);
            return;
        }

        switch (node.kind) {
            case BoundKind.NopStatement:
                DisplayNopStatement(text);
                break;
            case BoundKind.BlockStatement:
                DisplayBlockStatement(text, (BoundBlockStatement)node);
                break;
            case BoundKind.ExpressionStatement:
                DisplayExpressionStatement(text, (BoundExpressionStatement)node);
                break;
            case BoundKind.DeferStatement:
                DisplayDeferStatement(text, (BoundDeferStatement)node);
                break;
            case BoundKind.ScopedStatement:
                DisplayScopedStatement(text, (BoundScopedStatement)node);
                break;
            case BoundKind.LocalDeclarationStatement:
                DisplayLocalDeclarationStatement(text, (BoundLocalDeclarationStatement)node);
                break;
            case BoundKind.IfStatement:
                DisplayIfStatement(text, (BoundIfStatement)node);
                break;
            case BoundKind.NullBindingStatement:
                DisplayNullBindingStatement(text, (BoundNullBindingStatement)node);
                break;
            case BoundKind.WhileStatement:
                DisplayWhileStatement(text, (BoundWhileStatement)node);
                break;
            case BoundKind.ForStatement:
                DisplayForStatement(text, (BoundForStatement)node);
                break;
            case BoundKind.ForEachStatement:
                DisplayForEachStatement(text, (BoundForEachStatement)node);
                break;
            case BoundKind.GotoStatement:
                DisplayGotoStatement(text, (BoundGotoStatement)node);
                break;
            case BoundKind.LabelStatement:
                DisplayLabelStatement(text, (BoundLabelStatement)node);
                break;
            case BoundKind.ConditionalGotoStatement:
                DisplayConditionalGotoStatement(text, (BoundConditionalGotoStatement)node);
                break;
            case BoundKind.DoWhileStatement:
                DisplayDoWhileStatement(text, (BoundDoWhileStatement)node);
                break;
            case BoundKind.ReturnStatement:
                DisplayReturnStatement(text, (BoundReturnStatement)node);
                break;
            case BoundKind.TryStatement:
                DisplayTryStatement(text, (BoundTryStatement)node);
                break;
            case BoundKind.CatchBlockStatement:
                DisplayCatchBlockStatement(text, (BoundCatchBlockStatement)node);
                break;
            case BoundKind.InlineILStatement:
                DisplayInlineILStatement(text, (BoundInlineILStatement)node);
                break;
            case BoundKind.TypeExpression:
                DisplayTypeExpression(text, (BoundTypeExpression)node);
                break;
            case BoundKind.NamespaceExpression:
                DisplayNamespaceExpression(text, (BoundNamespaceExpression)node);
                break;
            case BoundKind.BreakStatement:
                DisplayBreakStatement(text);
                break;
            case BoundKind.CommitStatement:
                DisplayCommitStatement(text);
                break;
            case BoundKind.ContinueStatement:
                DisplayContinueStatement(text);
                break;
            case BoundKind.UnreachableStatement:
                DisplayUnreachableStatement(text, (BoundUnreachableStatement)node);
                break;
            case BoundKind.WithStatement:
                DisplayWithStatement(text, (BoundWithStatement)node);
                break;
            case BoundKind.SequencePoint:
                DisplaySequencePoint(text, (BoundSequencePoint)node);
                break;
            case BoundKind.SequencePointWithLocation:
                DisplaySequencePointWithLocation(text, (BoundSequencePointWithLocation)node);
                break;
            case BoundKind.GlobalStatement:
                DisplayGlobalStatement(text, (BoundGlobalStatement)node);
                break;
            case BoundKind.ArrayAccessExpression:
                DisplayArrayAccessExpression(text, (BoundArrayAccessExpression)node);
                break;
            case BoundKind.IndexerAccessExpression:
                DisplayIndexerAccessExpression(text, (BoundIndexerAccessExpression)node);
                break;
            case BoundKind.PointerIndexAccessExpression:
                DisplayPointerIndexAccessExpression(text, (BoundPointerIndexAccessExpression)node);
                break;
            case BoundKind.ReferenceExpression:
                DisplayReferenceExpression(text, (BoundReferenceExpression)node);
                break;
            case BoundKind.UnconvertedInitializerList:
                DisplayUnconvertedInitializerList(text, (BoundUnconvertedInitializerList)node);
                break;
            case BoundKind.UnconvertedNullptrExpression:
                DisplayUnconvertedNullptrExpression(text, (BoundUnconvertedNullptrExpression)node);
                break;
            case BoundKind.UnaryOperator:
                DisplayUnaryOperator(text, (BoundUnaryOperator)node);
                break;
            case BoundKind.IncrementOperator:
                DisplayIncrementOperator(text, (BoundIncrementOperator)node);
                break;
            case BoundKind.InitializerList:
                DisplayInitializerList(text, (BoundInitializerList)node);
                break;
            case BoundKind.InitializerDictionary:
                DisplayInitializerDictionary(text, (BoundInitializerDictionary)node);
                break;
            case BoundKind.BinaryOperator:
                DisplayBinaryOperator(text, (BoundBinaryOperator)node);
                break;
            case BoundKind.DataContainerExpression:
                DisplayDataContainerExpression(text, (BoundDataContainerExpression)node);
                break;
            case BoundKind.StackSlotExpression:
                DisplayStackSlotExpression(text, (BoundStackSlotExpression)node);
                break;
            case BoundKind.FieldSlotExpression:
                DisplayFieldSlotExpression(text, (BoundFieldSlotExpression)node);
                break;
            case BoundKind.AssignmentOperator:
                DisplayAssignmentOperator(text, (BoundAssignmentOperator)node);
                break;
            case BoundKind.CompoundAssignmentOperator:
                DisplayCompoundAssignmentOperator(text, (BoundCompoundAssignmentOperator)node);
                break;
            case BoundKind.ErrorExpression:
                DisplayErrorExpression(text, (BoundErrorExpression)node);
                break;
            case BoundKind.CallExpression:
                DisplayCallExpression(text, (BoundCallExpression)node);
                break;
            case BoundKind.CastExpression:
                DisplayCastExpression(text, (BoundCastExpression)node);
                break;
            case BoundKind.BitCastExpression:
                DisplayBitCastExpression(text, (BoundBitCastExpression)node);
                break;
            case BoundKind.TypeOfExpression:
                DisplayTypeOfExpression(text, (BoundTypeOfExpression)node);
                break;
            case BoundKind.ObjectCreationExpression:
                DisplayObjectCreationExpression(text, (BoundObjectCreationExpression)node);
                break;
            case BoundKind.UnconvertedObjectCreationExpression:
                DisplayUnconvertedObjectCreationExpression(text, (BoundUnconvertedObjectCreationExpression)node);
                break;
            case BoundKind.ArrayCreationExpression:
                DisplayArrayCreationExpression(text, (BoundArrayCreationExpression)node);
                break;
            case BoundKind.FieldAccessExpression:
                DisplayFieldAccessExpression(text, (BoundFieldAccessExpression)node);
                break;
            case BoundKind.PropertyAccessExpression:
                DisplayPropertyAccessExpression(text, (BoundPropertyAccessExpression)node);
                break;
            case BoundKind.ConditionalAccessExpression:
                DisplayConditionalAccessExpression(text, (BoundConditionalAccessExpression)node);
                break;
            case BoundKind.ThisExpression:
                DisplayThisExpression(text);
                break;
            case BoundKind.BaseExpression:
                DisplayBaseExpression(text);
                break;
            case BoundKind.ThrowExpression:
                DisplayThrowExpression(text, (BoundThrowExpression)node);
                break;
            case BoundKind.AsOperator:
                DisplayAsOperator(text, (BoundAsOperator)node);
                break;
            case BoundKind.IsOperator:
                DisplayIsOperator(text, (BoundIsOperator)node);
                break;
            case BoundKind.NullCoalescingOperator:
                DisplayNullCoalescingOperator(text, (BoundNullCoalescingOperator)node);
                break;
            case BoundKind.NullCoalescingAssignmentOperator:
                DisplayNullCoalescingAssignmentOperator(text, (BoundNullCoalescingAssignmentOperator)node);
                break;
            case BoundKind.NullAssertOperator:
                DisplayNullAssertOperator(text, (BoundNullAssertOperator)node);
                break;
            case BoundKind.NullErasureOperator:
                DisplayNullErasureOperator(text, (BoundNullErasureOperator)node);
                break;
            case BoundKind.ConditionalOperator:
                DisplayConditionalOperator(text, (BoundConditionalOperator)node);
                break;
            case BoundKind.AddressOfOperator:
                DisplayAddressOfOperator(text, (BoundAddressOfOperator)node);
                break;
            case BoundKind.PointerIndirectionOperator:
                DisplayPointerIndirectionOperator(text, (BoundPointerIndirectionOperator)node);
                break;
            case BoundKind.ClampOperator:
                DisplayClampOperator(text, (BoundClampOperator)node);
                break;
            case BoundKind.DataContainerDeclaration:
                DisplayDataContainerDeclaration(text, (BoundDataContainerDeclaration)node);
                break;
            case BoundKind.FieldEqualsValue:
                DisplayFieldEqualsValue(text, (BoundFieldEqualsValue)node);
                break;
            case BoundKind.ParameterExpression:
                DisplayParameterExpression(text, (BoundParameterExpression)node);
                break;
            case BoundKind.ParameterEqualsValue:
                DisplayParameterEqualsValue(text, (BoundParameterEqualsValue)node);
                break;
            case BoundKind.TemplateParameterEqualsValue:
                DisplayTemplateParameterEqualsValue(text, (BoundTemplateParameterEqualsValue)node);
                break;
            case BoundKind.MethodGroup:
                DisplayMethodGroup(text, (BoundMethodGroup)node);
                break;
            case BoundKind.LocalFunctionStatement:
                DisplayLocalFunctionStatement(text, (BoundLocalFunctionStatement)node);
                break;
            case BoundKind.FunctionPointerLoad:
                DisplayFunctionPointerLoad(text, (BoundFunctionPointerLoad)node);
                break;
            case BoundKind.FunctionLoad:
                DisplayFunctionLoad(text, (BoundFunctionLoad)node);
                break;
            case BoundKind.FunctionPointerCallExpression:
                DisplayFunctionPointerCallExpression(text, (BoundFunctionPointerCallExpression)node);
                break;
            case BoundKind.CompileTimeExpression:
                DisplayCompileTimeExpression(text, (BoundCompileTimeExpression)node);
                break;
            case BoundKind.SizeOfOperator:
                DisplaySizeOfOperator(text, (BoundSizeOfOperator)node);
                break;
            case BoundKind.CascadeListExpression:
                DisplayCascadeListExpression(text, (BoundCascadeListExpression)node);
                break;
            case BoundKind.StackAllocExpression:
            case BoundKind.ConvertedStackAllocExpression:
                DisplayStackAllocExpression(text, (BoundStackAllocExpressionBase)node);
                break;
            case BoundKind.UnconvertedImplicitEnumFieldExpression:
                DisplayUnconvertedImplicitEnumFieldExpression(text, (BoundUnconvertedImplicitEnumFieldExpression)node);
                break;
            case BoundKind.UnconvertedBinaryOperator:
                DisplayUnconvertedBinaryOperator(text, (BoundUnconvertedBinaryOperator)node);
                break;
            case BoundKind.SwitchDispatch:
                DisplaySwitchDispatch(text, (BoundSwitchDispatch)node);
                break;
            case BoundKind.InterpolatedStringExpression:
                DisplayInterpolatedStringExpression(text, (BoundInterpolatedStringExpression)node);
                break;
            case BoundKind.DefaultExpression:
                DisplayDefaultExpression(text, (BoundDefaultExpression)node);
                break;
            case BoundKind.CStringLiteral:
                DisplayCStringLiteral(text, (BoundCStringLiteral)node);
                break;
            case BoundKind.IsPatternExpression:
                DisplayIsPatternExpression(text, (BoundIsPatternExpression)node);
                break;
            case BoundKind.WithExpression:
                DisplayWithExpression(text, (BoundWithExpression)node);
                break;
            case BoundKind.DiscardExpression:
                DisplayDiscardExpression(text);
                break;
            case BoundKind.UnconvertedExtendedLiteralExpression:
                DisplayUnconvertedExtendedLiteralExpression(text, (BoundUnconvertedExtendedLiteralExpression)node);
                break;
            case BoundKind.TupleLiteral:
                DisplayTupleLiteral(text, (BoundTupleLiteral)node);
                break;
            case BoundKind.ConvertedTupleLiteral:
                DisplayConvertedTupleLiteral(text, (BoundConvertedTupleLiteral)node);
                break;
            case BoundKind.TupleBinaryOperator:
                DisplayTupleBinaryOperator(text, (BoundTupleBinaryOperator)node);
                break;
            case BoundKind.DeconstructionAssignmentOperator:
                DisplayDeconstructionAssignmentOperator(text, (BoundDeconstructionAssignmentOperator)node);
                break;
            case BoundKind.ReverseStatement:
                DisplayReverseStatement(text, (BoundReverseStatement)node);
                break;
            case BoundKind.ReverseDeferStatement:
                DisplayReverseDeferStatement(text, (BoundReverseDeferStatement)node);
                break;
            case BoundKind.ReversibleExpression:
                DisplayReversibleExpression(text, (BoundReversibleExpression)node);
                break;
            case BoundKind.ValuePlaceholder:
                DisplayValuePlaceholder(text, (BoundValuePlaceholder)node);
                break;
            case BoundKind.ArrayLength:
                DisplayArrayLength(text, (BoundArrayLength)node);
                break;
            case BoundKind.UnconvertedArrayLength:
                DisplayUnconvertedArrayLength(text, (BoundUnconvertedArrayLength)node);
                break;
            case BoundKind.RangeExpression:
                DisplayRangeExpression(text, (BoundRangeExpression)node);
                break;
            case BoundKind.OrReturnExpression:
                DisplayOrReturnExpression(text, (BoundOrReturnExpression)node);
                break;
            case BoundKind.OrThrowExpression:
                DisplayOrThrowExpression(text, (BoundOrThrowExpression)node);
                break;
            case BoundKind.OrContinueExpression:
                DisplayOrContinueExpression(text, (BoundOrContinueExpression)node);
                break;
            case BoundKind.OrBreakExpression:
                DisplayOrBreakExpression(text, (BoundOrBreakExpression)node);
                break;
            case BoundKind.OrValueExpression:
                DisplayOrValueExpression(text, (BoundOrValueExpression)node);
                break;
            case BoundKind.BindsExpression:
                DisplayBindsExpression(text, (BoundBindsExpression)node);
                break;
            case BoundKind.NewT:
                DisplayNewT(text, (BoundNewT)node);
                break;
            case BoundKind.Dup:
                DisplayDup(text);
                break;
            case BoundKind.InsertStatement:
                DisplayInsertStatement(text, (BoundInsertStatement)node);
                break;
            case BoundKind.DiagnosticExpression:
                DisplayDiagnosticExpression(text, (BoundDiagnosticExpression)node);
                break;
            case BoundKind.UnconvertedLateIdentifierName:
                DisplayUnconvertedLateIdentifierName(text, (BoundUnconvertedLateIdentifierName)node);
                break;
            case BoundKind.LateIdentifierName:
                DisplayLateIdentifierName(text, (BoundLateIdentifierName)node);
                break;
            default:
                throw ExceptionUtilities.UnexpectedValue(node.kind);
        }
    }

    /// <summary>
    /// Renders a <see cref="ConstantValue" /> and appends it to the given <see cref="DisplayText" />.
    /// </summary>
    internal static void DisplayConstant(DisplayText text, ConstantValue constant) {
        if (constant is null) {
            text.Write(CreateKeyword(SyntaxKind.QuestionToken));
        } else if (constant is TemplateConstantValue t) {
            DisplayNode(text, t.expression);
        } else if (constant.value is ImmutableArray<ConstantValue> il) {
            text.Write(CreatePunctuation(SyntaxKind.OpenBraceToken));
            var isFirst = true;

            foreach (var item in il) {
                if (isFirst) {
                    isFirst = false;
                } else {
                    text.Write(CreatePunctuation(SyntaxKind.CommaToken));
                    text.Write(CreateSpace());
                }

                DisplayConstant(text, item);
            }

            text.Write(CreatePunctuation(SyntaxKind.CloseBraceToken));
        } else {
            DisplayLiteralExpressionCore(text, constant.value);
        }
    }

    internal static void DisplayConstant(DisplayText text, object value) {
        DisplayLiteralExpressionCore(text, value);
    }

    /// <summary>
    /// Formats a literal into a string representation.
    /// </summary>
    internal static string FormatLiteral(object value) {
        var text = new DisplayText();
        DisplayLiteralExpressionCore(text, value);
        return text.ToString();
    }

    private static void DisplayLiteralExpressionCore(DisplayText text, object value) {
        if (value is null) {
            text.Write(CreateLiteral("null"));
            return;
        }

        var specialType = SpecialTypeExtensions.SpecialTypeFromLiteralValue(value);

        switch (specialType) {
            case SpecialType.String:
                DisplayStringLiteral(text, value.ToString(), false, true);
                break;
            case SpecialType.Char:
                DisplayStringLiteral(text, value.ToString(), true, true);
                break;
            case SpecialType.Code:
            case SpecialType.Location:
            case SpecialType.Type:
                text.Write(CreateLiteral(value.ToString()));
                break;
            default:
                text.Write(CreateLiteral(value.ToString().ToLower()));
                break;
        }
    }

    private static void DisplayStringLiteral(DisplayText text, string value, bool isCharacter, bool includeQuotes) {
        var stringBuilder = includeQuotes ? new StringBuilder(isCharacter ? "'" : "\"") : new StringBuilder();

        foreach (var c in value) {
            switch (c) {
                case '\a':
                    text.Write(CreateString(stringBuilder.ToString()));
                    stringBuilder.Clear();
                    text.Write(CreateEscape("\\a"));
                    break;
                case '\b':
                    text.Write(CreateString(stringBuilder.ToString()));
                    stringBuilder.Clear();
                    text.Write(CreateEscape("\\b"));
                    break;
                case '\f':
                    text.Write(CreateString(stringBuilder.ToString()));
                    stringBuilder.Clear();
                    text.Write(CreateEscape("\\f"));
                    break;
                case '\n':
                    text.Write(CreateString(stringBuilder.ToString()));
                    stringBuilder.Clear();
                    text.Write(CreateEscape("\\n"));
                    break;
                case '\r':
                    text.Write(CreateString(stringBuilder.ToString()));
                    stringBuilder.Clear();
                    text.Write(CreateEscape("\\r"));
                    break;
                case '\t':
                    text.Write(CreateString(stringBuilder.ToString()));
                    stringBuilder.Clear();
                    text.Write(CreateEscape("\\t"));
                    break;
                case '\v':
                    text.Write(CreateString(stringBuilder.ToString()));
                    stringBuilder.Clear();
                    text.Write(CreateEscape("\\v"));
                    break;
                case '\"':
                    text.Write(CreateString(stringBuilder.ToString()));
                    stringBuilder.Clear();
                    text.Write(CreateEscape("\\\""));
                    break;
                case '\\':
                    text.Write(CreateString(stringBuilder.ToString()));
                    stringBuilder.Clear();
                    text.Write(CreateEscape("\\\\"));
                    break;
                default:
                    stringBuilder.Append(c);
                    break;
            }
        }

        if (includeQuotes)
            stringBuilder.Append(isCharacter ? '\'' : '"');

        text.Write(CreateString(stringBuilder.ToString()));
    }

    private static void DisplayValuePlaceholder(DisplayText text, BoundValuePlaceholder node) {
        text.Write(CreatePunctuation("[ "));
        SymbolDisplay.AppendToDisplayText(text, node.type);
        text.Write(CreatePunctuation(" ]"));
    }

    private static void DisplayArrayLength(DisplayText text, BoundArrayLength node, bool conditional = false) {
        DisplayNode(text, node.receiver);
        text.Write(CreatePunctuation(conditional ? SyntaxKind.QuestionPeriodToken : SyntaxKind.PeriodToken));
        text.Write(CreateIdentifier(WellKnownMemberNames.BufferLength));
    }

    private static void DisplayUnconvertedArrayLength(DisplayText text, BoundUnconvertedArrayLength node) {
        DisplayNode(text, node.receiver);
        text.Write(CreatePunctuation(SyntaxKind.PeriodToken));
        text.Write(CreateIdentifier(WellKnownMemberNames.BufferLength));
    }

    private static void DisplayRangeExpression(DisplayText text, BoundRangeExpression node) {
        DisplayNode(text, node.left);
        text.Write(CreatePunctuation(node.inclusiveEnd
            ? SyntaxKind.PeriodPeriodEqualsToken
            : SyntaxKind.PeriodPeriodLessThanToken));
        DisplayNode(text, node.right);
    }

    private static void DisplayOrReturnExpression(DisplayText text, BoundOrReturnExpression node) {
        DisplayNode(text, node.expression);
        text.Write(CreateSpace());
        text.Write(CreateKeyword(SyntaxKind.OrKeyword));
        text.Write(CreateSpace());
        text.Write(CreateKeyword(SyntaxKind.ReturnKeyword));
    }

    private static void DisplayOrThrowExpression(DisplayText text, BoundOrThrowExpression node) {
        DisplayNode(text, node.expression);
        text.Write(CreateSpace());
        text.Write(CreateKeyword(SyntaxKind.OrKeyword));
        text.Write(CreateSpace());
        text.Write(CreateKeyword(SyntaxKind.ThrowKeyword));
    }

    private static void DisplayOrBreakExpression(DisplayText text, BoundOrBreakExpression node) {
        DisplayNode(text, node.expression);
        text.Write(CreateSpace());
        text.Write(CreateKeyword(SyntaxKind.OrKeyword));
        text.Write(CreateSpace());
        text.Write(CreateKeyword(SyntaxKind.BreakKeyword));
    }

    private static void DisplayOrContinueExpression(DisplayText text, BoundOrContinueExpression node) {
        DisplayNode(text, node.expression);
        text.Write(CreateSpace());
        text.Write(CreateKeyword(SyntaxKind.OrKeyword));
        text.Write(CreateSpace());
        text.Write(CreateKeyword(SyntaxKind.ContinueKeyword));
    }

    private static void DisplayOrValueExpression(DisplayText text, BoundOrValueExpression node) {
        DisplayNode(text, node.expression);
        text.Write(CreateSpace());
        text.Write(CreateKeyword(SyntaxKind.OrKeyword));
        text.Write(CreateSpace());
        DisplayNode(text, node.value);
    }

    private static void DisplayNewT(DisplayText text, BoundNewT node) {
        text.Write(CreateKeyword(SyntaxKind.NewKeyword));
        text.Write(CreateSpace());
        SymbolDisplay.AppendToDisplayText(text, node.type, SymbolDisplayFormat.ObjectCreationFormat);
        text.Write(CreatePunctuation(SyntaxKind.OpenParenToken));
        text.Write(CreatePunctuation(SyntaxKind.CloseParenToken));
    }

    private static void DisplayDup(DisplayText text) {
        text.Write(CreateKeyword("dup"));
        text.WriteLine();
    }

    private static void DisplayInsertStatement(DisplayText text, BoundInsertStatement node) {
        text.Write(CreateKeyword("$insert"));
        text.Write(CreatePunctuation(SyntaxKind.OpenParenToken));
        text.Write(CreateIdentifier(node.parameter.name));
        text.Write(CreatePunctuation(SyntaxKind.CloseParenToken));
    }

    private static void DisplayDiagnosticExpression(DisplayText text, BoundDiagnosticExpression node) {
        text.Write(CreateKeyword($"${node.severity switch {
            global::Diagnostics.DiagnosticSeverity.Error => "error",
            global::Diagnostics.DiagnosticSeverity.Warning => "warning",
            global::Diagnostics.DiagnosticSeverity.Info => "info",
            _ => throw ExceptionUtilities.UnexpectedValue(node.severity)
        }}"));
        text.Write(CreatePunctuation(SyntaxKind.OpenParenToken));
        DisplayStringLiteral(text, node.message, isCharacter: false, includeQuotes: true);
        text.Write(CreatePunctuation(SyntaxKind.CloseParenToken));

        if (node.prefixTarget is not null) {
            text.Write(CreateSpace());
            DisplayNode(text, node.prefixTarget);
        }
    }

    private static void DisplayUnconvertedLateIdentifierName(
        DisplayText text,
        BoundUnconvertedLateIdentifierName node) {
        text.Write(CreatePunctuation(SyntaxKind.GraveToken));
        text.Write(CreateIdentifier(((LateIdentifierName)node.syntax).name.ErrorDisplayName()));
    }

    private static void DisplayLateIdentifierName(DisplayText text, BoundLateIdentifierName node) {
        text.Write(CreatePunctuation(SyntaxKind.GraveToken));
        text.Write(CreateIdentifier(((LateIdentifierName)node.syntax).name.ErrorDisplayName()));
    }

    private static void DisplayBindsExpression(DisplayText text, BoundBindsExpression node) {
        text.Write(CreateKeyword(SyntaxKind.BindsKeyword));
        text.Write(CreatePunctuation(SyntaxKind.OpenParenToken));
        text.Write(CreateString(node.node.ToString()));
        text.Write(CreatePunctuation(SyntaxKind.CloseParenToken));
    }

    private static void DisplayReverseStatement(DisplayText text, BoundReverseStatement node) {
        text.Write(CreateKeyword(SyntaxKind.ReverseKeyword));
        text.Write(CreateSpace());
        text.Write(CreateIdentifier(node.token.name));
        text.WriteLine();
    }

    private static void DisplayReverseDeferStatement(DisplayText text, BoundReverseDeferStatement node) {
        text.Write(CreateKeyword(SyntaxKind.ReverseKeyword));
        text.Write(CreateSpace());
        text.Write(CreateKeyword(SyntaxKind.DeferKeyword));
        text.Write(CreateSpace());
        DisplayNode(text, node.call);
        text.WriteLine();
    }

    private static void DisplayReversibleExpression(DisplayText text, BoundReversibleExpression node) {
        text.Write(CreateKeyword(SyntaxKind.ReversibleKeyword));
        text.Write(CreateSpace());
        text.Write(CreateIdentifier(node.token.name));
        text.Write(CreatePunctuation(SyntaxKind.ColonToken));
        text.Write(CreateSpace());
        DisplayNode(text, node.call);
    }

    private static void DisplayDiscardExpression(DisplayText text) {
        text.Write(CreateIdentifier("_"));
    }

    private static void DisplayTupleLiteral(DisplayText text, BoundTupleLiteral node) {
        DisplayTupleLiteralCore(text, node.arguments);
    }

    private static void DisplayConvertedTupleLiteral(DisplayText text, BoundConvertedTupleLiteral node) {
        DisplayTupleLiteralCore(text, node.arguments);
    }

    private static void DisplayTupleBinaryOperator(DisplayText text, BoundTupleBinaryOperator node) {
        DisplayBinaryAdjacentExpression(text, node.left, node.right, node.operatorKind.ToSyntaxKind(), false);
    }

    private static void DisplayDeconstructionAssignmentOperator(
        DisplayText text,
        BoundDeconstructionAssignmentOperator node) {
        DisplayBinaryAdjacentExpression(text, node.left, node.right, SyntaxKind.EqualsToken, false);
    }

    private static void DisplayTupleLiteralCore(DisplayText text, ImmutableArray<BoundExpression> arguments) {
        text.Write(CreatePunctuation(SyntaxKind.OpenParenToken));

        var first = true;

        foreach (var argument in arguments) {
            if (first)
                first = false;
            else
                text.Write(CreatePunctuation(", "));

            DisplayNode(text, argument);
        }

        text.Write(CreatePunctuation(SyntaxKind.CloseParenToken));
    }

    private static void DisplayUnconvertedExtendedLiteralExpression(
        DisplayText text,
        BoundUnconvertedExtendedLiteralExpression node) {
        DisplayNode(text, node.literal);
        text.Write(CreateIdentifier(node.suffix));
    }

    private static void DisplayTypeExpression(DisplayText text, BoundTypeExpression node) {
        SymbolDisplay.DisplayType(text, node.type);
    }

    private static void DisplayNamespaceExpression(DisplayText text, BoundNamespaceExpression node) {
        SymbolDisplay.AppendToDisplayText(text, node.namespaceSymbol, SymbolDisplayFormat.BoundDisplayFormat);
    }

    private static void DisplaySwitchDispatch(DisplayText text, BoundSwitchDispatch node) {
        text.Write(CreateKeyword("<switch_dispatch>"));
        text.Write(CreatePunctuation(SyntaxKind.OpenParenToken));
        DisplayNode(text, node.expression);
        text.Write(CreatePunctuation(SyntaxKind.CloseParenToken));
        text.Write(CreateSpace());
        text.Write(CreatePunctuation("->"));
        text.Write(CreateSpace());
        text.Write(CreatePunctuation(SyntaxKind.OpenBracketToken));
        text.Write(CreateSpace());
        text.Write(CreateLiteral($"{node.cases.Length} cases"));
        text.Write(CreateSpace());
        text.Write(CreatePunctuation(SyntaxKind.CloseBracketToken));
        text.WriteLine();
    }

    private static void DisplayInterpolatedStringExpression(DisplayText text, BoundInterpolatedStringExpression node) {
        text.Write(CreateString("f\""));

        foreach (var expression in node.contents) {
            if (expression.constantValue?.specialType == SpecialType.String) {
                DisplayStringLiteral(
                    text,
                    (string)expression.constantValue.value,
                    isCharacter: false,
                    includeQuotes: false
                );
            } else {
                text.Write(CreatePunctuation(SyntaxKind.OpenBraceToken));
                DisplayNode(text, expression);
                text.Write(CreatePunctuation(SyntaxKind.CloseBraceToken));
            }
        }

        text.Write(CreateString("\""));
    }

    private static void DisplayDefaultExpression(DisplayText text, BoundDefaultExpression _) {
        text.Write(CreateKeyword(SyntaxKind.DefaultKeyword));
    }

    private static void DisplayCStringLiteral(DisplayText text, BoundCStringLiteral node) {
        text.Write(CreateString(node.isWide ? "w" : "c"));
        DisplayConstant(text, node.literal);
    }

    private static void DisplayMethodGroup(DisplayText text, BoundMethodGroup node) {
        text.Write(CreatePunctuation(SyntaxKind.OpenBracketToken));
        text.Write(CreateSpace());
        SymbolDisplay.AppendToDisplayText(text, node.methods[0], SymbolDisplayFormat.DebuggerDisplay);
        text.Write(CreateSpace());
        text.Write(CreateLiteral(node.methods.Length.ToString()));
        text.Write(CreateSpace());
        text.Write(CreatePunctuation(SyntaxKind.CloseBracketToken));
    }

    private static void DisplayBreakStatement(DisplayText text) {
        text.Write(CreateKeyword(SyntaxKind.BreakKeyword));
        text.WriteLine();
    }

    private static void DisplayCommitStatement(DisplayText text) {
        text.Write(CreateKeyword(SyntaxKind.CommitKeyword));
        text.WriteLine();
    }

    private static void DisplayContinueStatement(DisplayText text) {
        text.Write(CreateKeyword(SyntaxKind.ContinueKeyword));
        text.WriteLine();
    }

    private static void DisplayUnreachableStatement(DisplayText text, BoundUnreachableStatement node) {
        text.Write(CreateKeyword(SyntaxKind.UnreachableKeyword));

        if (node.value is not null) {
            text.Write(CreatePunctuation(SyntaxKind.OpenParenToken));
            DisplayNode(text, node.value);
            text.Write(CreatePunctuation(SyntaxKind.CloseParenToken));
        }

        text.WriteLine();
    }

    private static void DisplaySequencePoint(DisplayText text, BoundSequencePoint node, bool showSyntax = false) {
        if (showSyntax && node.syntax?.location is not null)
            DisplaySequencePointComment(text, node.syntax.location);

        if (node.statement is null)
            DisplayNopStatement(text);
        else
            DisplayNode(text, node.statement);
    }

    private static void DisplaySequencePointWithLocation(
        DisplayText text,
        BoundSequencePointWithLocation node,
        bool showSyntax = false) {
        if (showSyntax)
            DisplaySequencePointComment(text, node.location);

        if (node.statement is null)
            DisplayNopStatement(text);
        else
            DisplayNode(text, node.statement);
    }

    private static void DisplaySequencePointComment(DisplayText text, TextLocation location) {
        var span = location.span;
        var startLine = location.text.GetLineIndex(span.start);
        var endLine = location.text.GetLineIndex(span.end);

        for (var i = startLine; i <= endLine; i++) {
            var line = location.text.GetLines()[i];
            var start = Math.Max(line.start, span.start);
            var end = Math.Min(line.end, span.end);
            var lineSpan = TextSpan.FromBounds(start, end);
            var lineText = location.text.ToString(lineSpan);
            text.Write(CreateComment(lineText));
            text.WriteLine();
        }
    }

    private static void DisplayGlobalStatement(DisplayText text, BoundGlobalStatement node) {
        DisplayNode(text, node.statement);
    }

    private static void DisplayNopStatement(DisplayText text) {
        text.Write(CreateKeyword("nop"));
        text.WriteLine();
    }

    private static void DisplayBlockStatement(DisplayText text, BoundBlockStatement node, bool newLine = true) {
        text.Write(CreatePunctuation(SyntaxKind.OpenBraceToken));
        text.WriteLine();

        text.indent++;

        foreach (var statement in node.statements)
            DisplayNode(text, statement);

        text.indent--;
        text.Write(CreatePunctuation(SyntaxKind.CloseBraceToken));

        if (newLine)
            text.WriteLine();
    }

    private static void DisplayTryStatement(DisplayText text, BoundTryStatement node) {
        text.Write(CreateKeyword(SyntaxKind.TryKeyword));
        text.Write(CreateSpace());
        DisplayBlockStatement(text, node.body, false);

        if (node.catchBody is not null) {
            text.Write(CreateSpace());
            DisplayCatchBlockStatement(text, node.catchBody);
        }

        if (node.finallyBody is not null) {
            text.Write(CreateSpace());
            text.Write(CreateKeyword(SyntaxKind.FinallyKeyword));
            text.Write(CreateSpace());
            DisplayBlockStatement(text, node.finallyBody, false);
        }

        text.WriteLine();
    }

    private static void DisplayCatchBlockStatement(DisplayText text, BoundCatchBlockStatement node) {
        text.Write(CreateKeyword(SyntaxKind.CatchKeyword));

        if (node.exceptionSource is not null) {
            text.Write(CreateSpace());
            text.Write(CreatePunctuation(SyntaxKind.OpenParenToken));
            SymbolDisplay.AppendToDisplayText(text, node.exceptionType);
            text.Write(CreateSpace());
            DisplayNode(node.exceptionSource);
            text.Write(CreatePunctuation(SyntaxKind.CloseParenToken));
        }

        text.Write(CreateSpace());
        DisplayBlockStatement(text, node.body, false);
    }

    private static void DisplayInlineILStatement(DisplayText text, BoundInlineILStatement node) {
        text.Write(CreateKeyword(SyntaxKind.ILKeyword));
        text.Write(CreateSpace());
        text.Write(CreatePunctuation(SyntaxKind.OpenBraceToken));
        text.WriteLine();

        text.indent++;

        foreach (var instruction in node.instructions) {
            text.Write(CreateKeyword(instruction.Item1.ToString().ToLower()));

            if (instruction.Item2 is not null) {
                text.Write(CreateSpace());
                DisplayConstant(text, instruction.Item2);
            }

            if (instruction.Item3 is not null) {
                text.Write(CreateSpace());
                SymbolDisplay.AppendToDisplayText(text, instruction.Item3);
            }

            text.WriteLine();
        }

        text.indent--;

        text.Write(CreatePunctuation(SyntaxKind.CloseBraceToken));
        text.WriteLine();
    }

    private static void DisplayReturnStatement(DisplayText text, BoundReturnStatement node) {
        text.Write(CreateKeyword(SyntaxKind.ReturnKeyword));

        if (node.refKind != RefKind.None) {
            text.Write(CreateSpace());
            Debug.Assert(node.refKind == RefKind.Ref);
            Debug.Assert(node.expression is not null);
            text.Write(CreateKeyword(SyntaxKind.RefKeyword));
        }

        if (node.expression is not null) {
            text.Write(CreateSpace());
            DisplayNode(text, node.expression);
        }

        text.WriteLine();
    }

    private static void DisplayLocalFunctionStatement(DisplayText text, BoundLocalFunctionStatement node) {
        SymbolDisplay.AppendToDisplayText(text, node.symbol);
        text.WriteLine();
    }

    private static void DisplayNestedStatement(DisplayText text, BoundStatement node) {
        var needsIndentation = node is not BoundBlockStatement;

        if (needsIndentation)
            text.indent++;

        DisplayNode(text, node);

        if (needsIndentation)
            text.indent--;
    }

    private static void DisplayDoWhileStatement(DisplayText text, BoundDoWhileStatement node) {
        text.Write(CreateKeyword(SyntaxKind.DoKeyword));
        text.Write(CreateSpace());
        text.Write(CreatePunctuation(SyntaxKind.OpenBraceToken));
        text.WriteLine();
        DisplayNestedStatement(text, node.body);
        text.Write(CreatePunctuation(SyntaxKind.CloseBraceToken));
        text.Write(CreateSpace());
        text.Write(CreateKeyword(SyntaxKind.WhileKeyword));
        text.Write(CreateSpace());
        text.Write(CreatePunctuation(SyntaxKind.OpenParenToken));
        DisplayNode(text, node.condition);
        text.Write(CreatePunctuation(SyntaxKind.CloseParenToken));
        text.WriteLine();
    }

    private static void DisplayConditionalGotoStatement(DisplayText text, BoundConditionalGotoStatement node) {
        text.Write(CreateKeyword("goto"));
        text.Write(CreateSpace());
        text.Write(CreateIdentifier(node.label.name));
        text.Write(CreateSpace());
        text.Write(CreateKeyword(node.jumpIfTrue ? "if" : "unless"));
        text.Write(CreateSpace());
        DisplayNode(text, node.condition);
        text.WriteLine();
    }

    private static void DisplayLabelStatement(DisplayText text, BoundLabelStatement node) {
        var unindent = text.indent > 0;
        if (unindent)
            text.indent--;

        text.Write(CreatePunctuation(node.label.name));
        text.Write(CreatePunctuation(SyntaxKind.ColonToken));
        text.WriteLine();

        if (unindent)
            text.indent++;
    }

    private static void DisplayGotoStatement(DisplayText text, BoundGotoStatement node) {
        text.Write(CreateKeyword("goto"));
        text.Write(CreateSpace());
        text.Write(CreateIdentifier(node.label.name));
        text.WriteLine();
    }

    private static void DisplayForStatement(DisplayText text, BoundForStatement node) {
        text.Write(CreateKeyword(SyntaxKind.ForKeyword));
        text.Write(CreateSpace());
        text.Write(CreatePunctuation(SyntaxKind.OpenParenToken));
        DisplayNode(text, node.initializer);
        text.Write(CreateSpace());
        DisplayNode(text, node.condition);
        text.Write(CreateSpace());
        DisplayNode(text, node.step);
        text.Write(CreatePunctuation(SyntaxKind.CloseParenToken));
        text.Write(CreateSpace());

        if (node.unroll) {
            text.Write(CreateKeyword(SyntaxKind.UnrollKeyword));
            text.Write(CreateSpace());
        }

        text.Write(CreatePunctuation(SyntaxKind.OpenBraceToken));
        text.WriteLine();
        DisplayNestedStatement(text, node.body);
        text.Write(CreatePunctuation(SyntaxKind.CloseBraceToken));
        text.WriteLine();
    }

    private static void DisplayForEachStatement(DisplayText text, BoundForEachStatement node) {
        text.Write(CreateKeyword(SyntaxKind.ForKeyword));
        text.Write(CreateSpace());
        text.Write(CreatePunctuation(SyntaxKind.OpenParenToken));
        SymbolDisplay.AppendToDisplayText(text, node.valueLocal);

        if (node.indexLocal is not null) {
            text.Write(CreatePunctuation(SyntaxKind.CommaToken));
            text.Write(CreateSpace());
            SymbolDisplay.AppendToDisplayText(text, node.indexLocal);
        }

        text.Write(CreateSpace());
        text.Write(CreateKeyword(SyntaxKind.InKeyword));
        text.Write(CreateSpace());
        DisplayNode(text, node.expression);
        text.Write(CreatePunctuation(SyntaxKind.CloseParenToken));
        text.Write(CreateSpace());

        if (node.unroll) {
            text.Write(CreateKeyword(SyntaxKind.UnrollKeyword));
            text.Write(CreateSpace());
        }

        text.Write(CreatePunctuation(SyntaxKind.OpenBraceToken));
        text.WriteLine();
        DisplayNestedStatement(text, node.body);
        text.Write(CreatePunctuation(SyntaxKind.CloseBraceToken));
        text.WriteLine();
    }

    private static void DisplayWhileStatement(DisplayText text, BoundWhileStatement node) {
        text.Write(CreateKeyword(SyntaxKind.WhileKeyword));
        text.Write(CreateSpace());
        text.Write(CreatePunctuation(SyntaxKind.OpenParenToken));
        DisplayNode(text, node.condition);
        text.Write(CreatePunctuation(SyntaxKind.CloseParenToken));
        text.Write(CreateSpace());
        text.Write(CreatePunctuation(SyntaxKind.OpenBraceToken));
        text.WriteLine();
        DisplayNestedStatement(text, node.body);
        text.Write(CreatePunctuation(SyntaxKind.CloseBraceToken));
        text.WriteLine();
    }

    private static void DisplayIfStatement(DisplayText text, BoundIfStatement node) {
        text.Write(CreateKeyword(SyntaxKind.IfKeyword));
        text.Write(CreateSpace());
        text.Write(CreatePunctuation(SyntaxKind.OpenParenToken));
        DisplayNode(text, node.condition);
        text.Write(CreatePunctuation(SyntaxKind.CloseParenToken));
        text.Write(CreateSpace());
        text.Write(CreatePunctuation(SyntaxKind.OpenBraceToken));
        text.WriteLine();
        DisplayNestedStatement(text, node.consequence);
        text.Write(CreatePunctuation(SyntaxKind.CloseBraceToken));

        if (node.alternative is not null) {
            text.Write(CreateSpace());
            text.Write(CreateKeyword(SyntaxKind.ElseKeyword));
            text.Write(CreateSpace());
            text.Write(CreatePunctuation(SyntaxKind.OpenBraceToken));
            text.WriteLine();
            DisplayNestedStatement(text, node.alternative);
            text.Write(CreatePunctuation(SyntaxKind.CloseBraceToken));
        }

        text.WriteLine();
    }

    private static void DisplayNullBindingStatement(DisplayText text, BoundNullBindingStatement node) {
        text.Write(CreateKeyword(SyntaxKind.IfKeyword));
        text.Write(CreateSpace());
        text.Write(CreatePunctuation(SyntaxKind.OpenParenToken));
        DisplayNode(text, node.expression);
        text.Write(CreateSpace());
        text.Write(CreatePunctuation(SyntaxKind.MinusGreaterThanToken));
        text.Write(CreateSpace());
        SymbolDisplay.AppendToDisplayText(text, node.valueLocal);
        text.Write(CreatePunctuation(SyntaxKind.CloseParenToken));
        text.Write(CreateSpace());
        text.Write(CreatePunctuation(SyntaxKind.OpenBraceToken));
        text.WriteLine();
        DisplayNestedStatement(text, node.consequence);
        text.Write(CreatePunctuation(SyntaxKind.CloseBraceToken));

        if (node.alternative is not null) {
            text.Write(CreateSpace());
            text.Write(CreateKeyword(SyntaxKind.ElseKeyword));
            text.Write(CreateSpace());
            text.Write(CreatePunctuation(SyntaxKind.OpenBraceToken));
            text.WriteLine();
            DisplayNestedStatement(text, node.alternative);
            text.Write(CreatePunctuation(SyntaxKind.CloseBraceToken));
        }

        text.WriteLine();
    }

    private static void DisplayLocalDeclarationStatement(DisplayText text, BoundLocalDeclarationStatement node) {
        DisplayNode(text, node.declaration);
    }

    private static void DisplayDataContainerDeclaration(DisplayText text, BoundDataContainerDeclaration node) {
        var dataContainer = node.dataContainer;

        SymbolDisplay.AppendToDisplayText(text, dataContainer, SymbolDisplayFormat.BoundDisplayFormat);

        if (node.initializer is not null) {
            text.Write(CreateSpace());
            text.Write(CreatePunctuation(SyntaxKind.EqualsToken));
            text.Write(CreateSpace());

            if (dataContainer.isRef) {
                text.Write(CreateKeyword(SyntaxKind.RefKeyword));
                text.Write(CreateSpace());
            }

            DisplayNode(text, node.initializer);
        }

        text.WriteLine();
    }

    private static void DisplayExpressionStatement(DisplayText text, BoundExpressionStatement node) {
        DisplayNode(text, node.expression);
        text.WriteLine();
    }

    private static void DisplayDeferStatement(DisplayText text, BoundDeferStatement node) {
        text.Write(CreateKeyword(SyntaxKind.DeferKeyword));
        text.Write(CreateSpace());
        DisplayNode(text, node.statement);
    }

    private static void DisplayScopedStatement(DisplayText text, BoundScopedStatement node) {
        text.Write(CreateKeyword(SyntaxKind.ScopedKeyword));
        text.Write(CreateSpace());
        text.Write(CreatePunctuation(SyntaxKind.OpenParenToken));
        DisplayNode(text, node.declaration);
        text.Write(CreatePunctuation(SyntaxKind.CloseParenToken));
        text.Write(CreateSpace());
        DisplayNode(text, node.body);
    }

    private static void DisplayFieldAccessExpression(
        DisplayText text,
        BoundFieldAccessExpression node,
        bool conditional = false) {
        if (node.receiver is not null)
            DisplayNode(text, node.receiver);
        else
            SymbolDisplay.AppendToDisplayText(text, node.field.containingType, SymbolDisplayFormat.QualifiedNameFormat);

        text.Write(CreatePunctuation(conditional ? SyntaxKind.QuestionPeriodToken : SyntaxKind.PeriodToken));
        text.Write(CreateIdentifier(node.field.name));
    }

    private static void DisplayPropertyAccessExpression(
        DisplayText text,
        BoundPropertyAccessExpression node,
        bool conditional = false) {
        if (node.receiver is not null) {
            DisplayNode(text, node.receiver);
        } else {
            SymbolDisplay.AppendToDisplayText(
                text,
                node.property.containingType,
                SymbolDisplayFormat.QualifiedNameFormat
            );
        }

        text.Write(CreatePunctuation(conditional ? SyntaxKind.QuestionPeriodToken : SyntaxKind.PeriodToken));
        text.Write(CreateIdentifier(node.property.name));
    }

    private static void DisplayArrayAccessExpression(
        DisplayText text,
        BoundArrayAccessExpression node,
        bool conditional = false) {
        DisplayNode(text, node.receiver);
        text.Write(CreatePunctuation(conditional ? SyntaxKind.QuestionOpenBracketToken : SyntaxKind.OpenBracketToken));
        DisplayNode(text, node.index);
        text.Write(CreatePunctuation(SyntaxKind.CloseBracketToken));
    }

    private static void DisplayIndexerAccessExpression(
        DisplayText text,
        BoundIndexerAccessExpression node,
        bool conditional = false) {
        DisplayNode(text, node.receiver);
        text.Write(CreatePunctuation(conditional ? SyntaxKind.QuestionOpenBracketToken : SyntaxKind.OpenBracketToken));
        DisplayNode(text, node.index);
        text.Write(CreatePunctuation(SyntaxKind.CloseBracketToken));
    }

    private static void DisplayPointerIndexAccessExpression(DisplayText text, BoundPointerIndexAccessExpression node) {
        DisplayNode(text, node.receiver);
        text.Write(CreatePunctuation(SyntaxKind.OpenBracketToken));
        DisplayNode(text, node.index);
        text.Write(CreatePunctuation(SyntaxKind.CloseBracketToken));
    }

    private static void DisplayConditionalAccessExpression(DisplayText text, BoundConditionalAccessExpression node) {
        var accessExpression = node.accessExpression;

        switch (accessExpression) {
            case BoundArrayAccessExpression a:
                DisplayArrayAccessExpression(text, a, true);
                break;
            case BoundFieldAccessExpression f:
                DisplayFieldAccessExpression(text, f, true);
                break;
            case BoundCallExpression c:
                DisplayCallExpression(text, c, true);
                break;
            case BoundIndexerAccessExpression i:
                DisplayIndexerAccessExpression(text, i, true);
                break;
            case BoundArrayLength l:
                DisplayArrayLength(text, l, true);
                break;
            case BoundPropertyAccessExpression p:
                DisplayPropertyAccessExpression(text, p, true);
                break;
            default:
                throw ExceptionUtilities.UnexpectedValue(accessExpression.kind);
        }
    }

    private static void DisplayObjectCreationExpression(DisplayText text, BoundObjectCreationExpression node) {
        text.Write(CreateKeyword(SyntaxKind.NewKeyword));
        text.Write(CreateSpace());
        SymbolDisplay.DisplayType(text, node.type, SymbolDisplayFormat.ObjectCreationFormat);
        DisplayArguments(text, node.arguments);
    }

    private static void DisplayArrayCreationExpression(DisplayText text, BoundArrayCreationExpression node) {
        text.Write(CreateKeyword(SyntaxKind.NewKeyword));
        text.Write(CreateSpace());
        SymbolDisplay.DisplayType(text, node.type, SymbolDisplayFormat.BoundDisplayFormat);

        if (node.initializer is not null) {
            text.Write(CreateSpace());
            DisplayNode(text, node.initializer);
        }
    }

    private static void DisplayThisExpression(DisplayText text) {
        text.Write(CreateKeyword(SyntaxKind.ThisKeyword));
    }

    private static void DisplayBaseExpression(DisplayText text) {
        text.Write(CreateKeyword(SyntaxKind.BaseKeyword));
    }

    private static void DisplayThrowExpression(DisplayText text, BoundThrowExpression node) {
        text.Write(CreateKeyword(SyntaxKind.ThrowKeyword));
        text.Write(CreateSpace());
        DisplayNode(text, node.expression);
    }

    private static void DisplayConditionalOperator(DisplayText text, BoundConditionalOperator node) {
        text.Write(CreatePunctuation(SyntaxKind.OpenParenToken));
        DisplayNode(text, node.condition);

        text.Write(CreateSpace());
        text.Write(CreatePunctuation(SyntaxKind.QuestionToken));
        text.Write(CreateSpace());

        if (node.isRef) {
            text.Write(CreateKeyword(SyntaxKind.RefKeyword));
            text.Write(CreateSpace());
        }

        DisplayNode(text, node.trueExpression);

        text.Write(CreateSpace());
        text.Write(CreatePunctuation(SyntaxKind.ColonToken));
        text.Write(CreateSpace());

        if (node.isRef) {
            text.Write(CreateKeyword(SyntaxKind.RefKeyword));
            text.Write(CreateSpace());
        }

        DisplayNode(text, node.falseExpression);
        text.Write(CreatePunctuation(SyntaxKind.CloseParenToken));
    }

    private static void DisplayAddressOfOperator(DisplayText text, BoundAddressOfOperator node) {
        text.Write(CreatePunctuation(SyntaxKind.AmpersandToken));
        DisplayNode(text, node.operand);
    }

    private static void DisplayFunctionPointerLoad(DisplayText text, BoundFunctionPointerLoad node) {
        text.Write(CreatePunctuation(SyntaxKind.AmpersandToken));
        SymbolDisplay.AppendToDisplayText(text, node.targetMethod, SymbolDisplayFormat.QualifiedNameFormat);
    }

    private static void DisplayFunctionLoad(DisplayText text, BoundFunctionLoad node) {
        text.Write(CreateIdentifier("Func"));
        text.Write(CreatePunctuation(SyntaxKind.OpenParenToken));
        text.Write(CreatePunctuation(SyntaxKind.AmpersandToken));

        if (node.receiver is not null) {
            DisplayNode(text, node.receiver);
            text.Write(CreatePunctuation(SyntaxKind.PercentToken));
        }

        SymbolDisplay.AppendToDisplayText(text, node.targetMethod, SymbolDisplayFormat.QualifiedNameFormat);
        text.Write(CreatePunctuation(SyntaxKind.CloseParenToken));
    }

    private static void DisplayFunctionPointerCallExpression(
        DisplayText text,
        BoundFunctionPointerCallExpression node) {
        DisplayNode(text, node.invokedExpression);
        DisplayArguments(text, node.arguments);
    }

    private static void DisplayCompileTimeExpression(DisplayText text, BoundCompileTimeExpression node) {
        text.Write(CreatePunctuation(SyntaxKind.DollarToken));
        DisplayNode(text, node.expression);
    }

    private static void DisplaySizeOfOperator(DisplayText text, BoundSizeOfOperator node) {
        text.Write(CreateKeyword(SyntaxKind.SizeOfKeyword));
        text.Write(CreatePunctuation(SyntaxKind.OpenParenToken));
        SymbolDisplay.AppendToDisplayText(text, node.sourceType.type, SymbolDisplayFormat.ObjectCreationFormat);
        text.Write(CreatePunctuation(SyntaxKind.CloseParenToken));
    }

    private static void DisplayUnconvertedImplicitEnumFieldExpression(
        DisplayText text,
        BoundUnconvertedImplicitEnumFieldExpression node) {
        text.Write(CreatePunctuation(SyntaxKind.PeriodToken));
        text.Write(CreateIdentifier(node.name));
    }

    private static void DisplayUnconvertedBinaryOperator(
        DisplayText text,
        BoundUnconvertedBinaryOperator node) {
        var opKind = node.operatorKind == BinaryOperatorKind.Error
            ? SyntaxKind.QuestionToken
            : node.operatorKind.ToSyntaxKind();

        DisplayBinaryAdjacentExpression(text, node.left, node.right, opKind, isKeywordOp: false);
    }

    private static void DisplayStackAllocExpression(DisplayText text, BoundStackAllocExpressionBase node) {
        text.Write(CreateKeyword(SyntaxKind.StackAllocKeyword));
        text.Write(CreateSpace());
        SymbolDisplay.AppendToDisplayText(text, node.elementType, SymbolDisplayFormat.ObjectCreationFormat);
        text.Write(CreatePunctuation(SyntaxKind.OpenBracketToken));
        DisplayNode(text, node.count);
        text.Write(CreatePunctuation(SyntaxKind.CloseBracketToken));
    }

    private static void DisplayCascadeListExpression(DisplayText text, BoundCascadeListExpression node) {
        DisplayNode(text, node.receiver);

        for (var i = 0; i < node.cascades.Length; i++) {
            var cascade = node.cascades[i];
            var isConditional = node.conditionals[i];
            var opKind = isConditional ? SyntaxKind.QuestionPeriodPeriodToken : SyntaxKind.PeriodPeriodToken;
            text.Write(CreatePunctuation(opKind));
            DisplayNode(text, cascade);
        }
    }

    private static void DisplayPointerIndirectionOperator(DisplayText text, BoundPointerIndirectionOperator node) {
        text.Write(CreatePunctuation(SyntaxKind.AsteriskToken));
        DisplayNode(text, node.operand);
    }

    private static void DisplayClampOperator(DisplayText text, BoundClampOperator node) {
        DisplayNode(text, node.left);
        text.Write(CreatePunctuation(" >< ["));
        DisplayNode(text, node.lower);
        text.Write(CreatePunctuation(", "));
        DisplayNode(text, node.upper);
        text.Write(CreatePunctuation("]"));
    }

    private static void DisplayTypeOfExpression(DisplayText text, BoundTypeOfExpression node) {
        text.Write(CreateKeyword(SyntaxKind.TypeOfKeyword));
        text.Write(CreatePunctuation(SyntaxKind.OpenParenToken));
        SymbolDisplay.DisplayType(text, node.sourceType.type, SymbolDisplayFormat.BoundDisplayFormat);
        text.Write(CreatePunctuation(SyntaxKind.CloseParenToken));
    }

    private static void DisplayReferenceExpression(DisplayText text, BoundReferenceExpression node) {
        text.Write(CreateKeyword(SyntaxKind.RefKeyword));
        text.Write(CreateSpace());
        DisplayNode(text, node.expression);
    }

    private static void DisplayCastExpression(DisplayText text, BoundCastExpression node) {
        text.Write(CreatePunctuation(SyntaxKind.OpenParenToken));
        text.Write(CreatePunctuation(SyntaxKind.OpenParenToken));
        SymbolDisplay.DisplayType(text, node.type, SymbolDisplayFormat.ObjectCreationFormat);
        text.Write(CreatePunctuation(SyntaxKind.CloseParenToken));
        DisplayNode(text, node.operand);
        text.Write(CreatePunctuation(SyntaxKind.CloseParenToken));
    }

    private static void DisplayBitCastExpression(DisplayText text, BoundBitCastExpression node) {
        text.Write(CreatePunctuation(SyntaxKind.OpenParenToken));
        SymbolDisplay.DisplayType(text, node.type, SymbolDisplayFormat.ObjectCreationFormat);
        text.Write(CreatePunctuation(SyntaxKind.AmpersandToken));
        text.Write(CreatePunctuation(SyntaxKind.CloseParenToken));
        DisplayNode(text, node.operand);
    }

    private static void DisplayCallExpression(DisplayText text, BoundCallExpression node, bool conditional = false) {
        if (node.receiver is not null) {
            DisplayNode(text, node.receiver);
            text.Write(CreatePunctuation(conditional ? SyntaxKind.QuestionPeriodToken : SyntaxKind.PeriodToken));
            text.Write(CreateIdentifier(node.method.name));
        } else {
            // Static methods drop their receiver (it's functionally not used)
            // but we want to add it back here for clarity
            SymbolDisplay.AppendToDisplayText(text, node.method, SymbolDisplayFormat.QualifiedNameFormat);
        }

        DisplayArguments(text, node.arguments);
    }

    private static void DisplayArguments(DisplayText text, ImmutableArray<BoundExpression> arguments) {
        text.Write(CreatePunctuation(SyntaxKind.OpenParenToken));

        var isFirst = true;
        foreach (var argument in arguments) {
            if (isFirst) {
                isFirst = false;
            } else {
                text.Write(CreatePunctuation(SyntaxKind.CommaToken));
                text.Write(CreateSpace());
            }

            DisplayNode(text, argument);
        }

        text.Write(CreatePunctuation(SyntaxKind.CloseParenToken));
    }

    private static void DisplayUnconvertedInitializerList(DisplayText text, BoundUnconvertedInitializerList node) {
        DisplayListCore(text, node.items);
    }

    private static void DisplayUnconvertedNullptrExpression(DisplayText text, BoundUnconvertedNullptrExpression _) {
        text.Write(CreateKeyword(SyntaxKind.NullptrKeyword));
    }

    private static void DisplayUnconvertedObjectCreationExpression(
        DisplayText text,
        BoundUnconvertedObjectCreationExpression node) {
        text.Write(CreateKeyword(SyntaxKind.NewKeyword));
        text.Write(CreateSpace());
        DisplayArguments(text, node.arguments);
    }

    private static void DisplayInitializerList(DisplayText text, BoundInitializerList node) {
        DisplayListCore(text, node.items);
    }

    private static void DisplayListCore(DisplayText text, ImmutableArray<BoundExpression> items) {
        text.Write(CreatePunctuation(SyntaxKind.OpenBraceToken));

        var isFirst = true;

        foreach (var item in items) {
            if (isFirst) {
                isFirst = false;
            } else {
                text.Write(CreatePunctuation(SyntaxKind.CommaToken));
                text.Write(CreateSpace());
            }

            DisplayNode(text, item);
        }

        text.Write(CreatePunctuation(SyntaxKind.CloseBraceToken));
    }

    private static void DisplayInitializerDictionary(DisplayText text, BoundInitializerDictionary node) {
        text.Write(CreatePunctuation(SyntaxKind.OpenBraceToken));

        var isFirst = true;

        foreach (var item in node.items) {
            if (isFirst) {
                isFirst = false;
            } else {
                text.Write(CreatePunctuation(SyntaxKind.CommaToken));
                text.Write(CreateSpace());
            }

            DisplayNode(text, item.Item1);
            text.Write(CreatePunctuation(SyntaxKind.ColonToken));
            text.Write(CreateSpace());
            DisplayNode(text, item.Item2);
        }

        text.Write(CreatePunctuation(SyntaxKind.CloseBraceToken));
    }

    private static void DisplayErrorExpression(DisplayText text, BoundErrorExpression node) {
        text.Write(CreatePunctuation(SyntaxKind.OpenBracketToken));
        text.Write(CreateKeyword(SyntaxKind.QuestionToken));
        text.Write(CreateSpace());
        SymbolDisplay.DisplayType(text, node.type, SymbolDisplayFormat.Everything);
        text.Write(CreatePunctuation(SyntaxKind.CloseBracketToken));
    }

    private static void DisplayAssignmentOperator(DisplayText text, BoundAssignmentOperator node) {
        DisplayNode(text, node.left);
        text.Write(CreateSpace());
        text.Write(CreatePunctuation(SyntaxKind.EqualsToken));
        text.Write(CreateSpace());

        if (node.isRef) {
            text.Write(CreateKeyword(SyntaxKind.RefKeyword));
            text.Write(CreateSpace());
        }

        DisplayNode(text, node.right);
    }

    private static void DisplayBinaryAdjacentExpression(
        DisplayText text,
        BoundExpression left,
        BoundExpression right,
        SyntaxKind op,
        bool isKeywordOp) {
        text.Write(CreatePunctuation(SyntaxKind.OpenParenToken));
        DisplayNode(text, left);
        text.Write(CreateSpace());
        text.Write(isKeywordOp ? CreateKeyword(op) : CreatePunctuation(op));
        text.Write(CreateSpace());
        DisplayNode(text, right);
        text.Write(CreatePunctuation(SyntaxKind.CloseParenToken));
    }

    private static void DisplayBinaryOperator(DisplayText text, BoundBinaryOperator node) {
        var opKind = node.operatorKind == BinaryOperatorKind.Error
            ? SyntaxKind.QuestionToken
            : node.operatorKind.ToSyntaxKind();

        DisplayBinaryAdjacentExpression(text, node.left, node.right, opKind, false);
    }

    private static void DisplayCompoundAssignmentOperator(DisplayText text, BoundCompoundAssignmentOperator node) {
        var opKind = node.op.kind == BinaryOperatorKind.Error
            ? SyntaxKind.QuestionToken
            : SyntaxFacts.GetAssignmentOperatorOfBinaryOperator(node.op.kind.ToSyntaxKind());

        DisplayBinaryAdjacentExpression(text, node.left, node.right, opKind, false);
    }

    private static void DisplayIsOperator(DisplayText text, BoundIsOperator node) {
        var op = node.isNot ? SyntaxKind.IsntKeyword : SyntaxKind.IsKeyword;
        DisplayBinaryAdjacentExpression(text, node.left, node.right, op, true);
    }

    private static void DisplayIsPatternExpression(DisplayText text, BoundIsPatternExpression node) {
        text.Write(CreatePunctuation(SyntaxKind.OpenParenToken));
        DisplayNode(text, node.expression);
        text.Write(CreateSpace());
        text.Write(CreateKeyword(SyntaxKind.IsKeyword));
        text.Write(CreateSpace());
        SymbolDisplay.AppendToDisplayText(text, node.local);
        text.Write(CreatePunctuation(SyntaxKind.CloseParenToken));
    }

    private static void DisplayWithExpression(DisplayText text, BoundWithExpression node) {
        text.Write(CreateKeyword(SyntaxKind.WithKeyword));
        text.Write(CreateSpace());
        text.Write(CreatePunctuation(SyntaxKind.OpenParenToken));
        DisplayArguments(text, node.assignments);
        text.Write(CreatePunctuation(SyntaxKind.CloseParenToken));
        text.Write(CreateSpace());
        DisplayNode(text, node.body);
    }

    private static void DisplayWithStatement(DisplayText text, BoundWithStatement node) {
        text.Write(CreateKeyword(SyntaxKind.WithKeyword));
        text.Write(CreateSpace());
        text.Write(CreatePunctuation(SyntaxKind.OpenParenToken));
        DisplayArguments(text, node.assignments);
        text.Write(CreatePunctuation(SyntaxKind.CloseParenToken));
        text.Write(CreateSpace());

        if (node.wrapWithTry) {
            text.Write(CreateKeyword(SyntaxKind.TryKeyword));
            text.Write(CreateSpace());
        }

        DisplayNode(text, node.body);
    }

    private static void DisplayAsOperator(DisplayText text, BoundAsOperator node) {
        DisplayBinaryAdjacentExpression(text, node.left, node.right, SyntaxKind.AsKeyword, true);
    }

    private static void DisplayNullCoalescingOperator(DisplayText text, BoundNullCoalescingOperator node) {
        DisplayBinaryAdjacentExpression(
            text,
            node.left,
            node.right,
            node.isPropagation ? SyntaxKind.QuestionExclamationToken : SyntaxKind.QuestionQuestionToken,
            false
        );
    }

    private static void DisplayNullCoalescingAssignmentOperator(
        DisplayText text,
        BoundNullCoalescingAssignmentOperator node) {
        DisplayBinaryAdjacentExpression(
            text,
            node.left,
            node.right,
            node.isPropagation ? SyntaxKind.QuestionExclamationEqualsToken : SyntaxKind.QuestionQuestionEqualsToken,
            false
        );
    }

    private static void DisplayDataContainerExpression(DisplayText text, BoundDataContainerExpression node) {
        text.Write(CreateIdentifier(node.dataContainer.name));
    }

    private static void DisplayStackSlotExpression(DisplayText text, BoundStackSlotExpression node) {
        text.Write(CreateIdentifier(node.symbol.name));
    }

    private static void DisplayFieldSlotExpression(DisplayText text, BoundFieldSlotExpression node) {
        if (node.receiver is not null)
            DisplayNode(text, node.receiver);
        else
            SymbolDisplay.AppendToDisplayText(text, node.field.containingType, SymbolDisplayFormat.QualifiedNameFormat);

        text.Write(CreatePunctuation(SyntaxKind.PeriodToken));
        text.Write(CreateIdentifier(node.field.name));
    }

    private static void DisplayParameterExpression(DisplayText text, BoundParameterExpression node) {
        text.Write(CreateIdentifier(node.parameter.name));
    }

    private static void DisplayUnaryOperator(DisplayText text, BoundUnaryOperator node) {
        text.Write(CreatePunctuation(node.operatorKind.ToSyntaxKind()));
        DisplayNode(text, node.operand);
    }

    private static void DisplayIncrementOperator(DisplayText text, BoundIncrementOperator node) {
        if (node.operatorKind.Operator() is UnaryOperatorKind.PrefixDecrement or UnaryOperatorKind.PrefixIncrement)
            text.Write(CreatePunctuation(node.operatorKind.ToSyntaxKind()));

        DisplayNode(text, node.operand);

        if (node.operatorKind.Operator() is UnaryOperatorKind.PostfixDecrement or UnaryOperatorKind.PostfixIncrement)
            text.Write(CreatePunctuation(node.operatorKind.ToSyntaxKind()));
    }

    private static void DisplayNullAssertOperator(DisplayText text, BoundNullAssertOperator node) {
        DisplayNode(text, node.operand);
        text.Write(CreatePunctuation(SyntaxKind.ExclamationToken));
    }

    private static void DisplayNullErasureOperator(DisplayText text, BoundNullErasureOperator node) {
        DisplayNode(text, node.operand);
        text.Write(CreatePunctuation(SyntaxKind.QuestionToken));
    }

    private static void DisplayFieldEqualsValue(DisplayText text, BoundFieldEqualsValue node) {
        DisplayEqualsValueCore(text, node.field, node.value);
    }

    private static void DisplayParameterEqualsValue(DisplayText text, BoundParameterEqualsValue node) {
        DisplayEqualsValueCore(text, node.parameter, node.value);
    }

    private static void DisplayTemplateParameterEqualsValue(DisplayText text, BoundTemplateParameterEqualsValue node) {
        DisplayEqualsValueCore(text, node.parameter, node.value);
    }

    private static void DisplayEqualsValueCore(DisplayText text, Symbol symbol, BoundExpression value) {
        SymbolDisplay.AppendToDisplayText(text, symbol, SymbolDisplayFormat.BoundDisplayFormat);
        text.Write(CreateSpace());
        text.Write(CreatePunctuation(SyntaxKind.EqualsToken));
        text.Write(CreateSpace());
        DisplayNode(text, value);
        text.WriteLine();
    }
}
