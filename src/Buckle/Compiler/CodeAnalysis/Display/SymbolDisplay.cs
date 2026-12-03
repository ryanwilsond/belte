using System.Collections.Immutable;
using System.Diagnostics;
using Buckle.CodeAnalysis.Binding;
using Buckle.CodeAnalysis.Symbols;
using Buckle.CodeAnalysis.Syntax;
using Buckle.Utilities;
using static Buckle.CodeAnalysis.Display.DisplayTextSegment;

namespace Buckle.CodeAnalysis.Display;

/// <summary>
/// Prints a <see cref="Symbol" />.
/// </summary>
public static class SymbolDisplay {
    /// <summary>
    /// Generates a rich text representation of a single <see cref="Symbol" />.
    /// </summary>
    /// <param name="symbol"><see cref="Symbol" /> to convert to rich text.</param>
    /// <returns>New <see cref="DisplayText" /> representing the <see cref="Symbol" />.</returns>
    internal static DisplayText ToDisplayText(ISymbol symbol, SymbolDisplayFormat format = null) {
        var text = new DisplayText();
        AppendToDisplayText(text, symbol, format);
        return text;
    }

    internal static ImmutableArray<DisplayTextSegment> ToDisplaySegments(
        ISymbol symbol,
        SymbolDisplayFormat format = null) {
        return ToDisplayText(symbol, format).segments.ToImmutableArray();
    }

    internal static string ToDisplayString(ISymbol symbol, SymbolDisplayFormat format = null) {
        return ToDisplayText(symbol, format).ToString();
    }

    /// <summary>
    /// Adds a single <see cref="Symbol" /> to an existing <see cref="DisplayText" />.
    /// </summary>
    /// <param name="text"><see cref="DisplayText" /> to add to.</param>
    /// <param name="symbol"><see cref="Symbol" /> to add (not modified).</param>
    public static void AppendToDisplayText(DisplayText text, ISymbol symbol, SymbolDisplayFormat format = null) {
        format ??= SymbolDisplayFormat.ErrorMessageFormat;

        switch (symbol.kind) {
            case SymbolKind.Method:
                DisplayMethod(text, (MethodSymbol)symbol, format);
                break;
            case SymbolKind.Local:
                DisplayDataContainer(text, (DataContainerSymbol)symbol, format);
                break;
            case SymbolKind.Parameter:
                DisplayParameter(text, (ParameterSymbol)symbol, format);
                break;
            case SymbolKind.Field:
                DisplayField(text, (FieldSymbol)symbol, format);
                break;
            case SymbolKind.Property:
                DisplayProperty(text, (PropertySymbol)symbol, format);
                break;
            case SymbolKind.NamedType:
                DisplayType(text, (NamedTypeSymbol)symbol, format);
                break;
            case SymbolKind.TemplateParameter:
                DisplayTemplateParameter(text, (TemplateParameterSymbol)symbol, format);
                break;
            case SymbolKind.ArrayType:
            case SymbolKind.PointerType:
            case SymbolKind.FunctionPointerType:
            case SymbolKind.FunctionType:
            case SymbolKind.ErrorType:
                DisplayType(text, (TypeSymbol)symbol, format);
                break;
            case SymbolKind.Namespace:
                DisplayNamespace(text, (NamespaceSymbol)symbol, format);
                break;
            case SymbolKind.Label:
                DisplayLabel(text, (LabelSymbol)symbol, format);
                break;
            case SymbolKind.Token:
                DisplayToken(text, (TokenSymbol)symbol, format);
                break;
            case SymbolKind.Alias:
                DisplayAlias(text, (AliasSymbol)symbol, format);
                break;
            case SymbolKind.Assembly:
                DisplayAssembly(text, (AssemblySymbol)symbol);
                break;
            case SymbolKind.Module:
                DisplayModule(text, (ModuleSymbol)symbol);
                break;
            case SymbolKind.Preprocessing:
                DisplayPreprocessingSymbol(text, (PreprocessingSymbol)symbol);
                break;
            default:
                throw ExceptionUtilities.UnexpectedValue(symbol.kind);
        }
    }

    public static void DisplayType(
        DisplayText text,
        ITypeSymbol type,
        SymbolDisplayFormat format = null,
        bool outerMostType = true) {
        format ??= SymbolDisplayFormat.ErrorMessageFormat;
        var stripped = ((TypeSymbol)type).StrippedType();

        if ((format.memberOptions & SymbolDisplayMemberOptions.IncludeAttributes) != 0)
            DisplayAttributes(text, stripped.GetAttributes());

        if (type is ArrayTypeSymbol) {
            var array = (ArrayTypeSymbol)stripped;

            if ((format.miscellaneousOptions & SymbolDisplayMiscellaneousOptions.NetFormat) != 0) {
                DisplayType(text, array.elementType, format);
                text.Write(CreatePunctuation(SyntaxKind.OpenBracketToken));
                text.Write(CreatePunctuation(SyntaxKind.CloseBracketToken));
            } else {
                text.Write(CreateIdentifier("Buffer"));
                text.Write(CreatePunctuation(SyntaxKind.LessThanToken));
                DisplayType(text, array.elementType, format);
                text.Write(CreatePunctuation(SyntaxKind.GreaterThanToken));
            }

            // TODO Consider omitting exclamation mark
            if (outerMostType &&
                (format.miscellaneousOptions & SymbolDisplayMiscellaneousOptions.SimplifyNullable) != 0) {
                text.Write(CreatePunctuation(SyntaxKind.ExclamationToken));
            }
        } else if (type.specialType == SpecialType.Void) {
            text.Write(CreateKeyword("void"));
        } else if (type is NamedTypeSymbol namedType) {
            if ((format.miscellaneousOptions & SymbolDisplayMiscellaneousOptions.SimplifyNullable) != 0 &&
                namedType.specialType == SpecialType.Nullable) {
                var underlyingType = namedType.GetNullableUnderlyingType();
                DisplayType(text, underlyingType, format, outerMostType: false);
                text.Write(CreatePunctuation(SyntaxKind.QuestionToken));
                return;
            }

            if ((format.miscellaneousOptions & SymbolDisplayMiscellaneousOptions.SimplifyTuple) != 0 &&
                namedType.isTupleType) {
                text.Write(CreatePunctuation(SyntaxKind.OpenParenToken));

                var isFirst = true;

                var tupleTypes = namedType.tupleElementTypes;
                var tupleNames = namedType.tupleElementNames;

                for (var i = 0; i < tupleTypes.Length; i++) {
                    if (isFirst)
                        isFirst = false;
                    else
                        text.Write(CreatePunctuation(", "));

                    DisplayType(text, tupleTypes[i].type.type, format);

                    if (!tupleNames.IsDefaultOrEmpty) {
                        text.Write(CreateSpace());
                        text.Write(CreateIdentifier(tupleNames[i]));
                    }
                }

                text.Write(CreatePunctuation(SyntaxKind.CloseParenToken));
            } else if ((format.miscellaneousOptions & SymbolDisplayMiscellaneousOptions.NetFormat) == 0 &&
                    namedType.originalDefinition.specialType == SpecialType.ArrayT) {
                DisplayType(text, namedType.templateArguments[0].type.type, format);
                text.Write(CreatePunctuation(SyntaxKind.OpenBracketToken));
                text.Write(CreatePunctuation(SyntaxKind.CloseBracketToken));
            } else {
                DisplayTypeCore(text, namedType, format);
            }

            // TODO Consider omitting exclamation mark
            if (outerMostType &&
                (format.miscellaneousOptions & SymbolDisplayMiscellaneousOptions.SimplifyNullable) != 0) {
                text.Write(CreatePunctuation(SyntaxKind.ExclamationToken));
            }
        } else if (type is TemplateParameterSymbol templateParameter) {
            if ((format.templateOptions & SymbolDisplayTemplateOptions.IncludeTemplateParameters) != 0 &&
                !string.IsNullOrEmpty(templateParameter.name)) {
                text.Write(CreateIdentifier(templateParameter.name));
            }
        } else if (type is PointerTypeSymbol pointerType) {
            DisplayType(text, pointerType.pointedAtType, format);
            text.Write(CreatePunctuation(SyntaxKind.AsteriskToken));
        } else if (type is FunctionPointerTypeSymbol functionPointerType) {
            var signature = functionPointerType.signature;
            DisplayType(text, signature.returnType, format);
            text.Write(CreatePunctuation(SyntaxKind.OpenParenToken));

            var first = true;

            foreach (var param in signature.GetParameters()) {
                if (first)
                    first = false;
                else
                    text.Write(CreatePunctuation(", "));

                if ((format.parameterOptions & SymbolDisplayParameterOptions.IncludeModifiers) != 0)
                    DisplayConstExprRef(text, param.isConst, false, false, param.refKind);

                DisplayType(text, param.type, format);

                if (param.name != string.Empty &&
                    (format.parameterOptions & SymbolDisplayParameterOptions.IncludeName) != 0) {
                    text.Write(CreateSpace());
                    text.Write(CreateIdentifier(param.name));
                }
            }

            text.Write(CreatePunctuation(SyntaxKind.CloseParenToken));
            text.Write(CreatePunctuation(SyntaxKind.AsteriskToken));

            if (!functionPointerType.signature.isManaged)
                text.Write(CreatePunctuation(SyntaxKind.TildeToken));
        } else if (type is FunctionTypeSymbol functionType) {
            var signature = functionType.signature;
            DisplayType(text, signature.returnType, format);
            text.Write(CreatePunctuation(SyntaxKind.OpenParenToken));

            var first = true;

            foreach (var param in signature.GetParameters()) {
                if (first)
                    first = false;
                else
                    text.Write(CreatePunctuation(", "));

                if ((format.parameterOptions & SymbolDisplayParameterOptions.IncludeModifiers) != 0)
                    DisplayConstExprRef(text, param.isConst, false, false, param.refKind);

                DisplayType(text, param.type, format);

                if (param.name != string.Empty &&
                    (format.parameterOptions & SymbolDisplayParameterOptions.IncludeName) != 0) {
                    text.Write(CreateSpace());
                    text.Write(CreateIdentifier(param.name));
                }
            }

            text.Write(CreatePunctuation(SyntaxKind.CloseParenToken));
        }
    }

    private static void DisplayTypeCore(DisplayText text, NamedTypeSymbol namedType, SymbolDisplayFormat format) {
        if (namedType.containingSymbol is not null) {
            if ((format.memberOptions & SymbolDisplayMemberOptions.IncludeAccessibility) != 0)
                DisplayAccessibility(text, namedType);

            if ((format.memberOptions & SymbolDisplayMemberOptions.IncludeTypeModifiers) != 0)
                DisplayModifiers(text, namedType);
        }

        if ((format.miscellaneousOptions & SymbolDisplayMiscellaneousOptions.IncludeKeywords) != 0) {
            switch (namedType.typeKind) {
                case TypeKind.Class:
                    text.Write(CreateKeyword(SyntaxKind.ClassKeyword));
                    break;
                case TypeKind.Interface:
                    text.Write(CreateKeyword(SyntaxKind.InterfaceKeyword));
                    break;
                case TypeKind.Struct:
                    if (namedType.isUnionStruct) {
                        text.Write(CreateKeyword(SyntaxKind.UnionKeyword));
                        text.Write(CreateSpace());
                    }

                    text.Write(CreateKeyword(SyntaxKind.StructKeyword));
                    break;
                case TypeKind.Primitive:
                    text.Write(CreateKeyword("primitive"));
                    break;
                case TypeKind.Enum:
                    text.Write(CreateKeyword(SyntaxKind.EnumKeyword));
                    break;
                case TypeKind.Error:
                    text.Write(CreateKeyword("?"));
                    break;
                default:
                    throw ExceptionUtilities.UnexpectedValue(namedType.typeKind);
            }

            text.Write(CreateSpace());

            if (namedType.enumFlagsAttribute) {
                text.Write(CreateKeyword(SyntaxKind.FlagsKeyword));
                text.Write(CreateSpace());
            }

            if (namedType.explicitAlignment is not null) {
                text.Write(CreateKeyword(SyntaxKind.PackedKeyword));
                text.Write(CreatePunctuation(SyntaxKind.OpenParenToken));
                text.Write(CreateLiteral(DisplayText.FormatLiteral(namedType.explicitAlignment)));
                text.Write(CreatePunctuation(SyntaxKind.CloseParenToken));
                text.Write(CreateSpace());
            }
        }

        DisplayContainedNames(text, namedType, format);

        if (namedType is PrimitiveTypeSymbol)
            text.Write(CreateType(namedType.name));
        else if ((format.miscellaneousOptions & SymbolDisplayMiscellaneousOptions.NetFormat) != 0)
            text.Write(CreateIdentifier(namedType.metadataName));
        else
            text.Write(CreateIdentifier(namedType.name));

        if ((object)namedType.constructedFrom == namedType)
            DisplayTemplateParameters(text, namedType.templateParameters, format);
        else
            DisplayTemplateArguments(text, namedType.templateArguments, format);

        if ((format.miscellaneousOptions & SymbolDisplayMiscellaneousOptions.IncludeBaseList) != 0) {
            if (namedType.baseType is not null) {
                text.Write(CreateSpace());
                text.Write(CreateKeyword(SyntaxKind.ExtendsKeyword));
                text.Write(CreateSpace());
                DisplayType(text, namedType.baseType, SymbolDisplayFormat.ObjectCreationFormat);
            }

            var interfaces = namedType.Interfaces();

            if (interfaces.Length > 0) {
                text.Write(CreateSpace());
                text.Write(CreateKeyword(SyntaxKind.ImplementsKeyword));
                text.Write(CreateSpace());

                var first = true;

                foreach (var @interface in interfaces) {
                    if (first)
                        first = false;
                    else
                        text.Write(CreatePunctuation(", "));

                    DisplayType(text, @interface, SymbolDisplayFormat.ObjectCreationFormat);
                }
            }
        }

        DisplayTemplateConstraints(text, namedType.GetTemplateConstraintsNoComplete(), format);
    }

    internal static void DisplayTypeWithAnnotations(
        DisplayText text,
        TypeWithAnnotations type,
        SymbolDisplayFormat format) {
        DisplayType(text, type.type, format);

        if (type.isNullable)
            text.Write(CreatePunctuation(SyntaxKind.QuestionToken));
    }

    private static void DisplayContainedNames(DisplayText text, ISymbol symbol, SymbolDisplayFormat format) {
        if ((format.qualificationStyle & SymbolDisplayQualificationStyle.IncludeGlobalNamespace) != 0) {
            text.Write(CreateType("global"));
            text.Write(CreatePunctuation("::"));
        }

        var currentSymbol = symbol.containingSymbol;
        var includeTypes = (format.qualificationStyle & SymbolDisplayQualificationStyle.IncludeContainingTypes) != 0;
        var includeNamespaces =
            (format.qualificationStyle & SymbolDisplayQualificationStyle.IncludeContainingNamespaces) != 0;

        var nameText = new DisplayText();

        while (currentSymbol is not null) {
            if ((includeTypes && currentSymbol is TypeSymbol) ||
                (includeNamespaces && currentSymbol is NamespaceSymbol)) {
                if (currentSymbol is NamespaceSymbol ns && ns.isGlobalNamespace)
                    break;

                nameText.Write(CreatePunctuation(SyntaxKind.PeriodToken));
                nameText.Write(CreateType(currentSymbol.name));
                currentSymbol = currentSymbol.containingSymbol;
            } else {
                break;
            }
        }

        nameText.segments.Reverse();
        text.Write(nameText.segments);
    }

    private static void DisplayAssembly(DisplayText text, AssemblySymbol assembly) {
        text.Write(CreateIdentifier(assembly.identity.GetDisplayName()));
    }

    private static void DisplayModule(DisplayText text, ModuleSymbol module) {
        text.Write(CreateIdentifier(module.name));
    }

    private static void DisplayAlias(DisplayText text, AliasSymbol alias, SymbolDisplayFormat format) {
        if ((format.miscellaneousOptions & SymbolDisplayMiscellaneousOptions.UnwrapAliases) != 0) {
            text.Write(CreatePunctuation(SyntaxKind.OpenBracketToken));
            text.Write(CreateSpace());
            text.Write(CreateIdentifier(alias.name));
            text.Write(CreateSpace());
            text.Write(CreatePunctuation(SyntaxKind.OpenParenToken));
            AppendToDisplayText(text, alias.target);
            text.Write(CreatePunctuation(SyntaxKind.CloseParenToken));
            text.Write(CreateSpace());
            text.Write(CreatePunctuation(SyntaxKind.CloseBracketToken));
        } else {
            text.Write(CreateIdentifier(alias.name));
        }
    }

    private static void DisplayPreprocessingSymbol(DisplayText text, PreprocessingSymbol symbol) {
        text.Write(CreateIdentifier(symbol.name));
    }

    private static void DisplayLabel(DisplayText text, LabelSymbol label, SymbolDisplayFormat _) {
        text.Write(CreateIdentifier(label.name));
        text.Write(CreatePunctuation(SyntaxKind.ColonToken));
    }

    private static void DisplayToken(DisplayText text, TokenSymbol token, SymbolDisplayFormat _) {
        text.Write(CreateIdentifier(token.name));
    }

    private static void DisplayField(DisplayText text, FieldSymbol field, SymbolDisplayFormat format) {
        if ((format.memberOptions & SymbolDisplayMemberOptions.IncludeAttributes) != 0)
            DisplayAttributes(text, field.GetAttributes());

        if ((format.memberOptions & SymbolDisplayMemberOptions.IncludeAccessibility) != 0)
            DisplayAccessibility(text, field);

        if ((format.memberOptions & SymbolDisplayMemberOptions.IncludeTypeModifiers) != 0)
            DisplayModifiers(text, field);

        if ((format.memberOptions & SymbolDisplayMemberOptions.IncludeModifiers) != 0)
            DisplayConstExprRef(text, field.isConst, field.isFinal, field.isConstExpr, field.refKind);

        if ((format.memberOptions & SymbolDisplayMemberOptions.IncludeType) != 0) {
            DisplayType(text, field.type, ToMemberTypeFormat(format));
            text.Write(CreateSpace());
        }

        if ((format.memberOptions & SymbolDisplayMemberOptions.IncludeContainingType) != 0)
            DisplayContainedNames(text, field, format);

        text.Write(CreateIdentifier(field.name));
    }

    private static void DisplayProperty(DisplayText text, PropertySymbol property, SymbolDisplayFormat format) {
        if ((format.memberOptions & SymbolDisplayMemberOptions.IncludeAttributes) != 0)
            DisplayAttributes(text, property.GetAttributes());

        if ((format.memberOptions & SymbolDisplayMemberOptions.IncludeAccessibility) != 0)
            DisplayAccessibility(text, property);

        if ((format.memberOptions & SymbolDisplayMemberOptions.IncludeTypeModifiers) != 0)
            DisplayModifiers(text, property);

        if ((format.memberOptions & SymbolDisplayMemberOptions.IncludeModifiers) != 0)
            DisplayConstExprRef(text, false, false, false, property.refKind);

        if ((format.miscellaneousOptions & SymbolDisplayMiscellaneousOptions.IncludePropertyKeyword) != 0) {
            text.Write(CreateKeyword(SyntaxKind.PropertyKeyword));
            text.Write(CreateSpace());
        }

        if ((format.memberOptions & SymbolDisplayMemberOptions.IncludeType) != 0) {
            DisplayType(text, property.type, ToMemberTypeFormat(format));
            text.Write(CreateSpace());
        }

        if ((format.memberOptions & SymbolDisplayMemberOptions.IncludeContainingType) != 0)
            DisplayContainedNames(text, property, format);

        text.Write(CreateIdentifier(property.name));

        if ((format.miscellaneousOptions & SymbolDisplayMiscellaneousOptions.IncludePropertyBody) != 0) {
            text.Write(CreateSpace());

            text.Write(CreatePunctuation(SyntaxKind.OpenBraceToken));
            text.indent++;
            text.WriteLine();

            if (property.getMethod is { } getMethod) {
                text.Write(CreateKeyword(SyntaxKind.GetKeyword));
                text.Write(CreatePunctuation(" => "));
                text.Write(CreateIdentifier(getMethod.name));
                text.Write(CreatePunctuation(SyntaxKind.OpenParenToken));
                text.Write(CreatePunctuation(SyntaxKind.CloseParenToken));
                text.WriteLine();
            }

            if (property.setMethod is { } setMethod) {
                text.Write(CreateKeyword(SyntaxKind.SetKeyword));
                text.Write(CreatePunctuation(" => "));
                text.Write(CreateIdentifier(setMethod.name));
                text.Write(CreatePunctuation(SyntaxKind.OpenParenToken));
                text.Write(CreateIdentifier("value"));
                text.Write(CreatePunctuation(SyntaxKind.CloseParenToken));
                text.WriteLine();
            }

            text.indent--;
            text.Write(CreatePunctuation(SyntaxKind.CloseBraceToken));
        }
    }

    private static void DisplayParameter(DisplayText text, ParameterSymbol parameter, SymbolDisplayFormat format) {
        var needSpace = false;

        if ((format.memberOptions & SymbolDisplayMemberOptions.IncludeAttributes) != 0)
            DisplayAttributes(text, parameter.GetAttributes());

        if ((format.parameterOptions & SymbolDisplayParameterOptions.IncludeModifiers) != 0)
            DisplayConstExprRef(text, parameter.isConst, false, parameter.isConstExpr, parameter.refKind);

        if ((format.parameterOptions & SymbolDisplayParameterOptions.IncludeType) != 0) {
            DisplayType(text, parameter.type, ToMemberTypeFormat(format));
            needSpace = true;
        }

        if ((format.parameterOptions & SymbolDisplayParameterOptions.IncludeName) != 0 &&
            !string.IsNullOrEmpty(parameter.name)) {
            if (needSpace)
                text.Write(CreateSpace());

            text.Write(CreateIdentifier(parameter.name));
            needSpace = true;
        }

        if ((format.parameterOptions & SymbolDisplayParameterOptions.IncludeDefaultValue) != 0 &&
            parameter.hasExplicitDefaultValue) {
            if (needSpace) {
                text.Write(CreateSpace());
                text.Write(CreatePunctuation(SyntaxKind.EqualsToken));
                text.Write(CreateSpace());
            }

            DisplayText.DisplayConstant(text, parameter.explicitDefaultConstantValue);
        }
    }

    private static SymbolDisplayFormat ToMemberTypeFormat(SymbolDisplayFormat format) {
        format = format.WithOptions(format.memberOptions & ~(SymbolDisplayMemberOptions.IncludeTypeModifiers |
                                                             SymbolDisplayMemberOptions.IncludeAccessibility));
        return format.WithOptions(format.templateOptions & ~SymbolDisplayTemplateOptions.IncludeTemplateConstraints);
    }

    private static void DisplayTemplateParameter(
        DisplayText text,
        TemplateParameterSymbol templateParameter,
        SymbolDisplayFormat format) {
        var needSpace = false;

        if ((format.memberOptions & SymbolDisplayMemberOptions.IncludeAttributes) != 0)
            DisplayAttributes(text, templateParameter.GetAttributes());

        if ((format.miscellaneousOptions & SymbolDisplayMiscellaneousOptions.ExpandTemplateParameter) != 0) {
            DisplayType(text, templateParameter.underlyingType.type, format);
            needSpace = true;
        }

        if ((format.templateOptions & SymbolDisplayTemplateOptions.IncludeTemplateParameters) != 0 &&
            !string.IsNullOrEmpty(templateParameter.name)) {
            if (needSpace)
                text.Write(CreateSpace());

            text.Write(CreateIdentifier(templateParameter.name));
        }

        if ((format.templateOptions & SymbolDisplayTemplateOptions.IncludeTemplateConstraints) != 0) {
            var constraints = templateParameter.constraintTypes;

            if (constraints.Length > 0) {
                text.Write(CreateSpace());
                text.Write(CreateKeyword(SyntaxKind.ExtendsKeyword));
                text.Write(CreateSpace());

                var isFirst = true;

                foreach (var constraint in constraints) {
                    if (isFirst) {
                        isFirst = false;
                    } else {
                        text.Write(CreatePunctuation(SyntaxKind.CommaToken));
                        text.Write(CreateSpace());
                    }

                    DisplayType(text, constraint.type, format);
                }
            }
        }

        if ((format.templateOptions & SymbolDisplayTemplateOptions.IncludeTemplateDefaultValues) != 0) {
            var defaultValue = templateParameter.defaultValue;

            if (defaultValue is not null) {
                text.Write(CreateSpace());
                text.Write(CreatePunctuation(SyntaxKind.EqualsToken));
                text.Write(CreateSpace());

                if (defaultValue.isConstant)
                    DisplayText.DisplayConstant(text, defaultValue.constant);
                else
                    DisplayType(text, defaultValue.type.type, format);
            }
        }
    }

    private static void DisplayDataContainer(
        DisplayText text,
        DataContainerSymbol dataContainer,
        SymbolDisplayFormat format) {
        if ((format.memberOptions & SymbolDisplayMemberOptions.IncludeModifiers) != 0) {
            DisplayConstExprRef(
                text,
                dataContainer.isConst,
                dataContainer.isFinal,
                dataContainer.isConstExpr,
                dataContainer.refKind
            );
        }

        if ((format.memberOptions & SymbolDisplayMemberOptions.IncludeType) != 0) {
            DisplayType(text, dataContainer.type, ToMemberTypeFormat(format));
            text.Write(CreateSpace());
        }

        text.Write(CreateIdentifier(dataContainer.name));
    }

    private static void DisplayTemplateArguments(
        DisplayText text,
        ImmutableArray<TypeOrConstant> templateArguments,
        SymbolDisplayFormat format) {
        if ((format.templateOptions & SymbolDisplayTemplateOptions.IncludeTemplateParameters) != 0 &&
            templateArguments.Length > 0) {
            text.Write(CreatePunctuation(SyntaxKind.LessThanToken));

            var isFirst = true;

            foreach (var templateArgument in templateArguments) {
                if (isFirst) {
                    isFirst = false;
                } else {
                    text.Write(CreatePunctuation(SyntaxKind.CommaToken));
                    text.Write(CreateSpace());
                }

                if (templateArgument.isConstant)
                    DisplayText.DisplayConstant(text, templateArgument.constant);
                else
                    AppendToDisplayText(text, templateArgument.type.type, SymbolDisplayFormat.QualifiedNameFormat);
            }

            text.Write(CreatePunctuation(SyntaxKind.GreaterThanToken));
        }
    }

    private static void DisplayTemplateParameters(
        DisplayText text,
        ImmutableArray<TemplateParameterSymbol> templateParameters,
        SymbolDisplayFormat format) {
        if ((format.templateOptions & SymbolDisplayTemplateOptions.IncludeTemplateParameters) != 0 &&
            templateParameters.Length > 0) {
            text.Write(CreatePunctuation(SyntaxKind.LessThanToken));
            var first = true;

            foreach (var templateParameter in templateParameters) {
                if (first)
                    first = false;
                else
                    text.Write(CreatePunctuation(", "));

                DisplayTemplateParameter(
                    text,
                    templateParameter,
                    format.AddOptions(SymbolDisplayMiscellaneousOptions.SimplifyNullable)
                );
            }

            text.Write(CreatePunctuation(SyntaxKind.GreaterThanToken));
        }
    }

    private static void DisplayTemplateConstraints(
        DisplayText text,
        ImmutableArray<BoundExpression> templateConstraints,
        SymbolDisplayFormat format) {
        if ((format.templateOptions & SymbolDisplayTemplateOptions.IncludeTemplateConstraints) != 0 &&
            !templateConstraints.IsDefaultOrEmpty) {
            text.Write(CreateSpace());
            text.Write(CreateKeyword(SyntaxKind.WhereKeyword));
            text.Write(CreateSpace());
            text.Write(CreatePunctuation(SyntaxKind.OpenBraceToken));
            text.Write(CreateSpace());

            foreach (var constraint in templateConstraints) {
                DisplayText.DisplayNode(text, constraint);
                text.Write(CreatePunctuation(SyntaxKind.SemicolonToken));
                text.Write(CreateSpace());
            }

            text.Write(CreatePunctuation(SyntaxKind.CloseBraceToken));
        }
    }

    private static void DisplayMethod(DisplayText text, MethodSymbol method, SymbolDisplayFormat format) {
        if ((format.memberOptions & SymbolDisplayMemberOptions.IncludeAttributes) != 0)
            DisplayAttributes(text, method.GetAttributes());

        if ((format.memberOptions & SymbolDisplayMemberOptions.IncludeAccessibility) != 0)
            DisplayAccessibility(text, method);

        if ((format.memberOptions & SymbolDisplayMemberOptions.IncludeTypeModifiers) != 0)
            DisplayModifiers(text, method);

        if ((format.memberOptions & SymbolDisplayMemberOptions.IncludeModifiers) != 0)
            DisplayConstExprRef(text, method.isEffectivelyConst, false, false, method.refKind);

        if ((format.memberOptions & SymbolDisplayMemberOptions.IncludeType) != 0) {
            DisplayType(text, method.returnType, ToMemberTypeFormat(format));
            text.Write(CreateSpace());
        }

        if ((format.memberOptions & SymbolDisplayMemberOptions.IncludeContainingType) != 0)
            DisplayContainedNames(text, method, format);

        if (method is FunctionMethodSymbol or FunctionPointerMethodSymbol)
            DisplayType(text, method.returnType, ToMemberTypeFormat(format));
        else
            text.Write(CreateIdentifier(method.name));

        if ((object)method.constructedFrom == method)
            DisplayTemplateParameters(text, method.templateParameters, format);
        else
            DisplayTemplateArguments(text, method.templateArguments, format);

        if ((format.memberOptions & SymbolDisplayMemberOptions.IncludeParameters) != 0) {
            text.Write(CreatePunctuation(SyntaxKind.OpenParenToken));

            if (!method.parameters.IsDefault) {
                for (var i = 0; i < method.parameterCount; i++) {
                    if (i > 0) {
                        text.Write(CreatePunctuation(SyntaxKind.CommaToken));
                        text.Write(CreateSpace());
                    }

                    DisplayParameter(text, method.parameters[i], format);
                }
            }

            text.Write(CreatePunctuation(SyntaxKind.CloseParenToken));
        }

        if ((format.memberOptions & SymbolDisplayMemberOptions.IncludeModifiers) != 0 && method.coerceArguments) {
            text.Write(CreateSpace());
            text.Write(CreateKeyword(SyntaxKind.ImplicitKeyword));
        }

        if ((format.memberOptions & SymbolDisplayMemberOptions.IncludeModifiers) != 0)
            DisplaySpecifiers(text, method);

        DisplayTemplateConstraints(text, method.templateConstraints, format);
    }

    private static void DisplaySpecifiers(DisplayText text, MethodSymbol method) {
        if (method.shouldExpand) {
            text.Write(CreateSpace());
            text.Write(CreateKeyword(SyntaxKind.ExpandKeyword));
        }

        if (method.shouldMemoizeIfPure) {
            text.Write(CreateSpace());
            text.Write(CreateKeyword(SyntaxKind.MemoizeKeyword));
        }

        if (method.isNoAlloc) {
            text.Write(CreateSpace());
            text.Write(CreateKeyword(SyntaxKind.NoallocKeyword));
        }

        if (method.isNoThrow) {
            text.Write(CreateSpace());
            text.Write(CreateKeyword(SyntaxKind.NothrowKeyword));
        }

        if (method.isPure) {
            text.Write(CreateSpace());
            text.Write(CreateKeyword(SyntaxKind.PureKeyword));
        }
    }

    private static void DisplayAttributes(DisplayText text, ImmutableArray<AttributeData> attributes) {
        foreach (var attribute in attributes) {
            text.Write(CreatePunctuation(SyntaxKind.OpenBracketToken));
            text.Write(CreateIdentifier(attribute.attributeClass.name));
            text.Write(CreatePunctuation(SyntaxKind.OpenParenToken));

            var isFirst = true;

            foreach (var argument in attribute._commonConstructorArguments) {
                if (isFirst)
                    isFirst = false;
                else
                    text.Write(CreatePunctuation(", "));

                var constantValue = new ConstantValue(
                    argument.value,
                    SpecialTypeExtensions.SpecialTypeFromLiteralValue(argument.value)
                );

                DisplayText.DisplayConstant(text, constantValue);
            }

            text.Write(CreatePunctuation(SyntaxKind.CloseParenToken));
            text.Write(CreatePunctuation(SyntaxKind.CloseBracketToken));
        }
    }

    private static void DisplayNamespace(DisplayText text, NamespaceSymbol symbol, SymbolDisplayFormat format) {
        if ((format.miscellaneousOptions & SymbolDisplayMiscellaneousOptions.IncludeKeywords) != 0) {
            text.Write(CreateKeyword("namespace"));
            text.Write(CreateSpace());
        }

        DisplayContainedNames(text, symbol, format);

        if (!symbol.isGlobalNamespace ||
            ((format.qualificationStyle & SymbolDisplayQualificationStyle.IncludeGlobalNamespace) == 0)) {
            Debug.Assert(symbol.name == "" == symbol.isGlobalNamespace);

            if (symbol.isGlobalNamespace)
                text.Write(CreateIdentifier("<global>"));
            else
                text.Write(CreateIdentifier(symbol.name));
        }
    }

    private static void DisplayModifiers(DisplayText text, Symbol symbol) {
        if (symbol.IsLowLevel()) {
            text.Write(CreateKeyword(SyntaxKind.LowlevelKeyword));
            text.Write(CreateSpace());
        }

        if (symbol.isStatic) {
            text.Write(CreateKeyword(SyntaxKind.StaticKeyword));
            text.Write(CreateSpace());
        }

        if (symbol.isExtern) {
            text.Write(CreateKeyword(SyntaxKind.ExternKeyword));
            text.Write(CreateSpace());
        }

        if (symbol.isSealed) {
            text.Write(CreateKeyword(SyntaxKind.SealedKeyword));
            text.Write(CreateSpace());
        }

        if (symbol.isVirtual) {
            text.Write(CreateKeyword(SyntaxKind.VirtualKeyword));
            text.Write(CreateSpace());
        }

        if (symbol.isAbstract) {
            text.Write(CreateKeyword(SyntaxKind.AbstractKeyword));
            text.Write(CreateSpace());
        }

        if (symbol.isOverride) {
            text.Write(CreateKeyword(SyntaxKind.OverrideKeyword));
            text.Write(CreateSpace());
        }
    }

    private static void DisplayAccessibility(DisplayText text, Symbol symbol) {
        switch (symbol.declaredAccessibility) {
            case Accessibility.Public:
                text.Write(CreateKeyword(SyntaxKind.PublicKeyword));
                text.Write(CreateSpace());
                break;
            case Accessibility.Protected:
                text.Write(CreateKeyword(SyntaxKind.ProtectedKeyword));
                text.Write(CreateSpace());
                break;
            case Accessibility.Private:
                text.Write(CreateKeyword(SyntaxKind.PrivateKeyword));
                text.Write(CreateSpace());
                break;
            case Accessibility.Internal:
                text.Write(CreateKeyword(SyntaxKind.InternalKeyword));
                text.Write(CreateSpace());
                break;
            case Accessibility.InternalOrProtected:
                text.Write(CreateKeyword("internal | protected"));
                text.Write(CreateSpace());
                break;
            case Accessibility.InternalAndProtected:
                text.Write(CreateKeyword("internal & protected"));
                text.Write(CreateSpace());
                break;
        }
    }

    private static void DisplayConstExprRef(
        DisplayText text,
        bool isConst,
        bool isFinal,
        bool isConstExpr,
        RefKind refKind) {
        if (isConst) {
            text.Write(CreateKeyword(SyntaxKind.ConstKeyword));
            text.Write(CreateSpace());
        }

        if (isFinal) {
            text.Write(CreateKeyword(SyntaxKind.FinalKeyword));
            text.Write(CreateSpace());
        }

        if (isConstExpr) {
            text.Write(CreateKeyword(SyntaxKind.ConstexprKeyword));
            text.Write(CreateSpace());
        }

        if (refKind != RefKind.None) {
            text.Write(CreateKeyword(refKind == RefKind.Out ? SyntaxKind.OutKeyword : SyntaxKind.RefKeyword));
            text.Write(CreateSpace());
        }

        if (refKind is RefKind.RefConst) {
            text.Write(CreateKeyword(SyntaxKind.ConstKeyword));
            text.Write(CreateSpace());
        }

        if (refKind is RefKind.RefFinal) {
            text.Write(CreateKeyword(SyntaxKind.FinalKeyword));
            text.Write(CreateSpace());
        }
    }
}
