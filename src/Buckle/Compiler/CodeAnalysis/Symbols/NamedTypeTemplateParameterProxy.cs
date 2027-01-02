using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Buckle.CodeAnalysis.Binding;
using Buckle.CodeAnalysis.Syntax;
using Buckle.CodeAnalysis.Text;
using Buckle.Utilities;

namespace Buckle.CodeAnalysis.Symbols;

internal sealed class NamedTypeTemplateParameterProxy : NamedTypeSymbol {
    private readonly TemplateParameterSymbol _templateParameterSymbol;

    internal NamedTypeTemplateParameterProxy(TemplateParameterSymbol templateParameterSymbol) {
        _templateParameterSymbol = templateParameterSymbol;
    }

    public override string name => _templateParameterSymbol.name;

    public override ImmutableArray<TemplateParameterSymbol> templateParameters => [];

    public override ImmutableArray<BoundExpression> templateConstraints => [];

    public override ImmutableArray<TypeOrConstant> templateArguments => [];

    public override int arity => 0;

    public override TypeKind typeKind => TypeKind.TemplateParameter;

    internal TemplateParameterSymbol templateParameter => _templateParameterSymbol;

    internal override bool mangleName => false;

    internal override IEnumerable<string> memberNames => [];

    internal override NamedTypeSymbol constructedFrom => this;

    internal override Accessibility declaredAccessibility => Accessibility.NotApplicable;

    internal override bool isInterface => false;

    internal override NamedTypeSymbol baseType => null;

    internal override bool isRefLikeType => false;

    internal override Symbol containingSymbol => _templateParameterSymbol.containingSymbol;

    internal override bool isStatic => false;

    internal override bool isAbstract => false;

    internal override bool isSealed => false;

    internal override SyntaxReference syntaxReference => _templateParameterSymbol.syntaxReference;

    internal override TextLocation location => _templateParameterSymbol.location;

    internal override ImmutableArray<string> GetAppliedConditionalSymbols() {
        return [];
    }

    internal override AttributeUsageInfo GetAttributeUsageInfo() {
        return default;
    }

    internal override NamedTypeSymbol GetDeclaredBaseType(ConsList<TypeSymbol> basesBeingResolved) {
        return null;
    }

    internal override ImmutableArray<NamedTypeSymbol> GetDeclaredInterfaces(ConsList<TypeSymbol> basesBeingResolved) {
        return [];
    }

    internal override ImmutableArray<Symbol> GetEarlyAttributeDecodingMembers(string name) {
        return [];
    }

    internal override ImmutableArray<Symbol> GetEarlyAttributeDecodingMembers() {
        return [];
    }

    internal override ImmutableArray<Symbol> GetMembers() {
        return _templateParameterSymbol.GetMembers();
    }

    internal override ImmutableArray<Symbol> GetMembers(string name) {
        return _templateParameterSymbol.GetMembers(name);
    }

    internal override ImmutableArray<NamedTypeSymbol> GetTypeMembers() {
        return [];
    }

    internal override ImmutableArray<NamedTypeSymbol> GetTypeMembers(ReadOnlyMemory<char> name) {
        return [];
    }

    internal override bool HasEntryTypeAttribute() {
        return false;
    }

    internal override ImmutableArray<NamedTypeSymbol> Interfaces(ConsList<TypeSymbol> basesBeingResolved = null) {
        return [];
    }

    internal override IEnumerable<(MethodSymbol Body, MethodSymbol Implemented)> SynthesizedInterfaceMethodImpls() {
        return SpecializedCollections.EmptyEnumerable<(MethodSymbol Body, MethodSymbol Implemented)>();
    }

    private protected override NamedTypeSymbol WithTupleDataCore(TupleExtraData newData) {
        throw ExceptionUtilities.Unreachable();
    }

    internal override bool Equals(TypeSymbol other, TypeCompareKind compareKind) {
        if (other is NamedTypeTemplateParameterProxy proxy)
            return _templateParameterSymbol.Equals(proxy._templateParameterSymbol, compareKind);
        else
            return _templateParameterSymbol.Equals(other, compareKind);
    }
}
