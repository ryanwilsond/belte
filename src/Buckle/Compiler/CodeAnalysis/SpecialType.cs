
namespace Buckle.CodeAnalysis;

/// <summary>
/// Special type of symbol, if any.
/// </summary>
public enum SpecialType : byte {
    None,

    // Cor Types
    Array,
    Enum,
    Any,
    String,
    Bool,
    WinBool,
    Char,
    Int,
    Decimal,
    Int8,
    UInt8,
    Int16,
    UInt16,
    Int32,
    UInt32,
    Int64,
    UInt64,
    Float32,
    Float64,
    IntPtr,
    UIntPtr,
    Type,
    Nullable,
    Void,
    ValueType,
    TypedReference,
    Code,
    Location,

    Object,
    Buffer,
    ArrayT,

    // Superficial special types
    Pointer,
    FunctionPointer,

    // PE special types
    System_Collections_IEnumerable,
    System_Collections_Generic_IEnumerable_T,
    System_Collections_IEnumerator,
    System_Collections_Generic_IEnumerator_T,
    System_Collections_Generic_IList_T,
    System_Collections_Generic_IReadOnlyList_T,


    NextAvailable,
    LastCorType = Location,
}
