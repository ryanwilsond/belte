using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Linq;
using Buckle.CodeAnalysis.Binding;
using Buckle.CodeAnalysis.Symbols;
using Buckle.Libraries;
using Buckle.Utilities;
using Microsoft.CodeAnalysis.PooledObjects;
using static Buckle.CodeAnalysis.Binding.BoundFactory;

namespace Buckle.CodeAnalysis.Lowering;

internal partial class SharedFlowLowerer : BoundTreeRewriterWithStackGuard {
    // TODO Tune
    private const int MaxUnroll = 64;

    private readonly List<string> _localNames = [];
    // TODO Consider using ArrayBuilder instead of List (in BoundTreeExpander as well)
    private readonly Stack<List<DataContainerSymbol>> _synthesizedLocals = [];

    private int _tempCount = 0;
    private int _labelCount;

    private protected readonly Compilation _compilation;

    private protected SharedFlowLowerer(
        Compilation compilation,
        MethodSymbol method,
        BoundBlockStatement body) {
        _compilation = compilation;
        _container = method;
        _localNames.AddRange(body.locals.Select(l => l.name));
    }

    private protected MethodSymbol _container { get; set; }

    internal static BoundBlockStatement Lower(
        Compilation compilation,
        MethodSymbol method,
        BoundBlockStatement statement) {
        var lowerer = new SharedFlowLowerer(compilation, method, statement);
        return (BoundBlockStatement)lowerer.Visit(statement);
    }

    internal override BoundNode VisitBlockStatement(BoundBlockStatement node) {
        _synthesizedLocals.Push([]);
        var statements = VisitList(node.statements);
        var frameLocals = _synthesizedLocals.Pop();
        frameLocals.AddRange(node.locals);
        return node.Update(statements, frameLocals.ToImmutableArray(), node.localFunctions);
    }

    internal override BoundNode VisitForEachStatement(BoundForEachStatement node) {
        /*

        for (<value>, <index> in <collection>)
            <body>

        */

        // TODO Theres a lot of code duplicate here but I think its more readable this way that it was before
        // There is still room to cut out duplicate code especially for the final node creation step

        switch (node.forEachLoopKind) {
            case ForEachLoopKind.Array:
            case ForEachLoopKind.String:
                return VisitArrayOrStringForEach(node);
            case ForEachLoopKind.Enumerator:
                return VisitEnumeratorForEach(node);
            case ForEachLoopKind.Length:
                return VisitLengthForEach(node);
            case ForEachLoopKind.Iter:
                return VisitIterForEach(node);
            case ForEachLoopKind.IEnumerable:
                return VisitIEnumerableForEach(node);
            case ForEachLoopKind.Range:
                return VisitRangeForEach(node);
            default:
                throw ExceptionUtilities.UnexpectedValue(node.kind);
        }
    }

    private BoundNode VisitArrayOrStringForEach(BoundForEachStatement node) {
        /*

        {
            var temp = <collection>
            var length = temp.Length
            <index> = 0;

            for (; <index> < length; <index>++) {
                <value> = temp[<index>]
                <body>
            }
        }

        */
        Debug.Assert(node.forEachLoopKind is ForEachLoopKind.Array or ForEachLoopKind.String);
        Debug.Assert(node.enumeratorInfo is null);

        var syntax = node.syntax;
        var forEachLoopKind = node.forEachLoopKind;
        var type = node.expression.StrippedType();

        var isArray = forEachLoopKind == ForEachLoopKind.Array;

        var index = node.indexLocal ?? GenerateTempLocal(_compilation.GetSpecialType(SpecialType.Int));
        var temp = GenerateTempLocal(type);
        var lengthOrIter = GenerateTempLocal(_compilation.GetSpecialType(SpecialType.Int));

        BoundExpression lengthOrIterInit = isArray
            ? new BoundArrayLength(syntax, Local(syntax, temp), _compilation.GetSpecialType(SpecialType.Int))
            : Call(syntax,
                _compilation.standardLibrary.GetWellKnownMember(STLWellKnownMembers.String_Length),
                Local(syntax, temp));

        BoundExpression condition = Binary(syntax,
            Local(syntax, index),
            BinaryOperatorKind.Int64LessThan,
            Local(syntax, lengthOrIter),
            _compilation.GetSpecialType(SpecialType.Bool)
        );

        BoundExpression indexer = isArray
            ? new BoundArrayAccessExpression(syntax,
                Local(syntax, temp),
                Local(syntax, index),
                null,
                node.valueLocal.type)
            : new BoundIndexerAccessExpression(syntax,
                Local(syntax, temp),
                Local(syntax, index),
                null,
                null,
                node.valueLocal.type);

        var stepSyntax = node.expression.syntax;

        return Visit(Block(syntax, node.locals, [
            new BoundLocalDeclarationStatement(syntax, new BoundDataContainerDeclaration(syntax,
                temp,
                node.expression.Type().IsNullableType()
                    ? new BoundNullAssertOperator(syntax, node.expression, true, null, temp.type)
                    : node.expression
            )),
            new BoundLocalDeclarationStatement(syntax, new BoundDataContainerDeclaration(syntax,
                lengthOrIter,
                lengthOrIterInit
            )),
            new BoundLocalDeclarationStatement(syntax, new BoundDataContainerDeclaration(syntax,
                index,
                Literal(_compilation, syntax, 0L, index.type)
            )),
            new BoundForStatement(syntax,
                [],
                new BoundNopStatement(syntax),
                [],
                condition,
                new BoundExpressionStatement(stepSyntax, Increment(_compilation, stepSyntax, Local(stepSyntax, index))),
                node.unroll,
                Block(syntax,
                    new BoundLocalDeclarationStatement(syntax, new BoundDataContainerDeclaration(syntax,
                        node.valueLocal,
                        indexer
                    )),
                    node.body
                ),
                node.breakLabel,
                node.continueLabel
            )
        ]));
    }

    private BoundNode VisitEnumeratorForEach(BoundForEachStatement node) {
        /*

        {
            var temp = <collection>
            temp.Reset();
            <index> = 0;

            for (; temp.MoveNext(); <index>++) {
                <value> = temp.Current()
                <body>
            }
        }

        */
        Debug.Assert(node.forEachLoopKind == ForEachLoopKind.Enumerator);
        Debug.Assert(node.enumeratorInfo is not null);
        Debug.Assert(node.enumeratorInfo.moveNextMethod is not null);
        Debug.Assert(node.enumeratorInfo.getCurrentMethod is not null);
        Debug.Assert(node.enumeratorInfo.disposeMethod is not null);

        var syntax = node.syntax;
        var type = node.expression.StrippedType();

        var index = node.indexLocal ?? GenerateTempLocal(_compilation.GetSpecialType(SpecialType.Int));
        var temp = GenerateTempLocal(type);
        var lengthOrIter = temp;

        BoundExpression condition = InstanceCall(syntax,
            Local(syntax, lengthOrIter),
            node.enumeratorInfo.moveNextMethod
        );

        BoundExpression indexer = InstanceCall(syntax,
            Local(syntax, lengthOrIter),
            node.enumeratorInfo.getCurrentMethod
        );

        var stepSyntax = node.expression.syntax;

        return Visit(Block(syntax, node.locals, [
            new BoundLocalDeclarationStatement(syntax, new BoundDataContainerDeclaration(syntax,
                temp,
                node.expression.Type().IsNullableType()
                    ? new BoundNullAssertOperator(syntax, node.expression, true, null, temp.type)
                    : node.expression
            )),
            new BoundExpressionStatement(syntax, InstanceCall(syntax,
                Local(syntax, temp),
                node.enumeratorInfo.disposeMethod
            )),
            new BoundLocalDeclarationStatement(syntax, new BoundDataContainerDeclaration(syntax,
                index,
                Literal(_compilation, syntax, 0L, index.type)
            )),
            new BoundForStatement(syntax,
                [],
                new BoundNopStatement(syntax),
                [],
                condition,
                new BoundExpressionStatement(stepSyntax, Increment(_compilation, stepSyntax, Local(stepSyntax, index))),
                node.unroll,
                Block(syntax,
                    new BoundLocalDeclarationStatement(syntax, new BoundDataContainerDeclaration(syntax,
                        node.valueLocal,
                        indexer
                    )),
                    node.body
                ),
                node.breakLabel,
                node.continueLabel
            )
        ]));
    }

    private BoundNode VisitLengthForEach(BoundForEachStatement node) {
        /*

        {
            var temp = <collection>
            var length = temp.op_Length()
            <index> = 0;

            for (; <index> < length; <index>++) {
                <value> = temp.op_Index(<index>)
                <body>
            }
        }

        */
        Debug.Assert(node.forEachLoopKind == ForEachLoopKind.Length);
        Debug.Assert(node.enumeratorInfo is not null);
        Debug.Assert(node.enumeratorInfo.lengthOp is not null);
        Debug.Assert(node.enumeratorInfo.indexOp is not null);

        var syntax = node.syntax;
        var type = node.expression.StrippedType();

        var index = node.indexLocal ?? GenerateTempLocal(_compilation.GetSpecialType(SpecialType.Int));
        var temp = GenerateTempLocal(type);
        var lengthOrIter = GenerateTempLocal(_compilation.GetSpecialType(SpecialType.Int));

        BoundExpression lengthOrIterInit = Call(syntax, node.enumeratorInfo.lengthOp, Local(syntax, temp));

        BoundExpression condition = Binary(syntax,
            Local(syntax, index),
            BinaryOperatorKind.Int64LessThan,
            Local(syntax, lengthOrIter),
            _compilation.GetSpecialType(SpecialType.Bool));

        BoundExpression indexer = Call(syntax,
            node.enumeratorInfo.indexOp,
            Local(syntax, temp),
            !node.enumeratorInfo.indexOpNeedsCast
                ? Local(syntax, index)
                : CreateCast(syntax, _compilation,
                    _compilation.corLibrary.GetNullableType(SpecialType.Int),
                    Local(syntax, index)));

        var stepSyntax = node.expression.syntax;

        return Visit(Block(syntax, node.locals, [
            new BoundLocalDeclarationStatement(syntax, new BoundDataContainerDeclaration(syntax,
                temp,
                node.expression.Type().IsNullableType()
                    ? new BoundNullAssertOperator(syntax, node.expression, true, null, temp.type)
                    : node.expression
            )),
            new BoundLocalDeclarationStatement(syntax, new BoundDataContainerDeclaration(syntax,
                lengthOrIter,
                lengthOrIterInit
            )),
            new BoundLocalDeclarationStatement(syntax, new BoundDataContainerDeclaration(syntax,
                index,
                Literal(_compilation, syntax, 0L, index.type)
            )),
            new BoundForStatement(syntax,
                [],
                new BoundNopStatement(syntax),
                [],
                condition,
                new BoundExpressionStatement(stepSyntax, Increment(_compilation, stepSyntax, Local(stepSyntax, index))),
                node.unroll,
                Block(syntax,
                    new BoundLocalDeclarationStatement(syntax, new BoundDataContainerDeclaration(syntax,
                        node.valueLocal,
                        indexer
                    )),
                    node.body
                ),
                node.breakLabel,
                node.continueLabel
            )
        ]));
    }

    private BoundNode VisitIterForEach(BoundForEachStatement node) {
        /*

        {
            var temp = <collection>
            var iter = temp.op_Iter()
            <index> = 0;

            for (; iter.MoveNext(); <index>++) {
                <value> = iter.Current()
                <body>
            }
        }

        */
        Debug.Assert(node.forEachLoopKind == ForEachLoopKind.Iter);
        Debug.Assert(node.enumeratorInfo is not null);
        Debug.Assert(node.enumeratorInfo.iterOp is not null);

        var syntax = node.syntax;
        var type = node.expression.StrippedType();

        var index = node.indexLocal ?? GenerateTempLocal(_compilation.GetSpecialType(SpecialType.Int));
        var temp = GenerateTempLocal(type);
        var lengthOrIter = GenerateTempLocal(node.enumeratorInfo.iterOp.returnType);

        BoundExpression lengthOrIterInit = Call(syntax, node.enumeratorInfo.iterOp, Local(syntax, temp));

        BoundExpression condition = InstanceCall(syntax,
            Local(syntax, lengthOrIter),
            (MethodSymbol)lengthOrIter.type.GetMembers("MoveNext").Single());

        BoundExpression indexer = InstanceCall(syntax,
            Local(syntax, lengthOrIter),
            (MethodSymbol)lengthOrIter.type.GetMembers("Current").Single());

        var stepSyntax = node.expression.syntax;

        return Visit(Block(syntax, node.locals, [
            new BoundLocalDeclarationStatement(syntax, new BoundDataContainerDeclaration(syntax,
                temp,
                node.expression.Type().IsNullableType()
                    ? new BoundNullAssertOperator(syntax, node.expression, true, null, temp.type)
                    : node.expression
            )),
            new BoundLocalDeclarationStatement(syntax, new BoundDataContainerDeclaration(syntax,
                lengthOrIter,
                lengthOrIterInit
            )),
            new BoundLocalDeclarationStatement(syntax, new BoundDataContainerDeclaration(syntax,
                index,
                Literal(_compilation, syntax, 0L, index.type)
            )),
            new BoundForStatement(syntax,
                [],
                new BoundNopStatement(syntax),
                [],
                condition,
                new BoundExpressionStatement(stepSyntax, Increment(_compilation, stepSyntax, Local(stepSyntax, index))),
                node.unroll,
                Block(syntax,
                    new BoundLocalDeclarationStatement(syntax, new BoundDataContainerDeclaration(syntax,
                        node.valueLocal,
                        indexer
                    )),
                    node.body
                ),
                node.breakLabel,
                node.continueLabel
            )
        ]));
    }

    private BoundNode VisitIEnumerableForEach(BoundForEachStatement node) {
        /*

        {
            var temp = <collection>
            var iter = temp.GetEnumerator()
            <index> = 0;
            defer iter.Dispose();

            for (; iter.MoveNext(); <index>++) {
                <value> = iter.get_Current()
                <body>
            }
        }

        */
        Debug.Assert(node.forEachLoopKind == ForEachLoopKind.IEnumerable);
        Debug.Assert(node.enumeratorInfo is not null);
        Debug.Assert(node.enumeratorInfo.getEnumeratorMethod is not null);
        Debug.Assert(node.enumeratorInfo.moveNextMethod is not null);
        Debug.Assert(node.enumeratorInfo.getCurrentMethod is not null);

        var syntax = node.syntax;
        var enumeratorInfo = node.enumeratorInfo;
        var type = node.expression.StrippedType();

        var index = node.indexLocal ?? GenerateTempLocal(_compilation.GetSpecialType(SpecialType.Int));
        var temp = GenerateTempLocal(type);
        var iter = GenerateTempLocal(enumeratorInfo.getEnumeratorMethod.returnType);

        var iterInit = InstanceCall(syntax, Local(syntax, temp), enumeratorInfo.getEnumeratorMethod);

        var condition = InstanceCall(syntax, Local(syntax, iter), enumeratorInfo.moveNextMethod);
        var indexer = InstanceCall(syntax, Local(syntax, iter), enumeratorInfo.getCurrentMethod);

        BoundStatement deferDispose = enumeratorInfo.disposeMethod is null
            ? new BoundNopStatement(syntax)
            : new BoundDeferStatement(
                syntax,
                Statement(syntax, InstanceCall(syntax, Local(syntax, iter), enumeratorInfo.disposeMethod))
              );

        var stepSyntax = node.expression.syntax;

        return Visit(Block(syntax, node.locals, [
            LocalDeclaration(syntax, temp, node.expression.Type().IsNullableType()
                    ? new BoundNullAssertOperator(syntax, node.expression, true, null, temp.type)
                    : node.expression),
            LocalDeclaration(syntax, iter, iterInit),
            LocalDeclaration(syntax, index, Literal(_compilation, syntax, 0L, index.type)),
            deferDispose,
            new BoundForStatement(syntax,
                [],
                new BoundNopStatement(syntax),
                [],
                condition,
                new BoundExpressionStatement(stepSyntax, Increment(_compilation, stepSyntax, Local(stepSyntax, index))),
                node.unroll,
                Block(syntax,
                    new BoundLocalDeclarationStatement(syntax, new BoundDataContainerDeclaration(syntax,
                        node.valueLocal,
                        indexer
                    )),
                    node.body
                ),
                node.breakLabel,
                node.continueLabel
            )
        ]));
    }

    private BoundNode VisitRangeForEach(BoundForEachStatement node) {
        /*

        {
            for (int i = start; i < end; i++) {
                <value> = i
                <body>
            }
        }

        */
        Debug.Assert(node.forEachLoopKind == ForEachLoopKind.Range);
        Debug.Assert(node.enumeratorInfo is not null);
        Debug.Assert(node.enumeratorInfo.start is not null);
        Debug.Assert(node.enumeratorInfo.end is not null);

        var stepType = node.valueLocal.type.specialType;
        var isUnsigned = stepType.IsUnsigned();

        var shouldUnroll = node.unroll && IsInUnrollRange(node.enumeratorInfo, stepType, isUnsigned);

        if (shouldUnroll)
            return UnrollForEach(node, stepType, isUnsigned);

        var syntax = node.syntax;

        var i = GenerateTempLocal(node.enumeratorInfo.start.type);

        var condition = Binary(
            syntax,
            Local(syntax, i),
            GetOperatorKind(node.enumeratorInfo.inclusiveEnd, stepType),
            node.enumeratorInfo.end,
            _compilation.GetSpecialType(SpecialType.Bool)
        );

        // Specifically using the syntax of the range expression for the Increment for better unreachable code diagnostic positioning
        var stepSyntax = node.expression.syntax;

        return Visit(Block(syntax, node.locals, [
            new BoundForStatement(syntax,
                [i],
                LocalDeclaration(syntax, i, node.enumeratorInfo.start),
                [],
                condition,
                new BoundExpressionStatement(stepSyntax, Increment(_compilation, stepSyntax, Local(stepSyntax, i))),
                node.unroll,
                Block(syntax,
                    new BoundLocalDeclarationStatement(syntax, new BoundDataContainerDeclaration(syntax,
                        node.valueLocal,
                        Local(syntax, i)
                    )),
                    node.body
                ),
                node.breakLabel,
                node.continueLabel
            )
        ]));

        static bool IsInUnrollRange(ForEachEnumeratorInfo info, SpecialType stepType, bool isUnsigned) {
            var startValue = info.start.constantValue.value;
            var endValue = info.end.constantValue.value;

            if (isUnsigned) {
                var _ = LiteralUtilities.TrySpecialCastCore(startValue, stepType, SpecialType.UInt64, out var startULong);
                Debug.Assert(_);
                _ = LiteralUtilities.TrySpecialCastCore(endValue, stepType, SpecialType.UInt64, out var endULong);

                return (ulong)endULong - (ulong)startULong <= MaxUnroll;
            } else {
                var _ = LiteralUtilities.TrySpecialCastCore(startValue, stepType, SpecialType.Int64, out var startLong);
                Debug.Assert(_);
                _ = LiteralUtilities.TrySpecialCastCore(endValue, stepType, SpecialType.Int64, out var endLong);

                return (long)endLong - (long)startLong <= MaxUnroll;
            }
        }

        static BinaryOperatorKind GetOperatorKind(bool inclusiveEnd, SpecialType stepType) {
            var opKind = inclusiveEnd ? BinaryOperatorKind.LessThanOrEqual : BinaryOperatorKind.LessThan;
            var opType = stepType switch {
                SpecialType.Int or SpecialType.Int64 => BinaryOperatorKind.Int64,
                SpecialType.UInt64 => BinaryOperatorKind.UInt64,
                SpecialType.UInt32 => BinaryOperatorKind.UInt32,
                _ => BinaryOperatorKind.Int32
            };

            return opKind | opType;
        }
    }

    private BoundNode UnrollForEach(BoundForEachStatement node, SpecialType stepType, bool unsigned) {
        /*

        {
            {
                <value> = <start>
                <body>
            }
            {
                <value> = <start> + 1
                <body>
            }
            ...
        }

        */
        // TODO Could do some optimization here
        Debug.Assert(node.forEachLoopKind == ForEachLoopKind.Range);

        var syntax = node.syntax;
        var info = node.enumeratorInfo;

        ArrayBuilder<BoundStatement> statements;

        // TODO Is there a way to consolidate these instead of copy pasting?
        if (unsigned) {
            var _ = LiteralUtilities.TrySpecialCastCore(
                info.start.constantValue.value,
                stepType,
                SpecialType.UInt64,
                out var startO
            );

            Debug.Assert(_);
            var startULong = (ulong)startO;

            _ = LiteralUtilities.TrySpecialCastCore(
                info.end.constantValue.value,
                stepType,
                SpecialType.UInt64,
                out var endO
            );

            Debug.Assert(_);
            var endULong = (ulong)endO;

            if (info.inclusiveEnd)
                endULong++;

            statements = ArrayBuilder<BoundStatement>.GetInstance((int)(startULong - endULong));
            var valueType = node.valueLocal.type;

            for (var ind = startULong; ind < endULong; ind++) {
                _ = LiteralUtilities.TrySpecialCastCore(ind, SpecialType.UInt64, stepType, out var castedInd);
                Debug.Assert(_);

                statements.Add(Block(syntax, node.innerLocals, [
                    Statement(syntax, Assignment(syntax,
                        Local(syntax, node.valueLocal),
                        Literal(_compilation, syntax, castedInd, valueType),
                        false,
                        valueType
                    )),
                    node.body
                ]));
            }
        } else {
            var _ = LiteralUtilities.TrySpecialCastCore(
                info.start.constantValue.value,
                stepType,
                SpecialType.Int64,
                out var startO
            );

            Debug.Assert(_);
            var startLong = (long)startO;

            _ = LiteralUtilities.TrySpecialCastCore(
                info.end.constantValue.value,
                stepType,
                SpecialType.Int64,
                out var endO
            );

            Debug.Assert(_);
            var endLong = (long)endO;

            if (info.inclusiveEnd)
                endLong++;

            statements = ArrayBuilder<BoundStatement>.GetInstance((int)(startLong - endLong));
            var valueType = node.valueLocal.type;

            for (var ind = startLong; ind < endLong; ind++) {
                _ = LiteralUtilities.TrySpecialCastCore(ind, SpecialType.Int64, stepType, out var castedInd);
                Debug.Assert(_);

                statements.Add(Block(syntax, node.innerLocals, [
                    Statement(syntax, Assignment(syntax,
                        Local(syntax, node.valueLocal),
                        Literal(_compilation, syntax, castedInd, valueType),
                        false,
                        valueType
                    )),
                    node.body
                ]));
            }
        }

        return Visit(Block(syntax, node.locals, statements.ToArrayAndFree()));
    }

    internal override BoundNode VisitLocalFunctionStatement(BoundLocalFunctionStatement node) {
        var oldContainer = _container;
        _container = node.symbol;
        var newNode = base.VisitLocalFunctionStatement(node);
        _container = oldContainer;
        return newNode;
    }

    internal override BoundNode VisitLocalDeclarationStatement(BoundLocalDeclarationStatement node) {
        _localNames.Add(node.declaration.dataContainer.name);
        return base.VisitLocalDeclarationStatement(node);
    }

    private protected SynthesizedLabelSymbol GenerateLabel(string suffix = null) {
        return new SynthesizedLabelSymbol($"Label{++_labelCount}{suffix}");
    }

    private protected SynthesizedDataContainerSymbol GenerateTempLocal(TypeSymbol type) {
        string name;

        do {
            name = $"temp{_tempCount++}";
        } while (_localNames.Contains(name));

        var local = new SynthesizedDataContainerSymbol(
            _container,
            new TypeWithAnnotations(type),
            SynthesizedLocalKind.FlowLowererTemp,
            name
        );

        _synthesizedLocals.Peek().Add(local);

        return local;
    }
}
