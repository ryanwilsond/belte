using System.Collections.Immutable;
using Buckle.CodeAnalysis.Symbols;

namespace Buckle.CodeAnalysis;

internal abstract class DataFlowAnalysis {
    internal abstract ImmutableArray<ISymbol> variablesDeclared { get; }

    internal abstract ImmutableArray<ISymbol> dataFlowsIn { get; }

    internal abstract ImmutableArray<ISymbol> dataFlowsOut { get; }

    internal abstract ImmutableArray<ISymbol> definitelyAssignedOnEntry { get; }

    internal abstract ImmutableArray<ISymbol> definitelyAssignedOnExit { get; }

    internal abstract ImmutableArray<ISymbol> alwaysAssigned { get; }

    internal abstract ImmutableArray<ISymbol> readInside { get; }

    internal abstract ImmutableArray<ISymbol> writtenInside { get; }

    internal abstract ImmutableArray<ISymbol> readOutside { get; }

    internal abstract ImmutableArray<ISymbol> writtenOutside { get; }

    internal abstract ImmutableArray<ISymbol> captured { get; }

    internal abstract ImmutableArray<ISymbol> capturedInside { get; }

    internal abstract ImmutableArray<ISymbol> capturedOutside { get; }

    internal abstract ImmutableArray<ISymbol> unsafeAddressTaken { get; }

    internal abstract ImmutableArray<IMethodSymbol> usedLocalFunctions { get; }

    internal abstract bool succeeded { get; }
}
