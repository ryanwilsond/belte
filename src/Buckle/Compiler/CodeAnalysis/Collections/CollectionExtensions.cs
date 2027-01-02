using System.Collections.Generic;

namespace Buckle.CodeAnalysis;

internal static class CollectionExtensions {
    internal static bool IsNullOrEmpty<T>(this ICollection<T> collection) {
        return collection is null || collection.Count == 0;
    }

    internal static void AddIfNotNull<T>(this ICollection<T> collection, T value) {
        if (value is not null)
            collection.Add(value);
    }
}
