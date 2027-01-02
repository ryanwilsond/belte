using System;

namespace Buckle.CodeAnalysis;

internal abstract partial class BelteSemanticModel {
    [Flags]
    internal enum SymbolInfoOptions {
        PreferTypeToConstructors = 0x1,
        PreferConstructorsToType = 0x2,
        ResolveAliases = 0x4,
        PreserveAliases = 0x8,

        DefaultOptions = PreferConstructorsToType | ResolveAliases
    }
}
