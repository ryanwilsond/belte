using System.Collections.Immutable;
using System.Diagnostics;
using Buckle.CodeAnalysis.Display;
using Buckle.Libraries;
using Buckle.Utilities;

namespace Buckle.CodeAnalysis.Symbols;

/// <summary>
/// A type symbol with null clarification.
/// </summary>
[DebuggerDisplay("{GetDebuggerDisplay(), nq}")]
internal sealed partial class TypeWithAnnotations {
    internal TypeWithAnnotations(TypeSymbol underlyingType, bool isNullable) {
        type = underlyingType;
        this.isNullable = isNullable;
        Debug.Assert(underlyingType is null || underlyingType.IsNullableType() == isNullable);
    }

    internal TypeWithAnnotations(TypeSymbol underlyingType) {
        type = underlyingType;
        isNullable = type.IsNullableType();
    }

    internal TypeSymbol type { get; }

    internal bool isNullable { get; }

    internal bool hasType => type is not null;

    internal TypeKind typeKind => type.typeKind;

    internal SpecialType specialType => type.specialType;

    internal bool isStatic => type.isStatic;

    internal TypeSymbol nullableUnderlyingTypeOrSelf => type.StrippedType();

    internal bool IsSameAs(TypeWithAnnotations other) {
        return ReferenceEquals(type, other.type) && isNullable == other.isNullable;
    }

    internal bool IsNullableType() {
        return type.IsNullableType();
    }

    internal bool IsVoidType() {
        return type.IsVoidType();
    }

    internal bool IsAtLeastAsVisibleAs(Symbol symbol) {
        return type.IsAtLeastAsVisibleAs(symbol);
    }

    internal TypeWithAnnotations SetIsAnnotated() {
        var newType = CorLibrary.Instance.GetSpecialType(SpecialType.Nullable)
            .Construct([new TypeOrConstant(type, false)]);

        return new TypeWithAnnotations(newType, true);
    }

    internal TypeOrConstant SubstituteType(TemplateMap templateMap) {
        var typeSymbol = type.StrippedType();
        var newTypeOrConstant = templateMap.SubstituteType(typeSymbol);

        if (newTypeOrConstant.isConstant)
            return newTypeOrConstant;

        var newType = newTypeOrConstant.type;

        if (type.IsNullableType() && !newType.IsNullableType())
            newType = newType.SetIsAnnotated();

        if (!typeSymbol.IsTemplateParameter()) {
            if (typeSymbol.Equals(newType.type, TypeCompareKind.ConsiderEverything))
                return new TypeOrConstant(this, newTypeOrConstant.isTemplateSpecializedType);
            else if (typeSymbol.IsNullableType() && isNullable)
                return new TypeOrConstant(newType, newTypeOrConstant.isTemplateSpecializedType);

            return new TypeOrConstant(
                newType.type,
                isNullable,
                newTypeOrConstant.isTemplateSpecializedType
            );
        }

        if ((object)newType == typeSymbol.CastToTemplateParameter())
            return new TypeOrConstant(this, newTypeOrConstant.isTemplateSpecializedType);
        else if ((object)this == typeSymbol.CastToTemplateParameter())
            return new TypeOrConstant(newType, newTypeOrConstant.isTemplateSpecializedType);

        return new TypeOrConstant(
            newType.type,
            isNullable || newType.isNullable,
            newTypeOrConstant.isTemplateSpecializedType
        );
    }

    internal bool ApplyNullableTransforms(
        byte defaultTransformFlag,
        ImmutableArray<byte> transforms,
        ref int position,
        out TypeWithAnnotations result,
        bool isBelteMode) {
        result = this;

        var oldTypeSymbol = type;
        byte transformFlag;

        // if (CodeGenerator.IsValueType(oldTypeSymbol))
        //     transformFlag = NullableContextExtensions.ObliviousAttributeValue;
        if (transforms.IsDefault)
            transformFlag = defaultTransformFlag;
        else if (position < transforms.Length)
            transformFlag = transforms[position++];
        else
            // TODO Always annotate?
            // return false;
            transformFlag = defaultTransformFlag;

        if (!oldTypeSymbol.ApplyNullableTransforms(
                defaultTransformFlag,
                transforms,
                ref position,
                out var newTypeSymbol,
                isBelteMode)) {
            return false;
        }

        // var newTypeSymbol = new TypeWithAnnotations(oldTypeSymbol, true).SetIsAnnotated().type;

        if ((object)oldTypeSymbol != newTypeSymbol)
            result = new TypeWithAnnotations(newTypeSymbol, result.isNullable);

        if (result.specialType == SpecialType.Void)
            return true;

        if (isBelteMode) {
            switch (transformFlag) {
                case 0:
                    result = ShouldLift(result.type)
                        ? result.SetIsAnnotated()
                        : new TypeWithAnnotations(result.nullableUnderlyingTypeOrSelf);

                    break;
                case 1:
                    Debug.Assert(!result.IsNullableType());
                    break;
                default:
                    throw ExceptionUtilities.UnexpectedValue(transformFlag);
            }
        } else {
            // TODO Currently we don't "trust" C# nullability attributes and always treat them as nullable
            // Maybe if one day the C# compiler enforces nullability as errors instead of warnings we can actually
            // use them
            switch (transformFlag) {
                case NullableContextExtensions.AnnotatedAttributeValue:
                    result = result.isNullable
                        ? result
                        : ShouldLift(result.type)
                            ? result.SetIsAnnotated()
                            : result;

                    break;
                case NullableContextExtensions.NotAnnotatedAttributeValue:
                    result = ShouldLift(result.type)
                        ? result.SetIsAnnotated()
                        : new TypeWithAnnotations(result.nullableUnderlyingTypeOrSelf);

                    break;
                default:
                    result = ShouldLift(result.type) ? result.SetIsAnnotated() : result;
                    break;
                    // result = this;
                    // return false;
            }
        }

        return true;

        static bool ShouldLift(TypeSymbol type) {
            // TODO TemplateParameters or Interfaces?
            // Lifting TemplateParameters seems to cause problems where Nullable<type> T substitutes into Nullable<T> T instead of T T
            // e.g. `List<T>.Add(T)` with `int` becomes `List<int>.Add(Nullable<int>)` which is incorrect
            // Interfaces also cause problems with template parameters so need to double check that
            // return type.typeKind is TypeKind.Class or TypeKind.Array/* or TypeKind.TemplateParameter*/;

            if (type.IsTemplateParameter())
                return false;

            return type.isReferenceType;
        }
    }

    public string ToDisplayString(SymbolDisplayFormat format = null) {
        var emittedType = type.ToDisplayString(format);

        if (isNullable)
            return string.Concat(emittedType, "?");

        return emittedType;
    }

    public bool Equals(TypeWithAnnotations other) {
        return Equals(other, TypeCompareKind.ConsiderEverything);
    }

    public bool Equals(TypeWithAnnotations other, TypeCompareKind compareKind) {
        if (IsSameAs(other))
            return true;

        if (type is null) {
            if (other.type is not null)
                return false;
        } else if (other.type is null || !type.Equals(other.type, compareKind)) {
            return false;
        }

        if ((compareKind & TypeCompareKind.RuntimeTypeComparison) == 0)
            return isNullable == other.isNullable;
        else
            return true;
    }

    public override int GetHashCode() {
        if (type is null)
            return 0;

        return type.GetHashCode();
    }

    private string GetDebuggerDisplay() {
        return !hasType ? "<null>" : ToDisplayString(SymbolDisplayFormat.ErrorMessageFormat);
    }
}
