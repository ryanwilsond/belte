using System.Diagnostics;
using System.IO;
using System.Text;
using Buckle.CodeAnalysis.Symbols;
using Microsoft.CodeAnalysis.PooledObjects;
using ComplexTemplateParameterKind = Buckle.CodeAnalysis.TemplateMetadataWriter.ComplexTemplateParameterKind;

namespace Buckle.CodeAnalysis;

internal sealed partial class TemplateMetadataReader {
    internal sealed partial class TemplateMetadata {
        internal abstract class TemplateDecoder {
            private protected readonly TemplateMetadata _metadata;
            private protected readonly uint _offset;
            private protected readonly uint _size;

            private Symbol _enclosingContext;

            private protected TemplateDecoder(TemplateMetadata metadata, uint offset, uint size) {
                _metadata = metadata;
                _offset = offset;
                _size = size;
            }

            private protected BinaryReader _reader => _metadata._reader;

            private protected Compilation _compilation => _metadata._compilation;

            internal Symbol enclosingContext => _enclosingContext;

            internal void SetEnclosingContext(Symbol symbol) {
                _enclosingContext = symbol;
            }

            internal TemplateMethodDecoder GetMethodDecoder(uint index) {
                if (index >= _metadata._methodTableCount)
                    return null;

                return _metadata._methodTable[index];
            }

            internal TypeSymbol ReadTypeSymbol(byte kind, BinaryReader reader) {
                switch (kind) {
                    case 1:
                        var specialType = (SpecialType)reader.ReadByte();

                        if (!specialType.CanEncodeToTemplateMetadata())
                            return null;

                        return _compilation.GetSpecialType(specialType);
                    case 2: {
                            var nestedKind = reader.ReadByte();
                            var elementType = ReadTypeSymbol(nestedKind, reader);

                            return ArrayTypeSymbol.CreateSZArray(
                                _compilation.assembly,
                                new TypeWithAnnotations(elementType)
                            );
                        }
                    case 3: {
                            var nestedKind = reader.ReadByte();
                            var elementType = ReadTypeSymbol(nestedKind, reader);
                            return new PointerTypeSymbol(new TypeWithAnnotations(elementType));
                        }
                    case 4: {
                            var templateParameterKind = (ComplexTemplateParameterKind)reader.ReadByte();

                            var ordinal = reader.ReadUInt16();

                            Debug.Assert(_enclosingContext is not null);

                            switch (templateParameterKind) {
                                case ComplexTemplateParameterKind.Method: {
                                        if (_enclosingContext is not MethodSymbol method
                                            || method.GetArity() <= ordinal) {
                                            Debug.Assert(false);
                                            return null;
                                        }

                                        return method.templateParameters[ordinal];
                                    }
                                case ComplexTemplateParameterKind.Type: {
                                        if (_enclosingContext is MethodSymbol method) {
                                            var enclosing = method.containingType;

                                            if (enclosing.arity <= ordinal) {
                                                Debug.Assert(false);
                                                return null;
                                            }

                                            return enclosing.templateParameters[ordinal];
                                        } else {
                                            var current = (NamedTypeSymbol)_enclosingContext;

                                            while (current.containingType is not null)
                                                current = current.containingType;

                                            if (current.arity <= ordinal) {
                                                Debug.Assert(false);
                                                return null;
                                            }

                                            return current.templateParameters[ordinal];
                                        }
                                    }
                                case ComplexTemplateParameterKind.NestedType: {
                                        if (_enclosingContext is MethodSymbol method) {
                                            Debug.Assert(false);
                                            var enclosing = method.containingType;

                                            if (enclosing.arity <= ordinal) {
                                                Debug.Assert(false);
                                                return null;
                                            }

                                            return enclosing.templateParameters[ordinal];
                                        } else {
                                            var typeId = reader.ReadUInt32();
                                            var targetType = _metadata.ResolveType(typeId);
                                            var current = (NamedTypeSymbol)_enclosingContext;

                                            while (current.containingType is not null) {
                                                if (targetType.originalDefinition.Equals(current.originalDefinition))
                                                    break;

                                                current = current.containingType;
                                            }

                                            if (current.arity <= ordinal) {
                                                Debug.Assert(false);
                                                return null;
                                            }

                                            return current.templateParameters[ordinal];
                                        }
                                    }
                                default:
                                    Debug.Assert(false);
                                    return null;
                            }
                        }
                    case 5: {
                            var parameterCount = reader.ReadUInt16();
                            var parameterTypes = ArrayBuilder<TypeWithAnnotations>.GetInstance(parameterCount);

                            for (var i = 0; i < parameterCount; i++) {
                                var paramKind = reader.ReadByte();
                                parameterTypes.Add(new TypeWithAnnotations(ReadTypeSymbol(paramKind, reader)));
                            }

                            var returnKind = reader.ReadByte();
                            var returnType = new TypeWithAnnotations(ReadTypeSymbol(returnKind, reader));

                            return FunctionPointerTypeSymbol.CreateFromParts(
                                CallingConvention.Unspecified,
                                returnType,
                                RefKind.None,
                                parameterTypes.ToImmutableAndFree(),
                                default
                            );
                        }
                    case 6: {
                            var parameterCount = reader.ReadUInt16();
                            var parameterTypes = ArrayBuilder<TypeWithAnnotations>.GetInstance(parameterCount);

                            for (var i = 0; i < parameterCount; i++) {
                                var paramKind = reader.ReadByte();
                                parameterTypes.Add(new TypeWithAnnotations(ReadTypeSymbol(paramKind, reader)));
                            }

                            var returnKind = reader.ReadByte();
                            var returnType = new TypeWithAnnotations(ReadTypeSymbol(returnKind, reader));

                            return FunctionTypeSymbol.CreateFromParts(
                                returnType,
                                RefKind.None,
                                parameterTypes.ToImmutableAndFree(),
                                default
                            );
                        }
                    case 7: {
                            var typeEntryIndex = reader.ReadUInt32();
                            var typeSymbol = _metadata.ResolveType(typeEntryIndex);

                            if (typeSymbol is not NamedTypeSymbol namedTypeSymbol) {
                                Debug.Assert(false);
                                return null;
                            }

                            var arity = namedTypeSymbol.arity;
                            var builder = ArrayBuilder<TypeOrConstant>.GetInstance(arity);

                            for (var i = 0; i < arity; i++) {
                                var expectedType = namedTypeSymbol.templateParameters[i].underlyingType;
                                var typeOrConstant = ReadTypeOrConstant(expectedType.type, reader);

                                if (typeOrConstant is null) {
                                    Debug.Assert(false);
                                    return null;
                                }

                                builder.Add(typeOrConstant);
                            }

                            return namedTypeSymbol.Construct(builder.ToImmutableAndFree());
                        }
                    case 8: {
                            var typeEntryIndex = reader.ReadUInt32();
                            return _metadata.ResolveType(typeEntryIndex);
                        }
                    case 9: {
                            var typeEntryIndex = reader.ReadUInt32();
                            var typeSymbol = _metadata.ResolveType(typeEntryIndex);

                            if (typeSymbol is not NamedTypeSymbol current) {
                                Debug.Assert(false);
                                return null;
                            }

                            while (current is not null) {
                                var arity = current.arity;



                                var builder = ArrayBuilder<TypeOrConstant>.GetInstance(arity);

                                for (var i = 0; i < arity; i++) {
                                    var expectedType = current.templateParameters[i].underlyingType;
                                    var typeOrConstant = ReadTypeOrConstant(expectedType.type, reader);

                                    if (typeOrConstant is null) {
                                        Debug.Assert(false);
                                        return null;
                                    }

                                    builder.Add(typeOrConstant);
                                }

                                return current.Construct(builder.ToImmutableAndFree());
                            }

                            return null;
                        }
                    default:
                        Debug.Assert(false);
                        return null;
                }
            }

            internal MethodSymbol ReadMethodSymbol(byte kind, BinaryReader reader) {
                switch (kind) {
                    case 1: {
                            var methodIndex = reader.ReadUInt32();
                            var method = _metadata.ResolveMethod(methodIndex);
                            return method;
                        }
                    case 2: {
                            var methodIndex = reader.ReadUInt32();
                            var method = _metadata.ResolveMethod(methodIndex);

                            var arity = method.arity;
                            var builder = ArrayBuilder<TypeOrConstant>.GetInstance(arity);

                            for (var i = 0; i < arity; i++) {
                                var expectedType = method.templateParameters[i].underlyingType;
                                var typeOrConstant = ReadTypeOrConstant(expectedType.type, reader);

                                if (typeOrConstant is null)
                                    return null;

                                builder.Add(typeOrConstant);
                            }

                            return method.Construct(builder.ToImmutableAndFree());
                        }
                    case 3: {
                            var containingTypeKind = reader.ReadByte();
                            var containingType = ReadTypeSymbol(containingTypeKind, reader) as NamedTypeSymbol;
                            Debug.Assert(containingType is not null);
                            var methodIndex = reader.ReadUInt32();
                            var method = _metadata.ResolveMethod(methodIndex);
                            return method.AsMember(containingType);
                        }
                    case 4: {
                            var containingTypeKind = reader.ReadByte();
                            var containingType = ReadTypeSymbol(containingTypeKind, reader) as NamedTypeSymbol;
                            Debug.Assert(containingType is not null);
                            var methodIndex = reader.ReadUInt32();
                            var method = _metadata.ResolveMethod(methodIndex);

                            var arity = method.arity;
                            var builder = ArrayBuilder<TypeOrConstant>.GetInstance(arity);

                            for (var i = 0; i < arity; i++) {
                                var expectedType = method.templateParameters[i].underlyingType;
                                var typeOrConstant = ReadTypeOrConstant(expectedType.type, reader);

                                if (typeOrConstant is null)
                                    return null;

                                builder.Add(typeOrConstant);
                            }

                            return method.AsMember(containingType).Construct(builder.ToImmutableAndFree());
                        }
                    default:
                        Debug.Assert(false);
                        return null;
                }
            }

            internal TypeOrConstant ReadTypeOrConstant(TypeSymbol underlyingType, BinaryReader reader) {
                switch (underlyingType.specialType) {
                    case SpecialType.Type:
                        var argumentKind = reader.ReadByte();
                        return new TypeOrConstant(ReadTypeSymbol(argumentKind, reader));
                    case SpecialType.String: {
                            var size = reader.ReadUInt32();
                            var value = Encoding.UTF8.GetString(reader.ReadBytes((int)size));
                            return new TypeOrConstant(new ConstantValue(value, SpecialType.String));
                        }
                    case SpecialType.Bool: {
                            var value = reader.ReadBoolean();
                            return new TypeOrConstant(new ConstantValue(value, SpecialType.Bool));
                        }
                    case SpecialType.WinBool: {
                            var value = reader.ReadInt32();
                            return new TypeOrConstant(new ConstantValue(value, SpecialType.WinBool));
                        }
                    case SpecialType.Char: {
                            var value = reader.ReadChar();
                            return new TypeOrConstant(new ConstantValue(value, SpecialType.Char));
                        }
                    case SpecialType.Int8: {
                            var value = reader.ReadSByte();
                            return new TypeOrConstant(new ConstantValue(value, SpecialType.Int8));
                        }
                    case SpecialType.UInt8: {
                            var value = reader.ReadByte();
                            return new TypeOrConstant(new ConstantValue(value, SpecialType.UInt8));
                        }
                    case SpecialType.Int16: {
                            var value = reader.ReadInt16();
                            return new TypeOrConstant(new ConstantValue(value, SpecialType.Int16));
                        }
                    case SpecialType.UInt16: {
                            var value = reader.ReadUInt16();
                            return new TypeOrConstant(new ConstantValue(value, SpecialType.UInt16));
                        }
                    case SpecialType.Int32: {
                            var value = reader.ReadInt32();
                            return new TypeOrConstant(new ConstantValue(value, SpecialType.Int32));
                        }
                    case SpecialType.UInt32: {
                            var value = reader.ReadUInt32();
                            return new TypeOrConstant(new ConstantValue(value, SpecialType.UInt32));
                        }
                    case SpecialType.Int: {
                            var value = reader.ReadInt64();
                            return new TypeOrConstant(new ConstantValue(value, SpecialType.Int));
                        }
                    case SpecialType.Int64: {
                            var value = reader.ReadInt64();
                            return new TypeOrConstant(new ConstantValue(value, SpecialType.Int64));
                        }
                    case SpecialType.UInt64: {
                            var value = reader.ReadUInt64();
                            return new TypeOrConstant(new ConstantValue(value, SpecialType.UInt64));
                        }
                    case SpecialType.Float32: {
                            var value = reader.ReadSingle();
                            return new TypeOrConstant(new ConstantValue(value, SpecialType.Float32));
                        }
                    case SpecialType.Decimal: {
                            var value = reader.ReadDouble();
                            return new TypeOrConstant(new ConstantValue(value, SpecialType.Decimal));
                        }
                    case SpecialType.Float64: {
                            var value = reader.ReadDouble();
                            return new TypeOrConstant(new ConstantValue(value, SpecialType.Float64));
                        }
                    case SpecialType.IntPtr: {
                            var value = reader.ReadInt64();
                            return new TypeOrConstant(new ConstantValue(value, SpecialType.IntPtr));
                        }
                    case SpecialType.UIntPtr: {
                            var value = reader.ReadUInt64();
                            return new TypeOrConstant(new ConstantValue(value, SpecialType.UIntPtr));
                        }
                    default:
                        Debug.Assert(false);
                        return null;
                }
            }

            private protected AttributeData[] DecodeCustomAttributesCore(uint startPosition, out uint endPosition) {
                lock (_metadata) lock (this) lock (_reader) {
                    var position = _reader.BaseStream.Seek(startPosition, SeekOrigin.Begin);
                    Debug.Assert(_reader.BaseStream.Position == position && position == startPosition);

                    var count = _reader.ReadUInt16();
                    Debug.Assert(_reader.BaseStream.Position == startPosition + 2);

                    var attributes = new AttributeData[count];

                    for (var i = 0; i < count; i++) {
                        var size = _reader.ReadUInt32();
                        var constructorIndex = _reader.ReadUInt32();
                        var constructor = _metadata.ResolveMethod(constructorIndex);
                        Debug.Assert(constructor.methodKind == MethodKind.Constructor);
                        var parameterTypes = constructor.GetParameterTypes();

                        var arguments = ArrayBuilder<TypedConstant>.GetInstance(parameterTypes.Length);

                        for (var j = 0; j < parameterTypes.Length; j++) {
                            var parameterType = parameterTypes[j].type;
                            arguments.Add(DecodeTypedConstant(parameterType));
                        }

                        attributes[i] = new MetadataAttributeData(
                            _compilation,
                            constructor.containingType,
                            constructor,
                            arguments.ToImmutableAndFree()
                        );
                    }

                    endPosition = (uint)_reader.BaseStream.Position;

                    return attributes;
                }

                TypedConstant DecodeTypedConstant(TypeSymbol type) {
                    var typedConstantKind = type.GetAttributeParameterTypedConstantKind(_compilation);

                    if (type.IsNullableType()) {
                        var isNull = _reader.ReadBoolean();

                        if (isNull)
                            return new TypedConstant(type, typedConstantKind, null);
                    }

                    if (type.StrippedType() is ArrayTypeSymbol arrayType) {
                        var count = _reader.ReadUInt32();
                        var builder = ArrayBuilder<TypedConstant>.GetInstance((int)count);

                        for (var i = 0; i < count; i++)
                            builder.Add(DecodeTypedConstant(arrayType.elementType));

                        return new TypedConstant(type, builder.ToImmutableAndFree());
                    }

                    var value = ReadTypeOrConstant(type.StrippedType(), _reader);
                    Debug.Assert(value.isConstant);
                    return new TypedConstant(type, typedConstantKind, value.constant.value);
                }
            }
        }
    }
}
