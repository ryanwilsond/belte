using System.Collections.Generic;

namespace Buckle.CodeAnalysis;

internal static class SpecialTypes {
    private static readonly Dictionary<string, SpecialType> NameToTypeMap = new Dictionary<string, SpecialType>() {
        // Names as they would appear in source
        { "global::Object", SpecialType.Object },
        { "global::void", SpecialType.Void },
        { "global::int", SpecialType.Int },
        { "global::decimal", SpecialType.Decimal },
        { "global::int8", SpecialType.Int8 },
        { "global::int16", SpecialType.Int16 },
        { "global::int32", SpecialType.Int32 },
        { "global::int64", SpecialType.Int64 },
        { "global::uint8", SpecialType.UInt8 },
        { "global::uint16", SpecialType.UInt16 },
        { "global::uint32", SpecialType.UInt32 },
        { "global::uint64", SpecialType.UInt64 },
        { "global::float32", SpecialType.Float32 },
        { "global::float64", SpecialType.Float64 },
        { "global::intptr", SpecialType.IntPtr },
        { "global::uintptr", SpecialType.UIntPtr },
        { "global::bool", SpecialType.Bool },
        { "global::winbool", SpecialType.WinBool },
        { "global::char", SpecialType.Char },
        { "global::string", SpecialType.String },
        { "global::type", SpecialType.Type },
        { "global::any", SpecialType.Any },
        { "global::Buffer`1", SpecialType.Buffer },
        { "global::Array`1", SpecialType.ArrayT },
        { "global::Code", SpecialType.Code },
        { "global::Location", SpecialType.Location },

        // Names as they would appear in .NET libraries
        { "System.Object", SpecialType.Object },
        { "System.Array", SpecialType.Array },
        { "System.Enum", SpecialType.Enum },
        { "System.ValueType", SpecialType.ValueType },
        { "System.Collections.IEnumerable", SpecialType.System_Collections_IEnumerable},
        { "System.Collections.Generic.IEnumerable`1", SpecialType.System_Collections_Generic_IEnumerable_T},
        { "System.Collections.IEnumerator", SpecialType.System_Collections_IEnumerator},
        { "System.Collections.Generic.IEnumerator`1", SpecialType.System_Collections_Generic_IEnumerator_T},
        { "System.Collections.Generic.IList`1", SpecialType.System_Collections_Generic_IList_T },
        { "System.Collections.Generic.IReadOnlyList`1", SpecialType.System_Collections_Generic_IReadOnlyList_T },

        // Names as they would appear in Belte.Core
        { "Object", SpecialType.Object },
        { "Array`1", SpecialType.ArrayT },
        { "Buffer`1", SpecialType.Buffer },
    };

    internal static SpecialType GetTypeFromMetadataName(string metadataName) {
        if (NameToTypeMap.TryGetValue(metadataName, out var specialType))
            return specialType;

        return SpecialType.None;
    }
}
