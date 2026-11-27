using System.Collections.Immutable;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using Buckle.CodeAnalysis.Binding;
using Buckle.CodeAnalysis.Syntax;
using Buckle.CodeAnalysis.Text;
using Buckle.Diagnostics;
using Buckle.Utilities;

namespace Buckle.CodeAnalysis.Symbols;

internal abstract partial class SourceMethodSymbol : MethodSymbol, IAttributeTargetSymbol {
    private CustomAttributesBag<AttributeData> _lazyAttributesBag;
    private CustomAttributesBag<AttributeData> _lazyReturnTypeAttributesBag;
    private BehaviorSpecifierInfo _lazySpecifierInfo;

    private protected SourceMethodSymbol(SyntaxReference syntaxReference) {
        this.syntaxReference = syntaxReference;
        coerceArguments = ExtractImplicitKeyword() is not null;
    }

    internal sealed override bool hidesBaseMethodsByName => false;

    internal override SyntaxReference syntaxReference { get; }

    internal override bool hasSpecialName => methodKind switch {
        MethodKind.Constructor => true,
        MethodKind.StaticConstructor => true,
        MethodKind.Operator => true,
        MethodKind.Conversion => true,
        MethodKind.Literal => true,
        _ => false,
    };

    internal sealed override bool hasRuntimeSpecialName => base.hasRuntimeSpecialName || IsVtableGapInterfaceMethod();

    internal virtual Binder outerBinder => null;

    internal virtual Binder withTemplateParametersBinder => null;

    internal override bool coerceArguments { get; }

    internal override bool isPure {
        get {
            if (_lazySpecifierInfo is null) {
                var diagnostics = BelteDiagnosticQueue.GetInstance();

                if (Interlocked.CompareExchange(ref _lazySpecifierInfo, MakeSpecifierInfo(diagnostics), null) is null) {
                    AddDeclarationDiagnostics(diagnostics);
                    diagnostics.Free();
                }
            }

            return _lazySpecifierInfo.isPure;
        }
    }

    internal override bool shouldMemoizeIfPure {
        get {
            if (_lazySpecifierInfo is null) {
                var diagnostics = BelteDiagnosticQueue.GetInstance();

                if (Interlocked.CompareExchange(ref _lazySpecifierInfo, MakeSpecifierInfo(diagnostics), null) is null) {
                    AddDeclarationDiagnostics(diagnostics);
                    diagnostics.Free();
                }
            }

            return _lazySpecifierInfo.shouldMemoizeIfPure;
        }
    }

    internal override bool isNoThrow {
        get {
            if (_lazySpecifierInfo is null) {
                var diagnostics = BelteDiagnosticQueue.GetInstance();

                if (Interlocked.CompareExchange(ref _lazySpecifierInfo, MakeSpecifierInfo(diagnostics), null) is null) {
                    AddDeclarationDiagnostics(diagnostics);
                    diagnostics.Free();
                }
            }

            return _lazySpecifierInfo.isNoThrow;
        }
    }

    internal override bool isNoAlloc {
        get {
            if (_lazySpecifierInfo is null) {
                var diagnostics = BelteDiagnosticQueue.GetInstance();

                if (Interlocked.CompareExchange(ref _lazySpecifierInfo, MakeSpecifierInfo(diagnostics), null) is null) {
                    AddDeclarationDiagnostics(diagnostics);
                    diagnostics.Free();
                }
            }

            return _lazySpecifierInfo.isNoAlloc;
        }
    }

    internal override bool shouldExpand {
        get {
            if (_lazySpecifierInfo is null) {
                var diagnostics = BelteDiagnosticQueue.GetInstance();

                if (Interlocked.CompareExchange(ref _lazySpecifierInfo, MakeSpecifierInfo(diagnostics), null) is null) {
                    AddDeclarationDiagnostics(diagnostics);
                    diagnostics.Free();
                }
            }

            return _lazySpecifierInfo.shouldExpand;
        }
    }

    internal BelteSyntaxNode syntaxNode => (BelteSyntaxNode)syntaxReference.node;

    internal SyntaxTree syntaxTree => syntaxReference.syntaxTree;

    internal abstract ImmutableArray<ImmutableArray<TypeWithAnnotations>> GetTypeParameterConstraintTypes();

    internal abstract ImmutableArray<ImmutableArray<MethodSymbol>> GetTypeParameterConstraintMethods();

    internal abstract ImmutableArray<TypeParameterConstraintKinds> GetTypeParameterConstraintKinds();

    internal abstract ImmutableArray<BoundExpression> GetTemplateConstraints();

    // internal sealed override bool hasUnscopedRefAttribute => GetDecodedWellKnownAttributeData()?.hasUnscopedRefAttribute == true;
    internal sealed override bool hasUnscopedRefAttribute => false;

    internal sealed override bool hasMustUseReturnValueAttribute
        => GetDecodedWellKnownAttributeData()?.hasMustUseReturnValueAttribute ?? false;

    private protected virtual AttributeLocation _attributeLocationForLoadAndValidateAttributes
        => AttributeLocation.None;

    internal override ImmutableArray<AttributeData> GetAttributes() {
        return GetAttributesBag().attributes;
    }

    private protected abstract BehaviorSpecifierInfo MakeSpecifierInfo(BelteDiagnosticQueue diagnostics);

    private protected BehaviorSpecifiers MakeBehaviorSpecifiers(
        BelteDiagnosticQueue diagnostics,
        MethodKind methodKind) {
        var specifierList = ExtractSpecifierList();

        if (specifierList is null || specifierList.Count == 0)
            return BehaviorSpecifiers.None;

        var seenSpecifiers = BehaviorSpecifiers.None;
        SyntaxToken memoizeToken = null;

        foreach (var specifierToken in specifierList) {
            var specifier = ToBehaviorSpecifier(specifierToken.kind);

            if ((seenSpecifiers & specifier) != 0)
                diagnostics.Push(Error.DuplicateBehaviorSpecifier(specifierToken.location, specifierToken));
            else if (specifier == BehaviorSpecifiers.Memoize)
                memoizeToken = specifierToken;

            switch (specifier) {
                case BehaviorSpecifiers.Memoize:
                    if (!isStatic)
                        diagnostics.Push(Error.MemoizeRequiresStatic(specifierToken.location));

                    goto case BehaviorSpecifiers.Pure;
                case BehaviorSpecifiers.Pure:
                    if (methodKind is MethodKind.Constructor or MethodKind.Destructor or MethodKind.Finalizer)
                        diagnostics.Push(Error.InvalidBehaviorSpecifier(specifierToken.location, specifierToken));

                    break;
                case BehaviorSpecifiers.NoAlloc:
                    if (methodKind == MethodKind.Constructor)
                        diagnostics.Push(Error.InvalidBehaviorSpecifier(specifierToken.location, specifierToken));

                    break;
                case BehaviorSpecifiers.Expand:
                    if (methodKind != MethodKind.Ordinary)
                        diagnostics.Push(Error.InvalidBehaviorSpecifier(specifierToken.location, specifierToken));
                    else if (!isStatic)
                        diagnostics.Push(Error.ExpandRequiresStatic(specifierToken.location));

                    break;
            }

            seenSpecifiers |= specifier;
        }

        if ((seenSpecifiers & BehaviorSpecifiers.Pure) == 0 && memoizeToken is not null)
            diagnostics.Push(Error.MemoizeRequiresPureSpecifier(memoizeToken.location));

        return seenSpecifiers;

        static BehaviorSpecifiers ToBehaviorSpecifier(SyntaxKind syntaxKind) {
            return syntaxKind switch {
                SyntaxKind.PureKeyword => BehaviorSpecifiers.Pure,
                SyntaxKind.NoallocKeyword => BehaviorSpecifiers.NoAlloc,
                SyntaxKind.NothrowKeyword => BehaviorSpecifiers.NoThrow,
                SyntaxKind.MemoizeKeyword => BehaviorSpecifiers.Memoize,
                SyntaxKind.ExpandKeyword => BehaviorSpecifiers.Expand,
                _ => throw ExceptionUtilities.Unreachable()
            };
        }
    }

    internal override ImmutableArray<AttributeData> GetReturnTypeAttributes() {
        return GetReturnTypeAttributesBag().attributes;
    }

    private CustomAttributesBag<AttributeData> GetReturnTypeAttributesBag() {
        var bag = _lazyReturnTypeAttributesBag;

        if (bag is not null && bag.isSealed)
            return bag;

        return GetAttributesBag(ref _lazyReturnTypeAttributesBag, forReturnType: true);
    }

    private protected virtual IAttributeTargetSymbol _attributeOwner => this;

    IAttributeTargetSymbol IAttributeTargetSymbol.attributesOwner => _attributeOwner;

    AttributeLocation IAttributeTargetSymbol.defaultAttributeLocation => AttributeLocation.Method;

    AttributeLocation IAttributeTargetSymbol.allowedAttributeLocations {
        get {
            switch (methodKind) {
                case MethodKind.Constructor:
                case MethodKind.StaticConstructor:
                    return AttributeLocation.Method;
                default:
                    return AttributeLocation.Method | AttributeLocation.Return;
            }
        }
    }

    private CustomAttributesBag<AttributeData> GetAttributesBag() {
        var bag = _lazyAttributesBag;

        if (bag is not null && bag.isSealed)
            return bag;

        return GetAttributesBag(ref _lazyAttributesBag, forReturnType: false);
    }

    internal virtual OneOrMany<SyntaxList<AttributeListSyntax>> GetAttributeDeclarations() {
        return OneOrMany.Create(default(SyntaxList<AttributeListSyntax>));
    }

    private CustomAttributesBag<AttributeData> GetAttributesBag(
        ref CustomAttributesBag<AttributeData> lazyAttributesBag,
        bool forReturnType) {
        var (declarations, symbolPart) = forReturnType
            ? (GetReturnTypeAttributeDeclarations(), AttributeLocation.Return)
            : (GetAttributeDeclarations(), _attributeLocationForLoadAndValidateAttributes);

        if (LoadAndValidateAttributes(
            declarations,
            ref lazyAttributesBag,
            symbolPart,
            binderOpt: outerBinder
        )) {
            NoteAttributesComplete(forReturnType);
        }

        return lazyAttributesBag;
    }

    internal virtual OneOrMany<SyntaxList<AttributeListSyntax>> GetReturnTypeAttributeDeclarations() {
        return GetAttributeDeclarations();
    }

    private protected abstract void NoteAttributesComplete(bool forReturnType);

    private protected BelteSyntaxNode GetInMethodSyntaxNode() {
        return syntaxNode switch {
            ConstructorDeclarationSyntax constructor
                => constructor.constructorInitializer ?? (BelteSyntaxNode)constructor.body,
            BaseMethodDeclarationSyntax method => method.body,
            ReverseClauseSyntax reverse => reverse.body,
            StateClauseSyntax state => state.body,
            AccessorDeclarationSyntax accessor => (BelteSyntaxNode)accessor.body ?? accessor.expressionBody,
            ArrowExpressionClauseSyntax arrowExpression => arrowExpression,
            CompilationUnitSyntax _ when this is SynthesizedEntryPoint entryPoint
                => (BelteSyntaxNode)entryPoint.returnTypeSyntax,
            LocalFunctionStatementSyntax localFunction => localFunction.body,
            ClassDeclarationSyntax classDeclaration => classDeclaration,
            FileScopedClassDeclarationSyntax classDeclaration => classDeclaration,
            _ => null,
        };
    }

    internal override DllImportData? GetDllImportData() {
        var data = GetDecodedWellKnownAttributeData();
        return data?.dllImportPlatformInvokeData;
    }

    internal sealed override UnmanagedCallersOnlyAttributeData GetUnmanagedCallersOnlyAttributeData(bool forceComplete) {
        if (syntaxReference is null)
            return null;

        if (forceComplete)
            _ = GetAttributes();

        var lazyAttributesBag = _lazyAttributesBag;

        if (lazyAttributesBag is null || !lazyAttributesBag.isEarlyDecodedWellKnownAttributeDataComputed)
            return UnmanagedCallersOnlyAttributeData.Uninitialized;

        if (lazyAttributesBag.isDecodedWellKnownAttributeDataComputed) {
            var lateData = (MethodWellKnownAttributeData)lazyAttributesBag.decodedWellKnownAttributeData;
            return lateData?.unmanagedCallersOnlyAttributeData;
        }

        return null;
    }

    private protected override void DecodeWellKnownAttributeImpl(
        ref DecodeWellKnownAttributeArguments<AttributeSyntax, AttributeData, AttributeLocation> arguments) {
        if (arguments.symbolPart == AttributeLocation.None) {
            DecodeWellKnownAttributeAppliedToMethod(ref arguments);
        } else {
            // DecodeWellKnownAttributeAppliedToReturnValue(ref arguments);
            throw ExceptionUtilities.Unreachable();
        }
    }

    internal override (AttributeData, BoundAttribute) EarlyDecodeWellKnownAttribute(ref EarlyDecodeWellKnownAttributeArguments<EarlyWellKnownAttributeBinder, NamedTypeSymbol, AttributeSyntax, AttributeLocation> arguments) {
        Debug.Assert(arguments.symbolPart == AttributeLocation.None || arguments.symbolPart == AttributeLocation.Return);

        if (arguments.symbolPart == AttributeLocation.None) {
            if (AttributeData.IsTargetEarlyAttribute(
                    arguments.attributeType,
                    arguments.attributeSyntax,
                    AttributeDescription.ConditionalAttribute)) {
                var (attributeData, boundAttribute) = arguments.binder.GetAttribute(
                    arguments.attributeSyntax,
                    arguments.attributeType,
                    beforeAttributePartBound: null,
                    afterAttributePartBound: null,
                    out var hasAnyDiagnostics
                );

                if (!attributeData.hasErrors) {
                    var name = attributeData.GetConstructorArgument<string>(0, SpecialType.String);
                    arguments.GetOrCreateData<MethodEarlyWellKnownAttributeData>().AddConditionalSymbol(name);
                    if (!hasAnyDiagnostics)
                        return (attributeData, boundAttribute);
                }

                return (null, null);
                // } else if (EarlyDecodeDeprecatedOrExperimentalOrObsoleteAttribute(ref arguments, out CSharpAttributeData? attributeData, out BoundAttribute? boundAttribute, out ObsoleteAttributeData? obsoleteData)) {
                //     if (obsoleteData != null) {
                //         arguments.GetOrCreateData<MethodEarlyWellKnownAttributeData>().ObsoleteAttributeData = obsoleteData;
                //     }

                //     return (attributeData, boundAttribute);
            } else if (AttributeData.IsTargetEarlyAttribute(
                arguments.attributeType,
                arguments.attributeSyntax,
                AttributeDescription.UnmanagedCallersOnlyAttribute)) {
                arguments.GetOrCreateData<MethodEarlyWellKnownAttributeData>()
                    .unmanagedCallersOnlyAttributePresent = true;

                return (null, null);
            }
            // else if (CSharpAttributeData.IsTargetEarlyAttribute(arguments.AttributeType, arguments.AttributeSyntax, AttributeDescription.OverloadResolutionPriorityAttribute)) {
            //     if (!CanHaveOverloadResolutionPriority) {
            //         // Cannot use 'OverloadResolutionPriorityAttribute' on this member.
            //         return (null, null);
            //     }

            //     (attributeData, boundAttribute) = arguments.Binder.GetAttribute(arguments.AttributeSyntax, arguments.AttributeType, beforeAttributePartBound: null, afterAttributePartBound: null, out hasAnyDiagnostics);

            //     if (attributeData.CommonConstructorArguments is [{ ValueInternal: int priority }]) {
            //         arguments.GetOrCreateData<MethodEarlyWellKnownAttributeData>().OverloadResolutionPriority = priority;

            //         if (!hasAnyDiagnostics) {
            //             return (attributeData, boundAttribute);
            //         }
            //     }

            //     return (null, null);
            // }
        }

        return base.EarlyDecodeWellKnownAttribute(ref arguments);
    }

    private protected MethodWellKnownAttributeData GetDecodedWellKnownAttributeData() {
        var attributesBag = _lazyAttributesBag;

        if (attributesBag is null || !attributesBag.isDecodedWellKnownAttributeDataComputed)
            attributesBag = GetAttributesBag();

        return (MethodWellKnownAttributeData)attributesBag.decodedWellKnownAttributeData;
    }

    private void DecodeWellKnownAttributeAppliedToMethod(
        ref DecodeWellKnownAttributeArguments<AttributeSyntax, AttributeData, AttributeLocation> arguments) {
        var attribute = arguments.attribute;
        var diagnostics = arguments.diagnostics;

        if (attribute.IsTargetAttribute(AttributeDescription.DllImportAttribute) ||
            attribute.IsTargetAttribute(AttributeDescription.DllImportAttributeNative)) {
            DecodeDllImportAttribute(ref arguments);
        } else if (attribute.IsTargetAttribute(AttributeDescription.UnmanagedAttribute) ||
                   attribute.IsTargetAttribute(AttributeDescription.UnmanagedCallersOnlyAttribute)) {
            DecodeUnmanagedAttribute(ref arguments);
        } else if (attribute.IsTargetAttribute(AttributeDescription.MustUseReturnValueAttribute)) {
            DecodeMustUseReturnValueAttribute(ref arguments);
        } else if (attribute.IsTargetAttribute(AttributeDescription.ConditionalAttribute)) {
            ValidateConditionalAttribute(attribute, arguments.attributeSyntax, diagnostics);
        }
    }

    private void ValidateConditionalAttribute(
        AttributeData attribute,
        AttributeSyntax node,
        BelteDiagnosticQueue diagnostics) {
        Debug.Assert(isConditional);

        // if (this.IsAccessor()) {
        //     // CS1667: Attribute '{0}' is not valid on property or event accessors. It is only valid on '{1}' declarations.
        //     AttributeUsageInfo attributeUsage = attribute.AttributeClass.GetAttributeUsageInfo();
        //     diagnostics.Add(ErrorCode.ERR_AttributeNotOnAccessor, node.Name.Location, node.GetErrorDisplayName(), attributeUsage.GetValidTargetsErrorArgument());
        if (containingType.IsInterfaceType()) {
            diagnostics.Push(Error.ConditionalOnInterfaceMethod(node.location));
        } else if (isOverride) {
            diagnostics.Push(Error.ConditionalOnOverride(node.location, this));
        } else if (!canBeReferencedByName || methodKind == MethodKind.Finalizer) {
            diagnostics.Push(Error.ConditionalOnSpecialMethod(node.location, this));
        } else if (!returnsVoid) {
            diagnostics.Push(Error.ConditionalMustReturnVoid(node.location, this));
        } else if (HasAnyOutParameter()) {
            diagnostics.Push(Error.ConditionalWithOutParam(node.location, this));
        } else if (this is { methodKind: MethodKind.LocalFunction, isStatic: false }) {
            diagnostics.Push(Error.ConditionalOnLocalFunction(node.location, this));
        } else {
            var name = attribute.GetConstructorArgument<string>(0, SpecialType.String);

            if (name is null/* || !SyntaxFacts.IsValidIdentifier(name)*/) {
                diagnostics.Push(Error.InvalidAttributeArgument(
                    attribute.GetAttributeArgumentLocation(0),
                    node.GetErrorDisplayName()
                ));
            }
        }
    }

    internal sealed override ImmutableArray<string> GetAppliedConditionalSymbols() {
        var data = GetEarlyDecodedWellKnownAttributeData();
        return data is not null ? data.conditionalSymbols : [];
    }

    internal MethodEarlyWellKnownAttributeData GetEarlyDecodedWellKnownAttributeData() {
        var attributesBag = _lazyAttributesBag;

        if (attributesBag is null || !attributesBag.isEarlyDecodedWellKnownAttributeDataComputed)
            attributesBag = GetAttributesBag();

        return (MethodEarlyWellKnownAttributeData)attributesBag.earlyDecodedWellKnownAttributeData;
    }

    private bool HasAnyOutParameter() {
        foreach (var param in parameters) {
            if (param.refKind == RefKind.Out)
                return true;
        }

        return false;
    }

    private void DecodeMustUseReturnValueAttribute(
        ref DecodeWellKnownAttributeArguments<AttributeSyntax, AttributeData, AttributeLocation> arguments) {
        var diagnostics = arguments.diagnostics;

        arguments.GetOrCreateData<MethodWellKnownAttributeData>().hasMustUseReturnValueAttribute = true;

        if (returnsVoid)
            diagnostics.Push(Error.MustUseReturnValueAttributeOnVoid(arguments.attributeSyntax.name.location));
    }

    private void DecodeUnmanagedAttribute(
        ref DecodeWellKnownAttributeArguments<AttributeSyntax, AttributeData, AttributeLocation> arguments) {
        var diagnostics = arguments.diagnostics;

        arguments.GetOrCreateData<MethodWellKnownAttributeData>().unmanagedCallersOnlyAttributeData =
            DecodeUnmanagedAttributeData(
                this,
                arguments.attribute,
                arguments.attributeSyntax.location,
                diagnostics
            );

        var reportedError = CheckAndReportValidUnmanagedCallersOnlyTarget(arguments.attributeSyntax.name, diagnostics);
        var returnTypeSyntax = ExtractReturnTypeSyntax();

        if (ReferenceEquals(returnTypeSyntax, SyntaxTree.Dummy.GetRoot()))
            return;

        CheckAndReportManagedTypes(returnType, refKind, returnTypeSyntax, isParam: false, diagnostics);

        foreach (var param in parameters) {
            CheckAndReportManagedTypes(
                param.type,
                param.refKind,
                param.GetNonNullSyntaxNode(),
                isParam: true,
                diagnostics
            );
        }

        static void CheckAndReportManagedTypes(
            TypeSymbol type,
            RefKind refKind,
            SyntaxNode syntax,
            bool isParam,
            BelteDiagnosticQueue diagnostics) {
            if (refKind != RefKind.None) {
                // TODO error
                // diagnostics.Add(ErrorCode.ERR_CannotUseRefInUnmanagedCallersOnly, syntax.location);
            }

            // TODO error
            // switch (type.managedKindNoUseSiteDiagnostics) {
            //     case ManagedKind.Unmanaged:
            //     case ManagedKind.UnmanagedWithGenerics:
            //         // Note that this will let through some things that are technically unmanaged, but not
            //         // actually blittable. However, we don't have a formal concept of blittable in C#
            //         // itself, so checking for purely unmanaged types is the best we can do here.
            //         return;

            //     case ManagedKind.Managed:
            //         // Cannot use '{0}' as a {1} type on a method attributed with 'UnmanagedCallersOnly.
            //         diagnostics.Add(ErrorCode.ERR_CannotUseManagedTypeInUnmanagedCallersOnly, syntax.Location, type, (isParam ? MessageID.IDS_Parameter : MessageID.IDS_Return).Localize());
            //         return;

            //     default:
            //         throw ExceptionUtilities.UnexpectedValue(type.ManagedKindNoUseSiteDiagnostics);
            // }
        }

        static UnmanagedCallersOnlyAttributeData DecodeUnmanagedAttributeData(
            SourceMethodSymbol @this,
            AttributeData attribute,
            TextLocation location,
            BelteDiagnosticQueue diagnostics) {
            ImmutableHashSet<CallingConvention> callingConventionTypes = null;

            if (attribute._commonNamedArguments is { IsDefaultOrEmpty: false } namedArgs) {
                var callingConvention = CallingConvention.Default;

                foreach (var namedArg in attribute._commonNamedArguments) {
                    switch (namedArg.Key) {
                        case "CallingConvention":
                            callingConvention = namedArg.Value.value switch {
                                1 => CallingConvention.Winapi,
                                2 => CallingConvention.Cdecl,
                                _ => CallingConvention.Winapi,
                            };

                            break;
                    }
                }

                callingConventionTypes = [callingConvention];

                // TODO .NET UnmanagedCallersOnly args
                // var systemType = CorLibrary.GetSpecialType(SpecialType.Type);

                // foreach (var (key, value) in attribute._commonNamedArguments) {
                //     bool isField = attribute.attributeClass.GetMembers(key).Any(
                //         static (m, systemType) => m is FieldSymbol { Type: ArrayTypeSymbol { ElementType: NamedTypeSymbol elementType } } && elementType.Equals(systemType, TypeCompareKind.ConsiderEverything),
                //         systemType);

                //     var namedArgumentDecoded = TryDecodeUnmanagedCallersOnlyCallConvsField(key, value, isField, location, diagnostics);

                //     if (namedArgumentDecoded.IsCallConvs) {
                //         callingConventionTypes = namedArgumentDecoded.CallConvs;
                //     }
                // }
            } else {
                callingConventionTypes = [CallingConvention.Cdecl];
            }

            return UnmanagedCallersOnlyAttributeData.Create(callingConventionTypes);
        }
    }

    internal SyntaxNode ExtractReturnTypeSyntax() {
        if (this is SynthesizedEntryPoint synthesized)
            return synthesized.returnTypeSyntax;

        var node = syntaxReference.node;

        if (node is MethodDeclarationSyntax methodDeclaration)
            return methodDeclaration.returnType;
        else if (node is LocalFunctionStatementSyntax statement)
            return statement.returnType;

        return SyntaxTree.Dummy.GetRoot();
    }

    internal SyntaxToken ExtractImplicitKeyword() {
        var node = syntaxReference.node;

        if (node is BaseMethodDeclarationSyntax methodDeclaration)
            return methodDeclaration.implicitKeyword;
        else if (node is LocalFunctionStatementSyntax statement)
            return statement.implicitKeyword;

        return null;
    }

    internal SyntaxTokenList ExtractSpecifierList() {
        var node = syntaxReference.node;

        if (node is BaseMethodDeclarationSyntax methodDeclaration)
            return methodDeclaration.specifierList;
        else if (node is LocalFunctionStatementSyntax statement)
            return statement.specifierList;

        return null;
    }

    internal bool CheckAndReportValidUnmanagedCallersOnlyTarget(SyntaxNode node, BelteDiagnosticQueue diagnostics) {
        if (!isStatic || isAbstract || isVirtual || methodKind is not (MethodKind.Ordinary or MethodKind.LocalFunction)) {
            diagnostics?.Push(Error.UnmanagedRequiresStatic(node.location));
            return true;
        }

        if (IsTemplateMethod(this) || containingType.isTemplateType) {
            diagnostics?.Push(Error.UnmanagedCannotBeTemplate(node.location));
            return true;
        }

        return false;

        static bool IsTemplateMethod(MethodSymbol method) {
            do {
                if (method.isTemplateMethod)
                    return true;

                method = method.containingSymbol as MethodSymbol;
            } while (method is not null);

            return false;
        }
    }

    private void DecodeDllImportAttribute(
        ref DecodeWellKnownAttributeArguments<AttributeSyntax, AttributeData, AttributeLocation> arguments) {
        var attribute = arguments.attribute;
        var diagnostics = (BelteDiagnosticQueue)arguments.diagnostics;
        var hasErrors = false;

        var implementationPart = this;

        if (!isExtern || !isStatic) {
            diagnostics.Push(Error.DllImportOnInvalidMethod(arguments.attributeSyntax.name.location));
            hasErrors = true;
        }

        var isAnyNestedMethodGeneric = false;

        for (MethodSymbol current = this; current is not null; current = current.containingSymbol as MethodSymbol) {
            if (current.isTemplateMethod) {
                isAnyNestedMethodGeneric = true;
                break;
            }
        }

        if (isAnyNestedMethodGeneric || containingType?.isTemplateType == true) {
            diagnostics.Push(Error.DllImportOnTemplateMethod(arguments.attributeSyntax.name.location));
            hasErrors = true;
        }

        var moduleName = attribute.GetConstructorArgument<string>(0, SpecialType.String);

        if (!MetadataHelpers.IsValidMetadataIdentifier(moduleName)) {
            diagnostics.Push(Error.InvalidAttributeArgument(
                attribute.GetAttributeArgumentLocation(0),
                arguments.attributeSyntax.name.ErrorDisplayName()
            ));

            hasErrors = true;
            moduleName = null;
        }

        var charSet = GetEffectiveDefaultMarshallingCharSet() ?? (CharSet)1;

        string importName = null;
        var preserveSig = true;
        var callingConvention = CallingConvention.Winapi;
        var setLastError = false;
        var exactSpelling = false;
        bool? bestFitMapping = null;
        bool? throwOnUnmappable = null;

        var position = 1;
        foreach (var namedArg in attribute._commonNamedArguments) {
            switch (namedArg.Key) {
                // TODO Implement as needed
                // case "EntryPoint":
                //     importName = namedArg.Value.ValueInternal as string;
                //     if (!MetadataHelpers.IsValidMetadataIdentifier(importName)) {
                //         // Dev10 reports CS0647: "Error emitting attribute ..."
                //         diagnostics.Add(ErrorCode.ERR_InvalidNamedArgument, arguments.AttributeSyntaxOpt.ArgumentList.Arguments[position].Location, namedArg.Key);
                //         hasErrors = true;
                //         importName = null;
                //     }

                //     break;

                // case "CharSet":
                //     // invalid values will be ignored
                //     charSet = namedArg.Value.DecodeValue<CharSet>(SpecialType.System_Enum);
                //     break;

                // case "SetLastError":
                //     // invalid values will be ignored
                //     setLastError = namedArg.Value.DecodeValue<bool>(SpecialType.System_Boolean);
                //     break;

                // case "ExactSpelling":
                //     // invalid values will be ignored
                //     exactSpelling = namedArg.Value.DecodeValue<bool>(SpecialType.System_Boolean);
                //     break;

                // case "PreserveSig":
                //     preserveSig = namedArg.Value.DecodeValue<bool>(SpecialType.System_Boolean);
                //     break;

                case "CallingConvention":
                    // invalid values will be ignored
                    callingConvention = namedArg.Value.value switch {
                        1U => CallingConvention.Winapi,
                        2U => CallingConvention.Cdecl,
                        _ => CallingConvention.Winapi,
                    };
                    // callingConvention = namedArg.Value.DecodeValue<CallingConvention>(SpecialType.UInt32);
                    break;

                    // case "BestFitMapping":
                    //     bestFitMapping = namedArg.Value.DecodeValue<bool>(SpecialType.System_Boolean);
                    //     break;

                    // case "ThrowOnUnmappableChar":
                    //     throwOnUnmappable = namedArg.Value.DecodeValue<bool>(SpecialType.System_Boolean);
                    //     break;
            }

            position++;
        }

        if (!hasErrors) {
            arguments.GetOrCreateData<MethodWellKnownAttributeData>().SetDllImport(
                arguments.index,
                moduleName,
                importName ?? name,
                DllImportData.MakeFlags(
                    exactSpelling,
                    charSet,
                    setLastError,
                    callingConvention,
                    bestFitMapping,
                    throwOnUnmappable),
                preserveSig
            );
        }
    }

    internal static bool IsInstanceIncrementDecrementOrCompoundAssignmentOperator(MethodSymbol target) {
        if (target.methodKind == MethodKind.Operator && !target.isStatic) {
            var syntaxKind = SyntaxFacts.GetOperatorKind(target.name);

            return syntaxKind is SyntaxKind.PlusPlusToken or SyntaxKind.MinusMinusToken ||
                SyntaxFacts.IsOverloadableCompoundAssignmentOperator(syntaxKind);
        }

        return false;
    }

    private bool IsVtableGapInterfaceMethod() {
        return containingType.isInterface && ModuleExtensions.GetVTableGapSize(metadataName) > 0;
    }
}
