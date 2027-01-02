using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Buckle.Utilities;
using Microsoft.CodeAnalysis.PooledObjects;

namespace Buckle.CodeAnalysis.Symbols;

internal class TemplateMap {
    private static readonly TemplateMap _empty = new TemplateMap();
    private static Dictionary<TemplateParameterSymbol, TypeOrConstant> _emptyDictionary
        => new Dictionary<TemplateParameterSymbol, TypeOrConstant>(ReferenceEqualityComparer.Instance);

    internal static TemplateMap Empty => _empty;

    private protected readonly Dictionary<TemplateParameterSymbol, TypeOrConstant> _mapping;

    private TemplateMap() {
        _mapping = _emptyDictionary;
    }

    private protected TemplateMap(Dictionary<TemplateParameterSymbol, TypeOrConstant> mapping) {
        _mapping = new Dictionary<TemplateParameterSymbol, TypeOrConstant>(mapping, ReferenceEqualityComparer.Instance);
    }

    internal TemplateMap(ImmutableArray<TemplateParameterSymbol> from, ImmutableArray<TypeOrConstant> to) {
        _mapping = new Dictionary<TemplateParameterSymbol, TypeOrConstant>(ReferenceEqualityComparer.Instance);

        for (var i = 0; i < from.Length; i++) {
            var tp = from[i];
            var ta = to[i];
            _mapping.Add(tp, ta);
        }
    }

    internal TemplateMap(
        NamedTypeSymbol containingType,
        ImmutableArray<TemplateParameterSymbol> from,
        ImmutableArray<TypeOrConstant> to,
        IEqualityComparer<TemplateParameterSymbol> equalityComparer = null) {
        _mapping = ForType(containingType, equalityComparer);

        for (var i = 0; i < from.Length; i++) {
            var templateParameter = from[i];
            var templateArgument = to[i];

            if (templateArgument.type?.type?.Equals(templateParameter) != true)
                _mapping.Add(templateParameter, templateArgument);
        }
    }

    internal TemplateMap(ImmutableArray<TemplateParameterSymbol> from, ImmutableArray<TemplateParameterSymbol> to)
        : this(from, TemplateParametersAsTypeOrConstants(to)) { }

    internal Dictionary<TemplateParameterSymbol, TypeOrConstant> mapping => _mapping;

    private static Dictionary<TemplateParameterSymbol, TypeOrConstant> ForType(
        NamedTypeSymbol containingType,
        IEqualityComparer<TemplateParameterSymbol> equalityComparer) {
        return containingType is SubstitutedNamedTypeSymbol substituted
            ? new Dictionary<TemplateParameterSymbol, TypeOrConstant>(
                substituted.templateSubstitution._mapping, equalityComparer ?? ReferenceEqualityComparer.Instance)
            : new Dictionary<TemplateParameterSymbol, TypeOrConstant>(equalityComparer ?? ReferenceEqualityComparer.Instance);
    }

    internal ImmutableArray<TemplateParameterSymbol> SubstituteTemplateParameters(
        ImmutableArray<TemplateParameterSymbol> original) {
        return original.SelectAsArray(
            (tp, m) => (TemplateParameterSymbol)m.SubstituteTemplateParameter(tp).type.type, this
        );
    }

    internal TypeOrConstant SubstituteTemplateParameter(TemplateParameterSymbol templateParameter) {
        if (_mapping.TryGetValue(templateParameter, out var result))
            return result;

        return new TypeOrConstant(templateParameter);
    }

    internal TypeOrConstant SubstituteType(TypeSymbol previous) {
        if (previous is null)
            return null;

        TypeSymbol result;

        switch (previous.kind) {
            case SymbolKind.NamedType:
                result = SubstituteNamedType((NamedTypeSymbol)previous);
                break;
            case SymbolKind.TemplateParameter:
                return SubstituteTemplateParameter((TemplateParameterSymbol)previous);
            case SymbolKind.ArrayType:
                result = SubstituteArrayType((ArrayTypeSymbol)previous);
                break;
            case SymbolKind.PointerType:
                result = SubstitutePointerType((PointerTypeSymbol)previous);
                break;
            case SymbolKind.FunctionPointerType:
                result = SubstituteFunctionPointerType((FunctionPointerTypeSymbol)previous);
                break;
            case SymbolKind.FunctionType:
                result = SubstituteFunctionType((FunctionTypeSymbol)previous);
                break;
            case SymbolKind.ErrorType:
                return ((ErrorTypeSymbol)previous).Substitute(this);
            default:
                result = previous;
                break;
        }

        return new TypeOrConstant(result);
    }

    internal ImmutableArray<TypeOrConstant> SubstituteTypes(ImmutableArray<TypeWithAnnotations> original) {
        if (original.IsDefault)
            return default;

        var result = ArrayBuilder<TypeOrConstant>.GetInstance(original.Length);

        foreach (var type in original)
            result.Add(SubstituteType(type));

        return result.ToImmutableAndFree();
    }

    internal TypeOrConstant SubstituteType(TypeWithAnnotations previous) {
        return previous.SubstituteType(this);
    }

    internal ImmutableArray<NamedTypeSymbol> SubstituteNamedTypes(ImmutableArray<NamedTypeSymbol> original) {
        NamedTypeSymbol[] result = null;

        for (var i = 0; i < original.Length; i++) {
            var t = original[i];
            var substituted = SubstituteNamedType(t);

            if (!ReferenceEquals(substituted, t)) {
                if (result is null) {
                    result = new NamedTypeSymbol[original.Length];

                    for (var j = 0; j < i; j++)
                        result[j] = original[j];
                }
            }

            result?[i] = substituted;
        }

        return result is not null ? ImmutableCollectionsMarshal.AsImmutableArray(result) : original;
    }

    internal ArrayTypeSymbol SubstituteArrayType(ArrayTypeSymbol previous) {
        var oldElement = previous.elementTypeWithAnnotations;
        var element = oldElement.SubstituteType(this).type;

        if (element.IsSameAs(oldElement))
            return previous;

        if (previous.isSZArray) {
            var interfaces = previous.Interfaces();
            Debug.Assert(0 <= interfaces.Length && interfaces.Length <= 2);

            if (interfaces.Length == 1) {
                Debug.Assert(interfaces[0] is not null);
                interfaces = [SubstituteNamedType(interfaces[0])];
            } else if (interfaces.Length == 2) {
                Debug.Assert(interfaces[0] is not null);
                interfaces = [SubstituteNamedType(interfaces[0]), SubstituteNamedType(interfaces[1])];
            } else if (interfaces.Length != 0) {
                throw ExceptionUtilities.Unreachable();
            }

            return ArrayTypeSymbol.CreateSZArray(element, previous.baseType, interfaces);
        }

        return ArrayTypeSymbol.CreateMDArray(
            element,
            previous.rank,
            previous.sizes,
            previous.lowerBounds,
            previous.baseType
        );
    }

    internal NamedTypeSymbol SubstituteNamedType(NamedTypeSymbol previous) {
        if (previous is null)
            return null;

        var oldConstructedFrom = previous.constructedFrom;
        var newConstructedFrom = SubstituteTypeDeclaration(oldConstructedFrom);

        var oldTemplateArguments = previous.templateArguments;
        var changed = !ReferenceEquals(oldConstructedFrom, newConstructedFrom);
        var newTypeArguments = ArrayBuilder<TypeOrConstant>.GetInstance(oldTemplateArguments.Length);

        for (var i = 0; i < oldTemplateArguments.Length; i++) {
            var oldArgument = oldTemplateArguments[i];
            var newArgument = oldArgument.Substitute(this);

            if (!changed && !oldArgument.IsSameAs(newArgument))
                changed = true;

            newTypeArguments.Add(newArgument);
        }

        if (!changed)
            return previous;

        return newConstructedFrom.ConstructIfGeneric(newTypeArguments.ToImmutableAndFree()).WithTupleDataFrom(previous);
    }

    private PointerTypeSymbol SubstitutePointerType(PointerTypeSymbol t) {
        var oldPointedAtType = t.pointedAtTypeWithAnnotations;
        var pointedAtType = oldPointedAtType.SubstituteType(this).type;

        if (pointedAtType.IsSameAs(oldPointedAtType))
            return t;

        return new PointerTypeSymbol(pointedAtType);
    }

    internal void SubstituteConstraintTypesDistinctWithoutModifiers(
        ImmutableArray<TypeWithAnnotations> original,
        ArrayBuilder<TypeWithAnnotations> result) {
        if (original.Length == 0) {
            return;
        } else if (original.Length == 1) {
            var type = original[0];
            result.Add(SubstituteType(type).type);
        } else {
            var map = PooledDictionary<TypeSymbol, int>.GetInstance();

            foreach (var type in original) {
                var substituted = SubstituteType(type).type;

                if (!map.TryGetValue(substituted.type, out var mergeWith)) {
                    map.Add(substituted.type, result.Count);
                    result.Add(substituted);
                } else {
                    result[mergeWith] = substituted.isNullable ? result[mergeWith] : substituted;
                }
            }

            map.Free();
        }
    }

    internal void SubstituteConstraintMethodsDistinct(
        ImmutableArray<MethodSymbol> original,
        ArrayBuilder<MethodSymbol> result) {
        if (original.Length == 0) {
            return;
        } else if (original.Length == 1) {
            var method = original[0];
            result.Add(SubstituteMethod(method));
        } else {
            var map = PooledDictionary<MethodSymbol, int>.GetInstance();

            foreach (var method in original) {
                var substituted = SubstituteMethod(method);

                if (!map.TryGetValue(substituted, out var mergeWith)) {
                    map.Add(substituted, result.Count);
                    result.Add(substituted);
                } else {
                    result[mergeWith] = substituted;
                }
            }

            map.Free();
        }

        MethodSymbol SubstituteMethod(MethodSymbol method) {
            return new SubstitutedMethodSymbol(method.containingType, this, method);
        }
    }

    internal NamedTypeSymbol SubstituteTypeDeclaration(NamedTypeSymbol previous) {
        var newContainingType = SubstituteNamedType(previous.containingType);

        if ((object)newContainingType is null)
            return previous;

        return previous.originalDefinition.AsMember(newContainingType);
    }

    internal TemplateMap WithAlphaRename(
        MethodSymbol oldOwner,
        Symbol newOwner,
        out ImmutableArray<TemplateParameterSymbol> newTemplateParameters) {
        return WithAlphaRename(oldOwner.originalDefinition.templateParameters, newOwner, out newTemplateParameters);
    }

    internal TemplateMap WithAlphaRename(
        NamedTypeSymbol oldOwner,
        NamedTypeSymbol newOwner,
        out ImmutableArray<TemplateParameterSymbol> newTemplateParameters) {
        return WithAlphaRename(oldOwner.originalDefinition.templateParameters, newOwner, out newTemplateParameters);
    }

    internal TemplateMap WithAlphaRename(
        ImmutableArray<TemplateParameterSymbol> oldTemplateParameters,
        Symbol newOwner,
        out ImmutableArray<TemplateParameterSymbol> newTemplateParameters) {
        if (oldTemplateParameters.Length == 0) {
            newTemplateParameters = [];
            return this;
        }

        var result = new TemplateMap(_mapping);
        var newTypeParametersBuilder = ArrayBuilder<TemplateParameterSymbol>.GetInstance();

        var isSynthesized = !ReferenceEquals(
            oldTemplateParameters[0].containingSymbol.originalDefinition,
            newOwner.originalDefinition
        );

        var ordinal = 0;

        foreach (var templateParameter in oldTemplateParameters) {
            var newTemplateParameter = isSynthesized
                ? new SynthesizedSubstitutedTemplateParameterSymbol(newOwner, result, templateParameter, ordinal)
                : new SubstitutedTemplateParameterSymbol(newOwner, result, templateParameter, ordinal);

            result._mapping.Add(templateParameter, new TypeOrConstant(newTemplateParameter));
            newTypeParametersBuilder.Add(newTemplateParameter);
            ordinal++;
        }

        newTemplateParameters = newTypeParametersBuilder.ToImmutableAndFree();
        return result;
    }

    internal static ImmutableArray<TemplateParameterSymbol> ConcatMethodTemplateParameters(
        MethodSymbol oldOwner,
        MethodSymbol stopAt) {
        var parameters = ArrayBuilder<TemplateParameterSymbol>.GetInstance();

        while (oldOwner is not null && oldOwner != stopAt) {
            var currentParameters = oldOwner.originalDefinition.templateParameters;

            for (var i = currentParameters.Length - 1; i >= 0; i--)
                parameters.Add(currentParameters[i]);

            oldOwner = oldOwner.containingSymbol.originalDefinition as MethodSymbol;
        }

        parameters.ReverseContents();

        return parameters.ToImmutableAndFree();
    }

    internal TemplateMap WithConcatAlphaRename(
        MethodSymbol oldOwner,
        Symbol newOwner,
        out ImmutableArray<TemplateParameterSymbol> newTypeParameters,
        out ImmutableArray<TemplateParameterSymbol> oldTypeParameters,
        MethodSymbol stopAt = null) {
        var parameters = ArrayBuilder<TemplateParameterSymbol>.GetInstance();

        while (oldOwner is not null && oldOwner != stopAt) {
            var currentParameters = oldOwner.originalDefinition.templateParameters;

            for (var i = currentParameters.Length - 1; i >= 0; i--)
                parameters.Add(currentParameters[i]);

            oldOwner = oldOwner.containingSymbol.originalDefinition as MethodSymbol;
        }

        parameters.ReverseContents();

        oldTypeParameters = parameters.ToImmutableAndFree();
        return WithAlphaRename(oldTypeParameters, newOwner, out newTypeParameters);
    }

    internal static ImmutableArray<TypeOrConstant> TemplateParametersAsTypeOrConstants(
        ImmutableArray<TemplateParameterSymbol> templateParameters) {
        return templateParameters.SelectAsArray(static (tp) => new TypeOrConstant(tp));
    }

    private FunctionPointerTypeSymbol SubstituteFunctionPointerType(FunctionPointerTypeSymbol f) {
        var substitutedReturnType = f.signature.returnTypeWithAnnotations.SubstituteType(this).type;

        var parameterTypesWithAnnotations = f.signature.parameterTypesWithAnnotations;
        var substitutedParamTypes = SubstituteTypes(parameterTypesWithAnnotations);

        if (!CollectionsEqual(substitutedParamTypes, parameterTypesWithAnnotations) ||
            !f.signature.returnTypeWithAnnotations.IsSameAs(substitutedReturnType)) {
            f = f.SubstituteTypeSymbol(substitutedReturnType, substitutedParamTypes);
        }

        return f;
    }

    private FunctionTypeSymbol SubstituteFunctionType(FunctionTypeSymbol f) {
        var substitutedReturnType = f.signature.returnTypeWithAnnotations.SubstituteType(this).type;

        var parameterTypesWithAnnotations = f.signature.parameterTypesWithAnnotations;
        var substitutedParamTypes = SubstituteTypes(parameterTypesWithAnnotations);

        if (!CollectionsEqual(substitutedParamTypes, parameterTypesWithAnnotations) ||
            !f.signature.returnTypeWithAnnotations.IsSameAs(substitutedReturnType)) {
            f = f.SubstituteTypeSymbol(substitutedReturnType, substitutedParamTypes);
        }

        return f;
    }

    private static bool CollectionsEqual(
        ImmutableArray<TypeOrConstant> collection1,
        ImmutableArray<TypeWithAnnotations> collection2) {
        if (collection1.Length != collection2.Length)
            return false;

        for (var i = 0; i < collection1.Length; i++) {
            var typeOrConstant = collection1[i];
            var typeWithAnnotations = collection2[i];

            if (!typeOrConstant.isType)
                return false;

            if (!typeOrConstant.type.Equals(typeWithAnnotations))
                return false;
        }

        return true;
    }
}
