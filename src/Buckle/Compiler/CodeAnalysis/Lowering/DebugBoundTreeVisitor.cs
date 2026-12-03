#if DEBUG

using System.Collections.Generic;
using System.Diagnostics;
using Buckle.CodeAnalysis.Binding;
using Buckle.CodeAnalysis.Symbols;

namespace Buckle.CodeAnalysis.Lowering;

internal sealed class DebugBoundTreeVisitor : BoundTreeWalkerWithStackGuard {
    private readonly HashSet<BoundNode> _seenNodes = [];
    private readonly HashSet<DataContainerSymbol> _seenLocals = [];
    private readonly bool _checkNodes;
    private readonly bool _checkLocals;
    private readonly bool _skipLocalFunctions;

    private DebugBoundTreeVisitor(
        bool checkNodes = false,
        bool checkLocals = false,
        bool skipLocalFunctions = false) {
        _checkNodes = checkNodes;
        _checkLocals = checkLocals;
        _skipLocalFunctions = skipLocalFunctions;
    }

    internal static void EnsureNoReusedNodes(BoundNode node) {
        var visitor = new DebugBoundTreeVisitor(checkNodes: true);
        visitor.Visit(node);
    }

    internal static void EnsureNoReusedLocals(BoundNode node) {
        var visitor = new DebugBoundTreeVisitor(checkLocals: true, skipLocalFunctions: true);
        visitor.Visit(node);
    }

    internal override BoundNode VisitLocalFunctionStatement(BoundLocalFunctionStatement node) {
        if (_skipLocalFunctions)
            return null;

        return base.VisitLocalFunctionStatement(node);
    }

    internal override BoundNode VisitBlockStatement(BoundBlockStatement node) {
        if (_checkLocals) {
            foreach (var local in node.locals) {
                if (!_seenLocals.Add(local))
                    Debug.Assert(false);
            }
        }

        return base.VisitBlockStatement(node);
    }

    internal override BoundNode Visit(BoundNode node) {
        if (_checkNodes && !_seenNodes.Add(node))
            Debug.Assert(false);

        return base.Visit(node);
    }
}

#endif
