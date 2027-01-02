using System.Collections.Immutable;
using System.Reflection;
using System.Threading;
using Buckle.CodeAnalysis.Syntax;
using Buckle.CodeAnalysis.Text;
using Buckle.Diagnostics;
using TemplateTypeDecoder = Buckle.CodeAnalysis.TemplateMetadataReader.TemplateMetadata.TemplateTypeDecoder;
using TemplateMethodDecoder = Buckle.CodeAnalysis.TemplateMetadataReader.TemplateMetadata.TemplateMethodDecoder;
using TemplateDecoder = Buckle.CodeAnalysis.TemplateMetadataReader.TemplateMetadata.TemplateDecoder;
using Microsoft.CodeAnalysis.PooledObjects;
using System.Diagnostics;

namespace Buckle.CodeAnalysis.Symbols;

internal sealed partial class PETemplateType {
    internal sealed class MetadataTemplateParameterSymbol : TemplateParameterSymbol {
        private readonly Symbol _containingSymbol;
        private readonly string _name;
        private readonly ushort _ordinal;
        private readonly GenericParameterAttributes _flags;
        private readonly TemplateMetadataWriter.TemplateParameterFlags _additionalFlags;
        private readonly TypeWithAnnotations _underlyingType;
        private readonly TypeOrConstant _defaultValue;
        private readonly ImmutableArray<AttributeData> _attributes;
        private readonly ImmutableArray<TypeWithAnnotations> _constraintTypes;
        private readonly uint[] _constraintMethodIndices;
        private readonly TemplateDecoder _decoder;

        private TypeParameterBounds _lazyBounds = TypeParameterBounds.Unset;

        private readonly TemplateParameterSymbol _symbolToLink;

        internal MetadataTemplateParameterSymbol(
            TemplateTypeDecoder decoder,
            PETemplateType definingNamedType,
            ushort ordinal) {
            _containingSymbol = definingNamedType;
            _ordinal = ordinal;
            containingModule = definingNamedType.containingPEModule;

            var info = decoder.DecodeTemplateParameter(ordinal);
            _decoder = decoder;

            _name = info.name;
            _flags = info.attributes;
            _additionalFlags = info.flags;
            _underlyingType = new TypeWithAnnotations(info.type);
            _defaultValue = info.defaultValue;
            _attributes = info.customAttributes.ToImmutableArray();
            _constraintTypes = info.constraintTypes.SelectAsArray(t => new TypeWithAnnotations(t));
            _constraintMethodIndices = info.constraintMethods;
            Debug.Assert(_constraintMethodIndices is not null);
        }

        internal MetadataTemplateParameterSymbol(
            TemplateTypeDecoder decoder,
            PETemplateType definingNamedType,
            ushort ordinal,
            TemplateParameterSymbol symbolToLink)
            : this(decoder, definingNamedType, ordinal) {
            _symbolToLink = symbolToLink;
        }

        internal MetadataTemplateParameterSymbol(
            TemplateMethodDecoder decoder,
            MetadataMethodSymbol definingMethod,
            ushort ordinal) {
            _containingSymbol = definingMethod;
            _ordinal = ordinal;
            containingModule = ((PETemplateType)definingMethod.containingType).containingPEModule;

            var info = decoder.DecodeTemplateParameter(ordinal);
            _decoder = decoder;

            _name = info.name;
            _flags = info.attributes;
            _additionalFlags = info.flags;
            _underlyingType = new TypeWithAnnotations(info.type);
            _defaultValue = info.defaultValue;
            _attributes = info.customAttributes.ToImmutableArray();
            _constraintTypes = info.constraintTypes.SelectAsArray(t => new TypeWithAnnotations(t));
            _constraintMethodIndices = info.constraintMethods;
            Debug.Assert(_constraintMethodIndices is not null);
        }

        internal MetadataTemplateParameterSymbol(
            TemplateMethodDecoder decoder,
            MetadataMethodSymbol definingMethod,
            ushort ordinal,
            TemplateParameterSymbol symbolToLink)
            : this(decoder, definingMethod, ordinal) {
            _symbolToLink = symbolToLink;
        }

        public override string name => _name;

        internal override TemplateParameterKind templateParameterKind
            => containingSymbol.kind == SymbolKind.Method
                ? TemplateParameterKind.Method
                : TemplateParameterKind.Type;

        internal override int ordinal => _ordinal;

        internal override PEModuleSymbol containingModule { get; }

        internal override Symbol containingSymbol => _containingSymbol;

        internal override TemplateParameterSymbol originalDefinition => _symbolToLink ?? base.originalDefinition;

        internal override AssemblySymbol containingAssembly => _containingSymbol.containingAssembly;

        internal override ImmutableArray<TextLocation> locations => _containingSymbol.locations;

        internal override ImmutableArray<SyntaxReference> declaringSyntaxReferences => [];

        internal sealed override Compilation declaringCompilation => null;

        internal override bool isOptional
            => (_additionalFlags & TemplateMetadataWriter.TemplateParameterFlags.HasDefaultValue) != 0;

        internal override bool isCompileTimeType
            => (_additionalFlags & TemplateMetadataWriter.TemplateParameterFlags.CompileTime) != 0;

        internal override bool hasNotNullConstraint
            => (_additionalFlags & TemplateMetadataWriter.TemplateParameterFlags.HasNotNullConstraint) != 0;

        internal override bool hasConstructorConstraint
            => (_flags & GenericParameterAttributes.DefaultConstructorConstraint) != 0;

        internal override bool allowsRefLikeType
            => (_flags & MetadataHelpers.GenericParameterAttributesAllowByRefLike) != 0;

        internal override bool hasDefaultConstraint
            => (_additionalFlags & TemplateMetadataWriter.TemplateParameterFlags.HasDefaultConstraint) != 0;

        internal override bool hasValueTypeConstraint
            => (_flags & GenericParameterAttributes.NotNullableValueTypeConstraint) != 0;

        internal override bool hasReferenceTypeConstraint
            => (_flags & GenericParameterAttributes.ReferenceTypeConstraint) != 0;

        internal override bool isReferenceTypeFromConstraintTypes
            => CalculateIsReferenceTypeFromConstraintTypes(constraintTypes);

        internal override bool isValueTypeFromConstraintTypes
            => CalculateIsValueTypeFromConstraintTypes(constraintTypes);

        internal override bool hasDefaultFromConstraintTypes
            => CalculateHasDefaultFromConstraintTypes(constraintTypes);

        internal override bool hasConstructorFromConstraintTypes
            => CalculateHasConstructorFromConstraintTypes(constraintTypes);

        internal override TextLocation location => locations[0];

        internal override SyntaxReference syntaxReference => null;

        internal override TypeWithAnnotations underlyingType => _underlyingType;

        internal override TypeOrConstant defaultValue => _defaultValue;

        internal TemplateMetadataWriter.TemplateParameterFlags AdditionalFlags() {
            return _additionalFlags;
        }

        internal override ImmutableArray<AttributeData> GetAttributes() {
            return _attributes;
        }

        private ImmutableArray<TypeWithAnnotations> GetDeclaredConstraintTypes(
            ConsList<PETemplateParameterSymbol> inProgress) {
            return _constraintTypes;
        }

        private ImmutableArray<MethodSymbol> GetDeclaredConstraintMethods(
            ConsList<PETemplateParameterSymbol> inProgress) {
            Debug.Assert(_constraintMethodIndices is not null);

            if (_constraintMethodIndices.Length == 0)
                return [];

            var builder = ArrayBuilder<MethodSymbol>.GetInstance();
            var proxy = new NamedTypeTemplateParameterProxy(this);

            foreach (var index in _constraintMethodIndices) {
                var methodDecoder = _decoder.GetMethodDecoder(index);

                if (_symbolToLink is null)
                    builder.Add(new MetadataMethodSymbol(proxy, methodDecoder));
                else
                    builder.Add(new MetadataMethodSymbol(proxy, methodDecoder, _symbolToLink));
            }

            return builder.ToImmutableAndFree();
        }

        internal override ImmutableArray<NamedTypeSymbol> GetInterfaces(ConsList<TemplateParameterSymbol> inProgress) {
            var bounds = GetBounds(inProgress);
            return (bounds is not null) ? bounds.interfaces : [];
        }

        internal override void EnsureConstraintsAreResolved() {
            if (!_lazyBounds.IsSet()) {
                var typeParameters = (_containingSymbol.kind == SymbolKind.Method)
                    ? ((MetadataMethodSymbol)_containingSymbol).templateParameters
                    : ((PETemplateType)_containingSymbol).templateParameters;

                EnsureConstraintsAreResolved(typeParameters);
            }
        }

        internal override ImmutableArray<TypeWithAnnotations> GetConstraintTypes(
            ConsList<TemplateParameterSymbol> inProgress) {
            var bounds = GetBounds(inProgress);
            return (bounds is not null) ? bounds.constraintTypes : [];
        }

        internal override ImmutableArray<MethodSymbol> GetConstraintMethods(
            ConsList<TemplateParameterSymbol> inProgress) {
            var bounds = GetBounds(inProgress);
            return (bounds is not null) ? bounds.methods : [];
        }

        internal override NamedTypeSymbol GetEffectiveBaseClass(ConsList<TemplateParameterSymbol> inProgress) {
            var bounds = GetBounds(inProgress);
            return (bounds is not null) ? bounds.effectiveBaseClass : GetDefaultBaseType();
        }

        internal override TypeSymbol GetDeducedBaseType(ConsList<TemplateParameterSymbol> inProgress) {
            var bounds = GetBounds(inProgress);
            return (bounds is not null) ? bounds.deducedBaseType : GetDefaultBaseType();
        }

        private TypeParameterBounds GetBounds(ConsList<TemplateParameterSymbol> inProgress) {
            if (_lazyBounds == TypeParameterBounds.Unset) {
                var constraintTypes = GetDeclaredConstraintTypes(ConsList<PETemplateParameterSymbol>.Empty);
                var constraintMethods = GetDeclaredConstraintMethods(ConsList<PETemplateParameterSymbol>.Empty);
                var diagnostics = BelteDiagnosticQueue.GetInstance();

                var inherited = (_containingSymbol.kind == SymbolKind.Method) &&
                    ((MethodSymbol)_containingSymbol).isOverride;

                var bounds = this.ResolveBounds(
                    containingAssembly.corLibrary,
                    inProgress.Prepend(this),
                    constraintTypes,
                    constraintMethods,
                    inherited,
                    null,
                    diagnostics,
                    null
                );

                diagnostics.Free();
                Interlocked.CompareExchange(ref _lazyBounds, bounds, TypeParameterBounds.Unset);
            }

            return _lazyBounds;
        }

        private NamedTypeSymbol GetDefaultBaseType() {
            return containingAssembly.corLibrary.GetSpecialType(SpecialType.Object);
        }
    }
}
