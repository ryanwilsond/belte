using System.Collections.Immutable;
using Buckle.CodeAnalysis.Syntax;

namespace Buckle.CodeAnalysis;

internal abstract class ControlFlowAnalysis {
    internal abstract ImmutableArray<SyntaxNode> entryPoints { get; }

    internal abstract ImmutableArray<SyntaxNode> exitPoints { get; }

    internal abstract bool endPointIsReachable { get; }

    internal abstract bool startPointIsReachable { get; }

    internal abstract ImmutableArray<SyntaxNode> returnStatements { get; }

    internal abstract bool succeeded { get; }
}
