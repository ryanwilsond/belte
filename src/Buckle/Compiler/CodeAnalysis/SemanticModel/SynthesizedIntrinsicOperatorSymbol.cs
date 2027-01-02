using System;
using System.Collections.Immutable;
using System.Diagnostics;
using Buckle.CodeAnalysis.Binding;
using Buckle.CodeAnalysis.Syntax;
using Buckle.CodeAnalysis.Text;
using Buckle.Utilities;

namespace Buckle.CodeAnalysis.Symbols;

internal sealed partial class SynthesizedIntrinsicOperatorSymbol : MethodSymbol {
    private readonly TypeSymbol _containingType;
    private readonly string _name;
    private readonly ImmutableArray<ParameterSymbol> _parameters;
    private readonly TypeSymbol _returnType;

    internal SynthesizedIntrinsicOperatorSymbol(
        TypeSymbol leftType,
        string name,
        TypeSymbol rightType,
        TypeSymbol returnType) {
        if (leftType.Equals(rightType, TypeCompareKind.IgnoreArraySizesAndLowerBounds)) {
            _containingType = leftType;
        } else if (rightType.Equals(returnType, TypeCompareKind.IgnoreArraySizesAndLowerBounds)) {
            _containingType = rightType;
        } else {
            Debug.Assert(leftType.Equals(returnType, TypeCompareKind.IgnoreArraySizesAndLowerBounds));
            _containingType = leftType;
        }

        _name = name;
        _returnType = returnType;

        _parameters = [
            new SynthesizedOperatorParameterSymbol(this, leftType, 0, "left"),
            new SynthesizedOperatorParameterSymbol(this, rightType, 1, "right"),
        ];
    }

    internal SynthesizedIntrinsicOperatorSymbol(TypeSymbol container, string name, TypeSymbol returnType) {
        _containingType = container;
        _name = name;
        _returnType = returnType;
        _parameters = ImmutableArray.Create<ParameterSymbol>(new SynthesizedOperatorParameterSymbol(this, container, 0, "value"));
    }

    public override string name => _name;

    public override MethodKind methodKind => MethodKind.Operator;

    internal override bool isImplicitlyDeclared => true;

    internal override Compilation declaringCompilation => null;

    internal override bool isMetadataFinal => false;

    public override int arity => 0;

    internal override bool hasSpecialName => true;

    internal override bool IsMetadataVirtual(bool forceComplete = false) {
        return false;
    }

    internal override DllImportData GetDllImportData() {
        return null;
    }

    internal override bool hidesBaseMethodsByName => false;

    public override bool returnsVoid => false;

    public override RefKind refKind => RefKind.None;

    internal override TypeWithAnnotations returnTypeWithAnnotations => new TypeWithAnnotations(_returnType);

    public override ImmutableArray<TypeOrConstant> templateArguments => [];

    public override ImmutableArray<TemplateParameterSymbol> templateParameters => [];

    public override ImmutableArray<BoundExpression> templateConstraints => [];

    internal override ImmutableArray<ParameterSymbol> parameters => _parameters;

    internal override bool hasMustUseReturnValueAttribute => false;

    internal override bool hasUnscopedRefAttribute => false;

    internal override ImmutableArray<MethodSymbol> explicitInterfaceImplementations => [];

    internal override bool isDeclaredConst => false;

    public override Symbol associatedSymbol => null;

    internal override ImmutableArray<string> GetAppliedConditionalSymbols() {
        return [];
    }

    internal override CallingConvention callingConvention => CallingConvention.Default;

    internal override Symbol containingSymbol => _containingType;

    internal override NamedTypeSymbol containingType => _containingType as NamedTypeSymbol;

    internal override ImmutableArray<TextLocation> locations => [];

    internal override TextLocation location => null;

    internal override ImmutableArray<SyntaxReference> declaringSyntaxReferences => [];

    internal override SyntaxReference syntaxReference => null;

    internal override Accessibility declaredAccessibility => Accessibility.Internal;

    internal override bool isStatic => true;

    internal override bool isVirtual => false;

    internal override bool isOverride => false;

    internal override bool isAbstract => false;

    internal override bool isSealed => false;

    internal override bool isExtern => false;

    internal sealed override UnmanagedCallersOnlyAttributeData GetUnmanagedCallersOnlyAttributeData(bool forceComplete) => null;

    internal override int CalculateLocalSyntaxOffset(int localPosition, SyntaxTree localTree) {
        throw ExceptionUtilities.Unreachable();
    }

    internal override bool Equals(Symbol obj, TypeCompareKind compareKind) {
        if (obj == (object)this)
            return true;

        if (obj is not SynthesizedIntrinsicOperatorSymbol other)
            return false;

        if (_parameters.Length == other._parameters.Length &&
            string.Equals(_name, other._name, StringComparison.Ordinal) &&
            TypeSymbol.Equals(_containingType, other._containingType, compareKind) &&
            TypeSymbol.Equals(_returnType, other._returnType, compareKind)) {

            for (var i = 0; i < _parameters.Length; i++) {
                if (!TypeSymbol.Equals(_parameters[i].type, other._parameters[i].type, compareKind))
                    return false;
            }

            return true;
        }

        return false;
    }

    public override int GetHashCode() {
        return Hash.Combine(_name, Hash.Combine(_containingType, _parameters.Length));
    }
}
