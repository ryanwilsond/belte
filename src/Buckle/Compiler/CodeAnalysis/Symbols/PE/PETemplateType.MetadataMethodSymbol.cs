using System;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using Buckle.CodeAnalysis.Binding;
using Buckle.CodeAnalysis.Syntax;
using Buckle.CodeAnalysis.Text;
using Buckle.Utilities;
using Microsoft.CodeAnalysis.PooledObjects;
using TemplateMethodDecoder = Buckle.CodeAnalysis.TemplateMetadataReader.TemplateMetadata.TemplateMethodDecoder;

namespace Buckle.CodeAnalysis.Symbols;

internal sealed partial class PETemplateType {
    internal sealed class MetadataMethodSymbol : MethodSymbol {
        private readonly TemplateMethodDecoder _decoder;
        private readonly string _name;
        private readonly ushort _arity;
        private readonly NamedTypeSymbol _containingType;
        private readonly TemplateMetadataWriter.ReturnFlags _returnFlags;
        private readonly TypeWithAnnotations _returnType;
        private readonly MethodAttributes _flags;
        private readonly TemplateMetadataWriter.MethodFlags _additionalFlags;
        private readonly CallingConvention _callingConvention;

        private Symbol _associatedSymbol;
        private ImmutableArray<AttributeData> _lazyAttributes;
        private ImmutableArray<AttributeData> _lazyReturnAttributes;
        private bool _lazyMethodKindIsPopulated;
        private MethodKind _lazyMethodKind;
        private ImmutableArray<TemplateParameterSymbol> _lazyTemplateParameters;
        private ImmutableArray<BoundExpression> _lazyTemplateConstraints;
        private ImmutableArray<ParameterSymbol> _lazyParameters;
        private int _lazyIsPure;
        private int _lazyIsNoThrow;
        private int _lazyIsNoAlloc;
        private ImmutableArray<string> _lazyConditionalSymbols;

        private bool _lazyMethodBodyIsPopulated;
        private BoundBlockStatement _lazyMethodBody;

        private readonly MethodSymbol _methodToLink;

        internal MetadataMethodSymbol(NamedTypeSymbol containingType, TemplateMethodDecoder decoder) {
            Debug.Assert(containingType is PETemplateType or NamedTypeTemplateParameterProxy);
            decoder.SetEnclosingContext(this);
            _containingType = containingType;
            _decoder = decoder;
            _name = decoder.GetMetadataName();
            _returnFlags = decoder.GetReturnFlags();
            _flags = decoder.GetFlags();
            _arity = decoder.GetArity();
            _additionalFlags = decoder.GetAdditionalFlags();
            _callingConvention = decoder.GetCallingConvention();
            _returnType = new TypeWithAnnotations(decoder.GetReturnType());
        }

        internal MetadataMethodSymbol(
            NamedTypeSymbol containingType,
            TemplateMethodDecoder decoder,
            TypeSymbol typeToLink)
            : this(containingType, decoder) {
            var candidates = typeToLink.GetMembers(_name);

            foreach (var candidate in candidates) {
                if (candidate is not MethodSymbol m)
                    continue;

                if (m.arity != _arity ||
                    m.returnsByRef != returnsByRef ||
                    !m.returnType.Equals(_returnType.type, TypeCompareKind.ConsiderEverything)) {
                    continue;
                }

                if (m.parameterCount != parameterCount)
                    continue;

                var sameSignature = true;

                for (var i = 0; i < m.parameterCount; i++) {
                    var param1 = m.parameters[i];
                    var param2 = parameters[i];

                    if (!param1.type.Equals(param2.type, TypeCompareKind.ConsiderEverything)) {
                        sameSignature = false;
                        break;
                    }
                }

                if (sameSignature) {
                    _methodToLink = m;
                    break;
                }
            }

            Debug.Assert(_methodToLink is not null);
        }

        public override int arity => _arity;

        public override string name => _name;

        public override RefKind refKind
            => (_returnFlags & TemplateMetadataWriter.ReturnFlags.ByRef) != 0 ? RefKind.Ref : RefKind.None;

        public override bool returnsVoid => returnType.IsVoidType();

        public override ImmutableArray<BoundExpression> templateConstraints {
            get {
                EnsureTemplateConstraintsAreLoaded();
                return _lazyTemplateConstraints;
            }
        }

        public override ImmutableArray<TemplateParameterSymbol> templateParameters
            => EnsureTemplateParametersAreLoaded();

        public override ImmutableArray<TypeOrConstant> templateArguments
            => isTemplateMethod ? GetTemplateParametersAsTemplateArguments() : [];

        public override MethodKind methodKind {
            get {
                if (!_lazyMethodKindIsPopulated) {
                    ComputeMethodKind();
                    Debug.Assert(_lazyMethodKindIsPopulated);
                }

                return _lazyMethodKind;
            }
        }

        public sealed override Symbol associatedSymbol => _associatedSymbol;

        internal override Symbol containingSymbol => _containingType;

        internal override NamedTypeSymbol containingType => _containingType;

        internal override ImmutableArray<ParameterSymbol> parameters => EnsureParametersAreLoaded();

        internal override TypeWithAnnotations returnTypeWithAnnotations => _returnType;

        internal override MethodSymbol originalDefinition => _methodToLink ?? base.originalDefinition;

        internal override ModuleSymbol containingModule => _containingType.containingModule;

        internal override bool hasSpecialName => HasFlag(MethodAttributes.SpecialName);

        internal override bool hasRuntimeSpecialName => HasFlag(MethodAttributes.RTSpecialName);

        internal override bool isExtern => HasFlag(MethodAttributes.PinvokeImpl);

        internal MethodAttributes flags => (MethodAttributes)_flags;

        internal override ImmutableArray<TextLocation> locations
            => ((PEModuleSymbol)_containingType.containingModule)
                .metadataLocation.Cast<MetadataLocation, TextLocation>();

        internal override ImmutableArray<SyntaxReference> declaringSyntaxReferences => [];

        internal override TextLocation location => locations[0];

        internal override SyntaxReference syntaxReference => null;

        internal override bool isAbstract => HasFlag(MethodAttributes.Abstract);

        internal override bool isVirtual
            => IsMetadataVirtual() && !_isFinalizer && !isMetadataFinal && !isAbstract &&
                (_containingType.isInterface ? (isStatic || IsMetadataNewSlot()) : !isOverride);

        internal override bool isOverride
            => !_containingType.isInterface &&
                IsMetadataVirtual() && !_isFinalizer &&
                ((!IsMetadataNewSlot() && _containingType.baseType is not null) || _isExplicitClassOverride);

        internal override bool isStatic => HasFlag(MethodAttributes.Static);

        private bool _isExplicitClassOverride {
            get {
                // TODO
                return false;
            }
        }

        internal override ImmutableArray<MethodSymbol> explicitInterfaceImplementations {
            get {
                // TODO
                return [];
            }
        }

        internal override bool hidesBaseMethodsByName => !HasFlag(MethodAttributes.HideBySig);

        internal override CallingConvention callingConvention => _callingConvention;

        private bool _isFinalizer => methodKind == MethodKind.Finalizer;

        internal override Accessibility declaredAccessibility {
            get {
                return (object)(flags & MethodAttributes.MemberAccessMask) switch {
                    MethodAttributes.Assembly => Accessibility.Internal,
                    MethodAttributes.FamORAssem => Accessibility.InternalOrProtected,
                    MethodAttributes.FamANDAssem => Accessibility.InternalAndProtected,
                    MethodAttributes.Private or MethodAttributes.PrivateScope => Accessibility.Private,
                    MethodAttributes.Public => Accessibility.Public,
                    MethodAttributes.Family => Accessibility.Protected,
                    _ => Accessibility.Private,
                };
            }
        }

        internal override OverriddenOrHiddenMembersResult overriddenOrHiddenMembers {
            get {
                // TODO
                return null;
            }
        }

        internal override bool hasMustUseReturnValueAttribute => false;

        internal sealed override bool hasUnscopedRefAttribute {
            get {
                // TODO
                return false;
            }
        }

        internal override bool isDeclaredConst {
            get {
                // TODO
                return false;
            }
        }

        internal override bool isSealed
            => isMetadataFinal &&
                (_containingType.isInterface
                    ? isAbstract && IsMetadataVirtual() && !IsMetadataNewSlot()
                    : !isAbstract && isOverride);

        internal override bool isMetadataFinal => HasFlag(MethodAttributes.Final);

        internal override int parameterCount => _decoder.GetParameterCount();

        internal override bool isPure {
            get {
                _ = GetAttributes();
                Debug.Assert(_lazyIsPure != (int)ThreeState.Unknown);
                return _lazyIsPure == (int)ThreeState.True;
            }
        }

        internal override bool isNoThrow {
            get {
                _ = GetAttributes();
                Debug.Assert(_lazyIsNoThrow != (int)ThreeState.Unknown);
                return _lazyIsNoThrow == (int)ThreeState.True;
            }
        }

        internal override bool isNoAlloc {
            get {
                _ = GetAttributes();
                Debug.Assert(_lazyIsNoAlloc != (int)ThreeState.Unknown);
                return _lazyIsNoAlloc == (int)ThreeState.True;
            }
        }

        internal override bool shouldExpand => false;

        internal BoundBlockStatement TryDecodeMethodBody() {
            if (!_lazyMethodBodyIsPopulated) {
                var body = _decoder.DecodeMethodBody(this);
                Debug.Assert(body is not null);

                if (Interlocked.CompareExchange(ref _lazyMethodBody, body, null) is null)
                    Interlocked.Exchange(ref _lazyMethodBodyIsPopulated, true);

                Debug.Assert(_lazyMethodBodyIsPopulated);
            }

            return _lazyMethodBody;
        }

        private void ComputeMethodKind() {
            var kind = ComputeMethodKindCore();

            if (!_lazyMethodKindIsPopulated) {
                if (Interlocked.Exchange(ref _lazyMethodKindIsPopulated, true) == false)
                    Interlocked.Exchange(ref _lazyMethodKind, kind);
            }
        }

        private MethodKind ComputeMethodKindCore() {
            if (hasSpecialName) {
                if (_name.StartsWith(".", StringComparison.Ordinal)) {
                    if ((_flags & (MethodAttributes.RTSpecialName | MethodAttributes.Virtual)) == MethodAttributes.RTSpecialName &&
                        _name.Equals(isStatic ? WellKnownMemberNames.StaticConstructorName : WellKnownMemberNames.InstanceConstructorName) &&
                        returnsVoid && arity == 0) {
                        if (isStatic) {
                            if (parameters.Length == 0)
                                return MethodKind.StaticConstructor;
                        } else {
                            return MethodKind.Constructor;
                        }
                    }

                    return MethodKind.Ordinary;
                }

                if (!hasRuntimeSpecialName && declaredAccessibility == Accessibility.Public) {
                    if (isStatic) {
                        switch (_name) {
                            case WellKnownMemberNames.AdditionOperatorName:
                            case WellKnownMemberNames.BitwiseAndOperatorName:
                            case WellKnownMemberNames.BitwiseOrOperatorName:
                            case WellKnownMemberNames.DivideOperatorName:
                            case WellKnownMemberNames.EqualityOperatorName:
                            case WellKnownMemberNames.BitwiseExclusiveOrOperatorName:
                            case WellKnownMemberNames.GreaterThanOperatorName:
                            case WellKnownMemberNames.GreaterThanOrEqualOperatorName:
                            case WellKnownMemberNames.InequalityOperatorName:
                            case WellKnownMemberNames.LeftShiftOperatorName:
                            case WellKnownMemberNames.LessThanOperatorName:
                            case WellKnownMemberNames.LessThanOrEqualOperatorName:
                            case WellKnownMemberNames.ModulusOperatorName:
                            case WellKnownMemberNames.MultiplyOperatorName:
                            case WellKnownMemberNames.RightShiftOperatorName:
                            case WellKnownMemberNames.UnsignedRightShiftOperatorName:
                            case WellKnownMemberNames.SubtractionOperatorName:
                                return IsValidUserDefinedOperatorSignature(2) ? MethodKind.Operator : MethodKind.Ordinary;
                            case WellKnownMemberNames.DecrementOperatorName:
                            case WellKnownMemberNames.IncrementOperatorName:
                            case WellKnownMemberNames.LogicalNotOperatorName:
                            case WellKnownMemberNames.BitwiseNotOperatorName:
                            case WellKnownMemberNames.UnaryNegationOperatorName:
                            case WellKnownMemberNames.UnaryPlusOperatorName:
                                return IsValidUserDefinedOperatorSignature(1) ? MethodKind.Operator : MethodKind.Ordinary;
                            case WellKnownMemberNames.ImplicitConversionName:
                            case WellKnownMemberNames.ExplicitConversionName:
                                return IsValidUserDefinedOperatorSignature(1) ? MethodKind.Conversion : MethodKind.Ordinary;
                            case WellKnownMemberNames.IndexOperatorName:
                                return IsValidUserDefinedOperatorSignature(2) ? MethodKind.Operator : MethodKind.Ordinary;
                            case WellKnownMemberNames.LengthOperatorName:
                            case WellKnownMemberNames.IterOperatorName:
                                return IsValidUserDefinedOperatorSignature(1) ? MethodKind.Operator : MethodKind.Ordinary;
                        }
                    } else {
                        switch (_name) {
                            case WellKnownMemberNames.DecrementAssignmentOperatorName:
                            case WellKnownMemberNames.IncrementAssignmentOperatorName:
                                return IsValidInstanceUserDefinedOperatorSignature(0) ? MethodKind.Operator : MethodKind.Ordinary;
                            case WellKnownMemberNames.AdditionAssignmentOperatorName:
                            case WellKnownMemberNames.SubtractionAssignmentOperatorName:
                            case WellKnownMemberNames.MultiplicationAssignmentOperatorName:
                            case WellKnownMemberNames.DivisionAssignmentOperatorName:
                            case WellKnownMemberNames.ModulusAssignmentOperatorName:
                            case WellKnownMemberNames.BitwiseAndAssignmentOperatorName:
                            case WellKnownMemberNames.BitwiseOrAssignmentOperatorName:
                            case WellKnownMemberNames.ExclusiveOrAssignmentOperatorName:
                            case WellKnownMemberNames.LeftShiftAssignmentOperatorName:
                            case WellKnownMemberNames.RightShiftAssignmentOperatorName:
                            case WellKnownMemberNames.UnsignedRightShiftAssignmentOperatorName:
                                return IsValidInstanceUserDefinedOperatorSignature(1) ? MethodKind.Operator : MethodKind.Ordinary;
                        }
                    }

                    return MethodKind.Ordinary;
                }
            }

            return MethodKind.Ordinary;
        }

        private bool IsValidInstanceUserDefinedOperatorSignature(int parameterCount) {
            if (!returnsVoid || isTemplateMethod || this.parameterCount != parameterCount)
                return false;

            return HasValidOperatorParameterRefKinds();
        }

        private bool HasValidOperatorParameterRefKinds() {
            if (parameterRefKinds.IsDefault)
                return true;

            foreach (var kind in parameterRefKinds) {
                switch (kind) {
                    case RefKind.None:
                        continue;
                    case RefKind.Out:
                    case RefKind.Ref:
                    case RefKind.RefConst:
                    case RefKind.RefFinal:
                        return false;
                    default:
                        throw ExceptionUtilities.UnexpectedValue(kind);
                }
            }

            return true;
        }

        private bool IsValidUserDefinedOperatorSignature(int parameterCount) {
            if (returnsVoid || isTemplateMethod || this.parameterCount != parameterCount)
                return false;

            if (parameterRefKinds.IsDefault)
                return true;

            foreach (var kind in parameterRefKinds) {
                switch (kind) {
                    case RefKind.None:
                        continue;
                    case RefKind.Ref:
                    case RefKind.Out:
                    case RefKind.RefConst:
                    case RefKind.RefFinal:
                        return false;
                    default:
                        throw ExceptionUtilities.UnexpectedValue(kind);
                }
            }

            return true;
        }

        private ImmutableArray<TemplateParameterSymbol> EnsureTemplateParametersAreLoaded() {
            var typeParams = _lazyTemplateParameters;

            if (!typeParams.IsDefault)
                return typeParams;

            return InterlockedOperations.Initialize(ref _lazyTemplateParameters, LoadTemplateParameters());
        }


        private void EnsureTemplateConstraintsAreLoaded() {
            if (_lazyTemplateConstraints.IsDefault) {
                var constraints = _decoder.DecodeConstraints();

                ImmutableInterlocked.InterlockedInitialize(
                    ref _lazyTemplateConstraints,
                    constraints.ToImmutableArray()
                );
            }
        }

        private ImmutableArray<TemplateParameterSymbol> LoadTemplateParameters() {
            var ownedParams = ArrayBuilder<TemplateParameterSymbol>.GetInstance(arity);
            ownedParams.Count = arity;

            for (var i = 0; i < ownedParams.Count; i++) {
                if (_methodToLink is null) {
                    ownedParams[i] = new MetadataTemplateParameterSymbol(_decoder, this, (ushort)i);
                } else {
                    ownedParams[i] = new MetadataTemplateParameterSymbol(
                        _decoder,
                        this,
                        (ushort)i,
                        _methodToLink.templateParameters[i]
                    );
                }
            }

            return ownedParams.ToImmutableAndFree();
        }

        private ImmutableArray<ParameterSymbol> EnsureParametersAreLoaded() {
            var parameters = _lazyParameters;

            if (!parameters.IsDefault)
                return parameters;

            return InterlockedOperations.Initialize(ref _lazyParameters, LoadParameters());
        }

        private ImmutableArray<ParameterSymbol> LoadParameters() {
            var ownedParams = ArrayBuilder<ParameterSymbol>.GetInstance(arity);
            ownedParams.Count = _decoder.GetParameterCount();

            for (var i = 0; i < ownedParams.Count; i++) {
                if (_methodToLink is null) {
                    ownedParams[i] = new MetadataParameterSymbol(_decoder, this, (ushort)i);
                } else {
                    ownedParams[i] = new MetadataParameterSymbol(
                        _decoder,
                        this,
                        (ushort)i,
                        _methodToLink.parameters[i]
                    );
                }
            }

            return ownedParams.ToImmutableAndFree();
        }

        private bool HasFlag(MethodAttributes flag) {
            return ((ushort)flag & (ushort)_flags) != 0;
        }

        internal override DllImportData GetDllImportData() {
            // TODO
            // return HasFlag(MethodAttributes.PinvokeImpl)
            // ? _containingType.containingPEModule.module.GetDllImportData(_handle)
            // : null;
            return null;
        }

        internal override bool IsMetadataVirtual(bool forceComplete = false) => HasFlag(MethodAttributes.Virtual);

        internal bool IsMetadataNewSlot(bool ignoreInterfaceImplementationChanges = false)
            => HasFlag(MethodAttributes.NewSlot);

        internal override int CalculateLocalSyntaxOffset(int localPosition, SyntaxTree localTree) {
            throw ExceptionUtilities.Unreachable();
        }

        internal override UnmanagedCallersOnlyAttributeData GetUnmanagedCallersOnlyAttributeData(bool forceComplete) {
            // TODO
            return null;
        }

        internal override ImmutableArray<AttributeData> GetAttributes() {
            if (_lazyAttributes.IsDefault) {
                var attributes = _decoder.DecodeCustomAttributes();
                var builder = ArrayBuilder<AttributeData>.GetInstance(attributes.Length);
                var isPure = false;
                var isNoThrow = false;
                var isNoAlloc = false;

                foreach (var attribute in attributes) {
                    if (attribute.IsTargetAttribute(AttributeDescription.PureAttribute)) {
                        isPure = true;
                        continue;
                    }

                    if (attribute.IsTargetAttribute(AttributeDescription.NoThrowAttribute)) {
                        isNoThrow = true;
                        continue;
                    }

                    if (attribute.IsTargetAttribute(AttributeDescription.NoAllocAttribute)) {
                        isNoAlloc = true;
                        continue;
                    }

                    builder.Add(attribute);
                }

                ImmutableInterlocked.InterlockedInitialize(ref _lazyAttributes, builder.ToImmutableAndFree());

                if (_lazyIsPure == (int)ThreeState.Unknown) {
                    var val = isPure ? (int)ThreeState.True : (int)ThreeState.False;
                    Interlocked.CompareExchange(ref _lazyIsPure, val, (int)ThreeState.Unknown);
                }

                if (_lazyIsNoThrow == (int)ThreeState.Unknown) {
                    var val = isNoThrow ? (int)ThreeState.True : (int)ThreeState.False;
                    Interlocked.CompareExchange(ref _lazyIsNoThrow, val, (int)ThreeState.Unknown);
                }

                if (_lazyIsNoAlloc == (int)ThreeState.Unknown) {
                    var val = isNoAlloc ? (int)ThreeState.True : (int)ThreeState.False;
                    Interlocked.CompareExchange(ref _lazyIsNoAlloc, val, (int)ThreeState.Unknown);
                }
            }

            return _lazyAttributes;
        }

        internal override ImmutableArray<AttributeData> GetReturnTypeAttributes() {
            if (_lazyReturnAttributes.IsDefault) {
                var attributes = _decoder.DecodeReturnCustomAttributes().ToImmutableArray();
                ImmutableInterlocked.InterlockedInitialize(ref _lazyReturnAttributes, attributes);
            }

            return _lazyReturnAttributes;
        }

        internal override ImmutableArray<string> GetAppliedConditionalSymbols() {
            if (_lazyConditionalSymbols.IsDefault) {
                var attributes = GetAttributes();

                if (attributes.Length == 0) {
                    ImmutableInterlocked.InterlockedInitialize(ref _lazyConditionalSymbols, []);
                } else {
                    var builder = ArrayBuilder<string>.GetInstance(1);

                    foreach (var attribute in attributes) {
                        if (attribute.IsTargetAttribute(AttributeDescription.ConditionalAttribute)) {
                            var arg = attribute.GetConstructorArgument<string>(0, SpecialType.String);
                            builder.Add(arg);
                        }
                    }

                    ImmutableInterlocked.InterlockedInitialize(ref _lazyConditionalSymbols, builder.ToImmutableAndFree());
                }
            }

            return _lazyConditionalSymbols;
        }

        internal bool SetAssociatedProperty(PropertySymbol propertySymbol, MethodKind methodKind) {
            Debug.Assert((methodKind == MethodKind.PropertyGet) || (methodKind == MethodKind.PropertySet));
            return SetAssociatedPropertyOrEvent(propertySymbol, methodKind);
        }

        private bool SetAssociatedPropertyOrEvent(Symbol propertyOrEventSymbol, MethodKind methodKind) {
            if (_associatedSymbol is null) {
                Debug.Assert(TypeSymbol.Equals(propertyOrEventSymbol.containingType, _containingType, TypeCompareKind.ConsiderEverything));

                _associatedSymbol = propertyOrEventSymbol;
                _lazyMethodKind = methodKind;

                return true;
            }

            return false;
        }
    }
}
