using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Buckle.CodeAnalysis;
using Buckle.CodeAnalysis.Binding;
using Buckle.CodeAnalysis.Symbols;
using Buckle.CodeAnalysis.Syntax;
using Buckle.CodeAnalysis.Text;
using Buckle.Utilities;
using Microsoft.CodeAnalysis.PooledObjects;

namespace Buckle.Libraries;

internal sealed class SynthesizedSimpleNamedTypeSymbol : NamedTypeSymbol {
    private readonly DeclarationModifiers _modifiers;

    internal SynthesizedSimpleNamedTypeSymbol(
        string name,
        TypeKind typeKind,
        NamedTypeSymbol baseType,
        DeclarationModifiers modifiers,
        Symbol earlyContainingSymbol,
        TypeWithAnnotations[] templateParameterTypes,
        SpecialType specialType = SpecialType.None,
        int? lookupPriority = null) {
        this.name = name;
        this.typeKind = typeKind;
        this.baseType = baseType;
        _modifiers = modifiers;
        containingSymbol = earlyContainingSymbol;
        this.specialType = specialType;

        var builder = ArrayBuilder<TemplateParameterSymbol>.GetInstance();

        for (var i = 0; i < templateParameterTypes.Length; i++) {
            var tName = templateParameterTypes.Length == 1 ? "T" : $"T{i + 1}";
            builder.Add(new SynthesizedTemplateParameterSymbol(this, templateParameterTypes[i], i, tName));
        }

        templateParameters = builder.ToImmutableAndFree();
        arity = templateParameters.Length;
        this.lookupPriority = lookupPriority;
    }

    public override string name { get; }

    public override ImmutableArray<TemplateParameterSymbol> templateParameters { get; }

    public override ImmutableArray<BoundExpression> templateConstraints => [];

    public override ImmutableArray<TypeOrConstant> templateArguments => GetTemplateParametersAsTemplateArguments();

    public override int arity { get; }

    public override SpecialType specialType { get; }

    public override TypeKind typeKind { get; }

    internal override int? lookupPriority { get; }

    internal override bool mangleName => false;

    internal override IEnumerable<string> memberNames => throw new InvalidOperationException();

    internal override NamedTypeSymbol constructedFrom => this;

    internal override Accessibility declaredAccessibility => ModifierHelpers.EffectiveAccessibility(_modifiers);

    internal override NamedTypeSymbol baseType { get; }

    internal override Symbol containingSymbol { get; }

    internal override bool isStatic => (_modifiers & DeclarationModifiers.Static) != 0;

    internal override bool isAbstract => (_modifiers & DeclarationModifiers.Abstract) != 0;

    internal override bool isSealed => (_modifiers & DeclarationModifiers.Sealed) != 0;

    internal override SyntaxReference syntaxReference => null;

    internal override TextLocation location => null;

    internal override bool isRefLikeType => false;

    internal override bool isInterface => false;

    internal override NamedTypeSymbol GetDeclaredBaseType(ConsList<TypeSymbol> basesBeingResolved) {
        return baseType;
    }

    internal override ImmutableArray<NamedTypeSymbol> Interfaces(ConsList<TypeSymbol> basesBeingResolved = null) {
        return [];
    }

    internal override ImmutableArray<NamedTypeSymbol> GetDeclaredInterfaces(ConsList<TypeSymbol> basesBeingResolved) {
        return [];
    }

    internal override ImmutableArray<Symbol> GetEarlyAttributeDecodingMembers() {
        return GetMembersUnordered();
    }

    internal override ImmutableArray<Symbol> GetEarlyAttributeDecodingMembers(string name) {
        return GetMembers(name);
    }

    internal override ImmutableArray<Symbol> GetMembers() {
        return [];
    }

    internal override ImmutableArray<Symbol> GetMembers(string name) {
        return [];
    }

    internal override ImmutableArray<NamedTypeSymbol> GetTypeMembers() {
        return [];
    }

    internal override ImmutableArray<NamedTypeSymbol> GetTypeMembers(ReadOnlyMemory<char> name) {
        return [];
    }

    internal override AttributeUsageInfo GetAttributeUsageInfo() {
        return AttributeUsageInfo.Null;
    }

    internal override bool HasEntryTypeAttribute() {
        return false;
    }

    private protected override NamedTypeSymbol WithTupleDataCore(TupleExtraData newData) {
        throw ExceptionUtilities.Unreachable();
    }

    internal sealed override IEnumerable<(MethodSymbol Body, MethodSymbol Implemented)> SynthesizedInterfaceMethodImpls() {
        return SpecializedCollections.EmptyEnumerable<(MethodSymbol Body, MethodSymbol Implemented)>();
    }

    internal override ImmutableArray<string> GetAppliedConditionalSymbols() {
        return [];
    }
}
