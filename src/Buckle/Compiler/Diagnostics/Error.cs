using System.Text;
using Buckle.CodeAnalysis.Binding;
using Buckle.CodeAnalysis.Display;
using Buckle.CodeAnalysis.Symbols;
using Buckle.CodeAnalysis.Syntax;
using Buckle.CodeAnalysis.Text;
using Buckle.Utilities;
using Diagnostics;

namespace Buckle.Diagnostics;

/// <summary>
/// All predefined error messages that can be used by the compiler.
/// The return value for all methods is a new diagnostic that needs to be manually handled or added to a
/// <see cref="DiagnosticQueue<T>" />.
/// The parameters for all methods allow the error messages to be more dynamic and represent the error more accurately.
/// </summary>
internal static class Error {
    /// <summary>
    /// Temporary error messages.
    /// Once the compiler is finished, this class will be unnecessary.
    /// </summary>
    internal static class Unsupported {
        internal static BelteDiagnostic NonTypeTemplateFunction(TextLocation location) {
            var message = "unsupported: cannot declare a non-type template local function";
            return CreateError(DiagnosticCode.UNS_NonTypeTemplateFunction, location, message);
        }

        internal static BelteDiagnostic GraphicsDll() {
            var message = "unsupported: cannot use the graphics project type when building for .NET or transpiling to C#; consider executing instead";
            return CreateError(DiagnosticCode.UNS_GraphicsDll, null, message);
        }

        internal static BelteDiagnostic ILOpCode(TextLocation location, string opCode) {
            var message = $"unsupported: inline IL instruction '{opCode}' not supported";
            return CreateError(DiagnosticCode.UNS_ILOpCode, location, message);
        }

        internal static BelteDiagnostic NonIntegralEnum(TextLocation location) {
            var message = $"unsupported: cannot use non-integral enums when building for .NET, transpiling to C#, or executing";
            return CreateError(DiagnosticCode.UNS_NonIntegralEnum, location, message);
        }

        internal static Diagnostic GraphicsCall() {
            var message = $"cannot make Graphics calls when the output kind is not graphics";
            return CreateError(DiagnosticCode.UNS_GraphicsCall, message);
        }

        internal static BelteDiagnostic InlineIL(TextLocation location) {
            var message = $"unsupported: cannot use inline IL when transpiling to C#";
            return CreateError(DiagnosticCode.UNS_InlineIL, location, message);
        }
    }

    internal static BelteDiagnostic InvalidReference(string reference) {
        var message = $"\"{reference}\": file is not a valid assembly";
        return CreateError(DiagnosticCode.ERR_InvalidReference, null, message);
    }

    internal static Diagnostic BadCharacter(char input) {
        var message = $"unexpected character '{input}'";
        return CreateError(DiagnosticCode.ERR_BadCharacter, message);
    }

    internal static Diagnostic UnexpectedToken(SyntaxKind unexpected) {
        var message = $"unexpected {DiagnosticText(unexpected)}";
        return CreateError(DiagnosticCode.ERR_UnexpectedToken, message);
    }

    internal static Diagnostic UnexpectedTokenExpectedAnother(SyntaxKind unexpected, SyntaxKind expected) {
        var message = $"unexpected {DiagnosticText(unexpected)}, expected {DiagnosticText(expected, false)}";
        return CreateError(DiagnosticCode.ERR_UnexpectedTokenExpectedAnother, message);
    }

    internal static Diagnostic ExpectedTokenAtEOF(SyntaxKind expected) {
        var message = $"expected {DiagnosticText(expected, false)} at end of input";
        return CreateError(DiagnosticCode.ERR_ExpectedTokenAtEOF, message);
    }

    internal static Diagnostic UnexpectedTokenExpectedOthers(SyntaxKind unexpected, SyntaxKind expected1, SyntaxKind expected2) {
        var message = $"unexpected {DiagnosticText(unexpected)}, expected {DiagnosticText(expected1, false)} or {DiagnosticText(expected2, false)}";
        return CreateError(DiagnosticCode.ERR_UnexpectedTokenExpectedOthers, message);
    }

    internal static Diagnostic ExpectedTokensAtEOF(SyntaxKind expected1, SyntaxKind expected2) {
        var message = $"expected {DiagnosticText(expected1, false)} or {DiagnosticText(expected2, false)} at end of input";
        return CreateError(DiagnosticCode.ERR_ExpectedTokensAtEOF, message);
    }

    internal static BelteDiagnostic UnexpectedToken(TextLocation location, SyntaxKind kind) {
        var message = $"unexpected {DiagnosticText(kind)}";
        return CreateError(DiagnosticCode.ERR_UnexpectedToken, location, message);
    }

    internal static BelteDiagnostic NoImplicitConversion(TextLocation location, TypeSymbol from, TypeSymbol to) {
        var message = $"cannot convert from type '{from.ToNullOrString()}' to '{to.ToNullOrString()}' implicitly";
        return CreateError(DiagnosticCode.ERR_NoImplicitConversion, location, message);
    }

    internal static BelteDiagnostic CannotConvertImplicitly(TextLocation location, TypeSymbol from, TypeSymbol to) {
        var message = $"cannot convert from type '{from.ToNullOrString()}' to '{to.ToNullOrString()}' implicitly; an explicit conversion exists (are you missing a cast?)";
        var suggestion = $"({to.ToNullOrString()})%";
        return CreateError(DiagnosticCode.ERR_CannotConvertImplicitly, location, message, suggestion);
    }

    internal static BelteDiagnostic CannotConvertImplicitlyNullable(TextLocation location, TypeSymbol from, TypeSymbol to) {
        var message = $"cannot convert from type '{from.ToNullOrString()}' to '{to.ToNullOrString()}' implicitly; an explicit conversion exists (are you missing a cast?)";
        var suggestions = (string[])[$"({to.ToNullOrString()})%", "(%)!"];
        return CreateError(DiagnosticCode.ERR_CannotConvertImplicitlyNullable, location, message, suggestions);
    }

    internal static BelteDiagnostic InvalidUnaryOperatorUse(TextLocation location, string op, TypeSymbol operand) {
        var message = $"unary operator '{op}' is not defined for type '{operand.ToNullOrString()}'";
        return CreateError(DiagnosticCode.ERR_InvalidUnaryOperatorUse, location, message);
    }

    internal static BelteDiagnostic NamedArgumentTwice(TextLocation location, string name) {
        var message = $"named argument '{name}' cannot be specified multiple times";
        return CreateError(DiagnosticCode.ERR_NamedArgumentTwice, location, message);
    }

    internal static BelteDiagnostic InvalidBinaryOperatorUse(TextLocation location, string op, TypeSymbol left, TypeSymbol right) {
        var message = $"binary operator '{op}' is not defined for operands of types '{left.ToNullOrString()}' and '{right.ToNullOrString()}'";
        return CreateError(DiagnosticCode.ERR_InvalidBinaryOperatorUse, location, message);
    }

    internal static BelteDiagnostic GlobalStatementsInMultipleFiles(TextLocation location) {
        var message = "multiple files with global statements creates ambiguous entry point";
        return CreateError(DiagnosticCode.ERR_GlobalStatementsInMultipleFiles, location, message);
    }

    internal static BelteDiagnostic BadArgumentName(TextLocation location, string methodName, string name) {
        var message = $"the best overload for '{methodName}' does not have a parameter named '{name}'";
        return CreateError(DiagnosticCode.ERR_BadArgumentName, location, message);
    }

    internal static BelteDiagnostic MainAndGlobals(TextLocation location) {
        var message = "declaring a main method and using global statements creates ambiguous entry point";
        return CreateError(DiagnosticCode.ERR_MainAndGlobals, location, message);
    }

    internal static BelteDiagnostic UndefinedSymbol(TextLocation location, string name) {
        var message = $"undefined symbol '{name}'";
        return CreateError(DiagnosticCode.ERR_UndefinedSymbol, location, message);
    }

    internal static BelteDiagnostic NotAllPathsReturn(TextLocation location) {
        var message = "not all code paths return a value";
        return CreateError(DiagnosticCode.ERR_NotAllPathsReturn, location, message);
    }

    internal static BelteDiagnostic CannotConvert(TextLocation location, TypeSymbol from, TypeSymbol to) {
        var message = $"cannot convert from type '{from.ToNullOrString()}' to '{to.ToNullOrString()}'";
        return CreateError(DiagnosticCode.ERR_CannotConvert, location, message);
    }

    internal static BelteDiagnostic CannotConvert(TextLocation location, string from, TypeSymbol to) {
        var message = $"cannot convert from type '{from}' to '{to.ToNullOrString()}'";
        return CreateError(DiagnosticCode.ERR_CannotConvert, location, message);
    }

    internal static BelteDiagnostic CannotConvertArgument(TextLocation location, object from, TypeSymbol to, int argument) {
        var message = $"argument {argument}: cannot convert from type '{ToNullOrString(from)}' to '{to.ToNullOrString()}'";
        return CreateError(DiagnosticCode.ERR_CannotConvertArgument, location, message);
    }

    internal static Diagnostic AmbiguousElse() {
        var message = "ambiguous which statement this else-clause belongs to; use curly braces";
        return CreateError(DiagnosticCode.ERR_AmbiguousElse, message);
    }

    internal static BelteDiagnostic CannotApplyIndexing(TextLocation location, TypeSymbol type) {
        var message = $"cannot apply indexing with [] to an expression of type '{type.ToNullOrString()}'";
        return CreateError(DiagnosticCode.ERR_CannotApplyIndexing, location, message);
    }

    internal static Diagnostic UnterminatedString() {
        var message = "unterminated string literal";
        return CreateError(DiagnosticCode.ERR_UnterminatedString, message);
    }

    internal static BelteDiagnostic CannotCallNonMethod(TextLocation location) {
        var message = $"called object is not a method";
        return CreateError(DiagnosticCode.ERR_CannotCallNonMethod, location, message);
    }

    internal static BelteDiagnostic InvalidExpressionStatement(TextLocation location) {
        var message = "only assignment, call, throw, and increment expressions can be used as a statement";
        return CreateError(DiagnosticCode.ERR_InvalidExpressionStatement, location, message);
    }

    internal static BelteDiagnostic CannotReturnFromDefer(TextLocation location) {
        var message = "control cannot leave the body of a defer statement";
        return CreateError(DiagnosticCode.ERR_CannotReturnFromDefer, location, message);
    }

    internal static BelteDiagnostic InvalidBreakOrContinue(TextLocation location) {
        var message = $"break and continue statements can only be used within a loop";
        return CreateError(DiagnosticCode.ERR_InvalidBreakOrContinue, location, message);
    }

    internal static BelteDiagnostic UnexpectedReturnValue(TextLocation location) {
        var message = "cannot return a value in a method returning void";
        return CreateError(DiagnosticCode.ERR_UnexpectedReturnValue, location, message);
    }

    internal static BelteDiagnostic MissingReturnValue(TextLocation location) {
        var message = "cannot return without a value in a method returning non-void";
        return CreateError(DiagnosticCode.ERR_MissingReturnValue, location, message);
    }

    internal static BelteDiagnostic NoInitOnImplicit(TextLocation location) {
        var message = "implicitly-typed locals must have initializer";
        return CreateError(DiagnosticCode.ERR_NoInitOnImplicit, location, message);
    }

    internal static Diagnostic UnterminatedComment() {
        var message = "unterminated multi-line comment";
        return CreateError(DiagnosticCode.ERR_UnterminatedComment, message);
    }

    internal static BelteDiagnostic NullAssignOnImplicit(TextLocation location) {
        var message = $"cannot assign <null> to an implicitly-typed data container";
        return CreateError(DiagnosticCode.ERR_NullAssignOnImplicit, location, message);
    }

    internal static Diagnostic NoCatchOrFinally() {
        var message = "try statement must have a catch or finally";
        return CreateError(DiagnosticCode.ERR_NoCatchOrFinally, message);
    }

    internal static Diagnostic ExpectedOverloadableOperator() {
        var message = $"expected overloadable unary, arithmetic, equality, or comparison operator";
        return CreateError(DiagnosticCode.ERR_ExpectedOverloadableOperator, message);
    }

    internal static Diagnostic ExpectedOverloadableBinaryOperator() {
        var message = $"expected overloadable arithmetic, equality, or comparison operator";
        return CreateError(DiagnosticCode.ERR_ExpectedOverloadableBinaryOperator, message);
    }

    internal static Diagnostic ExpectedOverloadableUnaryOperator() {
        var message = $"expected overloadable unary operator";
        return CreateError(DiagnosticCode.ERR_ExpectedOverloadableUnaryOperator, message);
    }

    internal static BelteDiagnostic InitializeByReferenceWithByValue(TextLocation location) {
        var message = $"a by-reference data container must be initialized with a reference";
        return CreateError(DiagnosticCode.ERR_InitializeByReferenceWithByValue, location, message);
    }

    internal static BelteDiagnostic InitializeByValueWithByReference(TextLocation location) {
        var message = $"cannot initialize a by-value data container with a reference";
        return CreateError(DiagnosticCode.ERR_InitializeByValueWithByReference, location, message);
    }

    internal static BelteDiagnostic ReferenceToConstant(TextLocation location) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"cannot assign a reference to a constant to a by-reference data container expecting a reference to a data container";
        // return CreateError(DiagnosticCode.ERR_ReferenceToConstant, location, message);
    }

    internal static BelteDiagnostic VoidUsedAsType(TextLocation location) {
        var message = "cannot use void as a type";
        return CreateError(DiagnosticCode.ERR_VoidUsedAsType, location, message);
    }

    internal static Diagnostic ExpectedToken(string name) {
        var message = $"expected {name}";
        return CreateError(DiagnosticCode.ERR_ExpectedToken, message);
    }

    internal static Diagnostic ExpectedToken(SyntaxKind type) {
        return ExpectedToken(DiagnosticText(type));
    }

    internal static BelteDiagnostic WrongArgumentCount(TextLocation location, string name, int argCount) {
        var message = $"no overload for method '{name}' takes {argCount} arguments";
        return CreateError(DiagnosticCode.ERR_WrongArgumentCount, location, message);
    }

    internal static BelteDiagnostic AmbiguousMethodOverload(TextLocation location, MethodSymbol[] symbols) {
        var message = new StringBuilder($"call is ambiguous between ");

        for (var i = 0; i < symbols.Length; i++) {
            if (i == symbols.Length - 1 && i > 1)
                message.Append(", and ");
            else if (i == symbols.Length - 1)
                message.Append(" and ");
            else if (i > 0)
                message.Append(", ");

            message.Append($"'{symbols[i]}'");
        }

        return CreateError(DiagnosticCode.ERR_AmbiguousMethodOverload, location, message.ToString());
    }

    internal static BelteDiagnostic NoSuchMember(TextLocation location, TypeSymbol operand, string text) {
        var message = $"'{operand.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' contains no such member '{text}'";
        return CreateError(DiagnosticCode.ERR_NoSuchMember, location, message);
    }

    internal static BelteDiagnostic NoSuchField(TextLocation location, TypeSymbol operand, string text) {
        var message = $"'{operand.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' contains no such field '{text}'";
        return CreateError(DiagnosticCode.ERR_NoSuchField, location, message);
    }

    internal static BelteDiagnostic NoSuchMember(TextLocation location, BoundExpression operand, string text) {
        var message = $"'{operand}' contains no such member '{text}'";
        return CreateError(DiagnosticCode.ERR_NoSuchMember, location, message);
    }

    internal static BelteDiagnostic AssignableLValueExpected(TextLocation location) {
        var message = "left side of assignment operation must be a variable, parameter, field, or indexer";
        return CreateError(DiagnosticCode.ERR_AssignableLValueExpected, location, message);
    }

    internal static BelteDiagnostic ConstantToNonConstantReference(TextLocation location) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"cannot assign a reference to a data container to a by-reference data container expecting a reference to a constant";
        // return CreateError(DiagnosticCode.ERR_ConstantToNonConstantReference, location, message);
    }

    internal static BelteDiagnostic ParameterAlreadySpecified(TextLocation location, string name) {
        var message = $"named argument '{name}' specifies a parameter for which a positional argument has already been given";
        return CreateError(DiagnosticCode.ERR_ParameterAlreadySpecified, location, message);
    }

    internal static BelteDiagnostic DefaultMustBeConstant(TextLocation location, string name) {
        var message = $"default parameter value for '{name}' must be a compile-time constant";
        return CreateError(DiagnosticCode.ERR_DefaultMustBeConstant, location, message);
    }

    internal static BelteDiagnostic DefaultBeforeNoDefault(TextLocation location) {
        var message = "all optional parameters must be specified after any required parameters";
        return CreateError(DiagnosticCode.ERR_DefaultBeforeNoDefault, location, message);
    }

    internal static BelteDiagnostic ConstantAndVariable(TextLocation location) {
        var message = "cannot mark a data container as both constant and variable";
        return CreateError(DiagnosticCode.ERR_ConstantAndVariable, location, message);
    }

    internal static BelteDiagnostic CannotImplyNull(TextLocation location, int argument, TypeSymbol type) {
        var message = $"argument {argument}: cannot implicitly pass 'null' to a parameter of non-nullable type '{type}'";
        return CreateError(DiagnosticCode.ERR_CannotImplyNull, location, message);
    }

    internal static BelteDiagnostic ModifierAlreadyApplied(TextLocation location, SyntaxToken modifier) {
        var message = $"modifier '{modifier.text}' has already been applied to this item";
        return CreateError(DiagnosticCode.ERR_ModifierAlreadyApplied, location, message);
    }

    internal static Diagnostic CannotUseRef() {
        var message = "cannot use a reference type in this context";
        return CreateError(DiagnosticCode.ERR_CannotUseRef, message);
    }

    internal static BelteDiagnostic DivideByZero(TextLocation location) {
        var message = "cannot divide by zero";
        return CreateError(DiagnosticCode.ERR_DivideByZero, location, message);
    }

    internal static Diagnostic UnrecognizedEscapeSequence(char escapeChar) {
        var message = $"unrecognized escape sequence '\\{escapeChar}'";
        return CreateError(DiagnosticCode.ERR_UnrecognizedEscapeSequence, message);
    }

    internal static BelteDiagnostic PrimitivesDoNotHaveMembers(TextLocation location) {
        var message = "primitive types do not contain any members";
        return CreateError(DiagnosticCode.ERR_PrimitivesDoNotHaveMembers, location, message);
    }

    internal static BelteDiagnostic CannotConstructPrimitive(TextLocation location) {
        var message = $"invalid object creation; cannot construct primitive";
        return CreateError(DiagnosticCode.ERR_CannotConstructPrimitive, location, message);
    }

    internal static BelteDiagnostic CannotUseStruct(TextLocation location) {
        throw ExceptionUtilities.Unreachable();
        // var message = "cannot use structs outside of low-level contexts";
        // return CreateError(DiagnosticCode.ERR_CannotUseStruct, location, message);
    }

    internal static BelteDiagnostic CannotUseThis(TextLocation location) {
        throw ExceptionUtilities.Unreachable();
        // var message = "cannot use 'this' in the current context";
        // return CreateError(DiagnosticCode.ERR_CannotUseThis, location, message);
    }

    internal static BelteDiagnostic MemberIsInaccessible(TextLocation location, Symbol symbol) {
        var message = $"'{symbol}' is inaccessible due to its protection level";
        return CreateError(DiagnosticCode.ERR_MemberIsInaccessible, location, message);
    }

    internal static BelteDiagnostic WrongConstructorArgumentCount(TextLocation location, string name, int argCount) {
        var message = $"type '{name}' does not contain a constructor that takes {argCount} arguments";
        return CreateError(DiagnosticCode.ERR_WrongConstructorArgumentCount, location, message);
    }

    internal static BelteDiagnostic InvalidModifier(TextLocation location, string name) {
        var message = $"modifier '{name}' is not valid for this item";
        return CreateError(DiagnosticCode.ERR_InvalidModifier, location, message);
    }

    internal static BelteDiagnostic NoInstanceRequired(TextLocation location, string name, Symbol symbol) {
        var message = $"member '{name}' cannot be accessed with an instance reference; qualify it with the type name instead";
        var suggestion = $"{symbol.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}.{name}";
        return CreateError(DiagnosticCode.ERR_NoInstanceRequired, location, message, suggestion);
    }

    internal static BelteDiagnostic InstanceRequired(TextLocation location, Symbol symbol) {
        var message = $"an object reference is required for non-static member '{symbol}'";
        return CreateError(DiagnosticCode.ERR_InstanceRequired, location, message);
    }

    internal static BelteDiagnostic CannotInitializeInStructs(TextLocation location) {
        var message = "cannot initialize fields in structure definitions";
        return CreateError(DiagnosticCode.ERR_CannotInitializeInStructs, location, message);
    }

    internal static BelteDiagnostic MultipleMains(TextLocation location) {
        var message = "cannot have multiple 'Main' entry points";
        return CreateError(DiagnosticCode.ERR_MultipleMains, location, message);
    }

    internal static BelteDiagnostic InvalidAttributes(TextLocation location) {
        var message = "attributes are not valid in this context";
        return CreateError(DiagnosticCode.ERR_InvalidAttributes, location, message);
    }

    internal static BelteDiagnostic StaticDataContainer(TextLocation location) {
        var message = $"cannot declare a field or data container with a static type";
        return CreateError(DiagnosticCode.ERR_StaticDataContainer, location, message);
    }

    internal static BelteDiagnostic CannotCreateStatic(TextLocation location, TypeSymbol type) {
        var message = $"cannot create an instance of the static class '{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}'";
        return CreateError(DiagnosticCode.ERR_CannotCreateStatic, location, message);
    }

    internal static BelteDiagnostic ConflictingModifiers(TextLocation location, string modifier1, string modifier2) {
        var message = $"cannot mark symbol as both {modifier1} and {modifier2}";
        return CreateError(DiagnosticCode.ERR_ConflictingModifiers, location, message);
    }

    internal static BelteDiagnostic AssignmentInConstMethod(TextLocation location) {
        var message = $"cannot assign to an instance member in a method marked as constant";
        return CreateError(DiagnosticCode.ERR_AssignmentInConstMethod, location, message);
    }

    internal static BelteDiagnostic NonConstantCallInConstant(TextLocation location, MethodSymbol symbol) {
        var message = $"cannot call non-constant method '{symbol}' in a method marked as constant";
        return CreateError(DiagnosticCode.ERR_NonConstantCallInConstant, location, message);
    }

    internal static BelteDiagnostic NonConstantCallOnConstant(TextLocation location, MethodSymbol symbol) {
        var message = $"cannot call non-constant method '{symbol}' on constant";
        return CreateError(DiagnosticCode.ERR_NonConstantCallOnConstant, location, message);
    }

    internal static BelteDiagnostic CannotBeRefAndConstexpr(TextLocation location) {
        var message = $"reference type cannot be marked as a constant expression because references are not compile-time constants";
        return CreateError(DiagnosticCode.ERR_CannotBeRefAndConstexpr, location, message);
    }

    internal static BelteDiagnostic ConstantExpected(TextLocation location) {
        var message = $"expected a compile-time constant value";
        return CreateError(DiagnosticCode.ERR_ConstantExpected, location, message);
    }

    internal static BelteDiagnostic CannotReturnStatic(TextLocation location, TypeSymbol type) {
        var message = $"'{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}': static types cannot be used as return types";
        return CreateError(DiagnosticCode.ERR_CannotReturnStatic, location, message);
    }

    internal static Diagnostic IncorrectBinaryOperatorArgs(string @operator) {
        var message = $"overloaded binary operator '{@operator}' takes 2 parameters";
        return CreateError(DiagnosticCode.ERR_IncorrectBinaryOperatorArgs, message);
    }

    internal static Diagnostic IncorrectUnaryOperatorArgs(string @operator) {
        var message = $"overloaded unary operator '{@operator}' takes 1 parameter";
        return CreateError(DiagnosticCode.ERR_IncorrectUnaryOperatorArgs, message);
    }

    internal static Diagnostic IncorrectCompoundOperatorArgs(string @operator) {
        var message = $"overloaded compound assignment operator '{@operator}' takes 1 parameter";
        return CreateError(DiagnosticCode.ERR_IncorrectCompoundOperatorArgs, message);
    }

    internal static BelteDiagnostic OperatorMustBePublicAndStatic(TextLocation location, MethodSymbol symbol) {
        var message = $"user-defined operator '{symbol}' must be declared public and static";
        return CreateError(DiagnosticCode.ERR_OperatorMustBePublicAndStatic, location, message);
    }

    internal static BelteDiagnostic OperatorMustBePublic(TextLocation location, MethodSymbol symbol) {
        var message = $"user-defined operator '{symbol}' must be declared public";
        return CreateError(DiagnosticCode.ERR_OperatorMustBePublic, location, message);
    }

    internal static BelteDiagnostic OperatorInStaticClass(TextLocation location) {
        var message = $"static classes cannot contain operators";
        return CreateError(DiagnosticCode.ERR_OperatorInStaticClass, location, message);
    }

    internal static Diagnostic EmptyCharacterLiteral() {
        var message = $"character literal cannot be empty";
        return CreateError(DiagnosticCode.ERR_EmptyCharacterLiteral, message);
    }

    internal static Diagnostic CharacterLiteralTooLong() {
        var message = $"character literal cannot be more than one character";
        return CreateError(DiagnosticCode.ERR_CharacterLiteralTooLong, message);
    }

    internal static BelteDiagnostic CannotBePrivateAndVirtualOrAbstract(TextLocation location, Symbol symbol) {
        var message = $"'{symbol}': virtual or abstract methods cannot be private";
        return CreateError(DiagnosticCode.ERR_CannotBePrivateAndVirtualOrAbstract, location, message);
    }

    internal static BelteDiagnostic CannotDerivePrimitive(TextLocation location, TypeSymbol type) {
        var message = $"cannot derive from primitive type '{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}'";
        return CreateError(DiagnosticCode.ERR_CannotDerivePrimitive, location, message);
    }

    internal static BelteDiagnostic UnknownTemplate(TextLocation location, Symbol symbol, string templateName) {
        var message = $"symbol '{symbol.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' has no such template parameter '{templateName}'";
        return CreateError(DiagnosticCode.ERR_UnknownTemplate, location, message);
    }

    internal static BelteDiagnostic CannotExtendCheckNonType(TextLocation location, string name) {
        var message = $"template '{name}' is not a type; cannot extension check a non-type";
        return CreateError(DiagnosticCode.ERR_CannotExtendCheckNonType, location, message);
    }

    internal static BelteDiagnostic ConstraintIsNotConstant(TextLocation location) {
        var message = $"template constraint is not a compile-time constant";
        return CreateError(DiagnosticCode.ERR_ConstraintIsNotConstant, location, message);
    }

    internal static BelteDiagnostic ExtendConstraintFailed(TextLocation location, Symbol constructed, string parameter, Symbol type, Symbol extend) {
        var message = $"the type '{type}' must be or derive from '{extend.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' in order to use it as parameter '{parameter}' in the template type or method '{constructed.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}'";
        return CreateError(DiagnosticCode.ERR_ExtendConstraintFailed, location, message);
    }

    internal static BelteDiagnostic ConstraintWasNull(TextLocation location, Symbol owner, string constraint) {
        var message = $"template constraint on '{owner.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' fails: constraint results in null ('{constraint}')";
        return CreateError(DiagnosticCode.ERR_ConstraintWasNull, location, message);
    }

    internal static BelteDiagnostic ConstraintFailed(TextLocation location, Symbol owner, string constraint) {
        var message = $"template constraint on '{owner.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' fails ('{constraint}')";
        return CreateError(DiagnosticCode.ERR_ConstraintFailed, location, message);
    }

    internal static BelteDiagnostic ConstraintFailedToEvaluate(TextLocation location, Symbol owner, string constraint) {
        var message = $"template constraint on '{owner.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' fails to evaluate ('{constraint}')";
        return CreateError(DiagnosticCode.ERR_ConstraintFailedToEvaluate, location, message);
    }

    internal static BelteDiagnostic ConflictingOverrideModifiers(TextLocation location, Symbol symbol) {
        var message = $"'{symbol}': a member marked as override cannot be marked as new or virtual";
        return CreateError(DiagnosticCode.ERR_ConflictingOverrideModifiers, location, message);
    }

    internal static BelteDiagnostic CannotDeriveSealed(TextLocation location, TypeSymbol type) {
        var message = $"cannot derive from sealed type '{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}'";
        return CreateError(DiagnosticCode.ERR_CannotDeriveSealed, location, message);
    }

    internal static BelteDiagnostic CannotDeriveStatic(TextLocation location, TypeSymbol type) {
        var message = $"cannot derive from static type '{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}'";
        return CreateError(DiagnosticCode.ERR_CannotDeriveStatic, location, message);
    }

    internal static BelteDiagnostic CannotUseBase(TextLocation location) {
        throw ExceptionUtilities.Unreachable();
        // var message = "cannot use 'base' in the current context";
        // return CreateError(DiagnosticCode.ERR_CannotUseBase, location, message);
    }

    internal static BelteDiagnostic CannotCreateAbstract(TextLocation location, TypeSymbol type) {
        var message = $"cannot create an instance of the abstract class '{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}'";
        return CreateError(DiagnosticCode.ERR_CannotCreateAbstract, location, message);
    }

    internal static BelteDiagnostic CannotCreateInterface(TextLocation location, TypeSymbol type) {
        var message = $"cannot create an instance of the interface '{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}'";
        return CreateError(DiagnosticCode.ERR_CannotCreateInterface, location, message);
    }

    internal static BelteDiagnostic NonAbstractMustHaveBody(TextLocation location, MethodSymbol method) {
        var message = $"'{method}' must declare a body because it is not marked abstract or extern";
        return CreateError(DiagnosticCode.ERR_NonAbstractMustHaveBody, location, message);
    }

    internal static BelteDiagnostic AbstractCannotHaveBody(TextLocation location, MethodSymbol method) {
        var message = $"'{method}' cannot declare a body because it is marked abstract";
        return CreateError(DiagnosticCode.ERR_AbstractCannotHaveBody, location, message);
    }

    internal static BelteDiagnostic ExternCannotHaveBody(TextLocation location, MethodSymbol method) {
        var message = $"'{method}' cannot declare a body because it is marked extern";
        return CreateError(DiagnosticCode.ERR_ExternCannotHaveBody, location, message);
    }

    internal static BelteDiagnostic AbstractInNonAbstractType(TextLocation location, Symbol symbol, TypeSymbol type) {
        var message = $"'{symbol}' is abstract but it is contained in non-abstract type '{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}'";
        return CreateError(DiagnosticCode.ERR_AbstractInNonAbstractType, location, message);
    }

    internal static BelteDiagnostic TypeDoesNotImplementAbstract(TextLocation location, Symbol symbol, Symbol member) {
        var message = $"'{symbol.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' does not implement inherited abstract member '{member}'";
        return CreateError(DiagnosticCode.ERR_TypeDoesNotImplementAbstract, location, message);
    }

    internal static BelteDiagnostic OperatorNeedsMatch(TextLocation location, MethodSymbol existingOperator, string neededOperator) {
        var message = $"the operator {existingOperator} requires a matching operator '{neededOperator}' to also be defined";
        return CreateError(DiagnosticCode.ERR_OperatorNeedsMatch, location, message);
    }

    internal static Diagnostic InvalidExpressionTerm(SyntaxKind kind) {
        var message = $"invalid expression term {DiagnosticText(kind, false)}";
        return CreateError(DiagnosticCode.ERR_InvalidExpressionTerm, message);
    }

    internal static BelteDiagnostic MultipleAccessibilities(TextLocation location) {
        var message = $"cannot apply multiple accessibility modifiers";
        return CreateError(DiagnosticCode.ERR_MultipleAccessibilities, location, message);
    }

    internal static BelteDiagnostic CircularConstraint(TextLocation location, string parameter1, string parameter2) {
        var message = $"template parameters '{parameter1}' and '{parameter2}' form a circular constraint";
        return CreateError(DiagnosticCode.ERR_CircularConstraint, location, message);
    }

    internal static BelteDiagnostic TemplateObjectBaseWithValueTypeBase(TextLocation location, string parameter1, string parameter2) {
        var message = $"template parameter '{parameter1}' cannot be used as a constraint for template parameter '{parameter2}'";
        return CreateError(DiagnosticCode.ERR_TemplateObjectBaseWithValueTypeBase, location, message);
    }

    internal static BelteDiagnostic TemplateBaseConstraintConflict(TextLocation location, string parameter, TypeSymbol base1, TypeSymbol base2) {
        var message = $"template parameter '{parameter}' cannot be constrained to both types '{base1.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' and '{base2.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}'";
        return CreateError(DiagnosticCode.ERR_TemplateBaseConstraintConflict, location, message);
    }

    internal static BelteDiagnostic TemplateBaseBothReferenceAndValueType(TextLocation location, string parameter) {
        var message = $"template parameter '{parameter}' cannot be constrained as both a reference type and a value type";
        return CreateError(DiagnosticCode.ERR_TemplateBaseBothReferenceAndValueType, location, message);
    }

    internal static BelteDiagnostic MemberNameSameAsType(TextLocation location, string name) {
        var message = $"cannot declare a member with the same name as the enclosing type '{name}'";
        return CreateError(DiagnosticCode.ERR_MemberNameSameAsType, location, message);
    }

    internal static BelteDiagnostic CircularBase(TextLocation location, Symbol type1, Symbol type2) {
        var message = $"circular base dependency involving '{type1.name}' and '{type2.name}'";
        return CreateError(DiagnosticCode.ERR_CircularBase, location, message);
    }

    internal static BelteDiagnostic InconsistentAccessibilityClass(TextLocation location, NamedTypeSymbol type1, NamedTypeSymbol type2) {
        var message = $"inconsistent accessibility: class '{type1.name}' is less accessible than class '{type2.name}'";
        return CreateError(DiagnosticCode.ERR_InconsistentAccessibilityClass, location, message);
    }

    internal static BelteDiagnostic InconsistentAccessibilityInterface(TextLocation location, NamedTypeSymbol type1, NamedTypeSymbol type2) {
        var message = $"inconsistent accessibility: interface '{type1.name}' is less accessible than interface '{type2.name}'";
        return CreateError(DiagnosticCode.ERR_InconsistentAccessibilityInterface, location, message);
    }

    internal static BelteDiagnostic StaticDeriveFromNotObject(TextLocation location, TypeSymbol type, TypeSymbol baseType) {
        var message = $"static class '{type.name}' cannot derive from type '{baseType.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}'; static classes must derive from Object";
        return CreateError(DiagnosticCode.ERR_StaticDeriveFromNotObject, location, message);
    }

    internal static BelteDiagnostic CannotDeriveTemplate(TextLocation location, TypeSymbol type) {
        var message = $"cannot derive from template parameter '{type}'";
        return CreateError(DiagnosticCode.ERR_CannotDeriveTemplate, location, message);
    }

    internal static BelteDiagnostic InconsistentAccessibilityField(TextLocation location, TypeSymbol type, FieldSymbol field) {
        var message = $"inconsistent accessibility: type '{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' is less accessible than field '{field}'";
        return CreateError(DiagnosticCode.ERR_InconsistentAccessibilityField, location, message);
    }

    internal static BelteDiagnostic InconsistentAccessibilityOperatorReturn(TextLocation location, TypeSymbol type, MethodSymbol method) {
        var message = $"inconsistent accessibility: return type '{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' is less accessible than operator '{method}'";
        return CreateError(DiagnosticCode.ERR_InconsistentAccessibilityOperatorReturn, location, message);
    }

    internal static BelteDiagnostic InconsistentAccessibilityReturn(TextLocation location, TypeSymbol type, MethodSymbol method) {
        var message = $"inconsistent accessibility: return type '{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' is less accessible than method '{method}'";
        return CreateError(DiagnosticCode.ERR_InconsistentAccessibilityReturn, location, message);
    }

    internal static BelteDiagnostic InconsistentAccessibilityOperatorParameter(TextLocation location, TypeSymbol type, MethodSymbol method) {
        var message = $"inconsistent accessibility: parameter type '{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' is less accessible than operator '{method}'";
        return CreateError(DiagnosticCode.ERR_InconsistentAccessibilityOperatorParameter, location, message);
    }

    internal static BelteDiagnostic InconsistentAccessibilityParameter(TextLocation location, TypeSymbol type, MethodSymbol method) {
        var message = $"inconsistent accessibility: parameter type '{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' is less accessible than method '{method}'";
        return CreateError(DiagnosticCode.ERR_InconsistentAccessibilityParameter, location, message);
    }

    internal static Diagnostic NoSuitableEntryPoint() {
        var message = $"no suitable entry point found";
        return CreateError(DiagnosticCode.ERR_NoSuitableEntryPoint, message);
    }

    internal static Diagnostic NoBuildMethod() {
        var message = $"no suitable build method found";
        return CreateError(DiagnosticCode.ERR_NoBuildMethod, message);
    }

    internal static BelteDiagnostic ArrayOfStaticType(TextLocation location, TypeSymbol type) {
        var message = $"array elements cannot be of static type '{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}'";
        return CreateError(DiagnosticCode.ERR_ArrayOfStaticType, location, message);
    }

    internal static BelteDiagnostic LocalUsedBeforeDeclarationAndHidesField(TextLocation location, DataContainerSymbol symbol, FieldSymbol field) {
        var message = $"cannot use local '{symbol}' before it is declared; '{symbol}' hides the field '{field}'";
        return CreateError(DiagnosticCode.ERR_LocalUsedBeforeDeclarationAndHidesField, location, message);
    }

    internal static BelteDiagnostic LocalUsedBeforeDeclaration(TextLocation location, DataContainerSymbol symbol) {
        var message = $"cannot use local '{symbol}' before it is declared";
        return CreateError(DiagnosticCode.ERR_LocalUsedBeforeDeclaration, location, message);
    }

    internal static BelteDiagnostic CannotUseThisInStaticMethod(TextLocation location) {
        var message = "cannot use 'this' in a static method";
        return CreateError(DiagnosticCode.ERR_CannotUseThisInStaticMethod, location, message);
    }

    internal static BelteDiagnostic CannotUseBaseInStaticMethod(TextLocation location) {
        var message = "cannot use 'base' in a static method";
        return CreateError(DiagnosticCode.ERR_CannotUseBaseInStaticMethod, location, message);
    }

    internal static BelteDiagnostic NoBaseClass(TextLocation location, Symbol symbol) {
        var message = $"cannot use the 'base' keyword; '{symbol}' has no base class";
        return CreateError(DiagnosticCode.ERR_CannotUseBaseInStaticMethod, location, message);
    }

    internal static BelteDiagnostic AmbiguousReference(TextLocation location, string name, Symbol first, Symbol second) {
        var message = $"'{name}' is an ambiguous reference between '{first.ToDisplayString(SymbolDisplayFormat.NamespaceQualifiedNameFormat)}' and '{second.ToDisplayString(SymbolDisplayFormat.NamespaceQualifiedNameFormat)}'";
        return CreateError(DiagnosticCode.ERR_AmbiguousReference, location, message);
    }

    internal static BelteDiagnostic AmbiguousMember(TextLocation location, Symbol first, Symbol second) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"Ambiguity between '{first}' and '{second}'";
        // return CreateError(DiagnosticCode.ERR_AmbiguousMember, location, message);
    }

    internal static BelteDiagnostic InvalidProtectedAccess(TextLocation location, Symbol symbol, Symbol throughType, Symbol containingType) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"cannot access protected member '{symbol}' via a qualifier of type '{throughType}'; the qualifier must be of type '{containingType}' (or derive from it)";
        // return CreateError(DiagnosticCode.ERR_InvalidProtectedAccess, location, message);
    }

    internal static BelteDiagnostic CannotInitializeVarWithStaticClass(TextLocation location, TypeSymbol type) {
        var message = $"cannot initialize an implicitly-typed data container with the static type '{type}'";
        return CreateError(DiagnosticCode.ERR_CannotInitializeVarWithStaticClass, location, message);
    }

    internal static BelteDiagnostic MustNotHaveRefReturn(TextLocation location) {
        var message = $"cannot return by-reference in a method without a reference return type";
        return CreateError(DiagnosticCode.ERR_MustNotHaveRefReturn, location, message);
    }

    internal static BelteDiagnostic MustHaveRefReturn(TextLocation location) {
        var message = $"must return by-reference in a method with a reference return type";
        return CreateError(DiagnosticCode.ERR_MustHaveRefReturn, location, message);
    }

    internal static BelteDiagnostic MethodGroupCannotBeUsedAsValue(TextLocation location, BoundMethodGroup methodGroup) {
        var message = $"method group '{methodGroup.name}' cannot be used as a value";
        return CreateError(DiagnosticCode.ERR_MethodGroupCannotBeUsedAsValue, location, message);
    }

    internal static BelteDiagnostic MethodFunctionMismatch(TextLocation location, string name, TypeSymbol type) {
        var message = $"no overload for '{name}' matches function '{type}'";
        return CreateError(DiagnosticCode.ERR_MethodFunctionMismatch, location, message);
    }

    internal static BelteDiagnostic LocalShadowsParameter(TextLocation location, string name) {
        var message = $"cannot declare a local with the name '{name}' because that name is already used by a parameter in an enclosing scope";
        return CreateError(DiagnosticCode.ERR_LocalShadowsParameter, location, message);
    }

    internal static BelteDiagnostic ParameterOrLocalShadowsTemplateParameter(TextLocation location, string name) {
        var message = $"cannot declare a parameter, local, or local function with the name '{name}' because that name is already used by a template parameter in an enclosing scope";
        return CreateError(DiagnosticCode.ERR_ParameterOrLocalShadowsTemplateParameter, location, message);
    }

    internal static BelteDiagnostic LocalAlreadyDeclared(TextLocation location, string name) {
        var message = $"a local or local function with the name '{name}' has already been declared in this scope";
        return CreateError(DiagnosticCode.ERR_LocalAlreadyDeclared, location, message);
    }

    internal static BelteDiagnostic AmbiguousBinaryOperator(TextLocation location, string op, TypeSymbol left, TypeSymbol right) {
        var message = $"binary operator '{op}' is ambiguous for operands with types '{left.ToNullOrString()}' and '{right.ToNullOrString()}'";
        return CreateError(DiagnosticCode.ERR_AmbiguousBinaryOperator, location, message);
    }

    internal static BelteDiagnostic ProgramLocalReferencedOutsideOfTopLevelStatement(TextLocation location, SimpleNameSyntax node) {
        var message = $"cannot reference synthesized program local '{node}' outside of top level statements";
        return CreateError(DiagnosticCode.ERR_ProgramLocalReferencedOutsideOfTopLevelStatement, location, message);
    }

    internal static BelteDiagnostic ValueCannotBeNull(TextLocation location, TypeSymbol type) {
        var message = $"cannot convert null to '{type}' because it is a non-nullable type";
        return CreateError(DiagnosticCode.ERR_ValueCannotBeNull, location, message);
    }

    internal static BelteDiagnostic InvalidObjectCreation(TextLocation location) {
        var message = "invalid object creation";
        return CreateError(DiagnosticCode.ERR_InvalidObjectCreation, location, message);
    }

    internal static BelteDiagnostic AmbiguousUnaryOperator(TextLocation location, string op, TypeSymbol operandType) {
        var message = $"unary operator '{op}' is ambiguous for operands with type '{operandType.ToNullOrString()}'";
        return CreateError(DiagnosticCode.ERR_AmbiguousUnaryOperator, location, message);
    }

    internal static BelteDiagnostic RefConditionalNeedsTwoRefs(TextLocation location) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"both conditional operator operands must be ref expressions or neither may be a ref expressions";
        // return CreateError(DiagnosticCode.ERR_RefConditionalNeedsTwoRefs, location, message);
    }

    internal static BelteDiagnostic NullAssertAlwaysThrows(TextLocation location) {
        var message = $"cannot perform a 'not null' assertion on an expression with constant value 'null'";
        return CreateError(DiagnosticCode.ERR_NullAssertAlwaysThrows, location, message);
    }

    internal static BelteDiagnostic NullAssertOnNonNullableType(TextLocation location, TypeSymbol type) {
        var message = $"cannot perform a 'not null' assertion on an expression with type '{type}' as it is a non-nullable type";
        return CreateError(DiagnosticCode.ERR_NullAssertOnNonNullableType, location, message);
    }

    internal static BelteDiagnostic CannotConvertToStatic(TextLocation location, TypeSymbol type) {
        var message = $"cannot cast to static type '{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}'";
        return CreateError(DiagnosticCode.ERR_CannotConvertToStatic, location, message);
    }

    internal static BelteDiagnostic ArraySizeInDeclaration(TextLocation location) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"cannot specify array size in a declaration";
        // return CreateError(DiagnosticCode.ERR_ArraySizeInDeclaration, location, message);
    }

    internal static BelteDiagnostic ListNoTargetType(TextLocation location) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"there is no target type for the initializer list";
        // return CreateError(DiagnosticCode.ERR_ListNoTargetType, location, message);
    }

    internal static BelteDiagnostic NullptrNoTargetType(TextLocation location) {
        var message = $"there is no target type for the null pointer";
        return CreateError(DiagnosticCode.ERR_NullptrNoTargetType, location, message);
    }

    internal static BelteDiagnostic ExtendedLiteralNoTargetType(TextLocation location, string suffix) {
        var message = $"there is no target type for the literal with suffix '{suffix}'";
        return CreateError(DiagnosticCode.ERR_ExtendedLiteralNoTargetType, location, message);
    }
    internal static BelteDiagnostic EnumFieldNoTargetType(TextLocation location) {
        var message = $"there is no target type for the implicit enum field";
        return CreateError(DiagnosticCode.ERR_EnumFieldNoTargetType, location, message);
    }

    internal static BelteDiagnostic ObjectCreationNoTargetType(TextLocation location) {
        var message = $"there is no target type for the implicit object creation";
        return CreateError(DiagnosticCode.ERR_ObjectCreationNoTargetType, location, message);
    }

    internal static BelteDiagnostic InstanceRequiredInFieldInitializer(TextLocation location, Symbol symbol) {
        var message = $"a field initializer cannot reference non-static member '{symbol}'";
        return CreateError(DiagnosticCode.ERR_InstanceRequiredInFieldInitializer, location, message);
    }

    internal static BelteDiagnostic ArgumentExtraRef(TextLocation location, string keyword, int arg) {
        var message = $"argument {arg} may not be passed with the '{keyword}' keyword";
        return CreateError(DiagnosticCode.ERR_ArgumentExtraRef, location, message);
    }

    internal static BelteDiagnostic ArgumentWrongRef(TextLocation location, string keyword, int arg) {
        var message = $"argument {arg} must be passed with the '{keyword}' keyword";
        return CreateError(DiagnosticCode.ERR_ArgumentWrongRef, location, message);
    }

    internal static BelteDiagnostic ArgumentWrongRefConst(TextLocation location, int arg) {
        var message = $"argument {arg}: cannot pass a reference to a constant to a parameter expecting a reference to a variable";
        return CreateError(DiagnosticCode.ERR_ArgumentWrongRefConst, location, message);
    }

    internal static BelteDiagnostic ArgumentWrongConst(TextLocation location, int arg) {
        var message = $"argument {arg}: cannot pass a constant to a parameter expecting a variable";
        return CreateError(DiagnosticCode.ERR_ArgumentWrongConst, location, message);
    }

    internal static BelteDiagnostic NoCorrespondingArgument(TextLocation location, string parameterName, Symbol member) {
        var message = $"there is no argument given that corresponds to the required parameter '{parameterName}' of '{member}'";
        return CreateError(DiagnosticCode.ERR_NoCorrespondingArgument, location, message);
    }

    internal static BelteDiagnostic BadNonTrailingNamedArgument(TextLocation location, string parameterName) {
        var message = $"named argument '{parameterName}' is used out-of-position but is followed by an unnamed argument";
        return CreateError(DiagnosticCode.ERR_BadNonTrailingNamedArgument, location, message);
    }

    internal static BelteDiagnostic NamedArgumentUsedInPositional(TextLocation location, string parameterName) {
        var message = $"named argument '{parameterName}' specifies a parameter for which a positional argument has already been given";
        return CreateError(DiagnosticCode.ERR_NamedArgumentUsedInPositional, location, message);
    }

    internal static BelteDiagnostic BadEmbeddedStatement(TextLocation location) {
        var message = $"embedded statement cannot be a declaration";
        return CreateError(DiagnosticCode.ERR_BadEmbeddedStatement, location, message);
    }

    internal static BelteDiagnostic BadEmbeddedStatementDefer(TextLocation location) {
        var message = $"embedded statement cannot be a defer";
        return CreateError(DiagnosticCode.ERR_BadEmbeddedStatementDefer, location, message);
    }

    internal static BelteDiagnostic IncrementableLValueExpected(TextLocation location) {
        var message = "left side of increment or decrement operation must be a variable, parameter, field, or indexer";
        return CreateError(DiagnosticCode.ERR_IncrementableLValueExpected, location, message);
    }

    internal static BelteDiagnostic RefLocalOrParameterExpected(TextLocation location) {
        var message = "left side of ref assignment must be a ref variable, ref field, ref parameter, or ref indexer";
        return CreateError(DiagnosticCode.ERR_RefLocalOrParameterExpected, location, message);
    }

    internal static BelteDiagnostic RefLValueExpected(TextLocation location) {
        var message = "ref value must be an assignable variable, field, parameter, or indexer";
        return CreateError(DiagnosticCode.ERR_RefLValueExpected, location, message);
    }

    internal static BelteDiagnostic RefReturnLValueExpected(TextLocation location) {
        var message = "an expression cannot be used in this context because it may not be passed or returned by reference";
        return CreateError(DiagnosticCode.ERR_RefReturnLValueExpected, location, message);
    }

    internal static BelteDiagnostic InternalError(TextLocation location) {
        throw ExceptionUtilities.Unreachable();
        // var message = "internal non-fatal compiler error";
        // return CreateError(DiagnosticCode.ERR_InternalError, location, message);
    }

    internal static BelteDiagnostic BadSKKnown(Symbol symbol, string kind1, string kind2) {
        var message = $"'{symbol.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' is a {kind1} but is used like a {kind2}";
        return CreateError(DiagnosticCode.ERR_BadSKKnown, null, message);
    }

    internal static BelteDiagnostic BadSKKnown(TextLocation location, Symbol symbol, string kind1, string kind2) {
        var message = $"'{symbol.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' is a {kind1} but is used like a {kind2}";
        return CreateError(DiagnosticCode.ERR_BadSKKnown, location, message);
    }

    internal static BelteDiagnostic BadSKKnown(TextLocation location, SyntaxNode node, string kind1, string kind2) {
        var message = $"'{node}' is a {kind1} but is used like a {kind2}";
        return CreateError(DiagnosticCode.ERR_BadSKKnown, location, message);
    }

    internal static BelteDiagnostic NonInvocableMemberCalled(TextLocation location, Symbol symbol) {
        var message = $"non-invocable member '{symbol.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' cannot be used like a method";
        return CreateError(DiagnosticCode.ERR_NonInvocableMemberCalled, location, message);
    }

    internal static BelteDiagnostic BadSKUnknown(TextLocation location, Symbol symbol, string kind) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"'{symbol.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' is a {kind}, which is not valid in the given context";
        // return CreateError(DiagnosticCode.ERR_BadSKUnknown, location, message);
    }

    internal static BelteDiagnostic RefConstLocal(TextLocation location) {
        throw ExceptionUtilities.Unreachable();
        // var message = "cannot use 'this' as a ref value because it is constant";
        // return CreateError(DiagnosticCode.ERR_RefConstLocal, location, message);
    }

    internal static BelteDiagnostic RefReturnThis(TextLocation location) {
        throw ExceptionUtilities.Unreachable();
        // var message = "cannot return 'this' by reference";
        // return CreateError(DiagnosticCode.ERR_RefReturnThis, location, message);
    }

    internal static BelteDiagnostic ConstantAssignmentThis(TextLocation location) {
        var message = "cannot assign to 'this' because it is constant";
        return CreateError(DiagnosticCode.ERR_ConstantAssignmentThis, location, message);
    }

    internal static BelteDiagnostic ReturnNotLValue(TextLocation location, Symbol symbol) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"cannot modify the return value of '{symbol}' because it is not variable";
        // return CreateError(DiagnosticCode.ERR_ReturnNotLValue, location, message);
    }

    internal static BelteDiagnostic RefReturnConstNotField(TextLocation location, string kind, Symbol symbol) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"cannot return {kind} '{symbol}' by writable reference because it is constant";
        // return CreateError(DiagnosticCode.ERR_RefReturnConstNotField, location, message);
    }

    internal static BelteDiagnostic RefReturnConstNotField2(TextLocation location, string kind, Symbol symbol) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"members of {kind} '{symbol}' cannot be returned by writable reference because it is constant";
        // return CreateError(DiagnosticCode.ERR_RefReturnConstNotField2, location, message);
    }

    internal static BelteDiagnostic RefConstNotField(TextLocation location, string kind, Symbol symbol) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"cannot use {kind} '{symbol}' as a ref value because it is constant";
        // return CreateError(DiagnosticCode.ERR_RefConstNotField, location, message);
    }

    internal static BelteDiagnostic RefConstNotField2(TextLocation location, string kind, Symbol symbol) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"members of {kind} '{symbol}' cannot be used as a ref value because it is constant";
        // return CreateError(DiagnosticCode.ERR_RefConstNotField2, location, message);
    }

    internal static BelteDiagnostic ConstantAssignmentNotField(TextLocation location, string kind, Symbol symbol) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"cannot assign to {kind} '{symbol}' or use it as the right hand side of a ref assignment because it is constant";
        // return CreateError(DiagnosticCode.ERR_ConstantAssignmentNotField, location, message);
    }

    internal static BelteDiagnostic ConstantAssignmentNotField2(TextLocation location, string kind, Symbol symbol) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"cannot assign to a member of {kind} '{symbol}' or use it as the right hand side of a ref assignment because it is constant";
        // return CreateError(DiagnosticCode.ERR_ConstantAssignmentNotField2, location, message);
    }

    internal static BelteDiagnostic RefReturnConstant(TextLocation location) {
        var message = "a constant field cannot be returned by writable reference";
        return CreateError(DiagnosticCode.ERR_RefReturnConstant, location, message);
    }

    internal static BelteDiagnostic RefConstant(TextLocation location) {
        var message = "a constant field cannot be used as a ref value (except in a constructor); consider using 'ref const'";
        return CreateError(DiagnosticCode.ERR_RefConstant, location, message);
    }

    internal static BelteDiagnostic AssignmentConstantField(TextLocation location) {
        var message = "a constant field cannot be assigned to (except in a constructor)";
        return CreateError(DiagnosticCode.ERR_AssignmentConstantField, location, message);
    }

    internal static BelteDiagnostic RefReturnConstantStatic(TextLocation location) {
        throw ExceptionUtilities.Unreachable();
        // var message = "a static constant field cannot be returned by writable reference";
        // return CreateError(DiagnosticCode.ERR_RefReturnConstantStatic, location, message);
    }

    internal static BelteDiagnostic RefConstantStatic(TextLocation location) {
        throw ExceptionUtilities.Unreachable();
        // var message = "a static constant field cannot be used as a ref value";
        // return CreateError(DiagnosticCode.ERR_RefConstantStatic, location, message);
    }

    internal static BelteDiagnostic AssignmentConstantStatic(TextLocation location) {
        throw ExceptionUtilities.Unreachable();
        // var message = "a static constant field cannot be assigned to";
        // return CreateError(DiagnosticCode.ERR_AssignmentConstantStatic, location, message);
    }
    internal static BelteDiagnostic RefReturnConstant2(TextLocation location, Symbol field) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"members of constant field '{field}' cannot be returned by writable reference";
        // return CreateError(DiagnosticCode.ERR_RefReturnConstant2, location, message);
    }

    internal static BelteDiagnostic RefConstant2(TextLocation location, Symbol field) {
        var message = $"members of constant field '{field}' cannot be used as a ref value (except in a constructor); consider using 'ref const'";
        return CreateError(DiagnosticCode.ERR_RefConstant2, location, message);
    }

    internal static BelteDiagnostic AssignmentConstantField2(TextLocation location, Symbol field) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"members of constant field '{field}' cannot be modified (except in a constructor)";
        // return CreateError(DiagnosticCode.ERR_AssignmentConstantField2, location, message);
    }

    internal static BelteDiagnostic RefReturnConstantStatic2(TextLocation location, Symbol field) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"fields of static constant field '{field}' cannot be returned by writable reference";
        // return CreateError(DiagnosticCode.ERR_RefReturnConstantStatic2, location, message);
    }

    internal static BelteDiagnostic RefConstantStatic2(TextLocation location, Symbol field) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"fields of static constant field '{field}' cannot be used as a ref value";
        // return CreateError(DiagnosticCode.ERR_RefConstantStatic2, location, message);
    }

    internal static BelteDiagnostic AssignmentConstantStatic2(TextLocation location, Symbol field) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"fields of static constant field '{field}' cannot be assigned to";
        // return CreateError(DiagnosticCode.ERR_AssignmentConstantStatic2, location, message);
    }

    internal static BelteDiagnostic RefConstantLocalCause(TextLocation location, string name, string kind) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"cannot use '{name}' as a ref value because it is a {kind}";
        // return CreateError(DiagnosticCode.ERR_RefConstantLocalCause, location, message);
    }

    internal static BelteDiagnostic AssignmentConstantLocalCause(TextLocation location, string name, string kind) {
        var message = $"cannot assign to '{name}' because it is a {kind}";
        return CreateError(DiagnosticCode.ERR_AssignmentConstantLocalCause, location, message);
    }

    internal static BelteDiagnostic PossibleBadNegativeCast(TextLocation location) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"to cast a negative value it must be enclosed in parentheses";
        // return CreateError(DiagnosticCode.ERR_PossibleBadNegativeCast, location, message);
    }

    internal static BelteDiagnostic RefReturnMustHaveIdentityConversion(TextLocation location, TypeSymbol type) {
        var message = $"the return expression must be of type '{type}' because this method returns by reference";
        return CreateError(DiagnosticCode.ERR_RefReturnMustHaveIdentityConversion, location, message);
    }

    internal static BelteDiagnostic RefAssignmentMustHaveIdentityConversion(TextLocation location, TypeSymbol type) {
        var message = $"the expression must be of type '{type}' because it is being assigned by reference";
        return CreateError(DiagnosticCode.ERR_RefAssignmentMustHaveIdentityConversion, location, message);
    }

    internal static BelteDiagnostic LocalSameNameAsTemplate(TextLocation location, string name) {
        var message = $"'{name}': a parameter, local, or local function cannot have the same name as a method template parameter";
        return CreateError(DiagnosticCode.ERR_LocalSameNameAsTemplate, location, message);
    }

    internal static BelteDiagnostic DuplicateParameterName(TextLocation location, string name) {
        var message = $"the parameter name '{name}' is a duplicate";
        return CreateError(DiagnosticCode.ERR_DuplicateParameterName, location, message);
    }

    internal static BelteDiagnostic RecursiveConstructorCall(TextLocation location, MethodSymbol constructor) {
        var message = $"constructor '{constructor}' cannot call itself";
        return CreateError(DiagnosticCode.ERR_RecursiveConstructorCall, location, message);
    }

    internal static BelteDiagnostic NewTemplateWithArguments(TextLocation location, TemplateParameterSymbol symbol) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"'{symbol}': cannot provide arguments when creating an instance of a variable type";
        // return CreateError(DiagnosticCode.ERR_NewTemplateWithArguments, location, message);
    }

    internal static BelteDiagnostic LookupInTemplateVariable(TextLocation location, TypeSymbol type) {
        var message = $"cannot do non-virtual member lookup in '{type}' because it is a template parameter";
        return CreateError(DiagnosticCode.ERR_LookupInTemplateVariable, location, message);
    }

    internal static BelteDiagnostic AbstractBaseCall(TextLocation location, Symbol symbol) {
        var message = $"cannot call abstract base member '{symbol}'";
        return CreateError(DiagnosticCode.ERR_AbstractBaseCall, location, message);
    }

    internal static BelteDiagnostic StaticMemberInObjectInitializer(TextLocation location, Symbol symbol) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"static field '{symbol}' cannot be assigned in an object initializer";
        // return CreateError(DiagnosticCode.ERR_StaticMemberInObjectInitializer, location, message);
    }

    internal static BelteDiagnostic RefConditionalDifferentTypes(TextLocation location, TypeSymbol type) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"the expression must be of type '{type}' to match the alternative ref value";
        // return CreateError(DiagnosticCode.ERR_RefConditionalDifferentTypes, location, message);
    }

    internal static BelteDiagnostic DuplicateTemplateParameter(TextLocation location, string name) {
        var message = $"duplicate template parameter '{name}'";
        return CreateError(DiagnosticCode.ERR_DuplicateTemplateParameter, location, message);
    }

    internal static BelteDiagnostic RefDefaultValue(TextLocation location) {
        var message = "a ref parameter cannot have a default value";
        return CreateError(DiagnosticCode.ERR_RefDefaultValue, location, message);
    }

    internal static BelteDiagnostic NoCastForDefaultParameter(TextLocation location, TypeSymbol type1, TypeSymbol type2) {
        var message = $"a value of type '{type1}' cannot be used as a default parameter because there are no casts to type '{type2}'";
        return CreateError(DiagnosticCode.ERR_NoCastForDefaultParameter, location, message);
    }

    internal static BelteDiagnostic NotNullRefDefaultParameter(TextLocation location, string name, TypeSymbol type) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"parameter '{name}' is of type '{type}'; a default parameter value of a reference type can only be initialized with 'null'";
        // return CreateError(DiagnosticCode.ERR_NotNullRefDefaultParameter, location, message);
    }

    internal static BelteDiagnostic InvalidRefParameter(TextLocation location) {
        var message = $"'ref' and 'out' are not valid in this context";
        return CreateError(DiagnosticCode.ERR_InvalidRefParameter, location, message);
    }

    internal static BelteDiagnostic RefConstWrongOrder(TextLocation location) {
        var message = "'const' modifier must be specified after 'ref'";
        return CreateError(DiagnosticCode.ERR_RefConstWrongOrder, location, message);
    }

    internal static BelteDiagnostic RefFinalWrongOrder(TextLocation location) {
        var message = "'final' modifier must be specified after 'ref'";
        return CreateError(DiagnosticCode.ERR_RefFinalWrongOrder, location, message);
    }

    internal static BelteDiagnostic ParameterIsStatic(TextLocation location, TypeSymbol type) {
        var message = $"'{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}': static types cannot be used as parameters";
        return CreateError(DiagnosticCode.ERR_ParameterIsStatic, location, message);
    }

    internal static BelteDiagnostic CircularConstantValue(TextLocation location, Symbol symbol) {
        var message = $"the evaluation of the constant value for '{symbol}' involves a circular definition";
        return CreateError(DiagnosticCode.ERR_CircularConstantValue, location, message);
    }

    internal static BelteDiagnostic DuplicateNameInClass(TextLocation location, Symbol type, string name) {
        var message = $"the type '{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' already contains a definition for '{name}'";
        return CreateError(DiagnosticCode.ERR_DuplicateNameInClass, location, message);
    }

    internal static BelteDiagnostic OverloadRefKind(TextLocation location, Symbol type, string methodKind, string refKind1, string refKind2) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"'{type}' cannot define an overloaded {methodKind} that differs only on parameter modifiers '{refKind1}' and '{refKind2}'";
        // return CreateError(DiagnosticCode.ERR_OverloadRefKind, location, message);
    }

    internal static BelteDiagnostic ConstructorAlreadyExists(TextLocation location, Symbol type) {
        var message = $"type '{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' already defines a constructor with the same parameter types";
        return CreateError(DiagnosticCode.ERR_ConstructorAlreadyExists, location, message);
    }

    internal static BelteDiagnostic MemberAlreadyExists(TextLocation location, Symbol type, string name) {
        var message = $"type '{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' already defines a member called '{name}' with the same parameter types";
        return CreateError(DiagnosticCode.ERR_MemberAlreadyExists, location, message);
    }

    internal static BelteDiagnostic ProtectedInStatic(TextLocation location, Symbol symbol) {
        var message = $"'{symbol}': static classes cannot contain protected members";
        return CreateError(DiagnosticCode.ERR_ProtectedInStatic, location, message);
    }

    internal static BelteDiagnostic SealedNonOverride(TextLocation location, Symbol symbol) {
        var message = $"'{symbol}' cannot be sealed because it is not an override";
        return CreateError(DiagnosticCode.ERR_SealedNonOverride, location, message);
    }

    internal static BelteDiagnostic AbstractAndSealed(TextLocation location, Symbol symbol) {
        var message = $"'{symbol}' cannot be both abstract and sealed";
        return CreateError(DiagnosticCode.ERR_AbstractAndSealed, location, message);
    }

    internal static BelteDiagnostic AbstractAndVirtual(TextLocation location, string kind, Symbol symbol) {
        var message = $"the abstract {kind} '{symbol}' cannot be marked virtual";
        return CreateError(DiagnosticCode.ERR_AbstractAndVirtual, location, message);
    }

    internal static BelteDiagnostic StaticAndConst(TextLocation location, Symbol symbol) {
        var message = $"the static member '{symbol}' cannot be marked 'const'";
        return CreateError(DiagnosticCode.ERR_StaticAndConst, location, message);
    }

    internal static BelteDiagnostic VirtualInSealedType(TextLocation location, Symbol symbol, TypeSymbol type) {
        var message = $"'{symbol}' is a new virtual member in sealed type '{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}'";
        return CreateError(DiagnosticCode.ERR_VirtualInSealedType, location, message);
    }

    internal static BelteDiagnostic InstanceMemberInStatic(TextLocation location, Symbol symbol) {
        var message = $"'{symbol}': cannot declare instance members in a static class";
        return CreateError(DiagnosticCode.ERR_InstanceMemberInStatic, location, message);
    }

    internal static BelteDiagnostic HidingAbstractMember(TextLocation location, Symbol symbol, Symbol hiddenMember) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"'{symbol}' hides inherited abstract member '{hiddenMember}'";
        // return CreateError(DiagnosticCode.ERR_HidingAbstractMember, location, message);
    }

    internal static BelteDiagnostic CantOverrideNonMethod(TextLocation location, Symbol symbol, Symbol hiddenMember) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"'{symbol}': cannot override because '{hiddenMember}' is not a method";
        // return CreateError(DiagnosticCode.ERR_CantOverrideNonMethod, location, message);
    }

    internal static BelteDiagnostic OverrideNotExpected(TextLocation location, Symbol symbol) {
        var message = $"'{symbol}': no suitable method found to override";
        return CreateError(DiagnosticCode.ERR_OverrideNotExpected, location, message);
    }

    internal static BelteDiagnostic AmbiguousOverride(TextLocation location, Symbol symbol1, Symbol symbol2, TypeSymbol type) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"the inherited members '{symbol1}' and '{symbol2}' have the same signature in type '{type}', so they cannot be overridden";
        // return CreateError(DiagnosticCode.ERR_AmbiguousOverride, location, message);
    }

    internal static BelteDiagnostic CantOverrideNonVirtual(TextLocation location, Symbol symbol, Symbol hiddenMember) {
        var message = $"'{symbol}': cannot override inherited member '{hiddenMember}' because it is not marked virtual, abstract, or override";
        return CreateError(DiagnosticCode.ERR_CantOverrideNonVirtual, location, message);
    }

    internal static BelteDiagnostic CantOverrideSealed(TextLocation location, Symbol symbol, Symbol hiddenMember) {
        var message = $"'{symbol}': cannot override inherited member '{hiddenMember}' because it is sealed";
        return CreateError(DiagnosticCode.ERR_CantOverrideSealed, location, message);
    }

    internal static BelteDiagnostic CantChangeAccessOnOverride(TextLocation location, Symbol symbol, string accessibility, Symbol hiddenMember) {
        var message = $"'{symbol}': cannot change access modifiers when overriding '{accessibility}' inherited member '{hiddenMember}'";
        return CreateError(DiagnosticCode.ERR_CantChangeAccessOnOverride, location, message);
    }

    internal static BelteDiagnostic CantChangeConstOnOverride(TextLocation location, Symbol symbol, Symbol hiddenMember) {
        var message = $"'{symbol}': member must be marked 'const' when overriding inherited member '{hiddenMember}' because it is marked 'const'";
        return CreateError(DiagnosticCode.ERR_CantChangeConstOnOverride, location, message);
    }

    internal static BelteDiagnostic CantChangeConstOnOverrideParameter(TextLocation location, Symbol symbol, Symbol hiddenMember, string name) {
        var message = $"'{symbol}': parameter '{name}' must be marked 'const' when overriding inherited member '{hiddenMember}' because the corresponding parameter is marked 'const'";
        return CreateError(DiagnosticCode.ERR_CantChangeConstOnOverrideParameter, location, message);
    }

    internal static BelteDiagnostic CantChangeRefReturnOnOverride(TextLocation location, Symbol symbol, Symbol hiddenMember) {
        var message = $"'{symbol}' must match by reference return of overridden member '{hiddenMember}'";
        return CreateError(DiagnosticCode.ERR_CantChangeRefReturnOnOverride, location, message);
    }

    internal static BelteDiagnostic CantChangeReturnTypeOnOverride(TextLocation location, Symbol symbol, Symbol hiddenMember, TypeSymbol returnType) {
        var message = $"'{symbol}': return type must be '{returnType}' to match overridden member '{hiddenMember}'";
        return CreateError(DiagnosticCode.ERR_CantChangeReturnTypeOnOverride, location, message);
    }

    internal static BelteDiagnostic OperatorCantReturnVoid(TextLocation location) {
        var message = $"user-defined operators cannot return void";
        return CreateError(DiagnosticCode.ERR_OperatorCantReturnVoid, location, message);
    }

    internal static BelteDiagnostic BadUnaryOperatorSignature(TextLocation location) {
        var message = $"the parameter of a unary operator must be the containing type";
        return CreateError(DiagnosticCode.ERR_BadUnaryOperatorSignature, location, message);
    }

    internal static BelteDiagnostic BadAbstractUnaryOperatorSignature(TextLocation location) {
        var message = $"the parameter of a unary operator must be the containing type, or its type template parameter constrained to it";
        return CreateError(DiagnosticCode.ERR_BadAbstractUnaryOperatorSignature, location, message);
    }

    internal static BelteDiagnostic BadShiftOperatorSignature(TextLocation location) {
        var message = $"the first operand of an overloaded shift operator must have the same type as the containing type";
        return CreateError(DiagnosticCode.ERR_BadShiftOperatorSignature, location, message);
    }

    internal static BelteDiagnostic BadAbstractShiftOperatorSignature(TextLocation location) {
        var message = $"the first operand of an overloaded shift operator must have the same type as the containing type or its type template parameter constrained to it";
        return CreateError(DiagnosticCode.ERR_BadAbstractShiftOperatorSignature, location, message);
    }

    internal static BelteDiagnostic BadBinaryOperatorSignature(TextLocation location) {
        var message = $"one of the parameters of a binary operator must be the containing type";
        return CreateError(DiagnosticCode.ERR_BadBinaryOperatorSignature, location, message);
    }

    internal static BelteDiagnostic BadAbstractBinaryOperatorSignature(TextLocation location) {
        var message = $"one of the parameters of a binary operator must be the containing type, or its type template parameter constrained to it";
        return CreateError(DiagnosticCode.ERR_BadAbstractBinaryOperatorSignature, location, message);
    }

    internal static BelteDiagnostic BadAbstractEqualityOperatorSignature(TextLocation location, TypeSymbol type) {
        var message = $"one of the parameters of an equality, or inequality operator declared in interface '{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' must be a type template parameter on '{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' constrained to '{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}'";
        return CreateError(DiagnosticCode.ERR_BadAbstractEqualityOperatorSignature, location, message);
    }

    internal static BelteDiagnostic BadIncrementOperatorSignature(TextLocation location) {
        var message = $"the parameter type for ++ or -- operator must be the containing type";
        return CreateError(DiagnosticCode.ERR_BadIncrementOperatorSignature, location, message);
    }

    internal static BelteDiagnostic BadAbstractIncrementOperatorSignature(TextLocation location) {
        var message = $"the parameter type for ++ or -- operator must be the containing type, or its type template parameter constrained to it";
        return CreateError(DiagnosticCode.ERR_BadAbstractIncrementOperatorSignature, location, message);
    }

    internal static BelteDiagnostic BadIncrementReturnType(TextLocation location) {
        var message = $"the return type for ++ or -- operator must match the parameter type or be derived from the parameter type";
        return CreateError(DiagnosticCode.ERR_BadIncrementReturnType, location, message);
    }

    internal static BelteDiagnostic BadLiteralOperatorReturnType(TextLocation location) {
        var message = $"the return type for literal operators must match the containing type or be derived from the containing type";
        return CreateError(DiagnosticCode.ERR_BadLiteralOperatorReturnType, location, message);
    }

    internal static BelteDiagnostic BadAbstractIncrementReturnType(TextLocation location) {
        var message = $"the return type for ++ or -- operator must either match the parameter type, or be derived from the parameter type, or be the containing type's type template parameter constrained to it unless the parameter type is a different type template parameter";
        return CreateError(DiagnosticCode.ERR_BadAbstractIncrementReturnType, location, message);
    }

    internal static BelteDiagnostic BadIndexCount(TextLocation location, int rank) {
        var message = $"wrong number of indices inside []; expected {rank}";
        return CreateError(DiagnosticCode.ERR_BadIndexCount, location, message);
    }

    internal static BelteDiagnostic MultipleUpdates(TextLocation location) {
        var message = "cannot have multiple 'Update' graphics update points";
        return CreateError(DiagnosticCode.ERR_MultipleUpdates, location, message);
    }

    internal static BelteDiagnostic SeparateMainAndUpdate(TextLocation location) {
        var message = "the 'Main' entry point and 'Update' graphics update point must be declared in the same class";
        return CreateError(DiagnosticCode.ERR_SeparateMainAndUpdate, location, message);
    }

    internal static BelteDiagnostic FieldsCannotBeImplicitlyTyped(TextLocation location) {
        var message = "fields cannot be implicitly typed";
        return CreateError(DiagnosticCode.ERR_FieldsCannotBeImplicitlyTyped, location, message);
    }

    internal static BelteDiagnostic NonIntArraySize(TextLocation location) {
        var message = "array sizes must be of type 'int!'";
        return CreateError(DiagnosticCode.ERR_NonIntArraySize, location, message);
    }

    internal static BelteDiagnostic BadArity(TextLocation location, Symbol type, string text, int arity)
        => BadArity(location, type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat), text, arity);

    internal static BelteDiagnostic BadArity(TextLocation location, string type, string text, int arity) {
        var message = $"the template {text} '{type}' requires {arity} template arguments";
        return CreateError(DiagnosticCode.ERR_BadArity, location, message);
    }

    internal static BelteDiagnostic ProtectedInStruct(TextLocation location, Symbol symbol) {
        var message = $"'{symbol.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}': protected member declared in struct";
        return CreateError(DiagnosticCode.ERR_ProtectedInStruct, location, message);
    }

    internal static BelteDiagnostic EscapeCall(TextLocation location, Symbol symbol, string name) {
        var message = $"use of result of '{symbol}' in this context may expose locals referenced by parameter '{name}' outside of their declaration scope";
        return CreateError(DiagnosticCode.ERR_EscapeCall, location, message);
    }

    internal static BelteDiagnostic EscapeCall2(TextLocation location, Symbol symbol, string name) {
        var message = $"use of member of result of '{symbol}' in this context may expose locals referenced by parameter '{name}' outside of their declaration scope";
        return CreateError(DiagnosticCode.ERR_EscapeCall2, location, message);
    }

    internal static BelteDiagnostic EscapeLocal(TextLocation location, Symbol symbol) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"use of local '{symbol}' in this context may expose referenced locals outside of their declaration scope";
        // return CreateError(DiagnosticCode.ERR_EscapeLocal, location, message);
    }

    internal static BelteDiagnostic RefAssignReturnOnly(TextLocation location, object name, SyntaxNode syntax) {
        var message = $"cannot ref-assign '{syntax}' to '{name}' because '{syntax}' can only escape the current method through a return statement";
        return CreateError(DiagnosticCode.ERR_RefAssignReturnOnly, location, message);
    }

    internal static BelteDiagnostic RefAssignNarrower(TextLocation location, object name, SyntaxNode syntax) {
        var message = $"cannot ref-assign '{syntax}' to '{name}' because '{syntax}' has a narrower escape scope than '{name}'";
        return CreateError(DiagnosticCode.ERR_RefAssignNarrower, location, message);
    }

    internal static BelteDiagnostic RefAssignValEscapeWider(TextLocation location, object name, SyntaxNode syntax) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"cannot ref-assign '{syntax}' to '{name}' because '{syntax}' has a wider value escape scope than '{name}' allowing assignment through '{name}' of values with narrower escapes scopes than '{syntax}'";
        // return CreateError(DiagnosticCode.ERR_RefAssignValEscapeWider, location, message);
    }

    internal static BelteDiagnostic CallArgMixing(TextLocation location, Symbol symbol, string name) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"this combination of arguments to '{symbol}' is disallowed because it may expose variables referenced by parameter '{name}' outside of their declaration scope";
        // return CreateError(DiagnosticCode.ERR_CallArgMixing, location, message);
    }

    internal static BelteDiagnostic MismatchedRefEscapeInTernary(TextLocation location) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"branches of a ref conditional operator cannot refer to variables with incompatible declaration scopes";
        // return CreateError(DiagnosticCode.ERR_MismatchedRefEscapeInTernary, location, message);
    }

    internal static BelteDiagnostic RefReturnLocal(TextLocation location, Symbol symbol) {
        var message = $"cannot return local '{symbol}' by reference because it is not a ref local";
        return CreateError(DiagnosticCode.ERR_RefReturnLocal, location, message);
    }

    internal static BelteDiagnostic RefReturnLocal2(TextLocation location, Symbol symbol) {
        var message = $"cannot return a member of local '{symbol}' by reference because it is not a ref local";
        return CreateError(DiagnosticCode.ERR_RefReturnLocal2, location, message);
    }

    internal static BelteDiagnostic RefReturnNonreturnableLocal(TextLocation location, Symbol symbol) {
        var message = $"cannot return local '{symbol}' by reference because it was initialized to a value that cannot be returned by reference";
        return CreateError(DiagnosticCode.ERR_RefReturnNonreturnableLocal, location, message);
    }

    internal static BelteDiagnostic RefReturnNonreturnableLocal2(TextLocation location, Symbol symbol) {
        var message = $"a member of '{symbol}' is returned by reference but was initialized to a value that cannot be returned by reference";
        return CreateError(DiagnosticCode.ERR_RefReturnNonreturnableLocal2, location, message);
    }

    internal static BelteDiagnostic EscapeOther(TextLocation location) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"expression cannot be used in this context because it may indirectly expose variables outside of their declaration scope";
        // return CreateError(DiagnosticCode.ERR_EscapeOther, location, message);
    }

    internal static BelteDiagnostic RefReturnParameter(TextLocation location, string name) {
        var message = $"cannot return a parameter by reference '{name}' because it is not a ref parameter";
        return CreateError(DiagnosticCode.ERR_RefReturnParameter, location, message);
    }

    internal static BelteDiagnostic RefReturnParameter2(TextLocation location, string name) {
        var message = $"cannot return by reference a member of parameter '{name}' because is not a ref parameter";
        return CreateError(DiagnosticCode.ERR_RefReturnParameter2, location, message);
    }

    internal static BelteDiagnostic RefReturnOnlyParameter(TextLocation location, string name) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"cannot return a parameter by reference '{name}' through a ref parameter; it can only be returned in a return statement";
        // return CreateError(DiagnosticCode.ERR_RefReturnOnlyParameter, location, message);
    }

    internal static BelteDiagnostic RefReturnOnlyParameter2(TextLocation location, string name) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"cannot return by reference a member of parameter '{name}' through a ref parameter; it can only be returned in a return statement";
        // return CreateError(DiagnosticCode.ERR_RefReturnOnlyParameter2, location, message);
    }

    internal static BelteDiagnostic RefReturnScopedParameter(TextLocation location, string name) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"cannot return a parameter by reference '{name}' because it is scoped to the current method";
        // return CreateError(DiagnosticCode.ERR_RefReturnScopedParameter, location, message);
    }

    internal static BelteDiagnostic RefReturnScopedParameter2(TextLocation location, string name) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"cannot return by reference a member of parameter '{name}' because it is scoped to the current method";
        // return CreateError(DiagnosticCode.ERR_RefReturnScopedParameter2, location, message);
    }

    internal static BelteDiagnostic UnexpectedTemplateName(TextLocation location) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"unexpected use of a templated name";
        // return CreateError(DiagnosticCode.ERR_UnexpectedTemplateName, location, message);
    }

    internal static BelteDiagnostic UnexpectedAliasName(TextLocation location) {
        var message = $"unexpected use of an aliased name";
        return CreateError(DiagnosticCode.ERR_UnexpectedAliasName, location, message);
    }

    internal static Diagnostic UnexpectedAliasName() {
        var message = $"unexpected use of an aliased name";
        return CreateError(DiagnosticCode.ERR_UnexpectedAliasName, message);
    }

    internal static BelteDiagnostic ColonColonWithTypeAlias(TextLocation location, string name) {
        var message = $"cannot use alias '{name}' with '::' since the alias references a type; use '.' instead";
        return CreateError(DiagnosticCode.ERR_ColonColonWithTypeAlias, location, message, $"{name}.");
    }

    internal static BelteDiagnostic DuplicateNameInNamespace(TextLocation location, string name, NamespaceSymbol @namespace) {
        var message = $"the namespace '{@namespace}' already contains a definition for '{name}'";
        return CreateError(DiagnosticCode.ERR_DuplicateNameInNamespace, location, message);
    }

    internal static BelteDiagnostic NoNamespacePrivate(TextLocation location) {
        var message = $"members defined in a namespace cannot be explicitly declared as private or protected";
        return CreateError(DiagnosticCode.ERR_NoNamespacePrivate, location, message);
    }

    internal static BelteDiagnostic DuplicateAlias(TextLocation location, string name) {
        var message = $"the alias '{name}' appeared previously in this namespace";
        return CreateError(DiagnosticCode.ERR_DuplicateAlias, location, message);
    }

    internal static BelteDiagnostic DuplicateWithGlobalUsing(TextLocation location, Symbol symbol) {
        var message = $"the using directive for '{symbol}' appeared previously as global using";
        return CreateError(DiagnosticCode.ERR_DuplicateWithGlobalUsing, location, message);
    }

    internal static BelteDiagnostic NoAliasHere(TextLocation location) {
        var message = $"a 'using static' directive cannot be used to declare an alias";
        return CreateError(DiagnosticCode.ERR_NoAliasHere, location, message);
    }

    internal static BelteDiagnostic BadUsingType(TextLocation location, NamespaceOrTypeSymbol symbol) {
        var message = $"a 'using static' or 'forward static' directive can only be applied to types; '{symbol}' is a namespace not a type";
        return CreateError(DiagnosticCode.ERR_BadUsingType, location, message);
    }

    internal static BelteDiagnostic DuplicateUsing(TextLocation location, Symbol symbol) {
        var message = $"the using directive for '{symbol}' appeared previously in this namespace";
        return CreateError(DiagnosticCode.ERR_DuplicateUsing, location, message);
    }

    internal static BelteDiagnostic BadUsingNamespace(TextLocation location, Symbol symbol) {
        var message = $"a 'using' directive can only be applied to namespaces; '{symbol.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' is a type not a namespace; consider a 'using static' directive instead";
        return CreateError(DiagnosticCode.ERR_BadUsingNamespace, location, message);
    }

    internal static BelteDiagnostic BadUsingStaticType(TextLocation location, string kind) {
        var message = $"'{kind}' type is not valid for 'using static'; only a class can be used";
        return CreateError(DiagnosticCode.ERR_BadUsingStaticType, location, message);
    }

    internal static BelteDiagnostic ArrayInitExpected(TextLocation location) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"a nested initializer list is expected";
        // return CreateError(DiagnosticCode.ERR_ArrayInitExpected, location, message);
    }

    internal static BelteDiagnostic ArrayInitWrongLength(TextLocation location, long length) {
        var message = $"an array initializer of length '{length}' is expected";
        return CreateError(DiagnosticCode.ERR_ArrayInitWrongLength, location, message);
    }

    internal static BelteDiagnostic IncompatibleEntryPointReturn(TextLocation location, Symbol symbol) {
        var message = $"entry point '{symbol}' must return 'void' or 'int32!'";
        return CreateError(DiagnosticCode.ERR_IncompatibleEntryPointReturn, location, message);
    }

    internal static BelteDiagnostic ImplicitlyTypedLocalAssignedBadValue(TextLocation location, TypeSymbol type) {
        var message = $"cannot assign {type} to an implicitly-typed local";
        return CreateError(DiagnosticCode.ERR_ImplicitlyTypedLocalAssignedBadValue, location, message);
    }

    internal static BelteDiagnostic AnnotationsDisallowedInObjectCreation(TextLocation location) {
        var message = $"cannot use a nullability annotation in object or array creation";
        return CreateError(DiagnosticCode.ERR_AnnotationsDisallowedInObjectCreation, location, message);
    }

    internal static BelteDiagnostic MissingArraySize(TextLocation location) {
        var message = $"array creation must have array size or array initializer";
        return CreateError(DiagnosticCode.ERR_MissingArraySize, location, message);
    }

    internal static BelteDiagnostic UnexpectedArrayInit(TextLocation location) {
        var message = $"cannot infer array type from initializer list; try using a new expression instead";
        return CreateError(DiagnosticCode.ERR_UnexpectedArrayInit, location, message);
    }

    internal static BelteDiagnostic GlobalUsingInNamespace(TextLocation location) {
        var message = $"cannot use a global using directive in a namespace declaration";
        return CreateError(DiagnosticCode.ERR_GlobalUsingInNamespace, location, message);
    }

    internal static BelteDiagnostic DottedTypeNamesNotFound(TextLocation location, string text, NamespaceOrTypeSymbol symbol) {
        var message = $"the type name '{text}' does not exist in the type '{symbol.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}'";
        return CreateError(DiagnosticCode.ERR_DottedTypeNamesNotFound, location, message);
    }

    internal static BelteDiagnostic AliasNotFound(TextLocation location, string text) {
        var message = $"alias '{text}' not found";
        return CreateError(DiagnosticCode.ERR_AliasNotFound, location, message);
    }

    internal static BelteDiagnostic SingleTypeNameNotFound(TextLocation location, string text) {
        var message = $"the type or namespace name '{text}' could not be found";
        return CreateError(DiagnosticCode.ERR_SingleTypeNameNotFound, location, message);
    }

    internal static BelteDiagnostic GlobalSingleTypeNameNotFound(TextLocation location, string text) {
        var message = $"the type or namespace name '{text}' could not be found in the global namespace";
        return CreateError(DiagnosticCode.ERR_GlobalSingleTypeNameNotFound, location, message);
    }

    internal static BelteDiagnostic DottedTypeNamesNotFoundInNamespace(TextLocation location, string text, object container) {
        var message = $"the type or namespace name '{text}' does not exist in the namespace '{container}'";
        return CreateError(DiagnosticCode.ERR_DottedTypeNamesNotFoundInNamespace, location, message);
    }

    internal static BelteDiagnostic ConflictingAliasAndMember(TextLocation location, string alias, NamespaceOrTypeSymbol container) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"namespace '{container}' contains a definition conflicting with alias '{alias}'";
        // return CreateError(DiagnosticCode.ERR_ConflictingAliasAndMember, location, message);
    }

    internal static BelteDiagnostic UnexpectedUnboundTemplateName(TextLocation location) {
        var message = $"unexpected use of an unbound template name";
        return CreateError(DiagnosticCode.ERR_UnexpectedUnboundTemplateName, location, message);
    }

    internal static BelteDiagnostic HasNoTemplate(TextLocation location, Symbol symbol, string text) {
        var message = $"the non-template {text} '{symbol.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' cannot be used with template arguments";
        return CreateError(DiagnosticCode.ERR_HasNoTemplate, location, message);
    }

    internal static BelteDiagnostic TemplateNotAllowed(TextLocation location, Symbol symbol, string text) {
        var message = $"the {text} '{symbol}' cannot be used with template arguments";
        return CreateError(DiagnosticCode.ERR_TemplateNotAllowed, location, message);
    }

    internal static BelteDiagnostic BadTemplateArgument(TextLocation location, Symbol symbol) {
        var message = $"the type '{symbol}' may not be used as a type argument";
        return CreateError(DiagnosticCode.ERR_BadTemplateArgument, location, message);
    }

    internal static BelteDiagnostic TemplateIsStatic(TextLocation location, Symbol symbol) {
        var message = $"'{symbol.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}': static types cannot be used as type arguments";
        return CreateError(DiagnosticCode.ERR_TemplateIsStatic, location, message);
    }

    internal static BelteDiagnostic ReferenceTypeConstraintFailed(TextLocation location, Symbol constructed, string parameter, TypeSymbol type) {
        var message = $"the type '{type}' must be a reference type in order to use it as parameter '{parameter}' in the template type or method '{constructed.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}'";
        return CreateError(DiagnosticCode.ERR_ReferenceTypeConstraintFailed, location, message);
    }

    internal static BelteDiagnostic ValueTypeConstraintFailed(TextLocation location, Symbol constructed, string parameter, TypeSymbol type) {
        var message = $"the type '{type}' must be a value type in order to use it as parameter '{parameter}' in the template type or method '{constructed.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}'";
        return CreateError(DiagnosticCode.ERR_ValueConstraintFailed, location, message);
    }

    internal static BelteDiagnostic DefaultConstraintFailed(TextLocation location, Symbol constructed, string parameter, TypeSymbol type) {
        var message = $"the type '{type}' must have a default value in order to use it as parameter '{parameter}' in the template type or method '{constructed.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}'";
        return CreateError(DiagnosticCode.ERR_DefaultConstraintFailed, location, message);
    }

    internal static BelteDiagnostic NotNullableConstraintFailed(TextLocation location, Symbol constructed, string parameter, TypeSymbol type) {
        var message = $"the type '{type}' must be a non-nullable type in order to use it as parameter '{parameter}' in the template type or method '{constructed.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}'";
        return CreateError(DiagnosticCode.ERR_NotNullableConstraintFailed, location, message);
    }

    internal static BelteDiagnostic ConstructorConstraintFailed(TextLocation location, Symbol constructed, string parameter, TypeSymbol type) {
        var message = $"the type '{type}' must have a public parameterless constructor in order to use it as parameter '{parameter}' in the template type or method '{constructed.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}'";
        return CreateError(DiagnosticCode.ERR_ConstructorConstraintFailed, location, message);
    }

    internal static BelteDiagnostic DuplicateConstraint(TextLocation location, string parameter) {
        var message = $"duplicate constraint on template parameter '{parameter}'";
        return CreateError(DiagnosticCode.ERR_DuplicateConstraint, location, message);
    }

    internal static BelteDiagnostic CannotIsCheckNonType(TextLocation location, string name) {
        var message = $"template '{name}' is not a type; cannot use 'is' constraints a non-type template parameter";
        return CreateError(DiagnosticCode.ERR_CannotIsCheckNonType, location, message);
    }

    internal static BelteDiagnostic OperatorRefParameter(TextLocation location) {
        var message = $"operators cannot have ref parameters";
        return CreateError(DiagnosticCode.ERR_OperatorRefParameter, location, message);
    }

    internal static BelteDiagnostic OperatorRefReturn(TextLocation location) {
        var message = $"non-indexing operators cannot return by reference";
        return CreateError(DiagnosticCode.ERR_OperatorRefReturn, location, message);
    }

    internal static BelteDiagnostic RefReturnGlobal(TextLocation location) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"cannot return a global by reference";
        // return CreateError(DiagnosticCode.ERR_RefReturnGlobal, location, message);
    }

    internal static BelteDiagnostic CannotPassGlobalByRef(TextLocation location) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"cannot pass a global by reference";
        // return CreateError(DiagnosticCode.ERR_CannotPassGlobalByRef, location, message);
    }

    internal static BelteDiagnostic ThrowMisplaced(TextLocation location) {
        var message = $"a throw expression is not valid in this context";
        return CreateError(DiagnosticCode.ERR_ThrowMisplaced, location, message);
    }

    internal static BelteDiagnostic CannotReturnFromFinally(TextLocation location) {
        var message = $"control cannot leave the body of a finally clause";
        return CreateError(DiagnosticCode.ERR_CannotReturnFromFinally, location, message);
    }

    internal static BelteDiagnostic StaticConstructorWithAccessModifier(TextLocation location) {
        var message = $"access modifiers are not allowed on static constructors";
        return CreateError(DiagnosticCode.ERR_StaticConstructorWithAccessModifier, location, message);
    }

    internal static BelteDiagnostic StaticConstructorParameter(TextLocation location) {
        var message = $"static constructors must be parameterless";
        return CreateError(DiagnosticCode.ERR_StaticConstructorParameter, location, message);
    }

    internal static BelteDiagnostic StaticConstructorWithInitializer(TextLocation location) {
        var message = $"static constructor cannot have an explicit 'this' or 'base' constructor call";
        return CreateError(DiagnosticCode.ERR_StaticConstructorWithInitializer, location, message);
    }

    internal static BelteDiagnostic DuplicateConversion(TextLocation location, TypeSymbol type) {
        var message = $"duplicate user-defined conversion in type '{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}'";
        return CreateError(DiagnosticCode.ERR_DuplicateConversion, location, message);
    }

    internal static BelteDiagnostic InvalidInitializerDictionary(TextLocation location) {
        var message = $"cannot infer dictionary type from initializer; try using an object creation expression instead";
        return CreateError(DiagnosticCode.ERR_InvalidInitializerDictionary, location, message);
    }

    internal static BelteDiagnostic InvalidAddrOp(TextLocation location) {
        var message = $"cannot take the address of the given expression";
        return CreateError(DiagnosticCode.ERR_InvalidAddrOp, location, message);
    }

    internal static BelteDiagnostic PtrExpected(TextLocation location) {
        var message = $"cannot dereference a non-pointer";
        return CreateError(DiagnosticCode.ERR_PtrExpected, location, message);
    }

    internal static BelteDiagnostic VoidPtr(TextLocation location) {
        var message = $"must cast a void pointer before dereferencing";
        return CreateError(DiagnosticCode.ERR_VoidPtr, location, message);
    }

    internal static BelteDiagnostic CannotConvertConstantValue(TextLocation location, object value, TypeSymbol type) {
        var message = $"constant value '{value}' cannot be converted to '{type}'";
        return CreateError(DiagnosticCode.ERR_CannotConvertConstantValue, location, message);
    }

    internal static BelteDiagnostic AbstractAndExtern(TextLocation location, Symbol symbol) {
        var message = $"'{symbol}' cannot be both abstract and extern";
        return CreateError(DiagnosticCode.ERR_AbstractAndExtern, location, message);
    }

    internal static BelteDiagnostic DllImportOnInvalidMethod(TextLocation location) {
        var message = $"the 'DllImport' attribute must be specified on a method marked 'static' and 'extern'";
        return CreateError(DiagnosticCode.ERR_DllImportOnInvalidMethod, location, message);
    }

    internal static BelteDiagnostic DllImportOnTemplateMethod(TextLocation location) {
        var message = $"the 'DllImport' attribute cannot be applied to a method that is template or contained in a template method or type";
        return CreateError(DiagnosticCode.ERR_DllImportOnTemplateMethod, location, message);
    }

    internal static BelteDiagnostic InvalidAttributeArgument(TextLocation location, string name) {
        var message = $"invalid value for argument to '{name}' attribute";
        return CreateError(DiagnosticCode.ERR_InvalidAttributeArgument, location, message);
    }

    internal static BelteDiagnostic BadAttributeArgument(TextLocation location) {
        var message = $"an attribute argument must be a constant expression, typeof expression, or array creation expression of an attribute parameter type";
        return CreateError(DiagnosticCode.ERR_BadAttributeArgument, location, message);
    }

    internal static BelteDiagnostic FixedBufferTooManyDimensions(TextLocation location) {
        var message = $"a fixed buffer can only have one dimension";
        return CreateError(DiagnosticCode.ERR_FixedBufferTooManyDimensions, location, message);
    }

    internal static BelteDiagnostic FixedOverflow(TextLocation location, int value, TypeSymbol type) {
        var message = $"fixed size buffer of length '{value}' and type '{type}' is too big";
        return CreateError(DiagnosticCode.ERR_FixedOverflow, location, message);
    }

    internal static BelteDiagnostic InvalidFixedArraySize(TextLocation location) {
        var message = $"fixed size buffers must have a length greater than zero";
        return CreateError(DiagnosticCode.ERR_InvalidFixedArraySize, location, message);
    }

    internal static BelteDiagnostic FixedNotInStruct(TextLocation location) {
        var message = $"fixed size buffer fields may only be members of structs";
        return CreateError(DiagnosticCode.ERR_FixedNotInStruct, location, message);
    }

    internal static BelteDiagnostic FixedFieldMustNotBeRef(TextLocation location) {
        var message = $"fixed fields cannot be ref fields";
        return CreateError(DiagnosticCode.ERR_FixedFieldMustNotBeRef, location, message);
    }

    internal static BelteDiagnostic IllegalFixedType(TextLocation location) {
        var message = $"fixed size buffer type must a non-nullable bool or a non-nullable sized numeric primitive";
        return CreateError(DiagnosticCode.ERR_IllegalFixedType, location, message);
    }

    internal static BelteDiagnostic InvalidCompileTimeExpression(TextLocation location) {
        var message = $"expression is not computable at compile time";
        return CreateError(DiagnosticCode.ERR_InvalidCompileTimeExpression, location, message);
    }

    internal static BelteDiagnostic FixedNeedsLValue(TextLocation location) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"fixed size buffers can only be accessed through locals or fields";
        // return CreateError(DiagnosticCode.ERR_FixedNeedsLValue, location, message);
    }

    internal static BelteDiagnostic InvalidCascadeExpression(TextLocation location) {
        var message = $"cascade expression must be an assignment or call expression";
        return CreateError(DiagnosticCode.ERR_InvalidCascadeExpression, location, message);
    }

    internal static BelteDiagnostic NestedCascadeExpression(TextLocation location) {
        var message = $"cascade expression must access a direct member of the target receiver";
        return CreateError(DiagnosticCode.ERR_NestedCascadeExpression, location, message);
    }

    internal static BelteDiagnostic InvalidCompileTimeType(TextLocation location) {
        var message = $"compile time expression must result in a primitive or struct type";
        return CreateError(DiagnosticCode.ERR_InvalidCompileTimeType, location, message);
    }

    internal static BelteDiagnostic BadStackAllocExpression(TextLocation location) {
        var message = $"a stackalloc expression or local requires a type with a single array size specifier";
        return CreateError(DiagnosticCode.ERR_BadStackAllocExpression, location, message);
    }

    internal static BelteDiagnostic NegativeStackAllocSize(TextLocation location) {
        var message = $"cannot use a negative size with a stackalloc expression or local";
        return CreateError(DiagnosticCode.ERR_NegativeStackAllocSize, location, message);
    }

    internal static BelteDiagnostic NoStackAllocTarget(TextLocation location) {
        var message = $"stackalloc expression can only be used as a data container initializer";
        return CreateError(DiagnosticCode.ERR_NoStackAllocTarget, location, message);
    }

    internal static BelteDiagnostic StackAllocInCatchFinally(TextLocation location) {
        var message = $"a stackalloc expression or local may not be used in a catch or finally block";
        return CreateError(DiagnosticCode.ERR_StackAllocInCatchFinally, location, message);
    }

    internal static BelteDiagnostic StackAllocLocalWithInitializer(TextLocation location) {
        var message = $"a stackalloc local cannot not have an explicit initializer";
        return CreateError(DiagnosticCode.ERR_StackAllocLocalWithInitializer, location, message);
    }

    internal static BelteDiagnostic ImplicitlyTypedStackAllocLocal(TextLocation location) {
        var message = $"a stackalloc local cannot be implicitly typed";
        return CreateError(DiagnosticCode.ERR_ImplicitlyTypedStackAllocLocal, location, message);
    }

    internal static BelteDiagnostic InvalidGotoCase(TextLocation location) {
        var message = $"a goto is only valid inside a switch statement";
        return CreateError(DiagnosticCode.ERR_InvalidGotoCase, location, message);
    }

    internal static BelteDiagnostic SwitchTypeValueExpected(TextLocation location) {
        var message = $"a switch expression or case label must be a primitive";
        return CreateError(DiagnosticCode.ERR_SwitchTypeValueExpected, location, message);
    }

    internal static BelteDiagnostic SwitchExpressionValueExpected(TextLocation location, BoundExpression expression) {
        var message = $"the switch expression must be a value; found '{expression}'";
        return CreateError(DiagnosticCode.ERR_SwitchExpressionValueExpected, location, message);
    }

    internal static BelteDiagnostic LabelNotFound(TextLocation location, string name) {
        var message = $"no such label '{name}' within the scope of the goto statement";
        return CreateError(DiagnosticCode.ERR_LabelNotFound, location, message);
    }

    internal static BelteDiagnostic DuplicateCaseLabel(TextLocation location, string value) {
        var message = $"the switch statement contains multiple cases with the label value '{value}'";
        return CreateError(DiagnosticCode.ERR_DuplicateCaseLabel, location, message);
    }

    internal static BelteDiagnostic SwitchCaseSubsumed(TextLocation location) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"the switch case is unreachable";
        // return CreateError(DiagnosticCode.ERR_SwitchCaseSubsumed, location, message);
    }

    internal static BelteDiagnostic InvalidEnumType(TextLocation location) {
        var message = $"an enum type can only derive from integral primitives or string";
        return CreateError(DiagnosticCode.ERR_InvalidEnumType, location, message);
    }

    internal static BelteDiagnostic EnumOverflow(TextLocation location, Symbol symbol) {
        var message = $"'{symbol}': the enum value is too large to fit in its type";
        return CreateError(DiagnosticCode.ERR_EnumOverflow, location, message);
    }

    internal static BelteDiagnostic UnbalancedILStack(TextLocation location) {
        var message = $"inline IL block does not have a balanced stack";
        return CreateError(DiagnosticCode.ERR_UnbalancedILStack, location, message);
    }

    internal static BelteDiagnostic UnknownILOpCode(TextLocation location, string opCode) {
        var message = $"unknown IL instruction '{opCode}'";
        return CreateError(DiagnosticCode.ERR_UnknownILOpCode, location, message);
    }

    internal static BelteDiagnostic InvalidILOperandKind(TextLocation location, string opCode, string operandKind) {
        var message = $"IL instruction '{opCode}' expects an operand of type '{operandKind.ToLower()}'";
        return CreateError(DiagnosticCode.ERR_InvalidILOperandKind, location, message);
    }

    internal static BelteDiagnostic InvalidILOperand(TextLocation location, string opCode) {
        var message = $"IL instruction '{opCode}' does not expect an operand";
        return CreateError(DiagnosticCode.ERR_InvalidILOperand, location, message);
    }

    internal static Diagnostic InvalidDirectivePlacement() {
        var message = $"preprocessor directives must appear as the first non-whitespace character on a line";
        return CreateError(DiagnosticCode.ERR_InvalidDirectivePlacement, message);
    }

    internal static Diagnostic EndifDirectiveExpected() {
        var message = $"#endif directive expected";
        return CreateError(DiagnosticCode.ERR_EndifDirectiveExpected, message);
    }

    internal static Diagnostic UnexpectedDirective() {
        var message = $"unexpected preprocessor directive";
        return CreateError(DiagnosticCode.ERR_UnexpectedDirective, message);
    }

    internal static Diagnostic DirectiveFollowsToken() {
        var message = $"cannot define/undefine preprocessor symbols after first token in file";
        return CreateError(DiagnosticCode.ERR_DirectiveFollowsToken, message);
    }

    internal static Diagnostic InvalidDirectiveExpression() {
        var message = $"invalid preprocessor expression";
        return CreateError(DiagnosticCode.ERR_InvalidDirectiveExpression, message);
    }

    internal static BelteDiagnostic InvalidImplicitEnum(TextLocation location) {
        var message = $"enum members with a string underlying type must have explicit values";
        return CreateError(DiagnosticCode.ERR_InvalidImplicitEnum, location, message);
    }

    internal static BelteDiagnostic WrongEnumTargetType(TextLocation location) {
        var message = $"cannot infer enum type from implicit enum field";
        return CreateError(DiagnosticCode.ERR_WrongEnumTargetType, location, message);
    }

    internal static BelteDiagnostic MultipleFileScopedNamespaces(TextLocation location) {
        var message = $"file can only contain one file-scoped namespace declaration";
        return CreateError(DiagnosticCode.ERR_MultipleFileScopedNamespaces, location, message);
    }

    internal static BelteDiagnostic FileScopedAndNormalNamespace(TextLocation location) {
        var message = $"file can not contain both file-scoped and normal namespace declarations";
        return CreateError(DiagnosticCode.ERR_FileScopedAndNormalNamespace, location, message);
    }

    internal static BelteDiagnostic FileScopedNamespaceNotFirstMember(TextLocation location) {
        var message = $"file-scoped namespace must precede all other members in a file";
        return CreateError(DiagnosticCode.ERR_FileScopedNamespaceNotFirstMember, location, message);
    }

    internal static BelteDiagnostic FileScopedClassNotFirstMember(TextLocation location) {
        var message = $"file-scoped class must precede all other members in a namespace or type";
        return CreateError(DiagnosticCode.ERR_FileScopedClassNotFirstMember, location, message);
    }

    internal static BelteDiagnostic FileScopedClassWithinNonFileScoped(TextLocation location) {
        var message = $"file-scoped class cannot be contained within a non-file-scoped namespace or non-file-scoped class";
        return CreateError(DiagnosticCode.ERR_FileScopedClassWithinNonFileScoped, location, message);
    }

    internal static BelteDiagnostic EntryConstructor(TextLocation location) {
        var message = $"entry point type cannot define instance constructors";
        return CreateError(DiagnosticCode.ERR_EntryConstructor, location, message);
    }

    internal static BelteDiagnostic StructLayoutCycle(TextLocation location, Symbol member, Symbol type) {
        var message = $"struct member '{member}' of type '{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' causes a cycle in the struct layout";
        return CreateError(DiagnosticCode.ERR_StructLayoutCycle, location, message);
    }

    internal static BelteDiagnostic InvalidForEachExpression(TextLocation location) {
        var message = $"for iterator expression must be an array, string, Enumerator or define the iter operator or define the length and [] operators";
        return CreateError(DiagnosticCode.ERR_InvalidForEachExpression, location, message);
    }

    internal static BelteDiagnostic LengthMustReturnInt(TextLocation location) {
        var message = $"length operator must return 'int!'";
        return CreateError(DiagnosticCode.ERR_LengthMustReturnInt, location, message);
    }

    internal static BelteDiagnostic IterMustReturnEnumerator(TextLocation location) {
        var message = $"iter operator must return 'Enumerator!'";
        return CreateError(DiagnosticCode.ERR_IterMustReturnEnumerator, location, message);
    }

    internal static BelteDiagnostic UnexpectedParameterList(TextLocation location) {
        var message = $"unexpected parameter list (operand is not a method)";
        return CreateError(DiagnosticCode.ERR_UnexpectedParameterList, location, message);
    }

    internal static BelteDiagnostic InvalidParameterList(TextLocation location, string name) {
        var message = $"no overload for method '{name}' matches the parameter list";
        return CreateError(DiagnosticCode.ERR_InvalidParameterList, location, message);
    }

    internal static BelteDiagnostic NamespaceUnexpected(TextLocation location) {
        var message = $"namespaces cannot directly contain fields, methods, or statements";
        return CreateError(DiagnosticCode.ERR_NamespaceUnexpected, location, message);
    }

    internal static BelteDiagnostic NullErasureOnNonNullableType(TextLocation location, TypeSymbol type) {
        var message = $"cannot apply a null erasure operator to an expression with type '{type}' as it is a non-nullable type";
        return CreateError(DiagnosticCode.ERR_NullErasureOnNonNullableType, location, message);
    }

    internal static BelteDiagnostic NullErasureOnTypeWithNoDefault(TextLocation location, TypeSymbol type) {
        var message = $"cannot apply a null erasure operator to an expression with type '{type}' because it has no non-null default value";
        return CreateError(DiagnosticCode.ERR_NullErasureOnTypeWithNoDefault, location, message);
    }

    internal static BelteDiagnostic TypeWithNoDefault(TextLocation location, TypeSymbol type) {
        var message = $"cannot use a default literal for type '{type}' because it has no default value";
        return CreateError(DiagnosticCode.ERR_TypeWithNoDefault, location, message);
    }

    internal static BelteDiagnostic OutUnassigned(TextLocation location, string name) {
        var message = $"not all code paths assign out parameter '{name}'";
        return CreateError(DiagnosticCode.ERR_OutUnassigned, location, message);
    }

    internal static BelteDiagnostic StructWithNoDefault(TextLocation location, TypeSymbol type) {
        var message = $"cannot use a default literal for struct type '{type}' because it has fields with no default value";
        return CreateError(DiagnosticCode.ERR_StructWithNoDefault, location, message);
    }

    internal static BelteDiagnostic NullErasureOnNull(TextLocation location) {
        var message = $"cannot apply a null erasure operator to a null literal";
        return CreateError(DiagnosticCode.ERR_NullErasureOnNull, location, message);
    }

    internal static BelteDiagnostic NullBindingRequiresNullable(TextLocation location) {
        var message = $"the source expression type of a null-binding contract must be nullable";
        return CreateError(DiagnosticCode.ERR_NullBindingRequiresNullable, location, message);
    }

    internal static BelteDiagnostic NullBindingOnNull(TextLocation location) {
        var message = $"cannot create a null-binding contract on a null literal";
        return CreateError(DiagnosticCode.ERR_NullBindingOnNull, location, message);
    }

    internal static BelteDiagnostic NoHandleTarget(TextLocation location, TypeSymbol type) {
        var message = $"type '{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' contains no valid handle method";
        return CreateError(DiagnosticCode.ERR_NoHandleTarget, location, message);
    }

    internal static BelteDiagnostic AmbiguousHandleTarget(TextLocation location, TypeSymbol type) {
        var message = $"type '{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' contains more than one valid handle method";
        return CreateError(DiagnosticCode.ERR_AmbiguousHandleTarget, location, message);
    }

    internal static BelteDiagnostic FunctionCannotContainPointer(TextLocation location) {
        var message = $"function types cannot contain pointers or function pointers; consider using a function pointer instead";
        var suggestion = $"%*";
        return CreateError(DiagnosticCode.ERR_FunctionCannotContainPointer, location, message, suggestion);
    }

    internal static BelteDiagnostic BadReturnType(TextLocation location, MethodSymbol method, TypeSymbol type, TypeSymbol expected) {
        var message = $"'{type} {method}' has the wrong return type; expected '{expected}'";
        return CreateError(DiagnosticCode.ERR_BadReturnType, location, message);
    }

    internal static BelteDiagnostic FunctionRefMismatch(TextLocation location, Symbol method, TypeSymbol type) {
        var message = $"ref mismatch between '{method}' and function '{type}'";
        return CreateError(DiagnosticCode.ERR_FunctionRefMismatch, location, message);
    }

    internal static BelteDiagnostic ReverseRefMismatch(TextLocation location, Symbol method, ParameterSymbol parameter) {
        var message = $"ref mismatch between '{method}' and parameter '{parameter.ToDisplayString(SymbolDisplayFormat.ErrorMessageExtendedFormat)}'";
        return CreateError(DiagnosticCode.ERR_ReverseRefMismatch, location, message);
    }

    internal static BelteDiagnostic UnknownCallingConvention(TextLocation location, string text) {
        var message = $"unrecognized calling convention '{text}'; valid calling conventions are 'stdcall', 'winapi', 'fastcall', 'cdecl', and 'thiscall'";
        return CreateError(DiagnosticCode.ERR_UnknownCallingConvention, location, message);
    }

    internal static BelteDiagnostic CannotAnnotatePointer(TextLocation location) {
        var message = $"cannot use a nullable annotation on a pointer or function pointer type";
        return CreateError(DiagnosticCode.ERR_CannotAnnotatePointer, location, message);
    }

    internal static BelteDiagnostic CannotAnnotateTypeTemplate(TextLocation location) {
        var message = $"type template parameters cannot be nullable";
        return CreateError(DiagnosticCode.ERR_CannotAnnotateTypeTemplate, location, message);
    }

    internal static BelteDiagnostic CannotAnnotateTemplate(TextLocation location) {
        var message = $"cannot use a non-nullable annotation on a template parameter type";
        return CreateError(DiagnosticCode.ERR_CannotAnnotateTemplate, location, message);
    }

    internal static BelteDiagnostic DefaultLiteralNoTargetType(TextLocation location) {
        var message = $"there is no target type for the default literal";
        return CreateError(DiagnosticCode.ERR_DefaultLiteralNoTargetType, location, message);
    }

    internal static BelteDiagnostic TypeInferenceFailedForOut(TextLocation location, string text) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"cannot infer the type of implicitly-typed out data container '{text}'";
        // return CreateError(DiagnosticCode.ERR_TypeInferenceFailedForOut, location, message);
    }

    internal static BelteDiagnostic TypeInferenceFailedForDeconstruction(TextLocation location, string text) {
        var message = $"cannot infer the type of implicitly-typed deconstruction variable '{text}'";
        return CreateError(DiagnosticCode.ERR_TypeInferenceFailedForDeconstruction, location, message);
    }

    internal static BelteDiagnostic OutVarAnnotated(TextLocation location) {
        var message = $"cannot annotate the type of an implicitly typed out data container";
        return CreateError(DiagnosticCode.ERR_OutVarAnnotated, location, message);
    }

    internal static BelteDiagnostic BadPatternExpression(TextLocation location, BoundExpression expression) {
        var message = $"invalid operand for pattern match; value required, but found '{expression}'";
        return CreateError(DiagnosticCode.ERR_BadPatternExpression, location, message);
    }

    internal static BelteDiagnostic CannotAnnotateTypePattern(TextLocation location, TypeSymbol type, TypeSymbol underlyingType) {
        var message = $"cannot use nullable type '{type}' in a pattern; use the underlying type '{underlyingType}' or a null-binding contract instead";
        var suggestion = $"{underlyingType}";
        return CreateError(DiagnosticCode.ERR_CannotAnnotateTypePattern, location, message, suggestion);
    }

    internal static BelteDiagnostic PatternCannotHandleTypes(TextLocation location, TypeSymbol source, TypeSymbol target) {
        var message = $"an expression of type '{source}' cannot be handled by a pattern of type '{target}'";
        return CreateError(DiagnosticCode.ERR_PatternCannotHandleTypes, location, message);
    }

    internal static BelteDiagnostic WithExpressionNotAssignment(TextLocation location) {
        var message = $"the context expression of a with statement or with expression must be an assignment";
        return CreateError(DiagnosticCode.ERR_WithExpressionNotAssignment, location, message);
    }

    internal static BelteDiagnostic UnmanagedRequiresStatic(TextLocation location) {
        var message = $"'Unmanaged' can only be applied to ordinary static non-abstract, non-virtual methods or static local functions";
        return CreateError(DiagnosticCode.ERR_UnmanagedRequiresStatic, location, message);
    }

    internal static BelteDiagnostic UnmanagedCannotBeTemplate(TextLocation location) {
        var message = $"methods attributed with 'Unmanaged' cannot have template parameters and cannot be declared in a template type";
        return CreateError(DiagnosticCode.ERR_UnmanagedCannotBeTemplate, location, message);
    }

    internal static BelteDiagnostic DestructorInStaticClass(TextLocation location) {
        var message = $"static classes cannot contain destructors";
        return CreateError(DiagnosticCode.ERR_DestructorInStaticClass, location, message);
    }

    internal static BelteDiagnostic FinalizerInStaticClass(TextLocation location) {
        var message = $"static classes cannot contain finalizers";
        return CreateError(DiagnosticCode.ERR_FinalizerInStaticClass, location, message);
    }

    internal static BelteDiagnostic ScopedWithoutDispose(TextLocation location, TypeSymbol type) {
        var message = $"'{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}': type used in a scoped statement must define a destructor";
        return CreateError(DiagnosticCode.ERR_ScopedWithoutDispose, location, message);
    }

    internal static BelteDiagnostic ObjectCreationIllegalTargetType(TextLocation location, TypeSymbol type) {
        var message = $"'{type.ToDisplayString(SymbolDisplayFormat.ObjectCreationFormat)}' is not a valid type for object creation";
        return CreateError(DiagnosticCode.ERR_ObjectCreationIllegalTargetType, location, message);
    }

    internal static Diagnostic ShebangNotOnFirstLine() {
        var message = $"'#!' must be the first characters on the first line of the file";
        return CreateError(DiagnosticCode.ERR_ShebangNotOnFirstLine, message);
    }

    internal static BelteDiagnostic AmbiguousTernary(TextLocation location, TypeSymbol type1, TypeSymbol type2) {
        var message = $"the type of conditional expression cannot be determined because '{type1.ToNullOrString()}' and '{type2.ToNullOrString()}' implicitly convert to one another";
        return CreateError(DiagnosticCode.ERR_AmbiguousTernary, location, message);
    }

    internal static BelteDiagnostic InvalidTernary(TextLocation location, TypeSymbol type1, TypeSymbol type2) {
        var message = $"the type of conditional expression cannot be determined because there is no implicit conversion between '{type1.ToNullOrString()}' and '{type2.ToNullOrString()}'";
        return CreateError(DiagnosticCode.ERR_InvalidTernary, location, message);
    }

    internal static BelteDiagnostic CannotTakeFunctionPointerOfNonStatic(TextLocation location, MethodSymbol method) {
        var message = $"cannot create a function pointer to '{method}' because it is not a static method";
        return CreateError(DiagnosticCode.ERR_CannotTakeFunctionPointerOfNonStatic, location, message);
    }

    internal static BelteDiagnostic NonPublicParameterlessStructConstructor(TextLocation location) {
        var message = $"parameterless struct constructors must be 'public'";
        return CreateError(DiagnosticCode.ERR_NonPublicParameterlessStructConstructor, location, message);
    }

    internal static BelteDiagnostic UnionMustHaveField(TextLocation location) {
        var message = $"unions must contain at least 1 non-static field";
        return CreateError(DiagnosticCode.ERR_UnionMustHaveField, location, message);
    }

    internal static BelteDiagnostic ClampMustBeNumeric(TextLocation location, TypeSymbol type) {
        var message = $"cannot clamp on type '{type}'; can only clamp on numeric primitives";
        return CreateError(DiagnosticCode.ERR_ClampMustBeNumeric, location, message);
    }

    internal static BelteDiagnostic CannotBitCastFromNullable(TextLocation location, TypeSymbol type) {
        var message = $"cannot bit cast operand of nullable type '{type.ToNullOrString()}'";
        return CreateError(DiagnosticCode.ERR_CannotBitCastFromNullable, location, message);
    }

    internal static BelteDiagnostic CannotBitCastToNullable(TextLocation location, TypeSymbol type) {
        var message = $"cannot bit cast to nullable type '{type}'";
        return CreateError(DiagnosticCode.ERR_CannotBitCastToNullable, location, message);
    }

    internal static BelteDiagnostic UnknownBitCastSize(TextLocation location, TypeSymbol type, TypeSymbol tFrom, TypeSymbol tTo, BoundExpression operand) {
        var message = $"cannot bit cast with '{type}' as it's size is not known at compile time; consider using 'LowLevel.BitCast<type TFrom, type TTo>(TFrom)' instead";
        var suggestion = $"LowLevel.BitCast<{tFrom}, {tTo}>({operand})";
        return CreateError(DiagnosticCode.ERR_UnknownBitCastSize, location, message, suggestion);
    }

    internal static BelteDiagnostic DifferentSizesInBitCast(TextLocation location, TypeSymbol tFrom, TypeSymbol tTo) {
        var message = $"cannot bit cast from '{tFrom}' to '{tTo}' because they don't have the same size";
        return CreateError(DiagnosticCode.ERR_DifferentSizesInBitCast, location, message);
    }

    internal static BelteDiagnostic VoidAssignment(TextLocation location) {
        var message = $"a value of type 'void' may not be assigned";
        return CreateError(DiagnosticCode.ERR_VoidAssignment, location, message);
    }

    internal static BelteDiagnostic DiscardTypeInferenceFailed(TextLocation location) {
        var message = $"cannot infer the type of implicitly-typed discard";
        return CreateError(DiagnosticCode.ERR_DiscardTypeInferenceFailed, location, message);
    }

    internal static Diagnostic TupleTooFewElements() {
        var message = $"tuple must contain at least 2 elements";
        return CreateError(DiagnosticCode.ERR_TupleTooFewElements, message);
    }

    internal static BelteDiagnostic TupleReservedElementNameAnyPosition(TextLocation location, string name) {
        var message = $"tuple element name '{name}' is disallowed";
        return CreateError(DiagnosticCode.ERR_TupleReservedElementNameAnyPosition, location, message);
    }

    internal static BelteDiagnostic TupleReservedElementName(TextLocation location, string name, int position) {
        var message = $"tuple element name '{name}' is only allowed at position {position}";
        return CreateError(DiagnosticCode.ERR_TupleReservedElementName, location, message);
    }

    internal static BelteDiagnostic TupleDuplicateElementName(TextLocation location, string name) {
        var message = $"'{name}': tuple element names must be unique";
        return CreateError(DiagnosticCode.ERR_TupleDuplicateElementName, location, message);
    }

    internal static BelteDiagnostic CannotCreateTuple(TextLocation location, SyntaxNode arguments) {
        var message = $"'new' cannot be used with tuple types; use a tuple literal instead";
        var suggestion = arguments.ToString();
        return CreateError(DiagnosticCode.ERR_CannotCreateTuple, location, message, suggestion);
    }

    internal static Diagnostic InvalidMemberDeclarationToken(string text) {
        var message = $"invalid token '{text}' in a member declaration";
        return CreateError(DiagnosticCode.ERR_InvalidMemberDeclarationToken, message);
    }

    internal static Diagnostic DirectiveAfterMembers() {
        var message = $"non-alias directive must precede all other non-directive namespace members";
        return CreateError(DiagnosticCode.ERR_DirectiveAfterMembers, message);
    }

    internal static BelteDiagnostic NoExtendedLiteralConversion(TextLocation location, TypeSymbol type, TypeSymbol type2, string suffix) {
        var message = $"type '{type}' has no definition for literals of type '{type2}' with the suffix '{suffix}'";
        return CreateError(DiagnosticCode.ERR_NoExtendedLiteralConversion, location, message);
    }

    internal static BelteDiagnostic LiteralOperatorMustHaveSingleParameter(TextLocation location) {
        var message = $"literal operators must have exactly 1 parameter";
        return CreateError(DiagnosticCode.ERR_LiteralOperatorMustHaveSingleParameter, location, message);
    }

    internal static BelteDiagnostic BadLiteralOperatorParameterType(TextLocation location) {
        var message = $"literal operator parameter must be a type represented by a literal";
        return CreateError(DiagnosticCode.ERR_BadLiteralOperatorParameterType, location, message);
    }

    internal static BelteDiagnostic VoidInTuple(TextLocation location) {
        var message = $"a tuple may not contain a value of type 'void'";
        return CreateError(DiagnosticCode.ERR_VoidInTuple, location, message);
    }

    internal static BelteDiagnostic InvalidPackedAlignment(TextLocation location) {
        var message = $"struct pack alignment must be 1, 2, 4, 8, 16, 32, 64, or 128";
        return CreateError(DiagnosticCode.ERR_InvalidPackedAlignment, location, message);
    }

    internal static Diagnostic PredefinedTypeNotFound(string name) {
        var message = $"predefined type '{name}' is not defined (are you using '--nostdlib'?)";
        return CreateError(DiagnosticCode.ERR_PredefinedTypeNotFound, message);
    }

    internal static BelteDiagnostic InvalidDeclarationExpression(TextLocation location) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"a declaration is not allowed in this context";
        // return CreateError(DiagnosticCode.ERR_InvalidDeclarationExpression, location, message);
    }

    internal static BelteDiagnostic DeconstructVariableCannotBeRef(TextLocation location) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"a deconstruction variable cannot be declared as a ref local";
        // return CreateError(DiagnosticCode.ERR_DeconstructVariableCannotBeRef, location, message);
    }

    internal static BelteDiagnostic DeconstructWrongCardinality(TextLocation location, int num1, int num2) {
        var message = $"cannot deconstruct a tuple of '{num1}' elements into '{num2}' variables";
        return CreateError(DiagnosticCode.ERR_DeconstructWrongCardinality, location, message);
    }

    internal static BelteDiagnostic DeconstructTooFewElements(TextLocation location) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"deconstruction must contain at least 2 variables";
        // return CreateError(DiagnosticCode.ERR_DeconstructTooFewElements, location, message);
    }

    internal static BelteDiagnostic InvalidReverseParameter(TextLocation location) {
        var message = $"reverse clause cannot take a parameter because the target method returns void";
        return CreateError(DiagnosticCode.ERR_InvalidReverseParameter, location, message);
    }

    internal static BelteDiagnostic RefReverseMustHaveIdentityConversion(TextLocation location, TypeSymbol type) {
        var message = $"the reverse clause parameter must be of type '{type}' because it is being assigned by reference";
        return CreateError(DiagnosticCode.ERR_RefReverseMustHaveIdentityConversion, location, message);
    }

    internal static BelteDiagnostic ReversibleCannotBeRef(TextLocation location, MethodSymbol method) {
        var message = $"a method with a state clause cannot return by reference";
        return CreateError(DiagnosticCode.ERR_ReversibleCannotBeRef, location, message);
    }

    internal static BelteDiagnostic StateClauseWithoutReverseClause(TextLocation location, MethodSymbol method) {
        var message = $"a method with a state clause must have a reverse clause";
        return CreateError(DiagnosticCode.ERR_StateClauseWithoutReverseClause, location, message);
    }

    internal static BelteDiagnostic UseOfUnassignedField(TextLocation location, FieldSymbol field) {
        var message = $"use of unassigned field '{field}'";
        return CreateError(DiagnosticCode.ERR_UseOfUnassignedField, location, message);
    }

    internal static BelteDiagnostic FieldNoDefiniteAssignment(TextLocation location, TypeSymbol type) {
        var message = $"cannot declare a class field without an initializer or definite constructor assignment with type '{type}' because it is non-nullable";
        return CreateError(DiagnosticCode.ERR_FieldNoDefiniteAssignment, location, message);
    }

    internal static BelteDiagnostic FieldNoDefiniteAssignmentStruct(TextLocation location, TypeSymbol type) {
        var message = $"cannot declare a struct field without definite constructor assignment with type '{type}' because it has no default value";
        return CreateError(DiagnosticCode.ERR_FieldNoDefiniteAssignmentStruct, location, message);
    }

    internal static BelteDiagnostic UseOfUnassignedLocal(TextLocation location, Symbol local) {
        var message = $"use of unassigned local '{local}'";
        return CreateError(DiagnosticCode.ERR_UseOfUnassignedLocal, location, message);
    }

    internal static BelteDiagnostic NoInitOnNonNullable(TextLocation location) {
        var message = $"non-nullable globals and const or final locals must have an initializer";
        return CreateError(DiagnosticCode.ERR_NoInitOnNonNullable, location, message);
    }

    internal static BelteDiagnostic NoNewTypeVar(TextLocation location, TemplateParameterSymbol symbol) {
        var message = $"cannot create an instance of the type '{symbol}' because it does not have the constructor constraint";
        return CreateError(DiagnosticCode.ERR_NoInitOnNonNullable, location, message);
    }

    internal static BelteDiagnostic MissingFieldInit(TextLocation location, FieldSymbol symbol) {
        var message = $"not all code paths initialize field '{symbol}'";
        return CreateError(DiagnosticCode.ERR_MissingFieldInit, location, message);
    }

    internal static BelteDiagnostic LowLevelDefaultOutsideLowLevelContext(TextLocation location) {
        var message = $"cannot use a lowlevel default literal outside of a lowlevel context";
        return CreateError(DiagnosticCode.ERR_LowLevelDefaultOutsideLowLevelContext, location, message);
    }

    internal static BelteDiagnostic LowLevelFieldInNonLowLevelType(TextLocation location) {
        var message = $"cannot declare a lowlevel field inside of a non-lowlevel type";
        return CreateError(DiagnosticCode.ERR_LowLevelFieldInNonLowLevelType, location, message);
    }

    internal static BelteDiagnostic NullableReceiver(TextLocation location, BoundExpression left, FieldSymbol right) {
        var message = $"cannot access fields through a nullable receiver; consider using a null assert or conditional access";
        var suggestion1 = $"{left}!.{right.ToDisplayString(SymbolDisplayFormat.ToStringNameFormat)}";
        var suggestion2 = $"{left}?.{right.ToDisplayString(SymbolDisplayFormat.ToStringNameFormat)}";
        return CreateError(DiagnosticCode.ERR_NullableReceiver, location, message, suggestion1, suggestion2);
    }

    internal static BelteDiagnostic NullableReceiverArray(TextLocation location, BoundExpression left, BoundExpression index) {
        var message = $"cannot access arrays through a nullable receiver; consider using a null assert or conditional access";
        var suggestion1 = $"{left}![{index}]";
        var suggestion2 = $"{left}?[{index}]";
        return CreateError(DiagnosticCode.ERR_NullableReceiverArray, location, message, suggestion1, suggestion2);
    }

    internal static BelteDiagnostic NullableReceiverCall(TextLocation location, BoundExpression left, string name) {
        var message = $"cannot call methods through a nullable receiver; consider using a null assert or conditional access";
        var suggestion1 = $"{left}!.{name}";
        var suggestion2 = $"{left}?.{name}";
        return CreateError(DiagnosticCode.ERR_NullableReceiverCall, location, message, suggestion1, suggestion2);
    }

    internal static BelteDiagnostic NullableReceiverIndex(TextLocation location, BoundExpression left, BoundExpression index) {
        var message = $"cannot index a nullable receiver; consider using a null assert or conditional access";
        var suggestion1 = $"{left}![{index}]";
        var suggestion2 = $"{left}?[{index}]";
        return CreateError(DiagnosticCode.ERR_NullableReceiverIndex, location, message, suggestion1, suggestion2);
    }

    internal static BelteDiagnostic ReverseDoesNotTakeState(TextLocation location, TypeSymbol type) {
        var message = $"reverse clause must have a parameter that matches the type of the state clause";
        var suggestion = $"% ({type} state)";
        return CreateError(DiagnosticCode.ERR_ReverseDoesNotTakeState, location, message, suggestion);
    }

    internal static BelteDiagnostic UndefinedToken(TextLocation location, string name) {
        var message = $"undefined token '{name}'";
        return CreateError(DiagnosticCode.ERR_UndefinedToken, location, message);
    }

    internal static BelteDiagnostic TokenAlreadyDeclared(TextLocation location, string name) {
        var message = $"a token with the name '{name}' has already been declared in this scope";
        return CreateError(DiagnosticCode.ERR_TokenAlreadyDeclared, location, message);
    }

    internal static BelteDiagnostic ReversibleExpressionNotReversible(TextLocation location) {
        var message = $"the target expression of a reversible expression must be a call to a reversible method";
        return CreateError(DiagnosticCode.ERR_ReversibleExpressionNotReversible, location, message);
    }

    internal static BelteDiagnostic ReverseDeferExpressionNotReversible(TextLocation location) {
        var message = $"the target expression of a reverse defer statement must be a call to a reversible method";
        return CreateError(DiagnosticCode.ERR_ReverseDeferExpressionNotReversible, location, message);
    }

    internal static BelteDiagnostic InvalidCommit(TextLocation location) {
        var message = $"commit statements can only be used within a with statement";
        return CreateError(DiagnosticCode.ERR_InvalidCommit, location, message);
    }

    internal static BelteDiagnostic MissingDeconstruct(TextLocation location, TypeSymbol type, int cardinality) {
        var message = $"type '{type}' has no implicit conversion to a tuple of cardinality {cardinality}";
        return CreateError(DiagnosticCode.ERR_MissingDeconstruct, location, message);
    }

    internal static BelteDiagnostic DeconstructRequiresExpression(TextLocation location) {
        var message = $"deconstruct assignment requires an expression with a type on the right-hand-side";
        return CreateError(DiagnosticCode.ERR_DeconstructRequiresExpression, location, message);
    }

    internal static BelteDiagnostic AmbiguousDeconstruct(TextLocation location, TypeSymbol type) {
        var message = $"deconstruction of type '{type}' is ambiguous; consider explicitly typing deconstruction variables";
        return CreateError(DiagnosticCode.ERR_AmbiguousDeconstruct, location, message);
    }

    internal static Diagnostic ExpectedVerbatimLiteral(string specifier) {
        var message = $"expected identifier after verbatim specifier: {specifier}";
        return CreateError(DiagnosticCode.ERR_ExpectedVerbatimLiteral, message);
    }

    internal static BelteDiagnostic InvalidBufferCreation(TextLocation location) {
        var message = $"buffer creation must have exactly 1 or 2 arguments";
        return CreateError(DiagnosticCode.ERR_InvalidBufferCreation, location, message);
    }

    internal static BelteDiagnostic InvalidRefKindInBufferCreation(TextLocation location) {
        var message = $"arguments in buffer creation cannot be by-reference";
        return CreateError(DiagnosticCode.ERR_InvalidRefKindInBufferCreation, location, message);
    }

    internal static BelteDiagnostic OmittedArgumentInBufferCreation(TextLocation location) {
        var message = $"arguments in buffer creation cannot be omitted";
        return CreateError(DiagnosticCode.ERR_OmittedArgumentInBufferCreation, location, message);
    }

    internal static BelteDiagnostic InvalidBufferCreationArgument(TextLocation location) {
        var message = $"second argument in buffer creation must be an initializer list";
        return CreateError(DiagnosticCode.ERR_InvalidBufferCreationArgument, location, message);
    }

    internal static BelteDiagnostic CannotCreateEntryType(TextLocation location) {
        var message = $"invalid object creation; cannot construct the type containing the entry point";
        return CreateError(DiagnosticCode.ERR_CannotCreateEntryType, location, message);
    }

    internal static BelteDiagnostic NonNullableReceiver(TextLocation location, BoundExpression left, FieldSymbol right) {
        var message = $"cannot use a conditional field access because the receiver is not nullable; consider using a regular field access";
        var suggestion = $"{left}.{right.ToDisplayString(SymbolDisplayFormat.ToStringNameFormat)}";
        return CreateError(DiagnosticCode.ERR_NonNullableReceiver, location, message, suggestion);
    }

    internal static BelteDiagnostic NonNullableReceiverArray(TextLocation location, BoundExpression left, BoundExpression index) {
        var message = $"cannot use a conditional array access because the receiver is not nullable; consider using a regular array access";
        var suggestion = $"{left}[{index}]";
        return CreateError(DiagnosticCode.ERR_NonNullableReceiverArray, location, message, suggestion);
    }

    internal static BelteDiagnostic NonNullableReceiverCall(TextLocation location, BoundExpression left, string name) {
        var message = $"cannot use a conditional call because the receiver is not nullable; consider using a regular call";
        var suggestion = $"{left}.{name}";
        return CreateError(DiagnosticCode.ERR_NonNullableReceiverCall, location, message, suggestion);
    }

    internal static BelteDiagnostic NonNullableReceiverIndex(TextLocation location, BoundExpression left, BoundExpression index) {
        var message = $"cannot use a conditional indexer because the receiver is not nullable; consider using a regular indexer";
        var suggestion = $"{left}[{index}]";
        return CreateError(DiagnosticCode.ERR_NonNullableReceiverIndex, location, message, suggestion);
    }

    internal static BelteDiagnostic CannotNullCheckNonNull(TextLocation location, string op, TypeSymbol type) {
        var message = $"cannot perform an '{op} null' check on an operand of type '{type}' because it is a non-nullable type";
        return CreateError(DiagnosticCode.ERR_CannotNullCheckNonNull, location, message);
    }

    internal static BelteDiagnostic NullableReceiverProperty(TextLocation location, BoundExpression left, string right) {
        var message = $"cannot access properties through a nullable receiver; consider using a null assert or conditional access";
        var suggestion1 = $"{left}!.{right}";
        var suggestion2 = $"{left}?.{right}";
        return CreateError(DiagnosticCode.ERR_NullableReceiverProperty, location, message, suggestion1, suggestion2);
    }

    internal static BelteDiagnostic NonNullableReceiverProperty(TextLocation location, BoundExpression left, string right) {
        var message = $"cannot use a conditional property access because the receiver is not nullable; consider using a regular property access";
        var suggestion = $"{left}.{right}";
        return CreateError(DiagnosticCode.ERR_NonNullableReceiverProperty, location, message, suggestion);
    }

    internal static BelteDiagnostic SameFullNameAggAgg(AssemblySymbol assembly1, Symbol symbol, AssemblySymbol assembly2) {
        var message = $"the type '{symbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedNameFormat)}' exists in both '{assembly1}' and '{assembly2}'";
        return CreateError(DiagnosticCode.ERR_SameFullNameAggAgg, null, message);
    }

    internal static BelteDiagnostic CycleInInterfaceInheritance(TextLocation location, TypeSymbol type1, TypeSymbol type2) {
        var message = $"inherited interface '{type2.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' causes a cycle in the interface hierarchy of '{type1.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}'";
        return CreateError(DiagnosticCode.ERR_CycleInInterfaceInheritance, location, message);
    }

    internal static BelteDiagnostic DuplicateInterfaceInInterfaceList(TextLocation location, TypeSymbol type) {
        var message = $"'{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' is already listed in the interface list";
        return CreateError(DiagnosticCode.ERR_DuplicateInterfaceInInterfaceList, location, message);
    }

    internal static BelteDiagnostic StaticClassInterfaceImpl(TextLocation location, TypeSymbol type) {
        var message = $"'{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}': static classes cannot implement interfaces";
        return CreateError(DiagnosticCode.ERR_StaticClassInterfaceImpl, location, message);
    }

    internal static BelteDiagnostic NonInterfaceInInterfaceList(TextLocation location, TypeSymbol type) {
        var message = $"type '{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' in interface list is not an interface";
        return CreateError(DiagnosticCode.ERR_NonInterfaceInInterfaceList, location, message);
    }

    internal static BelteDiagnostic AbstractConversionNotInvolvingContainedType(TextLocation location) {
        var message = $"user-defined conversion in an interface must convert to or from a type template parameter on the enclosing type constrained to the enclosing type";
        return CreateError(DiagnosticCode.ERR_AbstractConversionNotInvolvingContainedType, location, message);
    }

    internal static BelteDiagnostic ConversionWithInterface(TextLocation location, MethodSymbol method) {
        var message = $"'{method}': user-defined conversions to or from an interface are not allowed";
        return CreateError(DiagnosticCode.ERR_ConversionWithInterface, location, message);
    }

    internal static BelteDiagnostic ConversionNotInvolvingContainedType(TextLocation location) {
        var message = $"user-defined conversion must convert to or from the enclosing type";
        return CreateError(DiagnosticCode.ERR_ConversionNotInvolvingContainedType, location, message);
    }

    internal static BelteDiagnostic IdentityConversion(TextLocation location) {
        var message = $"user-defined conversion cannot convert a type to itself";
        return CreateError(DiagnosticCode.ERR_IdentityConversion, location, message);
    }

    internal static BelteDiagnostic ConversionWithBase(TextLocation location, MethodSymbol method) {
        var message = $"'{method}': user-defined conversions to or from a base type are not allowed";
        return CreateError(DiagnosticCode.ERR_ConversionWithBase, location, message);
    }

    internal static BelteDiagnostic ConversionWithDerived(TextLocation location, MethodSymbol method) {
        var message = $"'{method}': user-defined conversions to or from a derived type are not allowed";
        return CreateError(DiagnosticCode.ERR_ConversionWithDerived, location, message);
    }

    internal static BelteDiagnostic DuplicateInterfaceWithTupleNamesInBaseList(TextLocation location, TypeSymbol type1, TypeSymbol type2, TypeSymbol type3) {
        var message = $"'{type1.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' is already listed in the interface list on type '{type3.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' with different tuple element names, as '{type2.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}'";
        return CreateError(DiagnosticCode.ERR_DuplicateInterfaceWithTupleNamesInBaseList, location, message);
    }

    internal static BelteDiagnostic DuplicateInterfaceWithDifferencesInBaseList(TextLocation location, TypeSymbol type1, TypeSymbol type2, TypeSymbol type3) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"'{type1.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' is already listed in the interface list on type '{type3.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' as '{type2.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}'";
        // return CreateError(DiagnosticCode.ERR_DuplicateInterfaceWithDifferencesInBaseList, location, message);
    }

    internal static BelteDiagnostic DefaultInterfaceImplementation(TextLocation location) {
        var message = $"interface members cannot define an implementation";
        return CreateError(DiagnosticCode.ERR_DefaultInterfaceImplementation, location, message);
    }

    internal static BelteDiagnostic InterfacesCantContainConstructors(TextLocation location) {
        var message = $"interfaces cannot contain constructors";
        return CreateError(DiagnosticCode.ERR_InterfacesCantContainConstructors, location, message);
    }

    internal static BelteDiagnostic OnlyClassesCanContainFinalizers(TextLocation location) {
        var message = $"only class types can contain finalizers";
        return CreateError(DiagnosticCode.ERR_OnlyClassesCanContainFinalizers, location, message);
    }

    internal static BelteDiagnostic InterfacesCantContainFields(TextLocation location) {
        var message = $"interfaces cannot contain fields";
        return CreateError(DiagnosticCode.ERR_InterfacesCantContainFields, location, message);
    }

    internal static BelteDiagnostic InterfacesCantContainConversionOrEqualityOperators(TextLocation location) {
        var message = $"conversion, equality, or inequality operators declared in interfaces must be abstract";
        return CreateError(DiagnosticCode.ERR_InterfacesCantContainConversionOrEqualityOperators, location, message);
    }

    internal static BelteDiagnostic ExplicitImplementationOfOperatorsMustBeStatic(TextLocation location, MethodSymbol method) {
        var message = $"explicit implementation of a user-defined operator '{method}' must be declared static";
        return CreateError(DiagnosticCode.ERR_ExplicitImplementationOfOperatorsMustBeStatic, location, message);
    }

    internal static BelteDiagnostic ExplicitInterfaceImplementationInNonClassOrStruct(TextLocation location, Symbol member) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"'{member}': explicit interface declaration can only be declared in a class, struct, or interface";
        // return CreateError(DiagnosticCode.ERR_ExplicitInterfaceImplementationInNonClassOrStruct, location, message);
    }

    internal static BelteDiagnostic ExplicitInterfaceImplementationNotInterface(TextLocation location, Symbol member) {
        var message = $"'{member.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' in explicit interface declaration is not an interface";
        return CreateError(DiagnosticCode.ERR_ExplicitInterfaceImplementationNotInterface, location, message);
    }

    internal static BelteDiagnostic ClassDoesntImplementInterface(TextLocation location, Symbol symbol1, Symbol symbol2) {
        var message = $"'{symbol1.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}': containing type does not implement interface '{symbol2.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}'";
        return CreateError(DiagnosticCode.ERR_ClassDoesntImplementInterface, location, message);
    }

    internal static BelteDiagnostic ExplicitInterfaceMemberReturnTypeMismatch(TextLocation location, Symbol member1, TypeSymbol type, Symbol member2) {
        var message = $"'{member1}': return type must be '{type}' to match implemented member '{member2}'";
        return CreateError(DiagnosticCode.ERR_ExplicitInterfaceMemberReturnTypeMismatch, location, message);
    }

    internal static BelteDiagnostic ExplicitInterfaceMemberTypeMismatch(TextLocation location, Symbol member1, TypeSymbol type, Symbol member2) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"'{member1}': type must be '{type}' to match implemented member '{member2}'";
        // return CreateError(DiagnosticCode.ERR_ExplicitInterfaceMemberTypeMismatch, location, message);
    }

    internal static BelteDiagnostic InterfaceMemberNotFound(TextLocation location, Symbol member) {
        var message = $"'{member}' in explicit interface declaration is not found among members of the interface that can be implemented";
        return CreateError(DiagnosticCode.ERR_InterfaceMemberNotFound, location, message);
    }

    internal static BelteDiagnostic ImplBadTupleNames(TextLocation location, Symbol member1, Symbol member2) {
        var message = $"the tuple element names in the signature of method '{member1}' must match the tuple element names of interface method '{member2}' (including on the return type)";
        return CreateError(DiagnosticCode.ERR_ImplBadTupleNames, location, message);
    }

    internal static BelteDiagnostic ExplicitImplCollisionOnRefOut(TextLocation location, Symbol member1, Symbol member2) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"cannot inherit interface '{member1}' with the specified template parameters because it causes method '{member2}' to contain overloads which differ only on ref and out";
        // return CreateError(DiagnosticCode.ERR_ExplicitImplCollisionOnRefOut, location, message);
    }

    internal static BelteDiagnostic DuplicateExplicitImpl(TextLocation location, Symbol member) {
        var message = $"'{member}' is explicitly implemented more than once";
        return CreateError(DiagnosticCode.ERR_DuplicateExplicitImpl, location, message);
    }

    internal static BelteDiagnostic UnimplementedInterfaceMember(TextLocation location, TypeSymbol type, Symbol member) {
        var message = $"'{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' does not implement interface member '{member}'";
        return CreateError(DiagnosticCode.ERR_UnimplementedInterfaceMember, location, message);
    }

    internal static BelteDiagnostic UnifyingInterfaceInstantiations(TextLocation location, TypeSymbol type, TypeSymbol interface1, TypeSymbol interface2) {
        var message = $"'{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' cannot implement both '{interface1.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' and '{interface2.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' because they may unify for some type template parameter substitutions";
        return CreateError(DiagnosticCode.ERR_UnifyingInterfaceInstantiations, location, message);
    }

    internal static BelteDiagnostic MostSpecificImplementationIsNotFound(TextLocation location, Symbol member, Symbol candidate1, Symbol candidate2) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"interface member '{member}' does not have a most specific implementation; neither '{candidate1}', nor '{candidate2}' are most specific";
        // return CreateError(DiagnosticCode.ERR_MostSpecificImplementationIsNotFound, location, message);
    }

    internal static BelteDiagnostic ImplicitImplementationOfInaccessibleInterfaceMember(TextLocation location, TypeSymbol type, Symbol member1, Symbol member2) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"'{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' does not implement interface member '{member1}'; '{member2}' cannot implicitly implement an inaccessible member";
        // return CreateError(DiagnosticCode.ERR_ImplicitImplementationOfInaccessibleInterfaceMember, location, message);
    }

    internal static BelteDiagnostic InterfaceImplementedByUnmanagedCallersOnlyMethod(TextLocation location, Symbol method, Symbol member, TypeSymbol type) {
        var message = $"'Unmanaged' method '{method}' cannot implement interface member '{member}' in type '{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}'";
        return CreateError(DiagnosticCode.ERR_InterfaceImplementedByUnmanagedCallersOnlyMethod, location, message);
    }

    internal static BelteDiagnostic ImplBadConstraints(TextLocation location, string name1, MethodSymbol method1, string name2, MethodSymbol method2, string interfaceName) {
        var message = $"the constraints for type template parameter '{name1}' of method '{method1}' must match the constraints for type template parameter '{name2}' of interface method '{method2}'; consider using an explicit interface implementation instead";
        var suggestion = $"{interfaceName}.%";
        return CreateError(DiagnosticCode.ERR_ImplBadConstraints, location, message, suggestion);
    }

    internal static BelteDiagnostic CloseUnimplementedInterfaceMemberStatic(TextLocation location, TypeSymbol type, Symbol member1, Symbol member2) {
        var message = $"'{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' does not implement instance interface member '{member1}'; '{member2}' cannot implement the interface member because it is static";
        return CreateError(DiagnosticCode.ERR_CloseUnimplementedInterfaceMemberStatic, location, message);
    }

    internal static BelteDiagnostic CloseUnimplementedInterfaceMemberNotStatic(TextLocation location, TypeSymbol type, Symbol member1, Symbol member2) {
        var message = $"'{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' does not implement static interface member '{member1}'; '{member2}' cannot implement the interface member because it is not static";
        return CreateError(DiagnosticCode.ERR_CloseUnimplementedInterfaceMemberNotStatic, location, message);
    }

    internal static BelteDiagnostic CloseUnimplementedInterfaceMemberNotPublic(TextLocation location, TypeSymbol type, Symbol member1, Symbol member2) {
        var message = $"'{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' does not implement interface member '{member1}'; '{member2}' cannot implement the interface member because it is not public";
        return CreateError(DiagnosticCode.ERR_CloseUnimplementedInterfaceMemberNotPublic, location, message);
    }

    internal static BelteDiagnostic CloseUnimplementedInterfaceMemberWrongRefReturn(TextLocation location, TypeSymbol type, Symbol member1, Symbol member2) {
        var message = $"'{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' does not implement interface member '{member1}'; '{member2}' cannot implement '{member1}' because it does not have matching return by reference";
        return CreateError(DiagnosticCode.ERR_CloseUnimplementedInterfaceMemberWrongRefReturn, location, message);
    }

    internal static BelteDiagnostic CloseUnimplementedInterfaceMemberOperatorMismatch(TextLocation location, TypeSymbol type, Symbol member1, Symbol member2) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"'{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' does not implement interface member '{member1}'; '{member2}' cannot implement '{member1}' because one of them is not an operator";
        // return CreateError(DiagnosticCode.ERR_CloseUnimplementedInterfaceMemberOperatorMismatch, location, message);
    }

    internal static BelteDiagnostic CloseUnimplementedInterfaceMemberWrongReturnType(TextLocation location, TypeSymbol type, Symbol member1, Symbol member2, TypeSymbol returnType) {
        var message = $"'{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' does not implement interface member '{member1}'; '{member2}' cannot implement '{member1}' because it does not have the matching return type of '{returnType}'";
        return CreateError(DiagnosticCode.ERR_CloseUnimplementedInterfaceMemberWrongReturnType, location, message);
    }

    internal static BelteDiagnostic AbstractAttributeClass(TextLocation location, Symbol symbol) {
        var message = $"cannot apply attribute class '{symbol.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' because it is abstract";
        return CreateError(DiagnosticCode.ERR_AbstractAttributeClass, location, message);
    }

    internal static BelteDiagnostic NotAnAttributeClass(TextLocation location, Symbol symbol) {
        var message = $"'{symbol.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' is not an attribute class";
        return CreateError(DiagnosticCode.ERR_NotAnAttributeClass, location, message);
    }

    internal static Diagnostic InvalidMultilineString() {
        var message = $"all lines must start with the same whitespace as the closing line of the multiline string; place the closing quotations on a non-isolated line if this is intentional";
        return CreateError(DiagnosticCode.ERR_InvalidMultilineString, message);
    }

    internal static BelteDiagnostic InsufficientStack(TextLocation location) {
        var message = $"expression is too long or complex to compile";
        return CreateError(DiagnosticCode.ERR_InsufficientStack, location, message);
    }

    internal static Diagnostic InsufficientStack() {
        var message = $"expression is too long or complex to compile";
        return CreateError(DiagnosticCode.ERR_InsufficientStack, message);
    }

    internal static BelteDiagnostic NonPrimitiveTemplate(TextLocation location) {
        var message = $"template parameter underlying type must be 'type' or a primitive";
        return CreateError(DiagnosticCode.ERR_NonPrimitiveTemplate, location, message);
    }

    internal static BelteDiagnostic BadAbstractStaticMemberAccess(TextLocation location) {
        throw ExceptionUtilities.Unreachable();
        // var message = $"a static virtual or abstract interface member can be accessed only on a type template parameter";
        // return CreateError(DiagnosticCode.ERR_BadAbstractStaticMemberAccess, location, message);
    }

    internal static BelteDiagnostic IgnoringRequiredReturnValue(TextLocation location, MethodSymbol method) {
        var message = $"ignoring return value of method '{method}' with 'MustUseReturnValue' attribute";
        return CreateError(DiagnosticCode.ERR_IgnoringRequiredReturnValue, location, message);
    }

    internal static BelteDiagnostic MustUseReturnValueAttributeOnVoid(TextLocation location) {
        var message = $"'MustUseReturnValue' can only be applied to methods returning a value";
        return CreateError(DiagnosticCode.ERR_MustUseReturnValueAttributeOnVoid, location, message);
    }

    internal static Diagnostic GetOrSetExpected() {
        var message = $"a get or set accessor expected";
        return CreateError(DiagnosticCode.ERR_GetOrSetExpected, message);
    }

    internal static BelteDiagnostic PointerTypeInPatternMatch(TextLocation location) {
        var message = $"patterns are not permitted for pointer types";
        return CreateError(DiagnosticCode.ERR_PointerTypeInPatternMatch, location, message);
    }

    internal static BelteDiagnostic TemplateRecursionWithCause(TextLocation location, Symbol template, Symbol original, string kind, Symbol cause) {
        var message = $"'{original.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' -> '{template.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}': template instantiation depth exceeds maximum; recurse caused by {kind} '{cause}'";
        return CreateError(DiagnosticCode.ERR_TemplateRecursionWithCause, location, message);
    }

    internal static BelteDiagnostic OperatorMustReturnVoid(TextLocation location) {
        var message = $"the return type for assignment operators must be void";
        return CreateError(DiagnosticCode.ERR_OperatorMustReturnVoid, location, message);
    }

    internal static BelteDiagnostic OperatorCantHaveTemplates(TextLocation location, MethodSymbol symbol) {
        var message = $"user-defined operator '{symbol}' cannot have template parameters";
        return CreateError(DiagnosticCode.ERR_OperatorCantHaveTemplates, location, message);
    }

    internal static BelteDiagnostic InvalidTypeOf(TextLocation location) {
        var message = $"the typeof operator cannot be used on a nullable reference type";
        return CreateError(DiagnosticCode.ERR_InvalidTypeOf, location, message);
    }

    internal static BelteDiagnostic ReverseMethodInEnum(TextLocation location) {
        var message = $"enum methods cannot have a reverse clause";
        return CreateError(DiagnosticCode.ERR_ReverseMethodInEnum, location, message);
    }

    internal static BelteDiagnostic AttributeUsageOnNonAttributeClass(TextLocation location, string name) {
        var message = $"attribute '{name}' is only valid on classes derived from Attribute";
        return CreateError(DiagnosticCode.ERR_AttributeUsageOnNonAttributeClass, location, message);
    }

    internal static BelteDiagnostic DuplicateAttribute(TextLocation location, string name) {
        var message = $"duplicate '{name}' attribute";
        return CreateError(DiagnosticCode.ERR_DuplicateAttribute, location, message);
    }

    internal static BelteDiagnostic AttributeOnBadSymbolType(TextLocation location, string name, object kind) {
        var message = $"attribute '{name}' is not valid on this declaration type; it is only valid on '{kind}' declarations";
        return CreateError(DiagnosticCode.ERR_AttributeOnBadSymbolType, location, message);
    }

    internal static Diagnostic ModuleEmitFailure(string name) {
        var message = $"failed to emit module '{name}'";
        return CreateError(DiagnosticCode.ERR_ModuleEmitFailure, message);
    }

    internal static BelteDiagnostic InvalidAttributeParamType(TextLocation location, string name, TypeSymbol type) {
        var message = $"attribute constructor parameter '{name}' has type '{type}', which is not a valid attribute parameter type";
        return CreateError(DiagnosticCode.ERR_InvalidAttributeParamType, location, message);
    }

    internal static BelteDiagnostic UnmanagedCannotBeCalledDirectly(TextLocation location, Symbol symbol) {
        var message = $"'{symbol}' is attributed with 'Unmanaged' and cannot be called directly; obtain an unmanaged function pointer to this method";
        return CreateError(DiagnosticCode.ERR_UnmanagedCannotBeCalledDirectly, location, message);
    }

    internal static BelteDiagnostic DuplicateBehaviorSpecifier(TextLocation location, SyntaxToken token) {
        var message = $"behavior specifier '{token.text}' has already been applied to this item";
        return CreateError(DiagnosticCode.ERR_DuplicateBehaviorSpecifier, location, message);
    }

    internal static BelteDiagnostic MemoizeRequiresPureSpecifier(TextLocation location) {
        var message = $"behavior specifier 'memoize' can only be used with the behavior specifier 'pure'";
        return CreateError(DiagnosticCode.ERR_MemoizeRequiresPureSpecifier, location, message);
    }

    internal static BelteDiagnostic InvalidBehaviorSpecifier(TextLocation location, SyntaxToken token) {
        var message = $"behavior specifier '{token.text}' is not valid for this item";
        return CreateError(DiagnosticCode.ERR_InvalidBehaviorSpecifier, location, message);
    }

    internal static BelteDiagnostic CannotAllocateInNoAllocContext(TextLocation location) {
        var message = $"cannot allocate a new object in a 'noalloc' context";
        return CreateError(DiagnosticCode.ERR_CannotAllocateInNoAllocContext, location, message);
    }

    internal static BelteDiagnostic InvalidCallInSpecifierContext(TextLocation location, MethodSymbol method, string context) {
        var message = $"cannot call method '{method}' in the current context because it is not marked '{context}'";
        return CreateError(DiagnosticCode.ERR_InvalidCallInSpecifierContext, location, message);
    }

    internal static BelteDiagnostic ImpureWriteInPureContext(TextLocation location) {
        var message = $"cannot write to a member of a reference type in a method marked as 'pure'";
        return CreateError(DiagnosticCode.ERR_ImpureWriteInPureContext, location, message);
    }

    internal static BelteDiagnostic ImpureReadInPureContext(TextLocation location) {
        var message = $"cannot read from a mutable member of a reference type in a method marked as 'pure'";
        return CreateError(DiagnosticCode.ERR_ImpureReadInPureContext, location, message);
    }

    internal static BelteDiagnostic ThrowInNoThrowContext(TextLocation location) {
        var message = $"cannot throw an uncaught exception in a 'nothrow' context";
        return CreateError(DiagnosticCode.ERR_ThrowInNoThrowContext, location, message);
    }

    internal static BelteDiagnostic PureMethodCannotHaveReverse(TextLocation location) {
        var message = $"method marked as 'pure' cannot have a reverse clause";
        return CreateError(DiagnosticCode.ERR_PureMethodCannotHaveReverse, location, message);
    }

    internal static BelteDiagnostic CantChangeSpecifierOnOverride(TextLocation location, Symbol symbol, Symbol hiddenMember, string specifier) {
        var message = $"'{symbol}': member must be marked '{specifier}' when overriding inherited member '{hiddenMember}' because it is marked '{specifier}'";
        return CreateError(DiagnosticCode.ERR_CantChangeSpecifierOnOverride, location, message);
    }

    internal static BelteDiagnostic ThisDownCastInConstructor(TextLocation location, TypeSymbol type) {
        var message = $"cannot downcast 'this' to derived type '{type}' in a constructor";
        return CreateError(DiagnosticCode.ERR_ThisDownCastInConstructor, location, message);
    }

    internal static BelteDiagnostic PotentialThrowInNoThrowContext(TextLocation location) {
        var message = $"expression potentially throws; cannot throw an uncaught exception in a 'nothrow' context";
        return CreateError(DiagnosticCode.ERR_PotentialThrowInNoThrowContext, location, message);
    }

    internal static BelteDiagnostic CompileTimeTemplateMustBeType(TextLocation location) {
        var message = $"compile-time template parameter must have an underlying type of 'type!'";
        return CreateError(DiagnosticCode.ERR_CompileTimeTemplateMustBeType, location, message);
    }

    internal static BelteDiagnostic CannotTemplateSpecializeType(TextLocation location, TypeSymbol type) {
        var message = $"cannot use template specialization on type '{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' because it has no template metadata to instantiate from";
        return CreateError(DiagnosticCode.ERR_CannotTemplateSpecializeType, location, message);
    }

    internal static BelteDiagnostic BufferNoDefaultValue(TextLocation location, TypeSymbol type) {
        var message = $"cannot use a Buffer with element type '{type}' outside of a lowlevel context because it has no default value";
        return CreateError(DiagnosticCode.ERR_BufferNoDefaultValue, location, message);
    }

    internal static BelteDiagnostic ConditionalOnInterfaceMethod(TextLocation location) {
        var message = $"the 'Conditional' attribute is not valid on interface members";
        return CreateError(DiagnosticCode.ERR_ConditionalOnInterfaceMethod, location, message);
    }

    internal static BelteDiagnostic ConditionalOnOverride(TextLocation location, MethodSymbol method) {
        var message = $"the 'Conditional' attribute is not valid on '{method}' because it is an override method";
        return CreateError(DiagnosticCode.ERR_ConditionalOnOverride, location, message);
    }

    internal static BelteDiagnostic ConditionalOnSpecialMethod(TextLocation location, MethodSymbol method) {
        var message = $"the 'Conditional' attribute is not valid on '{method}' because it is a constructor, finalizer, operator, or explicit interface implementation";
        return CreateError(DiagnosticCode.ERR_ConditionalOnSpecialMethod, location, message);
    }

    internal static BelteDiagnostic ConditionalMustReturnVoid(TextLocation location, MethodSymbol method) {
        var message = $"the 'Conditional' attribute is not valid on '{method}' because its return type is not void";
        return CreateError(DiagnosticCode.ERR_ConditionalMustReturnVoid, location, message);
    }

    internal static BelteDiagnostic ConditionalWithOutParam(TextLocation location, MethodSymbol method) {
        var message = $"the 'Conditional' attribute is not valid on '{method}' because it has an out parameter";
        return CreateError(DiagnosticCode.ERR_ConditionalWithOutParam, location, message);
    }

    internal static BelteDiagnostic ConditionalOnLocalFunction(TextLocation location, MethodSymbol method) {
        var message = $"local function '{method}' must be 'static' in order to use the 'Conditional' attribute";
        return CreateError(DiagnosticCode.ERR_ConditionalOnLocalFunction, location, message);
    }

    internal static BelteDiagnostic ConditionalOnNonAttributeClass(TextLocation location, string name) {
        var message = $"attribute '{name}' is only valid on methods or attribute classes";
        return CreateError(DiagnosticCode.ERR_ConditionalOnNonAttributeClass, location, message);
    }

    internal static BelteDiagnostic MemoizeRequiresStatic(TextLocation location) {
        var message = $"methods marked with 'memoize' must be static";
        return CreateError(DiagnosticCode.ERR_MemoizeRequiresStatic, location, message);
    }

    internal static BelteDiagnostic MemoizeDisallowsPointers(TextLocation location) {
        var message = $"methods marked with 'memoize' cannot have pointer types in their signature";
        return CreateError(DiagnosticCode.ERR_MemoizeDisallowsPointers, location, message);
    }

    internal static BelteDiagnostic MemoizeDisallowsRef(TextLocation location) {
        var message = $"methods marked with 'memoize' cannot have ref parameters or return by-reference";
        return CreateError(DiagnosticCode.ERR_MemoizeDisallowsRef, location, message);
    }

    internal static BelteDiagnostic InlineILInPureContext(TextLocation location) {
        var message = $"cannot use inline IL inside of a 'pure' context";
        return CreateError(DiagnosticCode.ERR_InlineILInPureContext, location, message);
    }

    internal static BelteDiagnostic NoTypeDef(TypeSymbol type, AssemblySymbol assembly) {
        var message = $"the type '{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' is defined in an assembly that is not referenced; you must add a reference to assembly '{assembly}'";
        return CreateError(DiagnosticCode.ERR_NoTypeDef, null, message);
    }

    internal static BelteDiagnostic NoTypeDefFromModule(TypeSymbol type, string name) {
        var message = $"the type '{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' is defined in a module that has not been added; you must add the module '{name}'";
        return CreateError(DiagnosticCode.ERR_NoTypeDefFromModule, null, message);
    }

    internal static BelteDiagnostic PropertyWithNoAccessors(TextLocation location, PropertySymbol property) {
        var message = $"'{property}': property must have at least one accessor";
        return CreateError(DiagnosticCode.ERR_PropertyWithNoAccessors, location, message);
    }

    internal static BelteDiagnostic AutoPropertyCannotBeRefReturning(TextLocation location) {
        var message = $"auto-implemented properties cannot return by reference";
        return CreateError(DiagnosticCode.ERR_AutoPropertyCannotBeRefReturning, location, message);
    }

    internal static BelteDiagnostic RefPropertyMustHaveGetAccessor(TextLocation location) {
        var message = $"properties which return by reference must have a get accessor";
        return CreateError(DiagnosticCode.ERR_RefPropertyMustHaveGetAccessor, location, message);
    }

    internal static BelteDiagnostic RefPropertyCannotHaveSetAccessor(TextLocation location) {
        var message = $"properties which return by reference cannot have set accessors";
        return CreateError(DiagnosticCode.ERR_RefPropertyCannotHaveSetAccessor, location, message);
    }

    internal static BelteDiagnostic RefProperty(TextLocation location) {
        var message = $"a non ref-returning property may not be used as an out or ref value";
        return CreateError(DiagnosticCode.ERR_RefProperty, location, message);
    }

    internal static BelteDiagnostic AssignmentConstProperty(TextLocation location, PropertySymbol property) {
        var message = $"property '{property}' cannot be assigned to";
        return CreateError(DiagnosticCode.ERR_AssignmentConstProperty, location, message);
    }

    internal static BelteDiagnostic InaccessibleSetter(TextLocation location, PropertySymbol property) {
        var message = $"the property '{property}' cannot be used in this context because the set accessor is inaccessible";
        return CreateError(DiagnosticCode.ERR_InaccessibleSetter, location, message);
    }

    internal static BelteDiagnostic PropertyLacksGet(TextLocation location, PropertySymbol property) {
        var message = $"the property '{property}' cannot be used in this context because it lacks the get accessor";
        return CreateError(DiagnosticCode.ERR_PropertyLacksGet, location, message);
    }

    internal static BelteDiagnostic InaccessibleGetter(TextLocation location, PropertySymbol property) {
        var message = $"the property '{property}' cannot be used in this context because the get accessor is inaccessible";
        return CreateError(DiagnosticCode.ERR_InaccessibleGetter, location, message);
    }

    internal static BelteDiagnostic OrRequiresResultType(TextLocation location) {
        var message = $"'or' expressions require an operand of type 'Result<type! T, type! E>!'";
        return CreateError(DiagnosticCode.ERR_OrRequiresResultType, location, message);
    }

    internal static BelteDiagnostic OrRequiresResultTypeInContainingMember(TextLocation location, TypeSymbol type, TypeSymbol type2) {
        var message = $"'or return' expression requires the containing member to have a return type of '{type}' or a Result type with the same second template argument '{type2}'";
        return CreateError(DiagnosticCode.ERR_OrRequiresResultTypeInContainingMember, location, message);
    }

    internal static BelteDiagnostic CannotUnrollNonRange(TextLocation location) {
        var message = $"only range for loops can use the 'unroll' specifier";
        return CreateError(DiagnosticCode.ERR_CannotUnrollNonRange, location, message);
    }

    internal static BelteDiagnostic UnrollRequiresCompileTimeRange(TextLocation location) {
        var message = $"range must be compile-time to use the 'unroll' specifier";
        return CreateError(DiagnosticCode.ERR_UnrollRequiresCompileTimeRange, location, message);
    }

    internal static BelteDiagnostic RangeCannotUseIndexLocal(TextLocation location) {
        var message = $"range for loops cannot use an index local";
        return CreateError(DiagnosticCode.ERR_RangeCannotUseIndexLocal, location, message);
    }

    internal static BelteDiagnostic UseOfUnassignedOutParameter(TextLocation location, string name) {
        var message = $"use of unassigned out parameter '{name}'";
        return CreateError(DiagnosticCode.ERR_UseOfUnassignedOutParameter, location, message);
    }

    internal static BelteDiagnostic PropertyNoDefiniteAssignment(TextLocation location, TypeSymbol type) {
        var message = $"cannot declare a class property without an initializer or definite constructor assignment with type '{type}' because it is non-nullable";
        return CreateError(DiagnosticCode.ERR_PropertyNoDefiniteAssignment, location, message);
    }

    internal static BelteDiagnostic PropertyNoDefiniteAssignmentStruct(TextLocation location, TypeSymbol type) {
        var message = $"cannot declare a struct property without definite constructor assignment with type '{type}' because it has no default value";
        return CreateError(DiagnosticCode.ERR_PropertyNoDefiniteAssignmentStruct, location, message);
    }

    internal static BelteDiagnostic DefaultValueCannotReferenceLaterParameter(TextLocation location, string name1, string name2) {
        var message = $"default parameter value for '{name1}' cannot reference later parameter '{name2}'";
        return CreateError(DiagnosticCode.ERR_DefaultValueCannotReferenceLaterParameter, location, message);
    }

    internal static BelteDiagnostic DefaultValueCannotReferenceParameter(TextLocation location, string name) {
        var message = $"default parameter value for '{name}' cannot reference itself";
        return CreateError(DiagnosticCode.ERR_DefaultValueCannotReferenceParameter, location, message);
    }

    internal static BelteDiagnostic PropertyCantHaveVoidType(TextLocation location, PropertySymbol property) {
        var message = $"'{property}': property cannot have void type";
        return CreateError(DiagnosticCode.ERR_PropertyCantHaveVoidType, location, message);
    }

    internal static BelteDiagnostic DefaultValueCannotReferenceLocals(TextLocation location, string name, Symbol symbol) {
        var message = $"default parameter value for '{name}' cannot reference local function '{symbol}'";
        return CreateError(DiagnosticCode.ERR_DefaultValueCannotReferenceLocals, location, message);
    }

    internal static BelteDiagnostic CompileTimeExpressionThrew(TextLocation location, object inner) {
        var message = $"expression threw an uncaught exception when evaluating at compile time";
        return CreateErrorWithInner(DiagnosticCode.ERR_CompileTimeExpressionThrew, location, message, inner);
    }

    internal static BelteDiagnostic InvalidCompileTimeExpressionState(TextLocation location, Symbol symbol) {
        var message = $"'{symbol}': cannot reference runtime state in a compile-time expression";
        return CreateError(DiagnosticCode.ERR_InvalidCompileTimeExpressionState, location, message);
    }

    internal static BelteDiagnostic InvalidCompileTimeExpressionWithReason(TextLocation location, object inner) {
        var message = $"expression is not computable at compile time; reason:";
        return CreateErrorWithInner(DiagnosticCode.ERR_InvalidCompileTimeExpressionWithReason, location, message, inner);
    }

    internal static BelteDiagnostic InvalidCompileTimeExpressionStack(TextLocation location) {
        var message = $"evaluation of compile-time expression caused stack overflow";
        return CreateError(DiagnosticCode.ERR_InvalidCompileTimeExpressionStack, location, message);
    }

    internal static BelteDiagnostic InitializerListTargetTypeNotConstructible(TextLocation location, TypeSymbol type) {
        var message = $"cannot initialize type '{type}' with an initializer list because the type does not define a conversion from 'T[]' or 'Buffer<T>'";
        return CreateError(DiagnosticCode.ERR_InitializerListTargetTypeNotConstructible, location, message);
    }

    internal static BelteDiagnostic InvalidEntryTypeAttribute(TextLocation location, TypeSymbol type) {
        var message = $"'{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' cannot use the 'EntryType' attribute because it contains no methods with an entry point signature";
        return CreateError(DiagnosticCode.ERR_InvalidEntryTypeAttribute, location, message);
    }

    internal static BelteDiagnostic NullBindingOnConstant(TextLocation location) {
        var message = $"null-binding target must be marked as constant if the source expression is constant";
        var suggestion = "const %";
        return CreateError(DiagnosticCode.ERR_NullBindingOnConstant, location, message, suggestion);
    }

    internal static BelteDiagnostic FinalAndVariable(TextLocation location) {
        var message = "cannot mark a data container as both final and variable";
        return CreateError(DiagnosticCode.ERR_FinalAndVariable, location, message);
    }

    internal static BelteDiagnostic ConstExprAndVariable(TextLocation location) {
        var message = "cannot mark a data container as both constant expression and variable";
        return CreateError(DiagnosticCode.ERR_ConstExprAndVariable, location, message);
    }

    internal static BelteDiagnostic PointerCannotBeConst(TextLocation location, Symbol symbol) {
        var message = $"symbol '{symbol}' cannot be marked as constant because it has a pointer type";
        return CreateError(DiagnosticCode.ERR_PointerCannotBeConst, location, message);
    }

    internal static BelteDiagnostic PointerCannotBeConstParameter(TextLocation location, string name) {
        var message = $"parameter '{name}' cannot be marked as constant because it has a pointer type";
        return CreateError(DiagnosticCode.ERR_PointerCannotBeConstParameter, location, message);
    }

    internal static BelteDiagnostic ArgumentWrongConstExpr(TextLocation location, int arg) {
        var message = $"argument {arg}: parameter requires a compile-time constant argument";
        return CreateError(DiagnosticCode.ERR_ArgumentWrongConstExpr, location, message);
    }

    internal static BelteDiagnostic ConstraintFailedToEvaluateWithInner(TextLocation location, Symbol owner, string constraint, object inner) {
        var message = $"template constraint on '{owner.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' fails to evaluate ('{constraint}') and could not be proven by the substituted constraints";
        return CreateErrorWithInner(DiagnosticCode.ERR_ConstraintFailedToEvaluateWithInner, location, message, inner);
    }

    internal static BelteDiagnostic ConstraintFailedToEvaluateWithInner_Inner(TextLocation location, Symbol owner, string constraint) {
        return new BelteDiagnostic(
            new DiagnosticInfo(DiagnosticSeverity.All),
            location,
            $"consider adding the following constraint to '{owner.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}':",
            [constraint]
        );
    }

    internal static BelteDiagnostic NonTemplateTypeCannotHaveConstraints(TextLocation location) {
        var message = $"non-template types cannot have constraints";
        return CreateError(DiagnosticCode.ERR_NonTemplateTypeCannotHaveConstraints, location, message);
    }

    internal static BelteDiagnostic CompileTimeExpressionInConstraint(TextLocation location) {
        var message = $"cannot use a compile time expression in a constraint clause";
        return CreateError(DiagnosticCode.ERR_CompileTimeExpressionInConstraint, location, message);
    }

    internal static BelteDiagnostic IdentityPattern(TextLocation location) {
        var message = $"pattern type is identical to the expression type; pattern always succeeds";
        return CreateError(DiagnosticCode.ERR_IdentityPattern, location, message);
    }

    internal static Diagnostic UnableToOpenFile(string fileName) {
        var message = $"failed to open file '{fileName}'; most likely due to the file being used by another process";
        return CreateError(DiagnosticCode.ERR_UnableToOpenFile, message);
    }

    internal static Diagnostic IntegralOverflow(string text) {
        var message = $"integral constant '{text}' is too large";
        return CreateError(DiagnosticCode.ERR_IntegralOverflow, message);
    }

    internal static Diagnostic FloatOverflow(string text) {
        var message = $"floating-point constant '{text}' is too large";
        return CreateError(DiagnosticCode.ERR_FloatOverflow, message);
    }

    internal static BelteDiagnostic FieldInitRefNonStatic(TextLocation location, Symbol symbol) {
        var message = $"a field initializer cannot reference non-static member '{symbol}'";
        return CreateError(DiagnosticCode.ERR_FieldInitRefNonStatic, location, message);
    }

    internal static Diagnostic PreprocessorDirectiveExpected() {
        var message = $"preprocessor directive expected";
        return CreateError(DiagnosticCode.ERR_PreprocessorDirectiveExpected, message);
    }

    internal static Diagnostic EndOfPreprocessorLineExpected() {
        var message = $"single-line comment or end-of-line expected";
        return CreateError(DiagnosticCode.ERR_EndOfPreprocessorLineExpected, message);
    }

    internal static BelteDiagnostic CannotUseOuterByRef(TextLocation location, string name) {
        var message = $"cannot use captured data container '{name}' by-reference inside of a local function";
        return CreateError(DiagnosticCode.ERR_CannotUseOuterByRef, location, message);
    }

    internal static BelteDiagnostic CannotEmitCompileTimeType(TextLocation location, TypeSymbol type) {
        var message = $"cannot emit type '{type.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}'; it is a compile-time type only";
        return CreateError(DiagnosticCode.ERR_CannotEmitCompileTimeType, location, message);
    }

    internal static BelteDiagnostic InsertMustHaveCodeConstant(TextLocation location) {
        var message = $"insert statement requires a compile-time constant of type 'Code'";
        return CreateError(DiagnosticCode.ERR_InsertMustHaveCodeConstant, location, message);
    }

    internal static BelteDiagnostic SecondaryLocation(TextLocation location) {
        var message = $"diagnostic raised by inserted code";
        return new BelteDiagnostic(new DiagnosticInfo(DiagnosticSeverity.All), location, message);
    }

    internal static BelteDiagnostic CannotInsertNonExpandParameter(TextLocation location, string name, Symbol symbol) {
        var message = $"cannot insert code from parameter '{name}' because '{symbol}' is not marked 'expand'";
        return CreateError(DiagnosticCode.ERR_CannotInsertNonExpandParameter, location, message);
    }

    internal static BelteDiagnostic ExpandRequiresStatic(TextLocation location) {
        var message = $"methods marked with 'expand' must be static";
        return CreateError(DiagnosticCode.ERR_ExpandRequiresStatic, location, message);
    }

    internal static BelteDiagnostic NotAllPathsReturnExpand(TextLocation location) {
        var message = "not all code paths for expansion method return a value";
        return CreateError(DiagnosticCode.ERR_NotAllPathsReturnExpand, location, message);
    }

    internal static BelteDiagnostic CodeStringMustBeStatement(TextLocation location) {
        var message = "code string must represent a single statement";
        return CreateError(DiagnosticCode.ERR_CodeStringMustBeStatement, location, message);
    }

    internal static BelteDiagnostic ExecExpressionMustBeCall(TextLocation location) {
        var message = "exec expression must be an ordinary static non-template method call with compile-time constant arguments";
        return CreateError(DiagnosticCode.ERR_ExecExpressionMustBeCall, location, message);
    }

    internal static BelteDiagnostic InvalidExecType(TextLocation location) {
        var message = "exec expression must result in a primitive type";
        return CreateError(DiagnosticCode.ERR_InvalidExecType, location, message);
    }

    internal static BelteDiagnostic TypeStringMustBeTypeDecl(TextLocation location) {
        var message = "type string must represent a single type declaration";
        return CreateError(DiagnosticCode.ERR_TypeStringMustBeTypeDecl, location, message);
    }

    internal static BelteDiagnostic ExecExpressionFailed(TextLocation location, Symbol symbol) {
        var message = $"exec expression failed to execute due to errors in method '{symbol}'";
        return CreateError(DiagnosticCode.ERR_ExecExpressionFailed, location, message);
    }

    internal static BelteDiagnostic CycleInExec(TextLocation location, Symbol symbol) {
        var message = $"cycle in exec expression; exec expression depends on '{symbol.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' which it is contained in";
        return CreateError(DiagnosticCode.ERR_CycleInExec, location, message);
    }

    internal static BelteDiagnostic LateIdentifierMustBeInExpand(TextLocation location) {
        var message = $"late-bound identifier names can only appear within methods marked 'expand'";
        return CreateError(DiagnosticCode.ERR_LateIdentifierMustBeInExpand, location, message);
    }

    internal static BelteDiagnostic LateIdentifierNoTargetType(TextLocation location) {
        var message = $"there is no target type for the late-bound identifier name";
        return CreateError(DiagnosticCode.ERR_LateIdentifierNoTargetType, location, message);
    }

    internal static BelteDiagnostic LateIdentifierMustBeLocalOrParameter(TextLocation location, string name, string kind) {
        var message = $"late-bound identifier name must refer to a parameter or local; '{name}' is a {kind}";
        return CreateError(DiagnosticCode.ERR_LateIdentifierMustBeLocalOrParameter, location, message);
    }

    internal static BelteDiagnostic LateIdentifierMustBeMatchType(TextLocation location, TypeSymbol target, TypeSymbol given) {
        var message = $"late-bound identifier name must refer to a parameter or local with the target type '{target}'; late-bound identifier name refers to a symbol with type '{given}'";
        return CreateError(DiagnosticCode.ERR_LateIdentifierMustBeMatchType, location, message);
    }

    internal static BelteDiagnostic LateIdentifierMustBeNonRefAndVariable(TextLocation location) {
        var message = $"late-bound identifier name must refer to a by-value variable";
        return CreateError(DiagnosticCode.ERR_LateIdentifierMustBeNonRefAndVariable, location, message);
    }

    internal static BelteDiagnostic DiagnosticExpressionRequiresTarget(TextLocation location) {
        var message = $"non-isolated diagnostic expression must be followed by an expression";
        return CreateError(DiagnosticCode.ERR_DiagnosticExpressionRequiresTarget, location, message);
    }

    internal static BelteDiagnostic AliasMethodMustBeStatic(TextLocation location, MethodSymbol method) {
        var message = $"cannot alias method '{method}' because it is not static";
        return CreateError(DiagnosticCode.ERR_AliasMethodMustBeStatic, location, message);
    }

    internal static BelteDiagnostic TemplateNotAllowedAlias(TextLocation location, Symbol symbol) {
        var message = $"the alias '{symbol}' cannot be used with template arguments because it targets an already constructed method group";
        return CreateError(DiagnosticCode.ERR_TemplateNotAllowedAlias, location, message);
    }

    internal static BelteDiagnostic BadExceptionType(TextLocation location) {
        var message = $"the type caught must be derived from 'System.Exception'";
        return CreateError(DiagnosticCode.ERR_BadExceptionType, location, message);
    }

    internal static BelteDiagnostic ForwardOutsideNamespace(TextLocation location) {
        var message = $"forward directives must be within a namespace declaration";
        return CreateError(DiagnosticCode.ERR_ForwardOutsideNamespace, location, message);
    }

    internal static BelteDiagnostic NoAliasHereForward(TextLocation location) {
        var message = $"a 'forward static' directive cannot be used to declare an alias";
        return CreateError(DiagnosticCode.ERR_NoAliasHereForward, location, message);
    }

    internal static BelteDiagnostic DuplicateForward(TextLocation location, Symbol symbol) {
        var message = $"the forward directive for '{symbol}' appeared previously in this namespace";
        return CreateError(DiagnosticCode.ERR_DuplicateForward, location, message);
    }

    internal static BelteDiagnostic BadForwardNamespace(TextLocation location, Symbol symbol) {
        var message = $"a 'forward' directive can only be applied to namespaces; '{symbol.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}' is a type not a namespace; consider a 'forward static' directive instead";
        return CreateError(DiagnosticCode.ERR_BadForwardNamespace, location, message);
    }

    internal static BelteDiagnostic BadForwardStaticType(TextLocation location, string kind) {
        var message = $"'{kind}' type is not valid for 'forward static'; only a class can be used";
        return CreateError(DiagnosticCode.ERR_BadForwardStaticType, location, message);
    }

    internal static BelteDiagnostic HasConstraintMustBeOnCompileTimeType(TextLocation location) {
        var message = $"'has' method constraints must be on compile-time type template parameters";
        return CreateError(DiagnosticCode.ERR_HasConstraintMustBeOnCompileTimeType, location, message);
    }

    internal static BelteDiagnostic HasConstraintFailed(TextLocation location, Symbol constructed, string parameter, Symbol type, MethodSymbol method) {
        var message = $"the type '{type}' must define the method '{method.ToDisplayString(SymbolDisplayFormat.CompactBoundDisplayFormat)}' in order to use it as parameter '{parameter}' in the template type or method '{constructed.ToDisplayString(SymbolDisplayFormat.QualifiedNameFormat)}'";
        return CreateError(DiagnosticCode.ERR_HasConstraintFailed, location, message);
    }

    private static DiagnosticInfo ErrorInfo(DiagnosticCode code) {
        return new DiagnosticInfo((int)code, "BU", DiagnosticSeverity.Error);
    }

    private static Diagnostic CreateError(DiagnosticCode code, string message) {
        return new Diagnostic(ErrorInfo(code), message);
    }

    private static BelteDiagnostic CreateError(DiagnosticCode code, TextLocation location, string message) {
        return CreateError(code, location, message, []);
    }

    private static BelteDiagnostic CreateError(
        DiagnosticCode code,
        TextLocation location,
        string message,
        params string[] suggestions) {
        return new BelteDiagnostic(ErrorInfo(code), location, message, suggestions);
    }

    private static BelteDiagnostic CreateErrorWithInner(
        DiagnosticCode code,
        TextLocation location,
        string message,
        object inner) {
        return new BelteDiagnostic(ErrorInfo(code), location, message, [], inner);
    }

    private static string DiagnosticText(SyntaxKind type, bool sayToken = true) {
        var factValue = SyntaxFacts.GetText(type);

        if (factValue is not null && type.IsToken() && sayToken)
            return $"token '{factValue}'";
        else if (factValue is not null)
            return $"'{factValue}'";

        if (type.IsStatement()) {
            return "statement";
        } else if (type.IsExpression()) {
            return "expression";
        } else if (type.IsKeyword()) {
            return "keyword";
        } else if (type.IsToken()) {
            var text = new StringBuilder();

            foreach (var c in type.ToString().Substring(0, type.ToString().Length - 5)) {
                if (char.IsUpper(c))
                    text.Append(' ');

                text.Append(char.ToLower(c));
            }

            return text.Remove(0, 1).ToString();
        } else {
            return type.ToString().ToLower();
        }
    }

    private static string ToNullOrString(object obj) {
        if (obj is null)
            return "<null>";

        return obj.ToString();
    }
}
