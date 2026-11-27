using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using Buckle.CodeAnalysis.Binding;
using Buckle.CodeAnalysis.Symbols;
using Buckle.Utilities;

namespace Buckle.CodeAnalysis;

internal sealed partial class TemplateMetadataReader {
    internal sealed partial class TemplateMetadata {
        internal sealed class TemplateMethodDecoder : TemplateDecoder {
            private readonly MethodEntry _methodEntry;
            private readonly uint _offsetAfterName;

            private bool _readTemplateParameters;
            private TemplateParameterInfo[] _templateParameters;
            private uint _offsetAfterTemplateParameters;

            private TypeSymbol _returnType;
            private uint _offsetAfterReturnType;

            private bool _readReturnAttributes;
            private AttributeData[] _returnAttributes;
            private uint _offsetAfterReturnAttributes;

            private bool _readParameters;
            private ParameterInfo[] _parameters;
            private ushort _parameterCount;
            private uint _offsetAfterParameters;

            private BoundBlockStatement _methodBody;

            private bool _readConstraints;
            private BoundExpression[] _constraints;
            private uint _offsetAfterConstraints;

            private bool _readAttributes;
            private AttributeData[] _attributes;

            internal TemplateMethodDecoder(
                TemplateMetadata metadata,
                uint offset,
                uint offsetAfterName,
                uint size,
                MethodEntry methodEntry)
                : base(metadata, offset, size) {
                _methodEntry = methodEntry;
                _offsetAfterName = offsetAfterName;
            }

            internal MethodEntry methodEntry => _methodEntry;

            internal string GetMetadataName() {
                return _methodEntry.name;
            }

            internal ushort GetArity() {
                return _methodEntry.arity;
            }

            internal TemplateParameterInfo DecodeTemplateParameter(uint ordinal) {
                if (ordinal >= _methodEntry.arity)
                    throw ExceptionUtilities.Unreachable();

                DecodeTemplateParameters();

                return _templateParameters[ordinal];
            }

            internal ParameterInfo DecodeParameter(uint ordinal) {
                DecodeParameters();

                if (ordinal >= _parameterCount)
                    throw ExceptionUtilities.Unreachable();

                return _parameters[ordinal];
            }

            internal ushort GetParameterCount() {
                DecodeParameters();
                return _parameterCount;
            }

            internal TemplateMetadataWriter.ReturnFlags GetReturnFlags() {
                DecodeTemplateParameters();

                lock (_metadata) lock (_reader) {
                    _reader.BaseStream.Seek(_offsetAfterTemplateParameters, SeekOrigin.Begin);
                    return (TemplateMetadataWriter.ReturnFlags)_reader.ReadByte();
                }
            }

            internal MethodAttributes GetFlags() {
                lock (_metadata) lock (_reader) {
                    _reader.BaseStream.Seek(_offsetAfterName + 6, SeekOrigin.Begin);
                    return (MethodAttributes)_reader.ReadUInt32();
                }
            }

            internal TemplateMetadataWriter.MethodFlags GetAdditionalFlags() {
                lock (_metadata) lock (_reader) {
                    _reader.BaseStream.Seek(_offsetAfterName + 10, SeekOrigin.Begin);
                    return (TemplateMetadataWriter.MethodFlags)_reader.ReadUInt16();
                }
            }

            internal CallingConvention GetCallingConvention() {
                lock (_metadata) lock (_reader) {
                    _reader.BaseStream.Seek(_offsetAfterName + 12, SeekOrigin.Begin);
                    return (CallingConvention)_reader.ReadByte();
                }
            }

            internal TypeSymbol GetReturnType() {
                if (_returnType is not null)
                    return _returnType;

                DecodeTemplateParameters();

                lock (_metadata) lock (this) lock (_reader) {
                    _reader.BaseStream.Seek(_offsetAfterTemplateParameters + 1, SeekOrigin.Begin);
                    var returnKind = _reader.ReadByte();
                    _returnType = ReadTypeSymbol(returnKind, _reader);
                    _offsetAfterReturnType = (uint)_reader.BaseStream.Position;
                }

                return _returnType;
            }

            internal BoundBlockStatement DecodeMethodBody(MethodSymbol methodSymbol) {
                if (_methodBody is not null)
                    return _methodBody;

                lock (_metadata) lock (this) lock (_reader) {
                    if (!_metadata.TryGetBoundTableOffsetForMethod(
                        methodEntry,
                        out var boundOffset,
                        out var boundIRSize)) {
                        _methodBody = null;
                        return _methodBody;
                    }

                    _methodBody = BoundNodeDecoder.DecodeMethodBody(
                        methodSymbol,
                        this,
                        _metadata,
                        _reader,
                        boundOffset,
                        boundIRSize
                    );
                }

                return _methodBody;
            }

            internal BoundExpression[] DecodeConstraints() {
                if (_readConstraints)
                    return _constraints;

                DecodeParameters();

                lock (_metadata) lock (this) lock (_reader) {
                    var position = _reader.BaseStream.Seek(_offsetAfterParameters, SeekOrigin.Begin);
                    Debug.Assert(_reader.BaseStream.Position == position && position == _offsetAfterParameters);

                    var count = _reader.ReadUInt16();
                    Debug.Assert(_reader.BaseStream.Position == _offsetAfterParameters + 2);

                    _constraints = new BoundExpression[count];

                    for (var i = 0; i < count; i++) {
                        var size = _reader.ReadUInt32();

                        _constraints[i] = BoundNodeDecoder.DecodeConstraint(
                            enclosingContext,
                            this,
                            _metadata,
                            _reader,
                            (uint)_reader.BaseStream.Position,
                            size - 4
                        );
                    }

                    _offsetAfterConstraints = (uint)_reader.BaseStream.Position;
                    _readConstraints = true;
                }

                return _constraints;
            }

            internal AttributeData[] DecodeCustomAttributes() {
                if (_readAttributes)
                    return _attributes;

                _ = DecodeConstraints();

                _attributes = DecodeCustomAttributesCore(_offsetAfterConstraints, out _);
                _readAttributes = true;

                return _attributes;
            }

            internal AttributeData[] DecodeReturnCustomAttributes() {
                if (_readReturnAttributes)
                    return _returnAttributes;

                _ = GetReturnType();

                _returnAttributes = DecodeCustomAttributesCore(_offsetAfterReturnType, out _);
                _offsetAfterReturnAttributes = (uint)_reader.BaseStream.Position;
                _readReturnAttributes = true;

                return _returnAttributes;
            }

            private void DecodeTemplateParameters() {
                if (_readTemplateParameters)
                    return;

                lock (_metadata) lock (this) lock (_reader) {
                    var position = _reader.BaseStream.Seek(_offsetAfterName + 13, SeekOrigin.Begin);
                    Debug.Assert(_reader.BaseStream.Position == position && position == _offsetAfterName + 13);

                    var count = _reader.ReadUInt16();
                    Debug.Assert(count == _methodEntry.arity);

                    _templateParameters = new TemplateParameterInfo[count];

                    for (var i = 0; i < count; i++) {
                        var nameSize = _reader.ReadUInt32();
                        var name = Encoding.UTF8.GetString(_reader.ReadBytes((int)nameSize));
                        var flags = (TemplateMetadataWriter.TemplateParameterFlags)_reader.ReadByte();
                        var attributes = (GenericParameterAttributes)_reader.ReadUInt32();
                        var underlyingKind = _reader.ReadByte();
                        var underlyingType = ReadTypeSymbol(underlyingKind, _reader);
                        TypeOrConstant defaultValue = null;

                        if ((flags & TemplateMetadataWriter.TemplateParameterFlags.HasDefaultValue) != 0)
                            defaultValue = ReadTypeOrConstant(underlyingType, _reader);

                        var customAttributes = DecodeCustomAttributesCore((uint)_reader.BaseStream.Position, out _);
                        var constraintTypeCount = _reader.ReadUInt16();
                        var constraintTypes = new TypeSymbol[constraintTypeCount];

                        for (var j = 0; j < constraintTypeCount; j++) {
                            var kind = _reader.ReadByte();
                            constraintTypes[j] = ReadTypeSymbol(kind, _reader);
                        }

                        var constraintMethodCount = _reader.ReadUInt16();
                        var constraintMethods = new uint[constraintMethodCount];

                        for (var j = 0; j < constraintMethodCount; j++)
                            constraintMethods[j] = _reader.ReadUInt32();

                        _templateParameters[i] = new TemplateParameterInfo(
                            name,
                            attributes,
                            flags,
                            underlyingType,
                            defaultValue,
                            customAttributes,
                            constraintTypes,
                            constraintMethods
                        );
                    }

                    _offsetAfterTemplateParameters = (uint)_reader.BaseStream.Position;
                    _readTemplateParameters = true;
                }
            }

            private void DecodeParameters() {
                if (_readParameters)
                    return;

                _ = DecodeReturnCustomAttributes();

                lock (_metadata) lock (this) lock (_reader) {
                    var position = _reader.BaseStream.Seek(_offsetAfterReturnAttributes, SeekOrigin.Begin);
                    Debug.Assert(_reader.BaseStream.Position == position && position == _offsetAfterReturnAttributes);

                    _parameterCount = _reader.ReadUInt16();
                    _parameters = new ParameterInfo[_parameterCount];
                    Debug.Assert(_reader.BaseStream.Position == _offsetAfterReturnAttributes + 2);

                    uint endPosition = 0;

                    for (var i = 0; i < _parameterCount; i++) {
                        var startPosition = (uint)_reader.BaseStream.Position;

                        if (i == 0)
                            Debug.Assert(startPosition == _offsetAfterReturnAttributes + 2);
                        else
                            Debug.Assert(startPosition == endPosition);

                        var nameSize = _reader.ReadUInt32();
                        Debug.Assert(_reader.BaseStream.Position == startPosition + 4);
                        var name = Encoding.UTF8.GetString(_reader.ReadBytes((int)nameSize));
                        Debug.Assert(_reader.BaseStream.Position == startPosition + 4 + nameSize);
                        var flags = (TemplateMetadataWriter.ParameterFlags)_reader.ReadByte();
                        Debug.Assert(_reader.BaseStream.Position == startPosition + 4 + nameSize + 1);
                        var attributes = (ParameterAttributes)_reader.ReadUInt32();
                        Debug.Assert(_reader.BaseStream.Position == startPosition + 4 + nameSize + 1 + 4);
                        var underlyingKind = _reader.ReadByte();
                        Debug.Assert(_reader.BaseStream.Position == startPosition + 4 + nameSize + 1 + 4 + 1);
                        var underlyingType = ReadTypeSymbol(underlyingKind, _reader);
                        ConstantValue defaultValue = null;

                        if ((attributes & ParameterAttributes.HasDefault) != 0 ||
                            (flags & TemplateMetadataWriter.ParameterFlags.HasOutDefaultValue) != 0) {
                            defaultValue = ReadTypeOrConstant(underlyingType, _reader).constant;
                            Debug.Assert(defaultValue is not null);
                        }

                        var customAttributes = DecodeCustomAttributesCore((uint)_reader.BaseStream.Position, out _);

                        _parameters[i] = new ParameterInfo(
                            name,
                            attributes,
                            flags,
                            underlyingType,
                            defaultValue,
                            customAttributes
                        );

                        endPosition = (uint)_reader.BaseStream.Position;
                    }

                    _offsetAfterParameters = (uint)_reader.BaseStream.Position;
                    _readParameters = true;
                }
            }
        }
    }
}
