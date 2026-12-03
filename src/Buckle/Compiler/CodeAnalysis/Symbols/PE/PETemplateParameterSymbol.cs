using System;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Threading;
using Buckle.CodeAnalysis.Syntax;
using Buckle.CodeAnalysis.Text;
using Buckle.Diagnostics;
using Buckle.Utilities;
using Microsoft.CodeAnalysis.PooledObjects;

namespace Buckle.CodeAnalysis.Symbols;

internal sealed class PETemplateParameterSymbol : TemplateParameterSymbol {
    private readonly Symbol _containingSymbol;
    private readonly GenericParameterHandle _handle;
    private readonly string _name;
    private readonly ushort _ordinal;

    private readonly GenericParameterAttributes _flags;
    private bool _lazyAdditionalFlagsAreRead;
    private TemplateMetadataWriter.TemplateParameterFlags _lazyAdditionalFlags;
    private TypeOrConstant _lazyDefaultValue;
    private bool _lazyDefaultValueIsRead;
    private ThreeState _lazyHasIsUnmanagedConstraint;
    private TypeParameterBounds _lazyBounds = TypeParameterBounds.Unset;
    private ImmutableArray<TypeWithAnnotations> _lazyDeclaredConstraintTypes;
    private ImmutableArray<MethodSymbol> _lazyDeclaredConstraintMethods;

    internal PETemplateParameterSymbol(
        PEModuleSymbol moduleSymbol,
        PENamedTypeSymbol definingNamedType,
        ushort ordinal,
        GenericParameterHandle handle)
        : this(moduleSymbol, (Symbol)definingNamedType, ordinal, handle) {
    }

    internal PETemplateParameterSymbol(
        PEModuleSymbol moduleSymbol,
        PEMethodSymbol definingMethod,
        ushort ordinal,
        GenericParameterHandle handle)
        : this(moduleSymbol, (Symbol)definingMethod, ordinal, handle) {
    }

    private PETemplateParameterSymbol(
        PEModuleSymbol moduleSymbol,
        Symbol definingSymbol,
        ushort ordinal,
        GenericParameterHandle handle) {
        _containingSymbol = definingSymbol;

        GenericParameterAttributes flags = 0;

        try {
            moduleSymbol.module.GetGenericParamPropsOrThrow(handle, out _name, out flags);
        } catch (BadImageFormatException) {
            _name ??= "";
        }

        _flags = ((flags & GenericParameterAttributes.NotNullableValueTypeConstraint) == 0)
            ? flags
            : (flags & ~GenericParameterAttributes.DefaultConstructorConstraint);

        _ordinal = ordinal;
        _handle = handle;
        containingModule = moduleSymbol;
    }

    public override string name => _name;

    internal override TemplateParameterKind templateParameterKind
        => containingSymbol.kind == SymbolKind.Method
            ? TemplateParameterKind.Method
            : TemplateParameterKind.Type;

    internal override int ordinal => _ordinal;

    internal override PEModuleSymbol containingModule { get; }

    internal GenericParameterHandle handle => _handle;

    internal override Symbol containingSymbol => _containingSymbol;

    internal override AssemblySymbol containingAssembly => _containingSymbol.containingAssembly;

    internal override ImmutableArray<TextLocation> locations => _containingSymbol.locations;

    internal override ImmutableArray<SyntaxReference> declaringSyntaxReferences => [];

    internal sealed override Compilation declaringCompilation => null;

    internal override bool isOptional => false;

    internal override bool isCompileTimeType {
        get {
            EnsureLazyFlagsAreLoaded();
            return (_lazyAdditionalFlags & TemplateMetadataWriter.TemplateParameterFlags.CompileTime) != 0;
        }
    }

    internal override bool hasNotNullConstraint {
        get {
            EnsureLazyFlagsAreLoaded();
            return (_lazyAdditionalFlags & TemplateMetadataWriter.TemplateParameterFlags.HasNotNullConstraint) != 0;
        }
    }

    internal override bool hasConstructorConstraint
        => (_flags & GenericParameterAttributes.DefaultConstructorConstraint) != 0;

    internal override bool allowsRefLikeType
        => (_flags & MetadataHelpers.GenericParameterAttributesAllowByRefLike) != 0;

    internal override bool hasDefaultConstraint {
        get {
            EnsureLazyFlagsAreLoaded();
            return (_lazyAdditionalFlags & TemplateMetadataWriter.TemplateParameterFlags.HasDefaultConstraint) != 0;
        }
    }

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

    internal override TypeWithAnnotations underlyingType
        => new TypeWithAnnotations(containingAssembly.corLibrary.GetSpecialType(SpecialType.Type));

    internal override TypeOrConstant defaultValue {
        get {
            EnsureDefaultValueIsLoaded();
            return _lazyDefaultValue;
        }
    }

    internal override ImmutableArray<AttributeData> GetAttributes() {
        // TODO
        // if (_lazyCustomAttributes.IsDefault) {
        //     var containingPEModuleSymbol = (PEModuleSymbol)this.ContainingModule;

        //     var loadedCustomAttributes = containingPEModuleSymbol.GetCustomAttributesForToken(
        //         Handle,
        //         out _,
        //         // Filter out [IsUnmanagedAttribute]
        //         HasUnmanagedTypeConstraint ? AttributeDescription.IsUnmanagedAttribute : default);

        //     ImmutableInterlocked.InterlockedInitialize(ref _lazyCustomAttributes, loadedCustomAttributes);
        // }

        // return _lazyCustomAttributes;
        return [];
    }

    private void EnsureLazyFlagsAreLoaded() {
        if (_lazyAdditionalFlagsAreRead)
            return;

        if (containingModule.containingAssembly.templateMetadataReader
            .GetLinkedSymbol(_containingSymbol) is not ISymbolWithTemplates linkedSymbol) {
            Interlocked.Exchange(ref _lazyAdditionalFlagsAreRead, true);
            return;
        }

        var additionalFlags = ((PETemplateType.MetadataTemplateParameterSymbol)linkedSymbol.templateParameters[ordinal])
            .AdditionalFlags();

        if (Interlocked.CompareExchange(
                ref _lazyAdditionalFlags,
                additionalFlags,
                TemplateMetadataWriter.TemplateParameterFlags.None)
                == TemplateMetadataWriter.TemplateParameterFlags.None) {
            Interlocked.Exchange(ref _lazyAdditionalFlagsAreRead, true);
        }
    }

    private void EnsureDefaultValueIsLoaded() {
        if (_lazyDefaultValueIsRead)
            return;

        if (containingModule.containingAssembly.templateMetadataReader
            .GetLinkedSymbol(_containingSymbol) is not ISymbolWithTemplates linkedSymbol) {
            Interlocked.Exchange(ref _lazyDefaultValueIsRead, true);
            return;
        }

        var defaultValue = ((PETemplateType.MetadataTemplateParameterSymbol)linkedSymbol.templateParameters[ordinal])
            .defaultValue;

        if (Interlocked.CompareExchange(ref _lazyDefaultValue, defaultValue, null) is null)
            Interlocked.Exchange(ref _lazyDefaultValueIsRead, true);
    }

    private ImmutableArray<TypeWithAnnotations> GetDeclaredConstraintTypes(
        ConsList<PETemplateParameterSymbol> inProgress) {
        if (_lazyDeclaredConstraintTypes.IsDefault) {
            ImmutableArray<TypeWithAnnotations> declaredConstraintTypes;

            var moduleSymbol = containingModule;
            var peModule = moduleSymbol.module;
            var constraints = GetConstraintHandleCollection(peModule);

            var hasUnmanagedModreqPattern = false;

            if (constraints.Count > 0) {
                var symbolsBuilder = ArrayBuilder<TypeWithAnnotations>.GetInstance();
                var tokenDecoder = GetDecoder(moduleSymbol);

                // TypeWithAnnotations bestObjectConstraint = default;

                var metadataReader = peModule.metadataReader;

                foreach (var constraintHandle in constraints) {
                    var type = GetConstraintTypeOrDefault(
                        moduleSymbol,
                        metadataReader,
                        tokenDecoder,
                        constraintHandle,
                        ref hasUnmanagedModreqPattern
                    );

                    if (type is null || !type.hasType)
                        continue;

                    // if (ConstraintsHelpers.IsObjectConstraint(type, ref bestObjectConstraint))
                    //     continue;

                    symbolsBuilder.Add(type);
                }

                // TODO
                // if (bestObjectConstraint.hasType) {
                //     if (ConstraintsHelpers.IsObjectConstraintSignificant(
                //         CalculateIsNotNullableFromNonTypeConstraints(),
                //         bestObjectConstraint)) {
                //         if (symbolsBuilder.Count != 0) {
                //             inProgress = inProgress.Prepend(this);

                //             foreach (var constraintType in symbolsBuilder) {
                //                 if (!ConstraintsHelpers.IsObjectConstraintSignificant(
                //                     IsNotNullableFromConstraintType(constraintType, inProgress, out _),
                //                     bestObjectConstraint)) {
                //                     bestObjectConstraint = default;
                //                     break;
                //                 }
                //             }
                //         }

                //         if (bestObjectConstraint.hasType)
                //             symbolsBuilder.Insert(0, bestObjectConstraint);
                //     }
                // }

                declaredConstraintTypes = symbolsBuilder.ToImmutableAndFree();
            } else {
                declaredConstraintTypes = [];
            }

            if (hasUnmanagedModreqPattern && (_flags & GenericParameterAttributes.NotNullableValueTypeConstraint) == 0
                || hasUnmanagedModreqPattern != peModule.HasIsUnmanagedAttribute(_handle)) {
                hasUnmanagedModreqPattern = false;
            }

            _lazyHasIsUnmanagedConstraint = hasUnmanagedModreqPattern.ToThreeState();
            ImmutableInterlocked.InterlockedInitialize(ref _lazyDeclaredConstraintTypes, declaredConstraintTypes);
        }

        return _lazyDeclaredConstraintTypes;
    }

    private ImmutableArray<MethodSymbol> GetDeclaredConstraintMethods(
        ConsList<PETemplateParameterSymbol> inProgress) {
        if (_lazyDeclaredConstraintMethods.IsDefault) {
            if (containingModule.containingAssembly.templateMetadataReader
                .GetLinkedSymbol(_containingSymbol) is not ISymbolWithTemplates linkedSymbol) {
                ImmutableInterlocked.InterlockedCompareExchange(ref _lazyDeclaredConstraintMethods, [], default);
                return _lazyDeclaredConstraintMethods;
            }

            var constraintMethods = ((PETemplateType.MetadataTemplateParameterSymbol)linkedSymbol
                .templateParameters[ordinal])
                .constraintMethods;

            ImmutableInterlocked.InterlockedCompareExchange(
                ref _lazyDeclaredConstraintMethods,
                constraintMethods,
                default
            );
        }

        return _lazyDeclaredConstraintMethods;
    }

    private MetadataDecoder GetDecoder(PEModuleSymbol moduleSymbol) {
        var tokenDecoder = _containingSymbol.kind == SymbolKind.Method
            ? new MetadataDecoder(moduleSymbol, (PEMethodSymbol)_containingSymbol)
            : new MetadataDecoder(moduleSymbol, (PENamedTypeSymbol)_containingSymbol);

        return tokenDecoder;
    }

    private TypeWithAnnotations GetConstraintTypeOrDefault(
        PEModuleSymbol moduleSymbol,
        MetadataReader metadataReader,
        MetadataDecoder tokenDecoder,
        GenericParameterConstraintHandle constraintHandle,
        ref bool hasUnmanagedModreqPattern) {
        var constraint = metadataReader.GetGenericParameterConstraint(constraintHandle);
        var typeSymbol = tokenDecoder.DecodeGenericParameterConstraint(constraint.Type, out var modifiers);

        if (!modifiers.IsDefaultOrEmpty && modifiers.Length > 1) {
            typeSymbol = new UnsupportedMetadataTypeSymbol();
        } else if (typeSymbol.specialType == SpecialType.ValueType) {
            if (!modifiers.IsDefaultOrEmpty) {
                var m = modifiers.Single();

                if (!m.isOptional && m.modifier.IsWellKnownTypeUnmanagedType())
                    hasUnmanagedModreqPattern = true;
                else
                    typeSymbol = new UnsupportedMetadataTypeSymbol();
            }

            if (typeSymbol.specialType == SpecialType.ValueType &&
                ((_flags & GenericParameterAttributes.NotNullableValueTypeConstraint) != 0)) {
                return default;
            }
        } else if (!modifiers.IsDefaultOrEmpty) {
            typeSymbol = new UnsupportedMetadataTypeSymbol();
        }

        var type = new TypeWithAnnotations(typeSymbol);
        type = NullableTypeDecoder.TransformType(type, constraintHandle, moduleSymbol, accessSymbol: _containingSymbol, nullableContext: _containingSymbol);
        type = TupleTypeDecoder.DecodeTupleTypesIfApplicable(type, constraintHandle, moduleSymbol);

        return type;
    }

    internal override ImmutableArray<NamedTypeSymbol> GetInterfaces(ConsList<TemplateParameterSymbol> inProgress) {
        var bounds = GetBounds(inProgress);
        return (bounds is not null) ? bounds.interfaces : [];
    }

    private GenericParameterConstraintHandleCollection GetConstraintHandleCollection(PEModule module) {
        GenericParameterConstraintHandleCollection constraints;

        try {
            constraints = module.metadataReader.GetGenericParameter(_handle).GetConstraints();
        } catch (BadImageFormatException) {
            constraints = default;
        }

        return constraints;
    }

    private GenericParameterConstraintHandleCollection GetConstraintHandleCollection() {
        return GetConstraintHandleCollection(containingModule.module);
    }

    internal override void EnsureConstraintsAreResolved() {
        if (!_lazyBounds.IsSet()) {
            var typeParameters = (_containingSymbol.kind == SymbolKind.Method)
                ? ((PEMethodSymbol)_containingSymbol).templateParameters
                : ((PENamedTypeSymbol)_containingSymbol).templateParameters;

            EnsureConstraintsAreResolved(typeParameters);
        }
    }

    internal override ImmutableArray<TypeWithAnnotations> GetConstraintTypes(
        ConsList<TemplateParameterSymbol> inProgress) {
        var bounds = GetBounds(inProgress);
        return (bounds is not null) ? bounds.constraintTypes : [];
    }

    internal override ImmutableArray<MethodSymbol> GetConstraintMethods(ConsList<TemplateParameterSymbol> inProgress) {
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
