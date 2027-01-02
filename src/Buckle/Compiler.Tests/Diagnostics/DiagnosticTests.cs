using System;
using System.IO;
using System.Text;
using Diagnostics;
using Xunit;
using Xunit.Abstractions;
using static Buckle.Tests.Assertions;

namespace Buckle.Tests.Diagnostics;

/// <summary>
/// At least one test per diagnostic (any severity) if testable. If not (easily) testable, an explanation as to why is given.
/// </summary>
public sealed class DiagnosticTests {
    private readonly ITestOutputHelper _writer;

    public DiagnosticTests(ITestOutputHelper writer) {
        _writer = writer;
    }

    [Fact]
    public void Reports_Warning_BU0001_AlwaysValue() {
        var text = @"
            var x = [null > 3];
        ";

        var diagnostics = @"
            expression will always result to 'null'
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Reports_Error_BU0002_NullableReceiver() {
        var text = @"
            class A {
                public int? num;
            }

            void MyFunc(A? a) {
                [a.num] = 3;
            }
        ";

        var diagnostics = @"
            cannot access fields through a nullable receiver; consider using a null assert or conditional access
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Error_BU0003_InvalidReference
    // Requires command-line arguments

    [Fact]
    public void Reports_Error_BU0004_IntegralOverflow() {
        var text = @"
            var x = [99999999999999999999];
        ";

        var diagnostics = @"
            integral constant '99999999999999999999' is too large
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0005_BadCharacter() {
        var text = @"
            [€];
        ";

        var diagnostics = @"
            unexpected character '€'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0006_UnexpectedToken() {
        var text = @"
            if [=](true) {}
        ";

        var diagnostics = @"
            unexpected token '='
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0007_CannotConvertImplicitly() {
        var text = @"
            string? x = [3];
        ";

        var diagnostics = @"
            cannot convert from type 'int!' to 'string?' implicitly; an explicit conversion exists (are you missing a cast?)
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0008_InvalidUnaryOperatorUse() {
        var text = @"
            [-false];
        ";

        var diagnostics = @"
            unary operator '-' is not defined for type 'bool!'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0009_UnexpectedArrayInit() {
        var text = @"
            var a = [{ null }];
        ";

        var diagnostics = @"
            cannot infer array type from initializer list; try using a new expression instead
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0010_NamedArgumentTwice() {
        var text = @"
            void F(int? x) { }
            F(x: 1, [x]: 3);
        ";

        var diagnostics = @"
            named argument 'x' cannot be specified multiple times
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0011_InvalidBinaryOperatorUse() {
        var text = @"
            [false + 3];
        ";

        var diagnostics = @"
            binary operator '+' is not defined for operands of types 'bool!' and 'int!'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Error_BU0012_GlobalStatementInMultipleFiles
    // Requires multiple files

    [Fact]
    public void Reports_Error_BU0013_NoNamespacePrivate() {
        var text = @"
            namespace A {
                private class [P] { }
            }
        ";

        var diagnostics = @"
            members defined in a namespace cannot be explicitly declared as private or protected
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0014_UnexpectedAliasName() {
        var text = @"
            using B = A;

            namespace A {
                namespace C { }
            }

            namespace [B::C] { }

            int? a = 3;
        ";

        var diagnostics = @"
            unexpected use of an aliased name
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0015_BadArgumentName() {
        var text = @"
            void Test(string? a) { }
            Test([msg]: ""test"");
        ";

        var diagnostics = @"
            the best overload for 'Test' does not have a parameter named 'msg'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0015_BadArgumentName2() {
        var text = @"
            void(int)? F;
            F([a]: 3);
        ";

        var diagnostics = @"
            the best overload for 'F' does not have a parameter named 'a'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0016_MainAndGlobals() {
        var text = @"
            [int? a = 3;]

            void [Main]() { }
        ";

        var diagnostics = @"
            declaring a main method and using global statements creates ambiguous entry point
            declaring a main method and using global statements creates ambiguous entry point
        ";

        AssertDiagnostics(text, diagnostics, _writer, script: false);
    }

    [Fact]
    public void Reports_Error_BU0017_UndefinedSymbol() {
        var text = @"
            int? x = [y];
        ";

        var diagnostics = @"
            undefined symbol 'y'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0018_ColonColonWithTypeAlias() {
        var text = @"
            using B = A;

            [B]::M();

            public static class A { public static void M() {}}
        ";

        var diagnostics = @"
            cannot use alias 'B' with '::' since the alias references a type; use '.' instead
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0019_NotAllPathsReturn() {
        var text = @"
            int? [myFunc]() { }
        ";

        var diagnostics = @"
            not all code paths return a value
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0019_NotAllPathsReturn2() {
        var text = @"
            class A {
                public void M() { } [state](int) { } reverse(int p) { }
            }
            ;
        ";

        var diagnostics = @"
            not all code paths return a value
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0020_CannotConvert() {
        var text = @"
            class A {
                int? num;
            }

            bool? x = [new A()];
        ";

        var diagnostics = @"
            cannot convert from type 'A!' to 'bool?'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0021_DuplicateNameInNamespace() {
        var text = @"
            class C { }
            class [C] { }
        ";

        var diagnostics = @"
            the namespace '<global>' already contains a definition for 'C'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0022_DuplicateAlias() {
        var text = @"
            using B = A;
            using [B] = A;

            public static class A { }

            ;
        ";

        var diagnostics = @"
            the alias 'B' appeared previously in this namespace
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0023_AmbiguousElse() {
        var text = @"
            if (true)
                if (true)
                    Console.PrintLine();
            [else]
                Console.PrintLine();
        ";

        var diagnostics = @"
            ambiguous which statement this else-clause belongs to; use curly braces
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Error_BU0024_DuplicateWithGlobalUsing
    // Requires multiple files

    [Fact]
    public void Reports_Error_BU0025_CannotApplyIndexing() {
        var text = @"
            int? x = 3;
            int? y = [x\[0\]];
        ";

        var diagnostics = @"
            cannot apply indexing with [] to an expression of type 'int?'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Warning_BU0026_UnreachableCode() {
        var text = @"
            if (false) {
                [Console.PrintLine();]
                Console.PrintLine();
            }
        ";

        var diagnostics = @"
            unreachable code
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Reports_Error_BU0027_UnterminatedString() {
        var text = @"
            string? x = [""];[]
        ";

        var diagnostics = @"
            unterminated string literal
            expected ';' at end of input
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0028_NoAliasHere() {
        var text = @"
            using static [B] = A;

            public static class A { }

            ;
        ";

        var diagnostics = @"
            a 'using static' directive cannot be used to declare an alias
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0029_BadUsingType() {
        var text = @"
            using static [A];
            namespace A { }
            ;
        ";

        var diagnostics = @"
            a 'using static' or 'forward static' directive can only be applied to types; 'A' is a namespace not a type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0030_DuplicateConversion() {
        var text = @"
            class A {
                public static implicit operator int?(A a) { return 1; }
                public static implicit operator [int?](A a) { return 1; }
            }
        ";

        var diagnostics = @"
            duplicate user-defined conversion in type 'A'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0031_DuplicateUsing() {
        var text = @"
            using A;
            using [A];
            namespace A { }
            ;
        ";

        var diagnostics = @"
            the using directive for 'A' appeared previously in this namespace
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0032_CannotCallNonMethod() {
        var text = @"
            int? x = 3;
            int? y = [x]();
        ";

        var diagnostics = @"
            called object is not a method
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0033_InvalidExpressionStatement() {
        var text = @"
            void myFunc() {
                [5 + 3;]
            }
        ";

        var diagnostics = @"
            only assignment, call, throw, and increment expressions can be used as a statement
        ";

        AssertDiagnostics(text, diagnostics, _writer, script: false);
    }

    [Fact]
    public void Reports_Error_BU0034_BadUsingNamespace() {
        var text = @"
            using [A];
            class A { }
            ;
        ";

        var diagnostics = @"
            a 'using' directive can only be applied to namespaces; 'A' is a type not a namespace; consider a 'using static' directive instead
        ";

        AssertDiagnostics(text, diagnostics, _writer, script: false);
    }

    [Fact]
    public void Reports_Error_BU0035_InvalidBreakOrContinue() {
        var text = @"
            [break;]
        ";

        var diagnostics = @"
            break and continue statements can only be used within a loop
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0035_BadUsingStaticType() {
        var text = @"
            using static [A];
            struct A { }
            ;
        ";

        var diagnostics = @"
            'struct' type is not valid for 'using static'; only a class can be used
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0037_UnexpectedReturnValue() {
        var text = @"
            void myFunc() {
                [return] 3;
            }
        ";

        var diagnostics = @"
            cannot return a value in a method returning void
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0038_MissingReturnValue() {
        var text = @"
            int? myFunc() {
                [return];
            }
        ";

        var diagnostics = @"
            cannot return without a value in a method returning non-void
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Reports_Error_BU0039_UnableToOpenFile
    // Hard to test

    [Fact]
    public void Reports_Error_BU0040_NoInitOnImplicit() {
        var text = @"
            [var x];
        ";

        var diagnostics = @"
            implicitly-typed locals must have initializer
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0041_UnterminatedComment() {
        var text = @"
            [/*]
        ";

        var diagnostics = @"
            unterminated multi-line comment
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0042_NullAssignOnImplicit() {
        var text = @"
            [var x = null];
        ";

        var diagnostics = @"
            cannot assign <null> to an implicitly-typed data container
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Error_BU0043_ArrayInitExpected
    // Requires multi-dimension array types (e.g. `int[3,3]`)

    [Fact]
    public void Reports_Error_BU0044_ArrayInitWrongLength() {
        var text = @"
            lowlevel {
                int?\[\] x = new int?\[4\] [{1, 2, 3}];
            }
        ";

        var diagnostics = @"
            an array initializer of length '4' is expected
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Error_BU0045_IncompatibleEntryPointReturn
    // Requires command-line arguments (specifically building to .NET dll)

    [Fact]
    public void Reports_Error_BU0046_NoCatchOrFinally() {
        var text = @"
            try { [}]
        ";

        var diagnostics = @"
            try statement must have a catch or finally
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0047_ImplicitlyTypedLocalAssignedBadValue() {
        var text = @"
            [var x = null];
        ";

        var diagnostics = @"
            cannot assign <null> to an implicitly-typed data container
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0048_ExpectedOverloadableOperator() {
        var text = @"
            class A {
                static A operator[.]() { }
            }
        ";

        var diagnostics = @"
            expected overloadable unary, arithmetic, equality, or comparison operator
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0049_InitializeByReferenceWithByValue() {
        var text = @"
            int? x = 3;
            [ref int? y = x];
        ";

        var diagnostics = @"
            a by-reference data container must be initialized with a reference
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0050_InitializeByValueWithByReference() {
        var text = @"
            int? x = 3;
            [int? y = ref x];
        ";

        var diagnostics = @"
            cannot initialize a by-value data container with a reference
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0051_UnexpectedTokenExpectedAnother() {
        var text = @"
            namespace [{] { }
        ";

        var diagnostics = @"
            unexpected token '{', expected identifier
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0052_ExpectedTokenAtEOF() {
        var text = @"
            namespace A {[]
        ";

        var diagnostics = @"
            expected '}' at end of input
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Warning_BU0053_ImpliedReference
    // Unreachable currently

    // TODO Potentially change error reporting around ref to better explain differences between ref const, etc.
    // ! Error_BU0054_ReferenceToConstant
    // Unreachable currently

    [Fact]
    public void Reports_Error_BU0055_VoidUsedAsType() {
        var text = @"
            [void] a;
        ";

        var diagnostics = @"
            cannot use void as a type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0055_VoidUsedAsType2() {
        var text = @"
            void F([void] a) { }
        ";

        var diagnostics = @"
            cannot use void as a type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0055_VoidUsedAsType3() {
        var text = @"
            void([void])? a;
        ";

        var diagnostics = @"
            cannot use void as a type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0055_VoidUsedAsType4() {
        var text = @"
            var a = sizeof([void]);
        ";

        var diagnostics = @"
            cannot use void as a type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0056_ExpectedToken() {
        var text = @"
            class [{]
                int? num;
            }
        ";

        var diagnostics = @"
            expected identifier
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0057_NoMethodOverload() {
        var text = @"
            class A {
                public static void F(int? a) { }

                public static void F(string? a) { }
            }

            A.[F](3, false);
        ";

        var diagnostics = @"
            no overload for method 'F' takes 2 arguments
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0058_AmbiguousMethodOverload() {
        var text = @"
            class A {
                public static void myFunc(int? a) { }

                public static void myFunc(string? a) { }
            }

            A.[myFunc](null);
        ";

        var diagnostics = @"
            call is ambiguous between 'A.myFunc(int?)' and 'A.myFunc(string?)'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0059_UnexpectedTokenExpectedOthers() {
        var text = @"
            class A {
                public constructor() : [if]() { }
            }
        ";

        var diagnostics = @"
            unexpected token 'if', expected 'this' or 'base'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0060_ExpectedTokensAtEOF() {
        var text = @"
            class A {
                public constructor() :[[[[[[]]]]]]
        ";

        var diagnostics = @"
            expected 'this' or 'base' at end of input
            expected '(' at end of input
            expected ')' at end of input
            expected '{' at end of input
            expected '}' at end of input
            expected '}' at end of input
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0061_NoSuchMember() {
        var text = @"
            class MyClass {
                int? a;
            }

            var myVar = new MyClass();
            myVar.[b];
        ";

        var diagnostics = @"
            'MyClass' contains no such member 'b'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0062_AssignableLValueExpected() {
        var text = @"
            [3] = 45;
        ";

        var diagnostics = @"
            left side of assignment operation must be a variable, parameter, field, or indexer
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0063_AnnotationsDisallowedInObjectCreation() {
        var text = @"
            class A { }
            var a = [new A!()];
        ";

        var diagnostics = @"
            cannot use a nullability annotation in object or array creation
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0063_AnnotationsDisallowedInObjectCreation2() {
        var text = @"
            var a = new [int\[1\]!] { 1 };
        ";

        var diagnostics = @"
            cannot use a nullability annotation in object or array creation
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Error_BU0064_ConstantToNonConstantReference
    // Unreachable currently

    [Fact]
    public void Reports_Error_BU0065_NoSuchField() {
        var text = @"
            class A {
                public void f() {}

                public void M() initializes([f]) { }
            }
            ;
        ";

        var diagnostics = @"
            'A' contains no such field 'f'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0066_IncorrectUnaryOperatorArgs() {
        var text = @"
            class A {
                public static A operator[~](A a, A b, A c) { return a; }
            }
        ";

        var diagnostics = @"
            overloaded unary operator '~' takes 1 parameter
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0067_ParameterAlreadySpecified() {
        var text = @"
            void M(int? x) { }
            M(x: 2, [x]: 2);
        ";

        var diagnostics = @"
            named argument 'x' cannot be specified multiple times
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0068_DefaultMustBeConstant() {
        var text = @"
            void MyFunc(out int? a = [Console.Input()]) { }
        ";

        var diagnostics = @"
            default parameter value for 'a' must be a compile-time constant
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0069_DefaultBeforeNoDefault() {
        var text = @"
            void MyFunc(int? a = 3, int? b[)] { }
        ";

        var diagnostics = @"
            all optional parameters must be specified after any required parameters
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0070_ConstantAndVariable() {
        var text = @"
            const var [x] = 3;
        ";

        var diagnostics = @"
            cannot mark a data container as both constant and variable
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Warning_BU0071_LocalUsingTypeName() {
        var text = @"
            class A {
                public void M() {
                    const int [A] = 3;
                    int [b] = A;
                }
            }
            ;
        ";

        var diagnostics = @"
            local 'A' shares a name with a type in this namespace
            local 'b' is unused
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Reports_Error_BU0072_CannotImplyNull() {
        var text = @"
            void MyFunc(int? a, int! b) { }

            MyFunc(,[]);
        ";

        var diagnostics = @"
            argument 2: cannot implicitly pass 'null' to a parameter of non-nullable type 'int!'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0073_ExpectedOverloadableUnaryOperator() {
        var text = @"
            class A {
                public static A operator[*](A a) { return a; }
            }
        ";

        var diagnostics = @"
            expected overloadable unary operator
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0074_ModifierAlreadyApplied() {
        var text = @"
            const [const] a = 3;
        ";

        var diagnostics = @"
            modifier 'const' has already been applied to this item
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0075_CannotUseRef() {
        var text = @"
            var a = typeof([ref] int);
        ";

        var diagnostics = @"
            cannot use a reference type in this context
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0076_DivideByZero() {
        var text = @"
            int? myInt = [5 / 0];
        ";

        var diagnostics = @"
            cannot divide by zero
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0076_DivideByZero2() {
        var text = @"
            int? myInt = [5 % 0];
        ";

        var diagnostics = @"
            cannot divide by zero
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0077_ExpectedOverloadableBinaryOperator() {
        var text = @"
            class A {
                public static A operator[~](A a, A b) { return a; }
            }
        ";

        var diagnostics = @"
            expected overloadable arithmetic, equality, or comparison operator
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Error_BU0078_RefReturnScopedParameter2
    // Scoped is not implemented yet

    [Fact]
    public void Reports_Error_BU0079_UnrecognizedEscapeSequence() {
        var text = @"
            var myString = ""test[\g]"";
        ";

        var diagnostics = @"
            unrecognized escape sequence '\g'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0080_PrimitivesDoNotHaveMembers() {
        var text = @"
            winbool a = true;
            [a.b];
        ";

        var diagnostics = @"
            primitive types do not contain any members
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0081_CannotConstructPrimitive() {
        var text = @"
            var myInt = new [int]();
        ";

        var diagnostics = @"
            invalid object creation; cannot construct primitive
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0082_MissingFieldInit() {
        var text = @"
            class A {
                public int a;
                public constructor() {
                    Init();
                }
                private void [Init]() initializes(a) {

                }
            }
            ;
        ";

        var diagnostics = @"
            not all code paths initialize field 'A.a'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0083_OperatorRefParameter() {
        var text = @"
            class A {
                public static A operator[+](ref A a, A b) { return a; }
            }
        ";

        var diagnostics = @"
            operators cannot have ref parameters
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Error_BU0084_CannotUseStruct
    // Lowlevel restrictions not enforced currently

    // ! Error_BU0085_CannotUseThis
    // Taking address of this not forbidden currently

    [Fact]
    public void Reports_Error_BU0086_MemberIsInaccessible() {
        var text = @"
            class A {
                private static void M() { }
            }
            [A.M]();
        ";

        var diagnostics = @"
            'A.M()' is inaccessible due to its protection level
        ";

        AssertDiagnostics(text, diagnostics, _writer, script: false);
    }

    [Fact]
    public void Reports_Error_BU0087_WrongConstructorArgumentCount() {
        var text = @"
            class MyClass {
                public constructor(int a) { }
            }

            MyClass myClass = new [MyClass](3, true);
        ";

        var diagnostics = @"
            type 'MyClass' does not contain a constructor that takes 2 arguments
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0088_InvalidModifier() {
        var text = @"
            class MyClass {
                const static [constructor]() { }
            }
        ";

        var diagnostics = @"
            modifier 'const' is not valid for this item
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0089_NoInstanceRequired() {
        var text = @"
            class MyClass {
                public static void MyMethod() { }
            }

            var myClass = new MyClass();
            [myClass.MyMethod]();
        ";

        var diagnostics = @"
            member 'MyMethod' cannot be accessed with an instance reference; qualify it with the type name instead
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0090_InstanceRequired() {
        var text = @"
            class MyClass {
                public void MyMethod() { }
            }

            [MyClass.MyMethod]();
        ";

        var diagnostics = @"
            an object reference is required for non-static member 'MyClass.MyMethod()'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0091_CannotInitializeInStructs() {
        var text = @"
            struct A {
                int? num [= 3];
            }
        ";

        var diagnostics = @"
            cannot initialize fields in structure definitions
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0092_MultipleMains() {
        var text = @"
            class P1 {
                public static void [Main]() { }
            }

            class P2 {
                public static void Main() { }
            }

        ";

        var diagnostics = @"
            cannot have multiple 'Main' entry points
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0093_InvalidAttributes() {
        var text = @"
            [\[SomeAttribute\]]
            namespace A { }
            ;
        ";

        var diagnostics = @"
            attributes are not valid in this context
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0094_OperatorRefReturn() {
        var text = @"
            class A {
                public static ref A? operator[+](A a, A b) { return null; }
            }
        ";

        var diagnostics = @"
            non-indexing operators cannot return by reference
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Error_BU0095_RefReturnGlobal
    // Not enforced currently
    // [Fact]
    // public void Reports_Error_BU0095_RefReturnGlobal() {
    //     var text = @"
    //         int? a = 3; ref int? b = ref a; ref int? F() { return ref [b]; }
    //     ";

    //     var diagnostics = @"
    //         cannot return a global by reference
    //     ";

    //     AssertDiagnostics(text, diagnostics, _writer);
    // }

    // ! Error_BU0096_RefReturnOnlyParameter2
    // Unreachable currently

    [Fact]
    public void Reports_Error_BU0097_DottedTypeNamesNotFound() {
        var text = @"
            class A { }
            var a = new A.[B]();
        ";

        var diagnostics = @"
            the type name 'B' does not exist in the type 'A'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0098_StaticConstructorParameter() {
        var text = @"
            static class A {
                static [constructor](int? a) { }
            }
        ";

        var diagnostics = @"
            static constructors must be parameterless
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0099_StaticDataContainer() {
        var text = @"
            static class A { }
            [A a];
        ";

        var diagnostics = @"
            cannot declare a field or data container with a static type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0100_CannotCreateStatic() {
        var text = @"
            static class A { }
            [var] a = [new A()];
        ";

        var diagnostics = @"
            cannot initialize an implicitly-typed data container with the static type 'A!'
            cannot create an instance of the static class 'A'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0101_ConflictingModifiers() {
        var text = @"
            abstract sealed class [A] { }
        ";

        var diagnostics = @"
            cannot mark symbol as both abstract and static
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0102_AssignmentInConstMethod() {
        var text = @"
            class A {
                int? a = 3;
                const void B() {
                    [a]++;
                }
            }
        ";

        var diagnostics = @"
            cannot assign to an instance member in a method marked as constant
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0103_NonConstantCallInConstant() {
        var text = @"
            class A {
                int? a = 3;
                void B() {
                    a++;
                }
                const void C() {
                    [B]();
                }
            }
        ";

        var diagnostics = @"
            cannot call non-constant method 'A.B()' in a method marked as constant
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0104_NonConstantCallOnConstant() {
        var text = @"
            class A {
                int? a = 3;
                public void B() {
                    a++;
                }
            }
            const a = new A();
            [a.B]();
        ";

        var diagnostics = @"
            cannot call non-constant method 'A.B()' on constant
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0105_CannotBeRefAndConstexpr() {
        var text = @"
            int? x = 3;
            constexpr ref int? [y] = [ref x];
        ";

        var diagnostics = @"
            reference type cannot be marked as a constant expression because references are not compile-time constants
            expected a compile-time constant value
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0106_ConstantExpected() {
        var text = @"
            int? Test() { return 3; }
            constexpr int? y = [Test()];
        ";

        var diagnostics = @"
            expected a compile-time constant value
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0107_CannotReturnStatic() {
        var text = @"
            static class A {}
            A [Test]() { return null; }
        ";

        var diagnostics = @"
            'A': static types cannot be used as return types
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0108_IncorrectBinaryOperatorArgs() {
        var text = @"
            class A {
                public static A operator[+](A a, A b, A c) { return a; }
            }
        ";

        var diagnostics = @"
            overloaded binary operator '+' takes 2 parameters
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0109_OperatorMustBePublicAndStatic() {
        var text = @"
            class A {
                A operator[+](A a, A b) { return a; }
            }
        ";

        var diagnostics = @"
            user-defined operator 'A.op_Addition(A!, A!)' must be declared public and static
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0110_OperatorInStaticClass() {
        var text = @"
            static class A {
                public static int? operator[+](int? a, int? b) { return a; }
            }
        ";

        var diagnostics = @"
            static classes cannot contain operators
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0111_RefReturnParameter2() {
        var text = @"
            struct A { int? f; }
            ref int? M(A a) {
                return ref [a].f;
            }
        ";

        var diagnostics = @"
            cannot return by reference a member of parameter 'a' because is not a ref parameter
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Error_BU0112_RefReturnScopedParameter
    // Scoped not implemented yet

    // ! Error_BU0113_RefReturnOnlyParameter
    // Unreachable currently

    [Fact]
    public void Reports_Error_BU0114_InitializerListTargetTypeNotConstructible() {
        var text = @"
            int a = [{ 1, 2, 3 }];
        ";

        var diagnostics = @"
            cannot initialize type 'int!' with an initializer list because the type does not define a conversion from 'T[]' or 'Buffer<T>'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0115_EmptyCharacterLiteral() {
        var text = @"
            char a = [''];
        ";

        var diagnostics = @"
            character literal cannot be empty
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0116_CharacterLiteralTooLong() {
        var text = @"
            char a = ['asdf'];
        ";

        var diagnostics = @"
            character literal cannot be more than one character
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0117_UseOfUnassignedLocal() {
        var text = @"
            void M() {
                int a;
                int b = [a];
            }
        ";

        var diagnostics = @"
            use of unassigned local 'a'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0117_UseOfUnassignedLocal2() {
        var text = @"
            void M() {
                int a;
                [F()];

                int F() { return a; }
            }
        ";

        var diagnostics = @"
            use of unassigned local 'a'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0118_CannotBePrivateAndVirtualOrAbstract() {
        var text = @"
            class A {
                virtual void [M]() {}
            }
        ";

        var diagnostics = @"
            'A.M()': virtual or abstract methods cannot be private
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0119_RefReturnParameter() {
        var text = @"
            ref int? M(int? a) {
                return ref [a];
            }
        ";

        var diagnostics = @"
            cannot return a parameter by reference 'a' because it is not a ref parameter
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Error_BU0120_EscapeOther
    // Unsure what expression would trigger this

    [Fact]
    public void Reports_Error_BU0121_CannotDerivePrimitive() {
        var text = @"
            class A extends [int] { }
        ";

        var diagnostics = @"
            cannot derive from primitive type 'int'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0122_UnknownTemplate() {
        var text = @"
            class A<type T> where { [T2] extends Object; } { }
        ";

        var diagnostics = @"
            symbol 'A<type! T>' has no such template parameter 'T2'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0122_UnknownTemplate2() {
        var text = @"
            class A {
                public static void M() where { [T] has default; } { }
            }
        ";

        var diagnostics = @"
            symbol 'A.M' has no such template parameter 'T'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0123_CannotExtendCheckNonType() {
        var text = @"
            class A<int? [T]> where { T extends Object; } { }
        ";

        var diagnostics = @"
            template 'T' is not a type; cannot extension check a non-type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0124_ConstraintIsNotConstant() {
        var text = @"
            class A<string a> where { [a == Console.Input()]; } { }
        ";

        var diagnostics = @"
            template constraint is not a compile-time constant
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0125_RefReturnNonreturnableLocal2() {
        var text = @"
            struct C { int? f; }

            ref int? A() {
                C a = new C();
                ref C b = ref a;
                return ref [b].f;
            }
        ";

        var diagnostics = @"
            a member of 'b' is returned by reference but was initialized to a value that cannot be returned by reference
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0126_ExtendConstraintFailed() {
        var text = @"
            class B { }
            class A<type T> where { T extends B; } {}
            var a = new [A<Object>]();
        ";

        var diagnostics = @"
            the type 'Object!' must be or derive from 'B' in order to use it as parameter 'T' in the template type or method 'A<type! T>'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Error_BU0127_ConstraintWasNull
    // Hopefully unreachable
    // [Fact]
    // public void Reports_Error_BU0127_ConstraintWasNull() {
    //     var text = @"
    //         class A<int? a> where { (a is null ? null : a == 3); } { }
    //         var a = new [A<null>]();
    //     ";

    //     var diagnostics = @"
    //         template constraint fails: constraint results in null ('a is null ? null : a == 3')
    //     ";

    //     AssertDiagnostics(text, diagnostics, _writer);
    // }

    [Fact]
    public void Reports_Error_BU0128_ConstraintFailed() {
        var text = @"
            class A<int a> where { a == 3; } { }
            var a = new [A<4>]();
        ";

        var diagnostics = @"
            template constraint on 'A<int! a>' fails ('a == 3')
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0129_RefReturnNonreturnableLocal() {
        var text = @"
            ref int? A() {
                int? a = 3;
                ref int? b = ref a;
                return ref [b];
            }
        ";

        var diagnostics = @"
            cannot return local 'b' by reference because it was initialized to a value that cannot be returned by reference
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0130_RefReturnLocal2() {
        var text = @"
            struct A { public int? f; }

            ref int? M() {
                A a = new A();
                return ref [a].f;
            }
        ";

        var diagnostics = @"
            cannot return a member of local 'a' by reference because it is not a ref local
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0131_RefReturnLocal() {
        var text = @"
            ref int? A() {
                int? a = 3;
                return ref [a];
            }
        ";

        var diagnostics = @"
            cannot return local 'a' by reference because it is not a ref local
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0132_ConflictingOverrideModifiers() {
        var text = @"
            class A {
                public virtual void M() {}
            }
            class B extends A {
                public virtual override void [M]() {}
            }
        ";

        var diagnostics = @"
            'B.M()': a member marked as override cannot be marked as new or virtual
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Error_BU0133_MismatchedRefEscapeInTernary
    // Ref expressions in ternary is not implemented yet

    [Fact]
    public void Reports_Error_BU0134_CannotDeriveSealed() {
        var text = @"
            sealed class A { }
            class B extends [A] { }
        ";

        var diagnostics = @"
            cannot derive from sealed type 'A'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0135_CannotDeriveStatic() {
        var text = @"
            static class A { }
            class [B] extends A { }
        ";

        var diagnostics = @"
            cannot derive from static type 'A'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Error_BU0136_CallArgMixing
    // Unsure what expression would trigger this

    // ! Error_BU0137_CannotUseBase
    // Taking address of this not forbidden currently

    [Fact]
    public void Reports_Error_BU0138_CannotCreateAbstract() {
        var text = @"
            abstract class A { }
            var a = [new A()];
        ";

        var diagnostics = @"
            cannot create an instance of the abstract class 'A'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0139_NonAbstractMustHaveBody() {
        var text = @"
            class A {
                void [M]();
            }
        ";

        var diagnostics = @"
            'A.M()' must declare a body because it is not marked abstract or extern
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0140_AbstractCannotHaveBody() {
        var text = @"
            abstract class A {
                public abstract void [M]() { }
            }
        ";

        var diagnostics = @"
            'A.M()' cannot declare a body because it is marked abstract
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0141_AbstractInNonAbstractType() {
        var text = @"
            class A {
                public abstract void [M]();
            }
        ";

        var diagnostics = @"
            'A.M()' is abstract but it is contained in non-abstract type 'A'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0142_TypeDoesNotImplementAbstract() {
        var text = @"
            abstract class A {
                public abstract void M();
            }
            class [B] extends A { }
        ";

        var diagnostics = @"
            'B' does not implement inherited abstract member 'A.M()'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0143_OperatorNeedsMatch() {
        var text = @"
            class A {
                public static bool? operator[==](A x, A y) {
                    return true;
                }
            }
        ";

        var diagnostics = @"
            the operator A.op_Equality(A!, A!) requires a matching operator '!=' to also be defined
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0144_InvalidExpressionTerm() {
        var text = @"
            + [ref x];
        ";

        var diagnostics = @"
            invalid expression term 'ref'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Error_BU0145_UnexpectedTemplateName
    // Unreachable currently (parser catches this instead of binder)

    [Fact]
    public void Reports_Error_BU0146_MultipleAccessibilities() {
        var text = @"
            public private class [A] {}
        ";

        var diagnostics = @"
            cannot apply multiple accessibility modifiers
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0147_CircularConstraint() {
        var text = @"
            class A<type T, [type T2]> where { T extends T2; T2 extends T; } { }
        ";

        var diagnostics = @"
            template parameters 'T' and 'T2' form a circular constraint
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0148_TemplateObjectBaseWithValueTypeBase() {
        var text = @"
            class A<[type T], type T2> where { T2 is struct; T extends T2; } { }
        ";

        var diagnostics = @"
            template parameter 'T2' cannot be used as a constraint for template parameter 'T'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0149_TemplateBaseConstraintConflict() {
        var text = @"
            class B { }
            class C { }
            class A<[type T]> where { T extends B; T extends C; } { }
        ";

        var diagnostics = @"
            template parameter 'T' cannot be constrained to both types 'C' and 'B'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0150_TemplateBaseBothReferenceAndValueType() {
        var text = @"
            class A<[type T]> where { T is struct; T is class; } { }
        ";

        var diagnostics = @"
            template parameter 'T' cannot be constrained as both a reference type and a value type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0151_MemberNameSameAsType() {
        var text = @"
            class A {
                class [A] { }
            }
        ";

        var diagnostics = @"
            cannot declare a member with the same name as the enclosing type 'A'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0152_CircularBase() {
        var text = @"
            class [A] extends A { }
        ";

        var diagnostics = @"
            circular base dependency involving 'A' and 'A'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0153_InconsistentAccessibilityClass() {
        var text = @"
            class C {
            private class A { }
            public class [B] extends A { }
            }
        ";

        var diagnostics = @"
            inconsistent accessibility: class 'A' is less accessible than class 'B'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0154_StaticDeriveFromNotObject() {
        var text = @"
            class A { }
            static class B extends [A] { }
        ";

        var diagnostics = @"
            static class 'B' cannot derive from type 'A'; static classes must derive from Object
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0155_CannotDeriveTemplate() {
        var text = @"
            class A<type T> extends [T] { }
        ";

        var diagnostics = @"
            cannot derive from template parameter 'type! T'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0155_CannotDeriveTemplate2() {
        var text = @"
            class A<[type T], int? T2> where { T extends T2; } { }
        ";

        var diagnostics = @"
            cannot derive from template parameter 'int? T2'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0156_InconsistentAccessibilityField() {
        var text = @"
            class A {
                private class B { }
                public [B? f];
            }
        ";

        var diagnostics = @"
            inconsistent accessibility: type 'A.B' is less accessible than field 'A.f'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0157_InconsistentAccessibilityOperatorReturn() {
        var text = @"
            class A {
                private class B { }
                public static B? operator[+](A a, A b) { return null; }
            }
        ";

        var diagnostics = @"
            inconsistent accessibility: return type 'A.B' is less accessible than operator 'A.op_Addition(A!, A!)'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0158_InconsistentAccessibilityReturn() {
        var text = @"
            class A {
                private class B { }
                public static B? [F]() { return null; }
            }
        ";

        var diagnostics = @"
            inconsistent accessibility: return type 'A.B' is less accessible than method 'A.F()'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0159_InconsistentAccessibilityOperatorParameter() {
        var text = @"
            class A {
                private class B { }
                public static A? operator[+](B b, A a) { return null; }
            }
        ";

        var diagnostics = @"
            inconsistent accessibility: parameter type 'A.B' is less accessible than operator 'A.op_Addition(A.B!, A!)'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0160_InconsistentAccessibilityParameter() {
        var text = @"
            class A {
                private class B { }
                public static void [F](B b) { }
            }
        ";

        var diagnostics = @"
            inconsistent accessibility: parameter type 'A.B' is less accessible than method 'A.F(A.B!)'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0161_NoSuitableEntryPoint() {
        var text = @"[]";

        var diagnostics = @"
            no suitable entry point found
        ";

        AssertDiagnostics(text, diagnostics, _writer, script: false);
    }

    [Fact]
    public void Reports_Error_BU0162_ArrayOfStaticType() {
        var text = @"
            static class A { }
            var a = new [A]\[\] {};
        ";

        var diagnostics = @"
            array elements cannot be of static type 'A'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0163_LocalUsedBeforeDeclarationAndHidesField() {
        var text = @"
            class A {
                int? a;
                void F() {
                    int? b = [a] + 3;
                    int? a = 7;
                }
            }
        ";

        var diagnostics = @"
            cannot use local 'a' before it is declared; 'a' hides the field 'A.a'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0164_LocalUsedBeforeDeclaration() {
        var text = @"
            class A {
                void F() {
                    int? b = [a] + 3;
                    int? a = 7;
                }
            }
        ";

        var diagnostics = @"
            cannot use local 'a' before it is declared
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0165_CannotUseThisInStaticMethod() {
        var text = @"
            class A {
                static A F() {
                    return [this];
                }
            }
        ";

        var diagnostics = @"
            cannot use 'this' in a static method
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0166_CannotUseBaseInStaticMethod() {
        var text = @"
            class A {
                static Object F() {
                    return [base];
                }
            }
        ";

        var diagnostics = @"
            cannot use 'base' in a static method
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0167_AmbiguousReference() {
        var text = @"
            using A;
            using C;

            namespace A {
                public class B { }
            }

            namespace C {
                public class B { }
            }

            var a = new [B]();
        ";

        var diagnostics = @"
            'B' is an ambiguous reference between 'A.B' and 'C.B'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Error_BU0168_AmbiguousMember
    // Unsure how to trigger this

    // ! Error_BU0169_InvalidProtectedAccess
    // Unsure how to trigger this

    [Fact]
    public void Reports_Error_BU0170_CannotInitializeVarWithStaticClass() {
        var text = @"
            static class A { }
            [var] a = [new A()];
        ";

        var diagnostics = @"
            cannot initialize an implicitly-typed data container with the static type 'A!'
            cannot create an instance of the static class 'A'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0171_MustNotHaveRefReturn() {
        var text = @"
            class A {
                int? f;
                int? F() {
                    [return] ref f;
                }
            }
        ";

        var diagnostics = @"
            cannot return by-reference in a method without a reference return type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0172_MustHaveRefReturn() {
        var text = @"
            class A {
                int? f;
                ref int? F() {
                    [return] f;
                }
            }
        ";

        var diagnostics = @"
            must return by-reference in a method with a reference return type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0173_NoImplicitConversion() {
        var text = @"
            [void] a = [3];
        ";

        var diagnostics = @"
            cannot use void as a type
            cannot convert from type 'int!' to 'void' implicitly
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0174_MethodGroupCannotBeUsedAsValue() {
        var text = @"
            int? F() { }
            var a = [F];
        ";

        var diagnostics = @"
            method group 'F' cannot be used as a value
        ";

        AssertDiagnostics(text, diagnostics, _writer, script: false);
    }

    [Fact]
    public void Reports_Error_BU0175_LocalShadowsParameter() {
        var text = @"
            void F(int? a) {
                int? [a] = 3;
            }
        ";

        var diagnostics = @"
            cannot declare a local with the name 'a' because that name is already used by a parameter in an enclosing scope
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0176_ParameterOrLocalShadowsTemplateParameter() {
        var text = @"
            void F<type T>() {
                int [T] = 3;
            }
        ";

        var diagnostics = @"
            cannot declare a parameter, local, or local function with the name 'T' because that name is already used by a template parameter in an enclosing scope
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0177_LocalAlreadyDeclared() {
        var text = @"
            void F() {
                int? a = 3;
                int? [a] = 6;
            }
        ";

        var diagnostics = @"
            a local or local function with the name 'a' has already been declared in this scope
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0177_LocalAlreadyDeclared2() {
        var text = @"
            void F() {
                int? a = 3;
                int? [@a] = 6;
            }
        ";

        var diagnostics = @"
            a local or local function with the name 'a' has already been declared in this scope
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0177_LocalAlreadyDeclared3() {
        var text = @"
            void F() {
                int? a = 3;
                int? [@@a] = 6;
            }
        ";

        var diagnostics = @"
            a local or local function with the name 'a' has already been declared in this scope
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0178_CannotConvertArgument() {
        var text = @"
            void F(int? a) { }
            F([true]);
        ";

        var diagnostics = @"
            argument 1: cannot convert from type 'bool!' to 'int?'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0179_CannotConvertImplicitlyNullable() {
        var text = @"
            int? a = 3;
            int! b = [a];
        ";

        var diagnostics = @"
            cannot convert from type 'int?' to 'int!' implicitly; an explicit conversion exists (are you missing a cast?)
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Warning_BU0180_NeverGivenType() {
        var text = @"
            static class A { }
            bool b = [3 is A];
        ";

        var diagnostics = @"
            the given expression is never of the provided type ('A')
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Reports_Error_BU0181_AmbiguousBinaryOperator() {
        var text = @"
            class A {
                public static A operator+(A a, B b) { return a; }
            }
            class B {
                public static B operator+(A a, B b) { return b; }
            }
            var a = new A();
            var b = new B();
            var c = [a + b];
        ";

        var diagnostics = @"
            binary operator '+' is ambiguous for operands with types 'A!' and 'B!'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0182_ProgramLocalReferencedOutsideOfTopLevelStatement() {
        var text = @"
            int? a = 3;
            class A {
                int? f = [a];
            }
        ";

        var diagnostics = @"
            cannot reference synthesized program local 'a' outside of top level statements
        ";

        AssertDiagnostics(text, diagnostics, _writer, script: false);
    }

    [Fact]
    public void Reports_Error_BU0183_ValueCannotBeNull() {
        var text = @"
            int! a = [null];
        ";

        var diagnostics = @"
            cannot convert null to 'int!' because it is a non-nullable type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0183_ValueCannotBeNull2() {
        var text = @"
            class A<type T> where { T is notnull; } { public T C() { return [null]; } }
        ";

        var diagnostics = @"
            cannot convert null to 'type! T' because it is a non-nullable type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0184_InvalidObjectCreation() {
        var text = @"
            using A = Buffer<int>;
            var a = new [A]();
        ";

        var diagnostics = @"
            invalid object creation
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0185_AmbiguousUnaryOperator() {
        var text = @"
            class A {
                public static implicit operator float64(A op) {
                    return 0;
                }

                public static implicit operator float32(A op) {
                    return 0;
                }
            }

            var a = new A();
            var b = [-a];
        ";

        var diagnostics = @"
            unary operator '-' is ambiguous for operands with type 'A!'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Error_BU0186_RefConditionalNeedsTwoRefs
    // Ternaries don't support ref expressions yet

    [Fact]
    public void Reports_Error_BU0187_NullAssertAlwaysThrows() {
        var text = @"
            [null!];
        ";

        var diagnostics = @"
            cannot perform a 'not null' assertion on an expression with constant value 'null'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0188_NullAssertOnNonNullableType() {
        var text = @"
            [3!];
        ";

        var diagnostics = @"
            cannot perform a 'not null' assertion on an expression with type 'int!' as it is a non-nullable type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0189_CannotConvertToStatic() {
        var text = @"
            static class A { }
            Object? a;
            [(A)a];
        ";

        var diagnostics = @"
            cannot cast to static type 'A'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Error_BU0190_ArraySizeInDeclaration
    // Parse catches this

    // ! Error_BU0191_ListNoTargetType
    // Pretty sure BU0009 covers all cases where this would be raised

    [Fact]
    public void Reports_Error_BU0192_InstanceRequiredInFieldInitializer() {
        var text = @"
            class A {
                int? a = [F]();
                int? F() { return 3; }
            }
        ";

        var diagnostics = @"
            a field initializer cannot reference non-static member 'A.F()'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0193_ArgumentExtraRef() {
        var text = @"
            void Outer() {
            void M(int a) { }
            int? a = 3;
            M([ref a]);
            }
        ";

        var diagnostics = @"
            argument 1 may not be passed with the 'ref' keyword
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0194_ArgumentWrongRef() {
        var text = @"
            void M(ref int? a) { }
            int? a = 3;
            M([a]);
        ";

        var diagnostics = @"
            argument 1 must be passed with the 'ref' keyword
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0195_NoCorrespondingArgument() {
        var text = @"
            void F(int? a, int? b) { }
            [F](a: 3);
        ";

        var diagnostics = @"
            there is no argument given that corresponds to the required parameter 'b' of 'F(int?, int?)'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0195_NoCorrespondingArgument2() {
        var text = @"
            void(int a)? F;
            [F]();
        ";

        var diagnostics = @"
            there is no argument given that corresponds to the required parameter 'a' of 'void(int!)'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0195_NoCorrespondingArgument3() {
        var text = @"
            void(int)? F;
            [F]();
        ";

        var diagnostics = @"
            there is no argument given that corresponds to the required parameter 'p1' of 'void(int!)'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0196_BadNonTrailingNamedArgument() {
        var text = @"
            void F(int? a, int? b) { }
            F([b]: 3, 3);
        ";

        var diagnostics = @"
            named argument 'b' is used out-of-position but is followed by an unnamed argument
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0197_NamedArgumentUsedInPositional() {
        var text = @"
            void F(int? a, int? b) { }
            F(3, [a]: 5);
        ";

        var diagnostics = @"
            named argument 'a' specifies a parameter for which a positional argument has already been given
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Warning_BU0198_PossibleMistakenEmptyStatement() {
        var text = @"
            if (true) [;]
        ";

        var diagnostics = @"
            possible mistaken empty statement
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Reports_Error_BU0199_BadEmbeddedStatement() {
        var text = @"
            if (true) [int a = 3;]
        ";

        var diagnostics = @"
            embedded statement cannot be a declaration
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0199_BadEmbeddedStatement2() {
        var text = @"
            int a = 10;
            with (a = 4) [int b = a;]
        ";

        var diagnostics = @"
            embedded statement cannot be a declaration
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0200_IncrementableLValueExpected() {
        var text = @"
            void F() {}
            [F()]++;
        ";

        var diagnostics = @"
            left side of increment or decrement operation must be a variable, parameter, field, or indexer
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0201_RefLocalOrParameterExpected() {
        var text = @"
            int? a = 3;
            [true ? 3 : 2] = ref a;
        ";

        var diagnostics = @"
            left side of ref assignment must be a ref variable, ref field, ref parameter, or ref indexer
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0202_RefLValueExpected() {
        var text = @"
            ref int? a = ref [3];
        ";

        var diagnostics = @"
            ref value must be an assignable variable, field, parameter, or indexer
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0203_RefReturnLValueExpected() {
        var text = @"
            int? F() { return 3; }
            ref int? G() { return ref [F()]; }
        ";

        var diagnostics = @"
            an expression cannot be used in this context because it may not be passed or returned by reference
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Error_BU0204_InternalError
    // Hopefully unreachable

    [Fact]
    public void Reports_Error_BU0205_BadSKKnown() {
        var text = @"
            class A { }
            [A];
        ";

        var diagnostics = @"
            'A' is a type but is used like a variable
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0206_NonInvocableMemberCalled() {
        var text = @"
            class A {
                constexpr int? f;
            }
            [A.f]();
        ";

        var diagnostics = @"
            non-invocable member 'A.f' cannot be used like a method
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Error_BU0207_BadSKUnknown
    // Unsure how to trigger this

    // ! Error_BU0208_RefConstLocal
    // Struct methods not implemented yet

    // ! Error_BU0209_RefReturnThis
    // Struct methods not implemented yet

    [Fact]
    public void Reports_Error_BU0210_ConstantAssignmentThis() {
        var text = @"
            class P {
                void M(P! p) {
                    [this] = p;
                }
            }

            ;
        ";

        var diagnostics = @"
            cannot assign to 'this' because it is constant
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // Unsure how to trigger any of these
    // ! Error_BU0211_ReturnNotLValue
    // ! Error_BU0212_RefConstNotField
    // ! Error_BU0213_RefReturnConstNotField
    // ! Error_BU0214_ConstantAssignmentNotField
    // ! Error_BU0215_RefReturnConstNotField2
    // ! Error_BU0216_RefConstNotField2
    // ! Error_BU0217_ConstantAssignmentNotField2

    [Fact]
    public void Reports_Error_BU0218_RefReturnConstant() {
        var text = @"
            class A {
                const int? x = 3;
                ref int? F() {
                    return ref [x];
                }
            }
        ";

        var diagnostics = @"
            a constant field cannot be returned by writable reference
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0219_RefConstant() {
        var text = @"
            class A {
                const int? x = 3;
                void F() {
                    ref int? f = ref [x];
                }
            }
            ;
        ";

        var diagnostics = @"
            a constant field cannot be used as a ref value (except in a constructor); consider using 'ref const'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0220_AssignmentConstantField() {
        var text = @"
            class A {
                const int? x = 3;
                void F() {
                    [x] = 7;
                }
            }
        ";

        var diagnostics = @"
            a constant field cannot be assigned to (except in a constructor)
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // Unsure how to trigger any of these
    // ! Error_BU0221_RefReturnConstantStatic
    // ! Error_BU0222_RefConstantStatic
    // ! Error_BU0223_AssignmentConstantStatic
    // ! Error_BU0224_RefReturnConstant2

    [Fact]
    public void Reports_Error_BU0225_RefConstant2() {
        var text = @"
            class A {
                const B x = new ();
                void F() {
                    ref int f = ref [x.a];
                }
            }
            class B {
                public int a = default;
            }
            ;
        ";

        var diagnostics = @"
            members of constant field 'A.x' cannot be used as a ref value (except in a constructor); consider using 'ref const'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Error_BU0226_AssignmentConstantField2
    // ! Error_BU0227_RefReturnConstantStatic2
    // ! Error_BU0228_RefConstantStatic2
    // ! Error_BU0229_AssignmentConstantStatic2
    // ! Error_BU0230_RefConstantLocalCause

    [Fact]
    public void Reports_Error_BU0231_AssignmentConstantLocalCause() {
        var text = @"
            [Console.PrintLine] = 10;
        ";

        var diagnostics = @"
            cannot assign to 'PrintLine' because it is a method group
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Error_BU0232_PossibleBadNegativeCast
    // Unreachable currently

    [Fact]
    public void Reports_Error_BU0233_RefReturnMustHaveIdentityConversion() {
        var text = @"
            class A {
                public static ref A operator[+](A a, A b) { return [null]; }
            }
        ";

        var diagnostics = @"
            non-indexing operators cannot return by reference
            the return expression must be of type 'A!' because this method returns by reference
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0234_RefAssignmentMustHaveIdentityConversion() {
        var text = @"
            class A {
                const int? x = 3;
                void F() {
                    ref const int f = ref [x];
                }
            }
            ;
        ";

        var diagnostics = @"
            the expression must be of type 'int!' because it is being assigned by reference
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0235_LocalSameNameAsTemplate() {
        var text = @"
            void M<type T>(int? [T]) { }
            ;
        ";

        var diagnostics = @"
            'T': a parameter, local, or local function cannot have the same name as a method template parameter
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0236_DuplicateParameterName() {
        var text = @"
            void F(int? a, int? [a]) {}
        ";

        var diagnostics = @"
            the parameter name 'a' is a duplicate
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0237_RecursiveConstructorCall() {
        var text = @"
            class A { constructor() : [this]() {} }
        ";

        var diagnostics = @"
            constructor 'A..ctor()' cannot call itself
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Error_BU0238_NewTemplateWithArguments
    // Unsure how to trigger this

    [Fact]
    public void Reports_Warning_BU0239_IncorrectBooleanAssignment() {
        var text = @"
            var a = true;
            if ([a = false]) { }
        ";

        var diagnostics = @"
            assignment in conditional expression is always constant; did you mean to use '==' instead of '=' ?
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Reports_Error_BU0240_LookupInTemplateVariable() {
        var text = @"
            void M<type T>() {
                [T].M();
            }
            ;
        ";

        var diagnostics = @"
            cannot do non-virtual member lookup in 'type! T' because it is a template parameter
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0241_AbstractBaseCall() {
        var text = @"
            abstract class A { public abstract void F(); }
            class B extends A {
                public override void F() { }
                void G() {
                    [base.F]();
                }
            }
        ";

        var diagnostics = @"
            cannot call abstract base member 'A.F()'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Error_BU0242_StaticMemberInObjectInitializer
    // Object initializers not implemented yet

    // ! Warning_BU0243_RefConstNotVariable
    // ! Warning_BU0244_ArgExpectedRef
    // ! Error_BU0245_RefConditionalDifferentTypes

    [Fact]
    public void Reports_Error_BU0246_DuplicateTemplateParameter() {
        var text = @"
            class A<type T, type [T]> { }
        ";

        var diagnostics = @"
            duplicate template parameter 'T'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Warning_BU0247_TemplateParameterSameAsOuterMethod
    // ! Warning_BU0248_TemplateParameterSameAsOuter

    [Fact]
    public void Reports_Error_BU0249_RefDefaultValue() {
        var text = @"
            void F([ref] int? a = 3) { }
        ";

        var diagnostics = @"
            a ref parameter cannot have a default value
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0250_NoCastForDefaultParameter() {
        var text = @"
            void F(bool? [a] = ""Test"") { }
        ";

        var diagnostics = @"
            a value of type 'string!' cannot be used as a default parameter because there are no casts to type 'bool?'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Error_BU0251_NotNullRefDefaultParameter

    [Fact]
    public void Reports_Warning_BU0252_DefaultValueNoEffect() {
        var text = @"
            class A {
                public static A operator+(A a, int? [_b] = 3) { return a; }
            }
        ";

        var diagnostics = @"
            the default value specified for parameter '_b' will have no effect because it applies to a member that is used in contexts that do not allow optional arguments
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Reports_Error_BU0253_RefFinalWrongOrder() {
        var text = @"
            void F([final] int a) { }
        ";

        var diagnostics = @"
            'final' modifier must be specified after 'ref'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0254_InvalidRefParameter() {
        var text = @"
            void F([ref] int a) pure { }
        ";

        var diagnostics = @"
            'ref' and 'out' are not valid in this context
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ? Currently not enforced
    // [Fact]
    // public void Reports_Error_BU0255_RefConstWrongOrder() {
    //     var text = @"
    //         void F([const] int a) { }
    //     ";

    //     var diagnostics = @"
    //         'const' modifier must be specified after 'ref'
    //     ";

    //     AssertDiagnostics(text, diagnostics, _writer);
    // }

    [Fact]
    public void Reports_Error_BU0257_CircularConstantValue() {
        var text = @"
            constexpr int? a = [a];
        ";

        var diagnostics = @"
            the evaluation of the constant value for 'a' involves a circular definition
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0258_DuplicateNameInClass() {
        var text = @"
            class A {
                int? a;
                int? [a];
            }
        ";

        var diagnostics = @"
            the type 'A' already contains a definition for 'a'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Error_BU0259_OverloadRefKind

    [Fact]
    public void Reports_Error_BU0260_ConstructorAlreadyExists() {
        var text = @"
            class A {
                constructor() {}
                [constructor]() {}
            }
        ";

        var diagnostics = @"
            type 'A' already defines a constructor with the same parameter types
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0261_MemberAlreadyExists() {
        var text = @"
            class A {
                void F() {}
                void [F]() {}
            }
        ";

        var diagnostics = @"
            type 'A' already defines a member called 'F' with the same parameter types
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0262_ProtectedInStatic() {
        var text = @"
            static class A {
                protected static void [F]() {}
            }
        ";

        var diagnostics = @"
            'A.F()': static classes cannot contain protected members
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Warning_BU0263_EqualsWithoutGetHashCode() {
        var text = @"
            class [A] {
                public override bool! Equals(Object? _o) { return true; }
            }
        ";

        var diagnostics = @"
            'A' overrides 'Object.Equals(Object)' but does not override 'Object.GetHashCode()'
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Reports_Warning_BU0264_EqualityOpWithoutEquals() {
        var text = @"
            class [[A]] {
                public static bool? operator==(A _a, A _b) { return true; }
                public static bool? operator!=(A _a, A _b) { return false; }
            }
        ";

        var diagnostics = @"
            'A' defines operator == or operator != but does not override 'Object.Equals(Object)'
            'A' defines operator == or operator != but does not override 'Object.GetHashCode()'
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Reports_Warning_BU0265_EqualityOpWithoutGetHashCode() {
        var text = @"
            class [[A]] {
                public static bool? operator==(A _a, A _b) { return true; }
                public static bool? operator!=(A _a, A _b) { return false; }
            }
        ";

        var diagnostics = @"
            'A' defines operator == or operator != but does not override 'Object.Equals(Object)'
            'A' defines operator == or operator != but does not override 'Object.GetHashCode()'
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Reports_Error_BU0266_SealedNonOverride() {
        var text = @"
            class A {
                sealed void [F]();
            }
        ";

        var diagnostics = @"
            'A.F()' cannot be sealed because it is not an override
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0267_AbstractAndSealed() {
        var text = @"
            class B {
                public virtual void F() { }
            }
            class A extends B {
                public sealed abstract override void [F]();
            }
        ";

        var diagnostics = @"
            'A.F()' cannot be both abstract and sealed
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0268_AbstractAndVirtual() {
        var text = @"
            class A {
                public virtual abstract void [F]();
            }
        ";

        var diagnostics = @"
            the abstract method 'A.F()' cannot be marked virtual
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0269_StaticAndConst() {
        var text = @"
            class A {
                public static const void [F]() { }
            }
        ";

        var diagnostics = @"
            the static member 'A.F()' cannot be marked 'const'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0270_VirtualInSealedType() {
        var text = @"
            sealed class A {
                public virtual void [F]() { }
            }
        ";

        var diagnostics = @"
            'A.F()' is a new virtual member in sealed type 'A'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0271_InstanceMemberInStatic() {
        var text = @"
            static class A {
                void [F]() { }
            }
        ";

        var diagnostics = @"
            'A.F()': cannot declare instance members in a static class
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Warning_BU0272_ProtectedInSealed() {
        var text = @"
            sealed class A {
                protected void [F]() { }
            }
        ";

        var diagnostics = @"
            'A.F': new protected member declared in sealed type; no different than private
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Reports_Warning_BU0273_NewRequired() {
        var text = @"
            class A {
                public void F() { }
            }
            class B extends A {
                public void [F]() { }
            }
        ";

        var diagnostics = @"
            'B.F()' hides inherited member 'A.F()'; use the new keyword if hiding was intended
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Reports_Warning_BU0274_NewNotRequired() {
        var text = @"
            class A {
                new void [F]() { }
            }
        ";

        var diagnostics = @"
            the member 'A.F()' does not hide an accessible member; the new keyword is not required
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    // ! Error_BU0275_HidingAbstractMember

    [Fact]
    public void Reports_Warning_BU0276_NewOrOverrideExpected() {
        var text = @"
            class A {
                public virtual void F() { }
            }
            class B extends A {
                public void [F]() { }
            }
        ";

        var diagnostics = @"
            'B.F()' hides inherited member 'A.F()'; to make the current member override that implementation, add the override keyword; otherwise add the new keyword
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    // ! Warning_BU0277_HidingDifferentRefness
    // ! Error_BU0278_CantOverrideNonMethod

    [Fact]
    public void Reports_Error_BU0279_OverrideNotExpected() {
        var text = @"
            class A {
                public override void [F]() {}
            }
        ";

        var diagnostics = @"
            'A.F()': no suitable method found to override
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Error_BU0280_AmbiguousOverride

    [Fact]
    public void Reports_Error_BU0281_CantOverrideNonVirtual() {
        var text = @"
            class A {
                public void F() {}
            }
            class B extends A {
                public override void [F]() { }
            }
        ";

        var diagnostics = @"
            'B.F()': cannot override inherited member 'A.F()' because it is not marked virtual, abstract, or override
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0282_CantOverrideSealed() {
        var text = @"
            class A {
                public virtual void F() {}
            }
            class B extends A {
                public sealed override void F() { }
            }
            class C extends B {
                public override void [F]() { }
            }
        ";

        var diagnostics = @"
            'C.F()': cannot override inherited member 'B.F()' because it is sealed
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0283_CantChangeAccessOnOverride() {
        var text = @"
            class A {
                public virtual void F() {}
            }
            class B extends A {
                protected override void [F]() { }
            }
        ";

        var diagnostics = @"
            'B.F()': cannot change access modifiers when overriding 'public' inherited member 'A.F()'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0284_CantChangeRefReturnOnOverride() {
        var text = @"
            class A {
                public virtual ref int? M(ref int? a) { return ref a; }
            }

            class B extends A {
                public override int? [M](ref int? a) { return 3; }
            }
            ;
        ";

        var diagnostics = @"
            'B.M(ref int?)' must match by reference return of overridden member 'A.M(ref int?)'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0285_CantChangeReturnTypeOnOverride() {
        var text = @"
            class A {
                public virtual void F() {}
            }
            class B extends A {
                public override int? [F]() { return 3; }
            }
        ";

        var diagnostics = @"
            'B.F()': return type must be 'void' to match overridden member 'A.F()'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // Not implemented yet
    // ! Warning_BU0286_OverridingDifferentRefness
    // ! Warning_BU0287_TopLevelNullabilityMismatchInParameterTypeOnOverride
    // ! Warning_BU0288_NullabilityMismatchInParameterTypeOnOverride
    // ! Warning_BU0289_TopLevelNullabilityMismatchInReturnTypeOnOverride
    // ! Warning_BU0290_NullabilityMismatchInReturnTypeOnOverride

    // ! Fatal_BU0291_LibraryErrors
    // Hopefully unreachable

    [Fact]
    public void Reports_Error_BU0292_OperatorCantReturnVoid() {
        var text = @"
            class A {
                public static void operator[+](A a, A b) { }
            }
        ";

        var diagnostics = @"
            user-defined operators cannot return void
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0293_BadUnaryOperatorSignature() {
        var text = @"
            class A {
                public static A? operator[+](int a) { return null; }
            }
        ";

        var diagnostics = @"
            the parameter of a unary operator must be the containing type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0294_BadAbstractUnaryOperatorSignature() {
        var text = @"
            interface A {
                static abstract A operator[+](int a);
            }
            ;
        ";

        var diagnostics = @"
            the parameter of a unary operator must be the containing type, or its type template parameter constrained to it
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0295_BadShiftOperatorSignature() {
        var text = @"
            class A {
                public static A? operator[<<](int? a, int? b) { return null; }
            }
        ";

        var diagnostics = @"
            the first operand of an overloaded shift operator must have the same type as the containing type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0296_BadAbstractShiftOperatorSignature() {
        var text = @"
            interface A {
                static abstract A operator[<<](int? a, int? b);
            }
            ;
        ";

        var diagnostics = @"
            the first operand of an overloaded shift operator must have the same type as the containing type or its type template parameter constrained to it
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0297_BadBinaryOperatorSignature() {
        var text = @"
            class A {
                public static A? operator[+](int? a, int? b) { return null; }
            }
        ";

        var diagnostics = @"
            one of the parameters of a binary operator must be the containing type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0298_BadAbstractBinaryOperatorSignature() {
        var text = @"
            interface A {
                static abstract A operator[+](int? a, int? b);
            }
            ;
        ";

        var diagnostics = @"
            one of the parameters of a binary operator must be the containing type, or its type template parameter constrained to it
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0299_BadAbstractEqualityOperatorSignature() {
        var text = @"
            interface A {
                static abstract bool operator[==](A left, A right);
                static abstract bool operator[!=](A left, A right);
            }
            ;
        ";

        var diagnostics = @"
            one of the parameters of an equality, or inequality operator declared in interface 'A' must be a type template parameter on 'A' constrained to 'A'
            one of the parameters of an equality, or inequality operator declared in interface 'A' must be a type template parameter on 'A' constrained to 'A'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0300_BadIncrementOperatorSignature() {
        var text = @"
            class A {
                public static A? operator[++](int? a) { return null; }
            }
        ";

        var diagnostics = @"
            the parameter type for ++ or -- operator must be the containing type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0301_BadAbstractIncrementOperatorSignature() {
        var text = @"
            interface A {
                static abstract A? operator[++](int? a);
            }
            ;
        ";

        var diagnostics = @"
            the parameter type for ++ or -- operator must be the containing type, or its type template parameter constrained to it
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0302_BadIncrementReturnType() {
        var text = @"
            class A {
                public static int? operator[++](A a) { return null; }
            }
        ";

        var diagnostics = @"
            the return type for ++ or -- operator must match the parameter type or be derived from the parameter type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0303_BadAbstractIncrementReturnType() {
        var text = @"
            interface A {
                static abstract int? operator[++](A a);
            }
            ;
        ";

        var diagnostics = @"
            the return type for ++ or -- operator must either match the parameter type, or be derived from the parameter type, or be the containing type's type template parameter constrained to it unless the parameter type is a different type template parameter
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0304_BadIndexCount() {
        var text = @"
            var a = new int\[\] {1, 2, 3};
            [a\[2,3\]];
        ";

        var diagnostics = @"
            wrong number of indices inside []; expected 1
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Error_BU0305_MultipleUpdates
    // Requires command-line arguments (specifically `--type=graphics`)

    // ! Error_BU0306_SeparateMainAndUpdate
    // Requires command-line arguments (specifically `--type=graphics`)

    [Fact]
    public void Reports_Error_BU0307_FieldsCannotBeImplicitlyTyped() {
        var text = @"
            class A {
                [var] a = 3;
            }
        ";

        var diagnostics = @"
            fields cannot be implicitly typed
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0308_NonIntArraySize() {
        var text = @"
            var a = new int[\[true\]];
        ";

        var diagnostics = @"
            array sizes must be of type 'int!'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0309_BadArity() {
        var text = @"
            class A<type t> { }
            var a = new [A]();
        ";

        var diagnostics = @"
            the template type 'A<type! t>' requires 1 template arguments
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0309_BadArity2() {
        var text = @"
            class A<int? t> { }
            var a = new [A]();
        ";

        var diagnostics = @"
            the template type 'A<int? t>' requires 1 template arguments
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0310_ProtectedInStruct() {
        var text = @"
            struct A {
                protected [int? f];
            }
        ";

        var diagnostics = @"
            'A': protected member declared in struct
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Error_BU0311_EscapeCall
    // TODO We don't properly handle nested spans that aren't identical
    // [Fact]
    // public void Reports_Error_BU0311_EscapeCall() {
    //     var text = @"
    //         ref int M() {
    //             int x = 10;
    //             return ref [GetRef(ref [x])];
    //         }

    //         ref int GetRef(ref int p) { return ref p; }
    //     ";

    //     var diagnostics = @"
    //         use of result of 'GetRef(ref int)' in this context may expose locals referenced by parameter 'p' outside of their declaration scope
    //         cannot return local 'x' by reference because it is not a ref local
    //     ";

    //     AssertDiagnostics(text, diagnostics, _writer);
    // }

    // [Fact]
    // public void Reports_Error_BU0312_EscapeCall2() {
    //     var text = @"
    //         struct A { int f; }

    //         ref int M() {
    //             A a = new A();
    //             ref A b = ref a;
    //             return ref [GetRef(ref [b])].f;
    //         }

    //         ref A GetRef(ref A p) { return ref p; }
    //     ";

    //     var diagnostics = @"
    //         use of member of result of 'GetRef(ref A!)' in this context may expose locals referenced by parameter 'p' outside of their declaration scope
    //         cannot return local 'b' by reference because it was initialized to a value that cannot be returned by reference
    //     ";

    //     AssertDiagnostics(text, diagnostics, _writer);
    // }

    // ! Error_BU0313_EscapeLocal
    // Unsure how to trigger this

    [Fact]
    public void Reports_Error_BU0314_RefAssignReturnOnly() {
        var text = @"
            struct A {
                protected [int? f];
            }
        ";

        var diagnostics = @"
            'A': protected member declared in struct
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0315_RefAssignNarrower() {
        var text = @"
            void M(int? a, ref int? b) {
                [b = ref a];
            }
        ";

        var diagnostics = @"
            cannot ref-assign 'a' to 'b' because 'a' has a narrower escape scope than 'b'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Error_BU0316_RefAssignValEscapeWider
    // Unsure how to trigger this

    [Fact]
    public void Reports_Error_BU0317_MissingArraySize() {
        var text = @"
            var a = new int[\[\]];
        ";

        var diagnostics = @"
            array creation must have array size or array initializer
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0318_GlobalUsingInNamespace() {
        var text = @"
            namespace A {
                [global] using B = A;
            }
            ;
        ";

        var diagnostics = @"
            cannot use a global using directive in a namespace declaration
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0319_AliasNotFound() {
        var text = @"
            var a = [A]::C();
        ";

        var diagnostics = @"
            alias 'A' not found
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0320_SingleTypeNameNotFound() {
        var text = @"
            [asdf] a = 3;
        ";

        var diagnostics = @"
            the type or namespace name 'asdf' could not be found
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Warning_BU0321_NamespaceNameShadowsBelte() {
        var text = @"
            namespace [Belte] { }
        ";

        var diagnostics = @"
            namespace 'Belte' potentially shadows parts of the Standard Library
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Reports_Error_BU0322_GlobalSingleTypeNameNotFound() {
        var text = @"
            var a = new global::[A]();
        ";

        var diagnostics = @"
            the type or namespace name 'A' could not be found in the global namespace
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0323_DottedTypeNamesNotFoundInNamespace() {
        var text = @"
            namespace A { }
            var a = new A.[B]();
        ";

        var diagnostics = @"
            the type or namespace name 'B' does not exist in the namespace 'A'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Error_BU0324_ConflictingAliasAndMember
    // Unsure how to trigger this

    [Fact]
    public void Reports_Error_BU0325_UnexpectedUnboundTemplateName() {
        var text = @"
            class A<type T> { }
            var a = new [A<>]();
        ";

        var diagnostics = @"
            unexpected use of an unbound template name
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0326_HasNoTemplate() {
        var text = @"
            class A { }
            var a = new [A<int>]();
            ;
        ";

        var diagnostics = @"
            the non-template type 'A' cannot be used with template arguments
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0327_TemplateNotAllowed() {
        var text = @"
            using M = A<int>;
            class A<type T> {}
            var a = new [M<int>]();
        ";

        var diagnostics = @"
            the alias 'M' cannot be used with template arguments
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0328_BadTemplateArgument() {
        var text = @"
            class A<type T> {}
            var a = new [A<void>]();
        ";

        var diagnostics = @"
            the type 'void' may not be used as a type argument
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0329_TemplateIsStatic() {
        var text = @"
            static class S { }
            class A<type T> {}
            var a = new [A<S>]();
        ";

        var diagnostics = @"
            'S': static types cannot be used as type arguments
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0330_ReferenceTypeConstraintFailed() {
        var text = @"
            class A<type T> where { T is class; } {}
            var a = new [A<int>]();
        ";

        var diagnostics = @"
            the type 'int!' must be a reference type in order to use it as parameter 'T' in the template type or method 'A<type! T>'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0331_ValueTypeConstraintFailed() {
        var text = @"
            class A<type T> where { T is struct; } {}
            var a = new [A<Object>]();
        ";

        var diagnostics = @"
            the type 'Object!' must be a value type in order to use it as parameter 'T' in the template type or method 'A<type! T>'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0332_NotNullableConstraintFailed() {
        var text = @"
            class A<type T> where { T is notnull; } {}
            var a = new [A<int?>]();
        ";

        var diagnostics = @"
            the type 'int?' must be a non-nullable type in order to use it as parameter 'T' in the template type or method 'A<type! T>'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0333_DuplicateConstraint() {
        var text = @"
            class A<type T> where { T is notnull; [T is notnull;] } { }
        ";

        var diagnostics = @"
            duplicate constraint on template parameter 'T'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0334_CannotIsCheckNonType() {
        var text = @"
            class A<int? [T]> where { T is struct; } { }
        ";

        var diagnostics = @"
            template 'T' is not a type; cannot use 'is' constraints a non-type template parameter
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Error_BU0335_CannotPassGlobalByRef
    // Error not currently enforced
    // [Fact]
    // public void Reports_Error_BU0335_CannotPassGlobalByRef() {
    //     var text = @"
    //         ref int? F(ref int? a) { return ref a; } int? b = 3; F([ref b]) = 6; return b;
    //     ";

    //     var diagnostics = @"
    //         cannot pass a global by reference
    //     ";

    //     AssertDiagnostics(text, diagnostics, _writer);
    // }

    [Fact]
    public void Reports_Error_BU0336_ThrowMisplaced() {
        var text = @"
            3 + [throw] new System.Exception();
        ";

        var diagnostics = @"
            a throw expression is not valid in this context
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0337_CannotReturnFromFinally() {
        var text = @"
            try {
                return 4;
            } finally {
                [return 6;]
            }
        ";

        var diagnostics = @"
            control cannot leave the body of a finally clause
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0338_StaticConstructorWithAccessModifier() {
        var text = @"
            static class A {
                public static [constructor]() { }
            }
        ";

        var diagnostics = @"
            access modifiers are not allowed on static constructors
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0339_StaticConstructorWithInitializer() {
        var text = @"
            static class A {
                static constructor() : [base]() { }
            }
        ";

        var diagnostics = @"
            static constructor cannot have an explicit 'this' or 'base' constructor call
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0340_InvalidInitializerDictionary() {
        var text = @"
            var a = [{3: ""test"", true: ""Test""}];
        ";

        var diagnostics = @"
            cannot infer dictionary type from initializer; try using an object creation expression instead
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0341_InvalidAddrOp() {
        var text = @"
            void* ptr = &[null];
        ";

        var diagnostics = @"
            cannot take the address of the given expression
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0342_PtrExpected() {
        var text = @"
            int? a = 3;
            int? b = [*a];
        ";

        var diagnostics = @"
            cannot dereference a non-pointer
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0343_VoidPtr() {
        var text = @"
            int? a = 3;
            void* ptr = &a;
            int? b = [*ptr];
        ";

        var diagnostics = @"
            must cast a void pointer before dereferencing
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0344_CannotConvertConstantValue() {
        var text = @"
            var? a = (bool?)[""asdf""];
        ";

        var diagnostics = @"
            constant value 'asdf' cannot be converted to 'bool?'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0345_AbstractAndExtern() {
        var text = @"
            abstract class A {
                public abstract extern void [M]();
            }
        ";

        var diagnostics = @"
            'A.M()' cannot be both abstract and extern
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0346_ExternCannotHaveBody() {
        var text = @"
            class A {
                public extern void [M]() { }
            }
        ";

        var diagnostics = @"
            'A.M()' cannot declare a body because it is marked extern
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0347_DllImportOnInvalidMethod() {
        var text = @"
            class A {
                \[[DllImport](""d3d12.dll"")\]
                public static void M() { }
            }
            ;
        ";

        var diagnostics = @"
            the 'DllImport' attribute must be specified on a method marked 'static' and 'extern'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0348_DllImportOnTemplateMethod() {
        var text = @"
            class A {
                \[[DllImport](""d3d12.dll"")\]
                public static extern void M<type T>();
            }
            ;
        ";

        var diagnostics = @"
            the 'DllImport' attribute cannot be applied to a method that is template or contained in a template method or type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0349_InvalidAttributeArgument() {
        var text = @"
            class A {
                \[DllImport([""""])\]
                public static extern void M();
            }
            ;
        ";

        var diagnostics = @"
            invalid value for argument to 'DllImport' attribute
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0350_FixedBufferTooManyDimensions() {
        var text = @"
            struct A {
                int32 a[\[1,1\]];
            }
        ";

        var diagnostics = @"
            a fixed buffer can only have one dimension
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0351_FixedOverflow() {
        var text = @"
            struct A {
                int32 a\[[[9999999999999]]\];
            }
        ";

        var diagnostics = @"
            cannot convert from type 'int!' to 'int32!' implicitly; an explicit conversion exists (are you missing a cast?)
            fixed size buffer of length '1316134911' and type 'int32!' is too big
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0352_InvalidFixedArraySize() {
        var text = @"
            struct A {
                int32 a\[[-1]\];
            }
        ";

        var diagnostics = @"
            fixed size buffers must have a length greater than zero
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0353_FixedNotInStruct() {
        var text = @"
            class A {
                [int32 a\[30\]];
            }
        ";

        var diagnostics = @"
            fixed size buffer fields may only be members of structs
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0354_FixedFieldMustNotBeRef() {
        var text = @"
            struct A {
                [ref int32 a\[30\]];
            }
        ";

        var diagnostics = @"
            fixed fields cannot be ref fields
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0355_IllegalFixedType() {
        var text = @"
            struct A {
                [char?] a\[30\];
            }
        ";

        var diagnostics = @"
            fixed size buffer type must a non-nullable bool or a non-nullable sized numeric primitive
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0356_NullptrNoTargetType() {
        var text = @"
            var a = [nullptr];
        ";

        var diagnostics = @"
            there is no target type for the null pointer
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ? Ideally not reachable, but not for sure
    // [Fact]
    // public void Reports_Error_BU0357_InvalidCompileTimeExpression() {
    //     var text = @"
    //         static int M() { return 0; }
    //         var a = [$(&M)()];
    //     ";

    //     var diagnostics = @"
    //         expression is not computable at compile time
    //     ";

    //     AssertDiagnostics(text, diagnostics, _writer);
    // }

    // ! Error_BU0358_FixedNeedsLValue
    // Unsure how to trigger this

    [Fact]
    public void Reports_Error_BU0359_InvalidCascadeExpression() {
        var text = @"
            class A { }

            var a = new A()..[3];
        ";

        var diagnostics = @"
            cascade expression must be an assignment or call expression
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0360_NestedCascadeExpression() {
        var text = @"
            class A { }

            var a = new A()..[a.M]();
        ";

        var diagnostics = @"
            cascade expression must access a direct member of the target receiver
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0361_InvalidCompileTimeType() {
        var text = @"
            class A { }
            A GetA() { return new A(); }
            var a = [$GetA()];
        ";

        var diagnostics = @"
            compile time expression must result in a primitive or struct type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0362_BadStackAllocExpression() {
        var text = @"
            int32 a[\[1,2\]];
        ";

        var diagnostics = @"
            a stackalloc expression or local requires a type with a single array size specifier
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0363_NegativeStackAllocSize() {
        var text = @"
            var a = stackalloc int32\[[(int32!)-1]\];
        ";

        var diagnostics = @"
            cannot use a negative size with a stackalloc expression or local
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0364_NoStackAllocTarget() {
        var text = @"
            [stackalloc int32\[10\]];
        ";

        var diagnostics = @"
            stackalloc expression can only be used as a data container initializer
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0365_StackAllocInCatchFinally() {
        var text = @"
            try {
            } catch {
                var a = [stackalloc int32\[10\]];
            }
        ";

        var diagnostics = @"
            a stackalloc expression or local may not be used in a catch or finally block
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0366_StackAllocLocalWithInitializer() {
        var text = @"
            [int32 a\[10\] = 3];
        ";

        var diagnostics = @"
            a stackalloc local cannot not have an explicit initializer
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0367_ImplicitlyTypedStackAllocLocal() {
        var text = @"
            [var a\[10\] = 3];
        ";

        var diagnostics = @"
            a stackalloc local cannot be implicitly typed
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0368_InvalidEnumType() {
        var text = @"
            enum A extends [Object] { }
        ";

        var diagnostics = @"
            an enum type can only derive from integral primitives or string
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0369_EnumOverflow() {
        var text = @"
            enum A extends uint8 {
                SomeField = 254,
                G,
                [H]
            }
        ";

        var diagnostics = @"
            'A.H': the enum value is too large to fit in its type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0370_UnbalancedILStack() {
        var text = @"
            [il] {
                dup;
            }
        ";

        var diagnostics = @"
            inline IL block does not have a balanced stack
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0371_UnknownILOpCode() {
        var text = @"
            il {
                [asdf;]
            }
        ";

        var diagnostics = @"
            unknown IL instruction 'asdf'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0372_InvalidILOperandKind() {
        var text = @"
            il noverify {
                [Ldc.I4;]
            }
        ";

        var diagnostics = @"
            IL instruction 'ldc.i4' expects an operand of type 'int32'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0373_InvalidILOperand() {
        var text = @"
            il noverify {
                [add 3;]
            }
        ";

        var diagnostics = @"
            IL instruction 'add' does not expect an operand
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0374_InvalidDirectivePlacement() {
        var text = @"
            int a = 3; [#]if
        ";

        var diagnostics = @"
            preprocessor directives must appear as the first non-whitespace character on a line
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0375_EndifDirectiveExpected() {
        var text = @"
            #if ASDF[]
        ";

        var diagnostics = @"
            #endif directive expected
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0376_UnexpectedDirective() {
        var text = @"
            [#endif]
        ";

        var diagnostics = @"
            unexpected preprocessor directive
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0377_DirectiveFollowsToken() {
        var text = @"
            int a = 3;
            #[define] ASDF
        ";

        var diagnostics = @"
            cannot define/undefine preprocessor symbols after first token in file
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0378_InvalidDirectiveExpression() {
        var text = @"
            #if [3][]
        ";

        var diagnostics = @"
            invalid preprocessor expression
            #endif directive expected
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0379_InvalidImplicitEnum() {
        var text = @"
            enum A extends string {
                [F]
            }
        ";

        var diagnostics = @"
            enum members with a string underlying type must have explicit values
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0380_EnumFieldNoTargetType() {
        var text = @"
            var a = [.A];
        ";

        var diagnostics = @"
            there is no target type for the implicit enum field
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0381_WrongEnumTargetType() {
        var text = @"
            int32 a = [.A];
        ";

        var diagnostics = @"
            cannot infer enum type from implicit enum field
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0382_InvalidGotoCase() {
        var text = @"
            [goto default;]
        ";

        var diagnostics = @"
            a goto is only valid inside a switch statement
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0383_SwitchTypeValueExpected() {
        var text = @"
            class A { }
            switch ([new A()]) { }
        ";

        var diagnostics = @"
            a switch expression or case label must be a primitive
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0384_SwitchExpressionValueExpected() {
        var text = @"
            switch ([null]) { }
        ";

        var diagnostics = @"
            the switch expression must be a value; found 'null'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0385_LabelNotFound() {
        var text = @"
            switch (3) {
                case 1:
                    [goto case 5;]
            }
        ";

        var diagnostics = @"
            no such label 'case 5:' within the scope of the goto statement
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0386_DuplicateCaseLabel() {
        var text = @"
            switch (3) {
                case 1:
                [case 1:]
            }
        ";

        var diagnostics = @"
            the switch statement contains multiple cases with the label value '1'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Error_BU0387_SwitchCaseSubsumed
    // Unreachable currently

    [Fact]
    public void Reports_Error_BU0388_MultipleFileScopedNamespaces() {
        var text = @"
            namespace A;
            namespace [B];
        ";

        var diagnostics = @"
            file can only contain one file-scoped namespace declaration
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0389_FileScopedAndNormalNamespace() {
        var text = @"
            namespace A;
            namespace [B] { }
        ";

        var diagnostics = @"
            file can not contain both file-scoped and normal namespace declarations
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0390_FileScopedNamespaceNotFirstMember() {
        var text = @"
            namespace A { }
            namespace [B];
        ";

        var diagnostics = @"
            file-scoped namespace must precede all other members in a file
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0391_EntryConstructor() {
        var text = @"
            public class [Program] {
                public constructor(int a) { }
                public void Main() { }
            }
        ";

        var diagnostics = @"
            entry point type cannot define instance constructors
        ";

        AssertDiagnostics(text, diagnostics, _writer, script: false);
    }

    [Fact]
    public void Reports_Error_BU0392_StructLayoutCycle() {
        var text = @"
            struct A { public B [b]; }
            struct B { public A [a]; }
            ;
        ";

        var diagnostics = @"
            struct member 'A.b' of type 'B' causes a cycle in the struct layout
            struct member 'B.a' of type 'A' causes a cycle in the struct layout
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0393_InvalidForEachExpression() {
        var text = @"
            for (val in [3]) { }
        ";

        var diagnostics = @"
            for iterator expression must be an array, string, Enumerator or define the iter operator or define the length and [] operators
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0394_LengthMustReturnInt() {
        var text = @"
            public class A {
                public static bool? operator [length](A a) { return true; }
            }
        ";

        var diagnostics = @"
            length operator must return 'int!'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0395_IterMustReturnEnumerator() {
        var text = @"
            public class A {
                public static bool? operator [iter](A a) { return true; }
            }
        ";

        var diagnostics = @"
            iter operator must return 'Enumerator!'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0396_UnexpectedParameterList() {
        var text = @"
            il noverify {
                box int : [(bool)];
            }
        ";

        var diagnostics = @"
            unexpected parameter list (operand is not a method)
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0397_InvalidParameterList() {
        var text = @"
            il noverify {
                call [Math.Sin] : (bool);
            }
        ";

        var diagnostics = @"
            no overload for method 'Sin' matches the parameter list
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0398_NamespaceUnexpected() {
        var text = @"
            namespace A;

            int? [a] = 3;
        ";

        var diagnostics = @"
            namespaces cannot directly contain fields, methods, or statements
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0399_NullErasureOnNonNullableType() {
        var text = @"
            int! a = 3;
            int! b = [a?];
        ";

        var diagnostics = @"
            cannot apply a null erasure operator to an expression with type 'int!' as it is a non-nullable type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0400_NullErasureOnTypeWithNoDefault() {
        var text = @"
            class A { }
            A? a = new A();
            A! b = [a?];
        ";

        var diagnostics = @"
            cannot apply a null erasure operator to an expression with type 'A?' because it has no non-null default value
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0401_NullErasureOnNull() {
        var text = @"
            [null?];
        ";

        var diagnostics = @"
            cannot apply a null erasure operator to a null literal
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0401_NullErasureOnNull2() {
        var text = @"
            [nullptr?];
        ";

        var diagnostics = @"
            cannot apply a null erasure operator to a null literal
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0402_NullBindingRequiresNullable() {
        var text = @"
            int! a = 3;

            if ([a] -> x!) {
            }
        ";

        var diagnostics = @"
            the source expression type of a null-binding contract must be nullable
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0403_NullBindingOnNull() {
        var text = @"
            if ([null] -> x!) {
            }
        ";

        var diagnostics = @"
            cannot create a null-binding contract on a null literal
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0403_NullBindingOnNull2() {
        var text = @"
            if ([nullptr] -> x!) {
            }
        ";

        var diagnostics = @"
            cannot create a null-binding contract on a null literal
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0404_NoHandleTarget() {
        var text = @"
            #handle [A]
            class A { }
            ;
        ";

        var diagnostics = @"
            type 'A' contains no valid handle method
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0405_AmbiguousHandleTarget() {
        var text = @"
            #handle [A]

            using Buckle.CodeAnalysis;

            class A {
                private static void Handler(Message msg, CompilerContext context) { }
                private static void Handler2(Message msg, CompilerContext context) { }
            }
            ;
        ";

        var diagnostics = @"
            type 'A' contains more than one valid handle method
        ";

        AssertDiagnostics(text, diagnostics, _writer,
            references: [Path.Join(Compiler.GetCompilerBaseDirectory(), "Compiler.dll")]
        );
    }

    [Fact]
    public void Reports_Error_BU0406_FunctionCannotContainPointer() {
        var text = @"
            [void(int*)]? a;
        ";

        var diagnostics = @"
            function types cannot contain pointers or function pointers; consider using a function pointer instead
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0407_MethodFunctionMismatch() {
        var text = @"
            void F(int a) { }
            void()? a = [F];
        ";

        var diagnostics = @"
            no overload for 'F' matches function 'void()?'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0408_BadReturnType() {
        var text = @"
            int? F() { return 3; }
            void() a = [F];
        ";

        var diagnostics = @"
            'int? F()' has the wrong return type; expected 'void'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0409_FunctionRefMismatch() {
        var text = @"
            ref int? F(ref int? a) { return ref a; }
            int?(ref int?) a = [F];
        ";

        var diagnostics = @"
            ref mismatch between 'F(ref int?)' and function 'int?(ref int?)'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0410_UnknownCallingConvention() {
        var text = @"
            void()*~\[[asdf]\] a;
        ";

        var diagnostics = @"
            unrecognized calling convention 'asdf'; valid calling conventions are 'stdcall', 'winapi', 'fastcall', 'cdecl', and 'thiscall'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0411_CannotAnnotatePointer() {
        var text = @"
            [int32*?] a;
        ";

        var diagnostics = @"
            cannot use a nullable annotation on a pointer or function pointer type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0412_CannotAnnotateTypeTemplate() {
        var text = @"
            class A<[type?] T> { }
        ";

        var diagnostics = @"
            type template parameters cannot be nullable
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0413_CannotAnnotateTemplate() {
        var text = @"
            class A<type T> {
                public [T!] a;
            }
        ";

        var diagnostics = @"
            cannot use a non-nullable annotation on a template parameter type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0414_DefaultLiteralNoTargetType() {
        var text = @"
            var a = [default];
        ";

        var diagnostics = @"
            there is no target type for the default literal
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0415_TypeWithNoDefault() {
        var text = @"
            class A { }
            A! a = [default];
        ";

        var diagnostics = @"
            cannot use a default literal for type 'A!' because it has no default value
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Warning_BU0416_UnusedUsingDirective() {
        var text = @"
            [using Test;]

            namespace Test { }

            ;
        ";

        var diagnostics = @"
            using directive is unnecessary
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    // ! Error_BU0417_TypeInferenceFailedForOut
    // Currently unreachable?
    // [Fact]
    // public void Reports_Error_BU0417_TypeInferenceFailedForOut() {
    //     var text = @"
    //         F(out var a);

    //         void F(out int a) { a = 3; }
    //     ";

    //     var diagnostics = @"
    //         cannot infer the type of implicitly-typed out data container 'a'
    //     ";

    //     AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    // }

    [Fact]
    public void Reports_Error_BU0418_OutVarAnnotated() {
        var text = @"
            F(out [var?] a);

            void F(out int a) { a = 3; }
        ";

        var diagnostics = @"
            cannot annotate the type of an implicitly typed out data container
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0419_OutUnassigned() {
        var text = @"
            void [F](out int a) { }
        ";

        var diagnostics = @"
            not all code paths assign out parameter 'a'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0420_BadPatternExpression() {
        var text = @"
            void F() {}

            var b = [F()] is int t;
        ";

        var diagnostics = @"
            invalid operand for pattern match; value required, but found 'F()'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0421_CannotAnnotateTypePattern() {
        var text = @"
            int a = 3;

            var b = a is [int?] c;
        ";

        var diagnostics = @"
            cannot use nullable type 'int?' in a pattern; use the underlying type 'int!' or a null-binding contract instead
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0422_PatternCannotHandleTypes() {
        var text = @"
            int a = 3;

            var b = a is [bool] c;
        ";

        var diagnostics = @"
            an expression of type 'int!' cannot be handled by a pattern of type 'bool!'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0423_StructWithNoDefault() {
        var text = @"
            class A { }

            struct B {
                A! a;

                constructor() {
                    a = new ();
                }
            }

            B b = [default];
        ";

        var diagnostics = @"
            cannot use a default literal for struct type 'B!' because it has fields with no default value
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0424_WithExpressionNotAssignment() {
        var text = @"
            int a = 3;

            with ([a]) {
                int b = 5;
            }
        ";

        var diagnostics = @"
            the context expression of a with statement or with expression must be an assignment
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Warning_BU0425_ExitingControlFlowInWith() {
        var text = @"
            int a = 3;

            with (a = 0) {
                [return 3;]
            }
        ";

        var diagnostics = @"
            exiting the with body early will result in the reversals not taking place; consider using a 'with (...) try'
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Reports_Error_BU0426_UnmanagedRequiresStatic() {
        var text = @"
            public class A {
                \[[Unmanaged]\]
                public void M() { }
            }
        ";

        var diagnostics = @"
            'Unmanaged' can only be applied to ordinary static non-abstract, non-virtual methods or static local functions
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0427_UnmanagedCannotBeTemplate() {
        var text = @"
            public class A<type T> {
                \[[Unmanaged]\]
                public static void M() { }
            }
        ";

        var diagnostics = @"
            methods attributed with 'Unmanaged' cannot have template parameters and cannot be declared in a template type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0428_DestructorInStaticClass() {
        var text = @"
            public static class A {
                [destructor]() { }
            }
        ";

        var diagnostics = @"
            static classes cannot contain destructors
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0429_CannotReturnFromDefer() {
        var text = @"
            defer {
                [return;]
            }
        ";

        var diagnostics = @"
            control cannot leave the body of a defer statement
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0430_ScopedWithoutDispose() {
        var text = @"
            {
                [scoped int a = 3;]
            }
        ";

        var diagnostics = @"
            'int': type used in a scoped statement must define a destructor
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0431_ObjectCreationNoTargetType() {
        var text = @"
            var a = [new ()];
        ";

        var diagnostics = @"
            there is no target type for the implicit object creation
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0432_ObjectCreationIllegalTargetType() {
        var text = @"
            int a = [new ()];
        ";

        var diagnostics = @"
            'int' is not a valid type for object creation
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0433_FileScopedClassNotFirstMember() {
        var text = @"
            class A { }
            class [B];
        ";

        var diagnostics = @"
            file-scoped class must precede all other members in a namespace or type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0434_FileScopedClassWithinNonFileScoped() {
        var text = @"
            class A {
                class [B];
            }
        ";

        var diagnostics = @"
            file-scoped class cannot be contained within a non-file-scoped namespace or non-file-scoped class
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Error_BU0435_NoBuildMethod
    // Requires CLI args

    [Fact]
    public void Reports_Error_BU0436_ShebangNotOnFirstLine() {
        var text = @"
            ;
            [#]!asdf
        ";

        var diagnostics = @"
            '#!' must be the first characters on the first line of the file
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0437_AmbiguousTernary() {
        var text = @"
            var a = [true ? (any)1 : (Object)1];
        ";

        var diagnostics = @"
            the type of conditional expression cannot be determined because 'any!' and 'Object!' implicitly convert to one another
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0438_InvalidTernary() {
        var text = @"
            var a = [true ? 1 : null];
        ";

        var diagnostics = @"
            the type of conditional expression cannot be determined because there is no implicit conversion between 'int!' and '<null>'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0439_CannotTakeFunctionPointerOfNonStatic() {
        var text = @"
            class A {
                public static void M() {
                    int a = 3;
                    int F() { return a; }
                    int()* g = &[F];
                }
            }
            ;
        ";

        var diagnostics = @"
            cannot create a function pointer to 'F()' because it is not a static method
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0440_NonPublicParameterlessStructConstructor() {
        var text = @"
            struct A {
                private [constructor]() { }
            }
            ;
        ";

        var diagnostics = @"
            parameterless struct constructors must be 'public'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0441_UnionMustHaveField() {
        var text = @"
            union [A] { }
            ;
        ";

        var diagnostics = @"
            unions must contain at least 1 non-static field
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0441_UnionMustHaveField2() {
        var text = @"
            struct A {
                [union] { }
            }
            ;
        ";

        var diagnostics = @"
            unions must contain at least 1 non-static field
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0442_ClampMustBeNumeric() {
        var text = @"
            var b = [true] >< \[false, true\];
        ";

        var diagnostics = @"
            cannot clamp on type 'bool!'; can only clamp on numeric primitives
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0443_CannotBitCastFromNullable() {
        var text = @"
            int? a = 3;
            decimal b = (decimal&)[a];
        ";

        var diagnostics = @"
            cannot bit cast operand of nullable type 'int?'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0444_CannotBitCastToNullable() {
        var text = @"
            int a = 3;
            decimal? b = ([decimal?]&)a;
        ";

        var diagnostics = @"
           cannot bit cast to nullable type 'decimal?'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0445_UnknownBitCastSize() {
        var text = @"
            A! a = new ();
            decimal b = [(decimal&)a];

            class A { }
        ";

        var diagnostics = @"
           cannot bit cast with 'A!' as it's size is not known at compile time; consider using 'LowLevel.BitCast<type TFrom, type TTo>(TFrom)' instead
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0446_DifferentSizesInBitCast() {
        var text = @"
            int32 a = 3;
            int64 b = [(int64&)a];
        ";

        var diagnostics = @"
           cannot bit cast from 'int32!' to 'int64!' because they don't have the same size
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Warning_BU0447_IgnoringReturnValue() {
        var text = @"
            int F() { return 0; }
            [F()];
        ";

        var diagnostics = @"
           ignoring return value of method 'F()'; consider using a discard assignment if this is intended
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Reports_Error_BU0448_VoidAssignment() {
        var text = @"
            void F() {}
            [_] = F();
        ";

        var diagnostics = @"
           a value of type 'void' may not be assigned
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0449_DiscardTypeInferenceFailed() {
        var text = @"
            [_] = null;
        ";

        var diagnostics = @"
           cannot infer the type of implicitly-typed discard
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0450_FinalizerInStaticClass() {
        var text = @"
            public static class A {
                [finalizer]() { }
            }
        ";

        var diagnostics = @"
            static classes cannot contain finalizers
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0451_ArgumentWrongRefConst() {
        var text = @"
            void M(ref int? a) { }

            void F() {
                const int? a = 3;
                M([ref a]);
            }
        ";

        var diagnostics = @"
            argument 1: cannot pass a reference to a constant to a parameter expecting a reference to a variable
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0452_TupleTooFewElements() {
        var text = @"
            static (int[)] M() {}
        ";

        var diagnostics = @"
            tuple must contain at least 2 elements
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0453_TupleReservedElementNameAnyPosition() {
        var text = @"
            (int [ToString], bool b)? a;
        ";

        var diagnostics = @"
            tuple element name 'ToString' is disallowed
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0454_TupleReservedElementName() {
        var text = @"
            (int a, bool [Item1])? a;
        ";

        var diagnostics = @"
            tuple element name 'Item1' is only allowed at position 1
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0455_TupleDuplicateElementName() {
        var text = @"
            (int a, bool [a])? a;
        ";

        var diagnostics = @"
            'a': tuple element names must be unique
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0456_CannotCreateTuple() {
        var text = @"
            var a = [new (int, bool)(3, true)];
        ";

        var diagnostics = @"
            'new' cannot be used with tuple types; use a tuple literal instead
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0457_InvalidMemberDeclarationToken() {
        var text = @"
            class A {
                [+]
            }
        ";

        var diagnostics = @"
            invalid token '+' in a member declaration
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0458_DirectiveAfterMembers() {
        var text = @"
            namespace B { }

            namespace A {
                class C { }
                [using B;]
            }
        ";

        var diagnostics = @"
            non-alias directive must precede all other non-directive namespace members
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0458_DirectiveAfterMembers2() {
        var text = @"
            namespace B { }

            namespace A {
                class C { }
                [forward B;]
            }
        ";

        var diagnostics = @"
            non-alias directive must precede all other non-directive namespace members
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0459_ExtendedLiteralNoTargetType() {
        var text = @"
            var a = [3s];
        ";

        var diagnostics = @"
            there is no target type for the literal with suffix 's'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0460_NoExtendedLiteralConversion() {
        var text = @"
            int a = [3s];
        ";

        var diagnostics = @"
            type 'int!' has no definition for literals of type 'int!' with the suffix 's'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0461_BadLiteralOperatorReturnType() {
        var text = @"
            class A {
                public static int [literal] s(int num) { return num; }
            }
        ";

        var diagnostics = @"
            the return type for literal operators must match the containing type or be derived from the containing type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0462_LiteralOperatorMustHaveSingleParameter() {
        var text = @"
            class A {
                public static A [literal] s() { return new(); }
            }
        ";

        var diagnostics = @"
            literal operators must have exactly 1 parameter
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0463_BadLiteralOperatorParameterType() {
        var text = @"
            class A {
                public static A [literal] s(A a) { return a; }
            }
        ";

        var diagnostics = @"
            literal operator parameter must be a type represented by a literal
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Warning_BU0464_TransientForEachAssignment() {
        var text = @"
            struct Elem {
                int e;
                constructor(int e) { this.e = e; }
            }

            Elem\[\] arr = { new (10), new (20) };

            for (elem in arr)
                [elem.e] = 10;
        ";

        var diagnostics = @"
            assignment to a for-each iterator local does not modify the element in the source collection
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Reports_Error_BU0465_VoidInTuple() {
        var text = @"
            void F() { }

            var a = ([F()], 3);
        ";

        var diagnostics = @"
            a tuple may not contain a value of type 'void'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Warning_BU0466_StructInefficiencyCache() {
        var text = @"
            struct [A] {
                int8  a0;
                int64  b0;

                int8  a1;
                int64  b1;

                int8  a2;
                int64  b2;

                int8  a3;
                int64  b3;

                int8  a4;
                int64  b4;

                int8  a5;
                int64  b5;

                int8  a6;
            }
        ";

        var diagnostics = @"
            'A': struct crosses an unnecessary cache line; struct layout could be reduced from 104 bytes to 56 bytes by reordering fields
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Reports_Warning_BU0467_StructInefficiencyPadding() {
        var text = @"
            struct [A] {
                int8 a;
                int64 b;
                int8 c;
            }
        ";

        var diagnostics = @"
            'A': struct layout could be reduced from 24 bytes to 16 bytes by reordering fields
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Reports_Warning_BU0467_StructInefficiencyPadding2() {
        var text = @"
            struct packed(4) [A] {
                int8 a;
                int64 b;
                int8 c;
                int64 d;
                int8 e;
            }
        ";

        var diagnostics = @"
            'A': struct layout could be reduced from 28 bytes to 20 bytes by reordering fields
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Reports_Warning_BU0467_StructInefficiencyPadding3() {
        var text = @"
            struct packed(8) [A] {
                int8 a;
                int64 b;
                int8 c;
                int64 d;
                int8 e;
            }
        ";

        var diagnostics = @"
            'A': struct layout could be reduced from 40 bytes to 24 bytes by reordering fields
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Reports_Info_BU0468_StructInefficiency() {
        var text = @"
            struct packed(8) [A] {
                int8 a;
                int64 b;
                int8 c;
                int64 d;
                int64 e;
            }
        ";

        var diagnostics = @"
            'A': struct layout could be reduced from 40 bytes to 32 bytes by reordering fields
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Info);
    }

    [Fact]
    public void Reports_Error_BU0469_InvalidPackedAlignment() {
        var text = @"
            struct packed([3]) A { }
        ";

        var diagnostics = @"
            struct pack alignment must be 1, 2, 4, 8, 16, 32, 64, or 128
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Reports_Error_BU0470_BadEmbeddedStatementDefer() {
        var text = @"
            int a = 10;
            if (true) [defer a = 4;]
        ";

        var diagnostics = @"
            embedded statement cannot be a defer
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0470_BadEmbeddedStatementDefer2() {
        var text = @"
            int a = 10;
            defer [defer a = 4;]
        ";

        var diagnostics = @"
            embedded statement cannot be a defer
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Warning_BU0471_LongTuple() {
        var text = @"
            var a = [(3, 3, 3, 3, 3, 3, 3, 3, 3, 3)];
        ";

        var diagnostics = @"
            long tuple (10 elements); consider using a named struct
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    // ! Error_BU0472_PredefinedTypeNotFound
    // Requires '--nostdlib' command-line argument

    // ! Error_BU0473_InvalidDeclarationExpression
    // Unreachable currently

    // ! Error_BU0474_DeconstructVariableCannotBeRef
    // Unreachable currently, parser catches this first
    // [Fact]
    // public void Reports_Error_BU0474_DeconstructVariableCannotBeRef() {
    //     var text = @"
    //         [ref] var (a, b) = (3, 3);
    //     ";

    //     var diagnostics = @"
    //         a deconstruction variable cannot be declared as a ref local
    //     ";

    //     AssertDiagnostics(text, diagnostics, _writer);
    // }

    [Fact]
    public void Reports_Error_BU0475_TypeInferenceFailedForDeconstruction() {
        var text = @"
            int x = 4;
            (var [a], int b) = [x];
        ";

        var diagnostics = @"
            cannot infer the type of implicitly-typed deconstruction variable 'a'
            type 'int!' has no implicit conversion to a tuple of cardinality 2
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0476_DeconstructWrongCardinality() {
        var text = @"
            [(var a, var b) = (3, 3, 3)];
        ";

        var diagnostics = @"
            cannot deconstruct a tuple of '3' elements into '2' variables
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Error_BU0477_DeconstructTooFewElements
    // Unreachable currently

    [Fact]
    public void Reports_Error_BU0478_InvalidReverseParameter() {
        var text = @"
            class A {
                void M() { }
                [reverse] (a) { }
            }
            ;
        ";

        var diagnostics = @"
            reverse clause cannot take a parameter because the target method returns void
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0479_ReverseRefMismatch() {
        var text = @"
            class A {
                int M() { return 1; }
                [reverse] (ref int a) { }
            }
            ;
        ";

        var diagnostics = @"
            ref mismatch between 'A.M()' and parameter 'ref int! a'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0480_RefReverseMustHaveIdentityConversion() {
        var text = @"
            class A {
                ref int M(ref int a) { return ref a; }
                reverse ([ref decimal] a) { }
            }
            ;
        ";

        var diagnostics = @"
            the reverse clause parameter must be of type 'int!' because it is being assigned by reference
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0481_ReversibleCannotBeRef() {
        var text = @"
            class A {
                ref int [M](ref int a) { return ref a; }
                state(int) { return 3; }
                reverse (int a) { }
            }
            ;
        ";

        var diagnostics = @"
            a method with a state clause cannot return by reference
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0482_StateClauseWithoutReverseClause() {
        var text = @"
            class A {
                void [M]() { }
                state(int) { return 3; }
            }
            ;
        ";

        var diagnostics = @"
            a method with a state clause must have a reverse clause
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0483_UseOfUnassignedField() {
        var text = @"
            class A {
                A! a;

                constructor() {
                    var b = [a];
                    a = new ();
                }
            }
            ;
        ";

        var diagnostics = @"
            use of unassigned field 'A.a'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0484_FieldNoDefiniteAssignment() {
        var text = @"
            class A {
                int! [a];
            }
            ;
        ";

        var diagnostics = @"
            cannot declare a class field without an initializer or definite constructor assignment with type 'int!' because it is non-nullable
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0485_LowLevelDefaultOutsideLowLevelContext() {
        var text = @"
            int a = [lowlevel default];
        ";

        var diagnostics = @"
            cannot use a lowlevel default literal outside of a lowlevel context
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0486_NoInitOnNonNullable() {
        var text = @"
            [int a];
        ";

        var diagnostics = @"
            non-nullable globals and const or final locals must have an initializer
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0487_NoNewTypeVar() {
        var text = @"
            class A<type T> {
                T t = [new ()];
            }
            ;
        ";

        var diagnostics = @"
            cannot create an instance of the type 'type! T' because it does not have the constructor constraint
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0488_FieldNoDefiniteAssignmentStruct() {
        var text = @"
            class C { }
            struct A {
                C! [a];
            }
            ;
        ";

        var diagnostics = @"
            cannot declare a struct field without definite constructor assignment with type 'C!' because it has no default value
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0489_LowLevelFieldInNonLowLevelType() {
        var text = @"
            class A {
                lowlevel [int a];
            }
            ;
        ";

        var diagnostics = @"
            cannot declare a lowlevel field inside of a non-lowlevel type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0490_NullableReceiverArray() {
        var text = @"
            var? a = new int\[10\];
            [a\[0\]] = 4;
        ";

        var diagnostics = @"
            cannot access arrays through a nullable receiver; consider using a null assert or conditional access
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0491_NullableReceiverCall() {
        var text = @"
            class A {
                public void M() { }
            }

            void MyFunc(A? a) {
                [a.M]();
            }
        ";

        var diagnostics = @"
            cannot call methods through a nullable receiver; consider using a null assert or conditional access
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0492_NullableReceiverIndex() {
        var text = @"
            var? a = ""test"";
            var b = [a\[0\]];
        ";

        var diagnostics = @"
            cannot index a nullable receiver; consider using a null assert or conditional access
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0493_ReverseDoesNotMatchState() {
        var text = @"
            class A {
                public static int M(int p) {
                    return p;
                } state(bool) {
                    return p > 4;
                } [reverse] {
                }
            }
            ;
        ";

        var diagnostics = @"
            reverse clause must have a parameter that matches the type of the state clause
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0494_UndefinedToken() {
        var text = @"
            reverse [a];
        ";

        var diagnostics = @"
            undefined token 'a'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0495_TokenAlreadyDeclared() {
        var text = @"
            class A {
                public static void M() { }
                    reverse { }
            }

            reversible T: A.M();
            reversible [T]: A.M();
        ";

        var diagnostics = @"
            a token with the name 'T' has already been declared in this scope
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0496_ReversibleExpressionNotReversible() {
        var text = @"
            reversible T: [3];
        ";

        var diagnostics = @"
            the target expression of a reversible expression must be a call to a reversible method
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0497_ReverseDeferExpressionNotReversible() {
        var text = @"
            reverse defer [3];
        ";

        var diagnostics = @"
            the target expression of a reverse defer statement must be a call to a reversible method
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0498_InvalidCommit() {
        var text = @"
            [commit;]
        ";

        var diagnostics = @"
            commit statements can only be used within a with statement
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0499_MissingDeconstruct() {
        var text = @"
            int x = 4;
            (int a, int b) = [x];
        ";

        var diagnostics = @"
            type 'int!' has no implicit conversion to a tuple of cardinality 2
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0500_DeconstructRequiresExpression() {
        var text = @"
            (int a, int b) = [null];
        ";

        var diagnostics = @"
            deconstruct assignment requires an expression with a type on the right-hand-side
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0501_AmbiguousDeconstruct() {
        var text = @"
            class A {
                public static implicit operator (int, int)(A _) {
                    return (0, 0);
                }
                public static implicit operator (bool, bool)(A _) {
                    return (false, false);
                }
            }
            var x = new A();
            (var [a], var [b]) = [x];
        ";

        var diagnostics = @"
            cannot infer the type of implicitly-typed deconstruction variable 'a'
            cannot infer the type of implicitly-typed deconstruction variable 'b'
            deconstruction of type 'A!' is ambiguous; consider explicitly typing deconstruction variables
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0502_ExpectedVerbatimLiteral() {
        var text = @"
            var [@] = 3;
        ";

        var diagnostics = @"
            expected identifier after verbatim specifier: @
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0502_ExpectedVerbatimLiteral2() {
        var text = @"
            var [@@] = 3;
        ";

        var diagnostics = @"
            expected identifier after verbatim specifier: @@
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Warning_BU0503_UnnecessaryLowLevelDefaultLiteral() {
        var text = @"
            lowlevel {
                int a = [lowlevel default];
            }
        ";

        var diagnostics = @"
            lowlevel default literal is unnecessary because the type 'int!' has a default value; consider using a regular default literal
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Reports_Warning_BU0504_UnnecessaryLowLevelDefaultExpression() {
        var text = @"
            lowlevel {
                var a = [lowlevel default(int)];
            }
        ";

        var diagnostics = @"
            lowlevel default expression is unnecessary because the type 'int!' has a default value; consider using a regular default expression
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Reports_Error_BU0505_InvalidBufferCreation() {
        var text = @"
            var a = [new Buffer<int>()];
        ";

        var diagnostics = @"
            buffer creation must have exactly 1 or 2 arguments
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0506_InvalidRefKindInBufferCreation() {
        var text = @"
            void Func() {
                int a = 3;
                var b = new Buffer<int>([ref a]);
            }
        ";

        var diagnostics = @"
            arguments in buffer creation cannot be by-reference
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0507_OmittedArgumentInBufferCreation() {
        var text = @"
            var a = new Buffer<int>([], 4);
        ";

        var diagnostics = @"
            arguments in buffer creation cannot be omitted
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0508_InvalidBufferCreationArgument() {
        var text = @"
            var a = new Buffer<int>(10, [10]);
        ";

        var diagnostics = @"
            second argument in buffer creation must be an initializer list
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Warning_BU0509_LocalFunctionUsingEntryPointName() {
        var text = @"
            void [Main](int _args) {

            }
        ";

        var diagnostics = @"
            local function uses the entry point name but is not treated as the entry point because it does not have the correct signature
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Reports_Error_BU0510_ArgumentWrongConst() {
        var text = @"
            class A {
                public int f = 0;
            }

            void Func(A a) { }

            const a = new A();
            Func([a]);
        ";

        var diagnostics = @"
            argument 1: cannot pass a constant to a parameter expecting a variable
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0511_CantChangeConstOnOverride() {
        var text = @"
            class A {
                public virtual const void M() { }
            }

            class B extends A {
                public override void [M]() { }
            }

            ;
        ";

        var diagnostics = @"
            'B.M()': member must be marked 'const' when overriding inherited member 'A.M()' because it is marked 'const'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Warning_BU0512_DifferentConstOnOverride() {
        var text = @"
            class A {
                public virtual void M() { }
            }

            class B extends A {
                public override const void [M]() { }
            }

            ;
        ";

        var diagnostics = @"
            'B.M()': member is marked 'const' but overridden member 'A.M()' is not
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Reports_Error_BU0513_CantChangeConstOnOverrideParameter() {
        var text = @"
            class A {
                public virtual void M(const int a) { }
            }

            class B extends A {
                public override void M(int [a]) { }
            }

            ;
        ";

        var diagnostics = @"
            'B.M(int!)': parameter 'a' must be marked 'const' when overriding inherited member 'A.M(const int!)' because the corresponding parameter is marked 'const'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Warning_BU0514_DifferentConstOnOverrideParameter() {
        var text = @"
            class A {
                public virtual void M(int _a) { }
            }

            class B extends A {
                public override void M(const int [_a]) { }
            }

            ;
        ";

        var diagnostics = @"
            'B.M(const int!)': parameter '_a' is marked 'const' but the corresponding parameter on overridden member 'A.M(int!)' is not
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Reports_Error_BU0515_CannotCreateEntryType() {
        var text = @"
            class Program;

            void Main() {
                var p = [new Program()];
            }
        ";

        var diagnostics = @"
            invalid object creation; cannot construct the type containing the entry point
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0516_NonNullableReceiver() {
        var text = @"
            class A {
                public int a = 0;
            }

            var a = new A();
            [a?.a] = 10;
        ";

        var diagnostics = @"
            cannot use a conditional field access because the receiver is not nullable; consider using a regular field access
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0517_NonNullableReceiverArray() {
        var text = @"
            var a = new int\[10\];
            [a?\[0\]] = 10;
        ";

        var diagnostics = @"
            cannot use a conditional array access because the receiver is not nullable; consider using a regular array access
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0518_NonNullableReceiverCall() {
        var text = @"
            class A {
                public void M() { }
            }

            var a = new A();
            [a?.M]();
        ";

        var diagnostics = @"
            cannot use a conditional call because the receiver is not nullable; consider using a regular call
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0519_NonNullableReceiverIndex() {
        var text = @"
            var a = ""test"";
            var b = [a?\[0\]];
        ";

        var diagnostics = @"
            cannot use a conditional indexer because the receiver is not nullable; consider using a regular indexer
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0520_CannotNullCheckNonNull() {
        var text = @"
            int a = 3;
            bool b = [a is null];
        ";

        var diagnostics = @"
            cannot perform an 'is null' check on an operand of type 'int!' because it is a non-nullable type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0521_NullableReceiverProperty() {
        var text = @"
            Buffer<int>? a = {1, 2, 3};
            var b = [a.Length];
        ";

        var diagnostics = @"
            cannot access properties through a nullable receiver; consider using a null assert or conditional access
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0522_NonNullableReceiverProperty() {
        var text = @"
            Buffer<int> a = {1, 2, 3};
            var b = [a?.Length];
        ";

        var diagnostics = @"
            cannot use a conditional property access because the receiver is not nullable; consider using a regular property access
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Reports_Error_BU0523_SameFullNameAggAgg
    // Requires references (i.e. command-line args)

    // ! Reports_Warning_BU0524_DuplicateReference
    // Requires references (i.e. command-line args)

    // ! Reports_Warning_BU0525_DuplicateAssembly
    // Unreachable currently

    [Fact]
    public void Reports_Error_BU0526_CannotCreateInterface() {
        var text = @"
            interface A { }
            var a = [new A()];
        ";

        var diagnostics = @"
            cannot create an instance of the interface 'A'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Warning_BU0527_SealedInSealed() {
        var text = @"
            class A {
                public virtual void M() { }
            }
            sealed class B extends A {
                public sealed override void [M]() { }
            }
            ;
        ";

        var diagnostics = @"
            'B.M': sealed member declared in sealed type; no different than non-sealed override
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Reports_Warning_BU0528_NullBinaryEquality() {
        var text = @"
            int? a = 3;
            bool b = [a == null];
        ";

        var diagnostics = @"
            null checks should use the 'is' or 'isnt' operator
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Reports_Error_BU0529_CycleInInterfaceInheritance() {
        var text = @"
            interface [A] implements B { }
            interface [B] implements A { }
            ;
        ";

        var diagnostics = @"
            inherited interface 'B' causes a cycle in the interface hierarchy of 'A'
            inherited interface 'A' causes a cycle in the interface hierarchy of 'B'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0530_InconsistentAccessibilityInterface() {
        var text = @"
            class Outer {
                private interface A { }
                public interface [B] implements A { }
            }
            ;
        ";

        var diagnostics = @"
            inconsistent accessibility: interface 'B' is less accessible than interface 'A'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0531_DuplicateInterfaceInInterfaceList() {
        var text = @"
            interface A { }
            class B implements A, [A] { }
            ;
        ";

        var diagnostics = @"
            'A' is already listed in the interface list
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0532_StaticClassInterfaceImpl() {
        var text = @"
            interface A { }
            static class B implements [A] { }
            ;
        ";

        var diagnostics = @"
            'B': static classes cannot implement interfaces
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0533_NonInterfaceInInterfaceList() {
        var text = @"
            class B implements [int] { }
            ;
        ";

        var diagnostics = @"
            type 'int' in interface list is not an interface
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0534_ConversionWithInterface() {
        var text = @"
            interface A { }
            class B {
                public static implicit operator [B?](A a) { return null; }
            }
            ;
        ";

        var diagnostics = @"
            'B.op_Implicit(A!)': user-defined conversions to or from an interface are not allowed
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0535_AbstractConversionNotInvolvingContainedType() {
        var text = @"
            interface A<type T> {
                static abstract implicit operator [T](int a);
            }
            ;
        ";

        var diagnostics = @"
            user-defined conversion in an interface must convert to or from a type template parameter on the enclosing type constrained to the enclosing type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0536_ConversionNotInvolvingContainedType() {
        var text = @"
            class A {
                public static implicit operator [int](int a) { return a; }
            }
            ;
        ";

        var diagnostics = @"
            user-defined conversion must convert to or from the enclosing type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0537_IdentityConversion() {
        var text = @"
            class A {
                public static implicit operator [A](A a) { return a; }
            }
            ;
        ";

        var diagnostics = @"
            user-defined conversion cannot convert a type to itself
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0538_ConversionWithBase() {
        var text = @"
            class A {
                public static implicit operator [Object](A a) { return a; }
            }
            ;
        ";

        var diagnostics = @"
            'A.op_Implicit(A!)': user-defined conversions to or from a base type are not allowed
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0539_ConversionWithDerived() {
        var text = @"
            class B extends A { }
            class A {
                public static implicit operator [B](A a) { return (B)a; }
            }
            ;
        ";

        var diagnostics = @"
            'A.op_Implicit(A!)': user-defined conversions to or from a derived type are not allowed
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0540_DuplicateInterfaceWithTupleNamesInBaseList() {
        var text = @"
            interface A<type T> { }
            class [B] implements A<(int a, int b)>, A<(int c, int d)> { }
            ;
        ";

        var diagnostics = @"
            'A<(int c, int d)>' is already listed in the interface list on type 'B' with different tuple element names, as 'A<(int a, int b)>'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Error_BU0541_DuplicateInterfaceWithDifferencesInBaseList
    // Not sure how to trigger this
    // On second look, this should be unreachable until we add more TypeCompareKind ignore options, but right now
    // its only tuples with have a specific diagnostic, and array sizes which never appear in a base list
    // [Fact]
    // public void Reports_Error_BU0541_DuplicateInterfaceWithDifferencesInBaseList() {
    //     var text = @"

    //         ;
    //     ";

    //     var diagnostics = @"
    //         'A.op_Implicit(A!)': user-defined conversions to or from a derived type are not allowed
    //     ";

    //     AssertDiagnostics(text, diagnostics, _writer);
    // }

    [Fact]
    public void Reports_Error_BU0542_DefaultInterfaceImplementation() {
        var text = @"
            interface A {
                void [M]() { }
            }
            ;
        ";

        var diagnostics = @"
            interface members cannot define an implementation
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0543_InterfacesCantContainConstructors() {
        var text = @"
            interface A {
                [constructor]() { }
            }
            ;
        ";

        var diagnostics = @"
            interfaces cannot contain constructors
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0544_OnlyClassesCanContainFinalizers() {
        var text = @"
            interface A {
                [finalizer]() { }
            }
            ;
        ";

        var diagnostics = @"
            only class types can contain finalizers
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0544_OnlyClassesCanContainFinalizers2() {
        var text = @"
            struct A {
                [finalizer]() { }
            }
            ;
        ";

        var diagnostics = @"
            only class types can contain finalizers
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0545_InterfacesCantContainFields() {
        var text = @"
            interface A {
                [int a];
            }
            ;
        ";

        var diagnostics = @"
            interfaces cannot contain fields
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0546_InterfacesCantContainConversionOrEqualityOperators() {
        var text = @"
            interface A {
                static bool operator [==](A left, A right);
                static bool operator [!=](A left, A right);
            }
            ;
        ";

        var diagnostics = @"
            conversion, equality, or inequality operators declared in interfaces must be abstract
            conversion, equality, or inequality operators declared in interfaces must be abstract
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0547_ExplicitImplementationOfOperatorsMustBeStatic() {
        var text = @"
            interface A<type T> where { T implements A<T>; } {
                static abstract bool operator ==(T left, T right);
                static abstract bool operator !=(T left, T right);
            }

            class B implements [A<B>] {
                bool A<B>.operator [[==]] (B left, B right) { return false; }
                static bool A<B>.operator != (B left, B right) { return false; }
            }
            ;
        ";

        var diagnostics = @"
            'B' does not implement interface member 'A.op_Equality(B!, B!)'
            'B.A<B>.op_Equality(B!, B!)' in explicit interface declaration is not found among members of the interface that can be implemented
            explicit implementation of a user-defined operator 'B.A<B>.op_Equality(B!, B!)' must be declared static
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Error_BU0548_ExplicitInterfaceImplementationInNonClassOrStruct
    // Not sure this is reachable right now
    // On second look, I believe this is only reachable in discriminated unions which we don't have an equivalent for
    // [Fact]
    // public void Reports_Error_BU0548_ExplicitInterfaceImplementationInNonClassOrStruct() {
    //     var text = @"

    //         ;
    //     ";

    //     var diagnostics = @"
    //         'A.op_Implicit(A!)': user-defined conversions to or from a derived type are not allowed
    //     ";

    //     AssertDiagnostics(text, diagnostics, _writer);
    // }

    [Fact]
    public void Reports_Error_BU0549_ExplicitInterfaceImplementationNotInterface() {
        var text = @"
            class A {
                void [int].B() { }
            }
            ;
        ";

        var diagnostics = @"
            'int' in explicit interface declaration is not an interface
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0550_ClassDoesntImplementInterface() {
        var text = @"
            interface A {
                void B();
            }
            class C {
                void [A].B() { }
            }
            ;
        ";

        var diagnostics = @"
            'C.A.B': containing type does not implement interface 'A'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0551_ExplicitInterfaceMemberReturnTypeMismatch() {
        var text = @"
            interface A {
                void B();
            }
            class B implements [A] {
                int A.[B]() { return 1; }
            }
            ;
        ";

        var diagnostics = @"
            'B' does not implement interface member 'A.B()'
            'B.A.B()': return type must be 'void' to match implemented member 'A.B()'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Error_BU0552_ExplicitInterfaceMemberTypeMismatch
    // We don't have non-method interface members
    // [Fact]
    // public void Reports_Error_BU0552_ExplicitInterfaceMemberTypeMismatch() {
    //     var text = @"

    //         ;
    //     ";

    //     var diagnostics = @"
    //         'A.op_Implicit(A!)': user-defined conversions to or from a derived type are not allowed
    //     ";

    //     AssertDiagnostics(text, diagnostics, _writer);
    // }

    [Fact]
    public void Reports_Error_BU0553_InterfaceMemberNotFound() {
        var text = @"
            interface A { }
            class C implements A {
                void A.[B]() { }
            }
            ;
        ";

        var diagnostics = @"
            'C.A.B()' in explicit interface declaration is not found among members of the interface that can be implemented
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0554_ImplBadTupleNames() {
        var text = @"
            interface A {
                (int a, int b) B();
            }
            class B implements A {
                (int c, int d) A.[B]() { return (1, 2); }
            }
            ;
        ";

        var diagnostics = @"
            the tuple element names in the signature of method 'B.A.B()' must match the tuple element names of interface method 'A.B()' (including on the return type)
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Error_BU0555_ExplicitImplCollisionOnRefOut
    // Unsure how to trigger this
    // [Fact]
    // public void Reports_Error_BU0555_ExplicitImplCollisionOnRefOut() {
    //     var text = @"

    //         ;
    //     ";

    //     var diagnostics = @"
    //         'A.op_Implicit(A!)': user-defined conversions to or from a derived type are not allowed
    //     ";

    //     AssertDiagnostics(text, diagnostics, _writer);
    // }

    [Fact]
    public void Reports_Error_BU0556_DuplicateExplicitImpl() {
        var text = @"
            interface A {
                void B();
            }
            class [C] implements A {
                void A.B() { }
                void A.[B]() { }
            }
            ;
        ";

        var diagnostics = @"
            'A.B()' is explicitly implemented more than once
            type 'C' already defines a member called 'A.B' with the same parameter types
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0557_UnimplementedInterfaceMember() {
        var text = @"
            interface A {
                void B();
            }
            class B implements [A] { }
            ;
        ";

        var diagnostics = @"
            'B' does not implement interface member 'A.B()'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0558_UnifyingInterfaceInstantiations() {
        var text = @"
            interface A<type T> { }
            class [C]<type T1, type T2> implements A<T1>, A<T2> { }
            ;
        ";

        var diagnostics = @"
            'C<type! T1, type! T2>' cannot implement both 'A<type T1>' and 'A<type T2>' because they may unify for some type template parameter substitutions
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Error_BU0559_MostSpecificImplementationIsNotFound
    // Unsure how to trigger this
    // [Fact]
    // public void Reports_Error_BU0559_MostSpecificImplementationIsNotFound() {
    //     var text = @"

    //         ;
    //     ";

    //     var diagnostics = @"
    //     ";

    //     AssertDiagnostics(text, diagnostics, _writer);
    // }

    // ! Error_BU0560_ImplicitImplementationOfInaccessibleInterfaceMember
    // Unsure how to trigger this (might require another accessibility like internal)
    // [Fact]
    // public void Reports_Error_BU0560_ImplicitImplementationOfInaccessibleInterfaceMember() {
    //     var text = @"
    //         ;
    //     ";

    //     var diagnostics = @"
    //         ;
    //     ";

    //     AssertDiagnostics(text, diagnostics, _writer);
    // }

    [Fact]
    public void Reports_Error_BU0561_InterfaceImplementedByUnmanagedCallersOnlyMethod() {
        var text = @"
            interface A {
                abstract static void B();
            }
            class C implements A {
                \[Unmanaged\]
                public static void [B]() { }
            }
            ;
        ";

        var diagnostics = @"
            'Unmanaged' method 'C.B()' cannot implement interface member 'A.B()' in type 'C'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0562_ImplBadConstraints() {
        var text = @"
            interface A {
                void B<type T>() where { T has default; };
            }
            class C implements A {
                public void [B]<type T>() { }
            }
            ;
        ";

        var diagnostics = @"
            the constraints for type template parameter 'T' of method 'C.B<type! T>()' must match the constraints for type template parameter 'T' of interface method 'A.B<type! T>()'; consider using an explicit interface implementation instead
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0563_CloseUnimplementedInterfaceMemberStatic() {
        var text = @"
            interface A {
                void B();
            }
            class C implements [A] {
                public static void B() { }
            }
            ;
        ";

        var diagnostics = @"
            'C' does not implement instance interface member 'A.B()'; 'C.B()' cannot implement the interface member because it is static
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0564_CloseUnimplementedInterfaceMemberNotStatic() {
        var text = @"
            interface A {
                static abstract void B();
            }
            class C implements [A] {
                public void B() { }
            }
            ;
        ";

        var diagnostics = @"
            'C' does not implement static interface member 'A.B()'; 'C.B()' cannot implement the interface member because it is not static
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0565_CloseUnimplementedInterfaceMemberNotPublic() {
        var text = @"
            interface A {
                void B();
            }
            class C implements [A] {
                void B() { }
            }
            ;
        ";

        var diagnostics = @"
            'C' does not implement interface member 'A.B()'; 'C.B()' cannot implement the interface member because it is not public
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0566_CloseUnimplementedInterfaceMemberWrongRefReturn() {
        var text = @"
            interface A {
                ref int B();
            }
            class C implements [A] {
                public int B() { return 3; }
            }
            ;
        ";

        var diagnostics = @"
            'C' does not implement interface member 'A.B()'; 'C.B()' cannot implement 'A.B()' because it does not have matching return by reference
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Error_BU0567_CloseUnimplementedInterfaceMemberOperatorMismatch
    // Not sure how to trigger this
    // [Fact]
    // public void Reports_Error_BU0567_CloseUnimplementedInterfaceMemberOperatorMismatch() {
    //     var text = @"
    //         ;
    //     ";

    //     var diagnostics = @"
    //         ;
    //     ";

    //     AssertDiagnostics(text, diagnostics, _writer);
    // }

    [Fact]
    public void Reports_Error_BU0568_CloseUnimplementedInterfaceMemberWrongReturnType() {
        var text = @"
            interface A {
                int B();
            }
            class C implements [A] {
                public void B() { }
            }
            ;
        ";

        var diagnostics = @"
            'C' does not implement interface member 'A.B()'; 'C.B()' cannot implement 'A.B()' because it does not have the matching return type of 'int!'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0569_AbstractAttributeClass() {
        var text = @"
            \[System.[Attribute]\]
            class A { }
            ;
        ";

        var diagnostics = @"
             cannot apply attribute class 'Attribute' because it is abstract
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0570_NotAnAttributeClass() {
        var text = @"
            \[[A]\]
            class A { }
            ;
        ";

        var diagnostics = @"
            'A' is not an attribute class
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0571_InvalidMultilineString() {
        var text = @"
var text = """"""
[asdf]
    """""";
        ";

        var diagnostics = @"
            all lines must start with the same whitespace as the closing line of the multiline string; place the closing quotations on a non-isolated line if this is intentional
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0572_DefaultConstraintFailed() {
        var text = @"
            class A<type T> where { T has default; } { }
            var a = new [A<string>]();
        ";

        var diagnostics = @"
            the type 'string!' must have a default value in order to use it as parameter 'T' in the template type or method 'A<type! T>'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Warning_BU0573_AssignmentToSelf() {
        var text = @"
            int a = 3;
            [a = a];
        ";

        var diagnostics = @"
            assignment made to same variable; did you mean to assign something else?
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Reports_Error_BU0574_InsufficientStack() {
        const int N = 10000;

        var sb = new StringBuilder();
        for (var i = 0; i < N; i++)
            sb.Append("class A{\n");

        for (var i = 0; i < N; i++)
            sb.Append("}\n");

        var diagnostics = @"
            expression is too long or complex to compile
        ";

        AssertDiagnostics(sb.ToString(), diagnostics, _writer, checkLocations: false);
    }

    [Fact]
    public void Reports_Error_BU0574_InsufficientStack2() {
        const int N = 10000;

        var sb = new StringBuilder();
        for (var i = 0; i < N; i++)
            sb.Append("namespace ns {\n");

        for (var i = 0; i < N; i++)
            sb.Append("}\n");

        var diagnostics = @"
            expression is too long or complex to compile
        ";

        AssertDiagnostics(sb.ToString(), diagnostics, _writer, checkLocations: false);
    }

    [Fact]
    public void Reports_Error_BU0574_InsufficientStack3() {
        const int N = 10000;

        var sb = new StringBuilder();
        int i;

        for (i = 0; i < N; i++) {
            sb.Append("(a + ");
            sb.Append(i.ToString(System.Globalization.CultureInfo.InvariantCulture));
            sb.Append(')');
            sb.Append(" * ");
            sb.Append("(a -");
            sb.Append(i.ToString(System.Globalization.CultureInfo.InvariantCulture));
            sb.Append(") * ");
        }

        sb.Append("(a + ");
        sb.Append(i.ToString(System.Globalization.CultureInfo.InvariantCulture));
        sb.Append(')');

        var text = $@"
            int a = 1;
            return {sb};
        ";

        var diagnostics = @"
            expression is too long or complex to compile
        ";

        AssertDiagnostics(text, diagnostics, _writer, checkLocations: false);
    }

    [Fact]
    public void Reports_Error_BU0575_NonPrimitiveTemplate() {
        var text = @"
            class A<[T T]> { }
            ;
        ";

        var diagnostics = @"
            template parameter underlying type must be 'type' or a primitive
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0575_NonPrimitiveTemplate2() {
        var text = @"
            class A<[Object T]> { }
            ;
        ";

        var diagnostics = @"
            template parameter underlying type must be 'type' or a primitive
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0576_ConstraintFailedToEvaluate() {
        var text = @"
            class A<int? a> where { a! == 3; } { }
            var a = new [A<null>]();
        ";

        var diagnostics = @"
            template constraint on 'A<int? a>' fails to evaluate ('a! == 3')
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Error_BU0577_BadAbstractStaticMemberAccess
    // We don't support static implemented interface members yet
    // [Fact]
    // public void Reports_Error_BU0577_BadAbstractStaticMemberAccess() {
    //     var text = @"
    //         class A<int? a> where { a! == 3; } { }
    //         var a = new [A<null>]();
    //     ";

    //     var diagnostics = @"
    //         template constraint fails to evaluate ('a! == 3')
    //     ";

    //     AssertDiagnostics(text, diagnostics, _writer);
    // }

    [Fact]
    public void Reports_Error_BU0578_IgnoringRequiredReturnValue() {
        var text = @"
            class A {
                \[MustUseReturnValue\]
                public static bool M() { return false; }
            }
            [A.M()];
        ";

        var diagnostics = @"
            ignoring return value of method 'A.M()' with 'MustUseReturnValue' attribute
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0579_MustUseReturnValueAttributeOnVoid() {
        var text = @"
            class A {
                \[[MustUseReturnValue]\]
                public static void M() { }
            }
            ;
        ";

        var diagnostics = @"
            'MustUseReturnValue' can only be applied to methods returning a value
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0580_GetOrSetExpected() {
        var text = @"
            class A {
                property int a { [if] }
            }
            ;
        ";

        var diagnostics = @"
            a get or set accessor expected
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ? Parser doesn't allow pointer types in this position currently
    // [Fact]
    // public void Reports_Error_BU0581_PointerTypeInPatternMatch() {
    //     var text = @"
    //         int a = 3;
    //         bool b = a is [int*] p;
    //     ";

    //     var diagnostics = @"
    //         patterns are not permitted for pointer types
    //     ";

    //     AssertDiagnostics(text, diagnostics, _writer);
    // }

    [Fact]
    public void Reports_Error_BU0582_TemplateRecursionWithCause() {
        var text = @"
            public sealed class A<int M> {
                A<M + 1>? [a] = null;
            }
            var a = new A<10>();
        ";

        var diagnostics = @"
            'A<int! M>' -> 'A<522>': template instantiation depth exceeds maximum; recurse caused by field 'A.a'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Warning_BU0583_UnnecessaryCompileTimeExpression() {
        var text = @"
            constexpr int local = [$10];
        ";

        var diagnostics = @"
            compile-time expression is unnecessary as the target expression is already a compile-time constant
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Reports_Error_BU0584_IncorrectCompoundOperatorArgs() {
        var text = @"
            class A {
                public void operator [+=]() { }
            }
            ;
        ";

        var diagnostics = @"
            overloaded compound assignment operator '+=' takes 1 parameter
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0585_OperatorMustReturnVoid() {
        var text = @"
            class A {
                public int operator [+=](A a) { return 0; }
            }
            ;
        ";

        var diagnostics = @"
            the return type for assignment operators must be void
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0586_OperatorMustBePublic() {
        var text = @"
            class A {
                void operator [+=](A a) { }
            }
            ;
        ";

        var diagnostics = @"
            user-defined operator 'A.op_AdditionAssignment(A!)' must be declared public
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0587_OperatorCantHaveTemplates() {
        var text = @"
            class A {
                public void operator<type T> [+=](A a) { }
            }
            ;
        ";

        var diagnostics = @"
            user-defined operator 'A.op_AdditionAssignment<type! T>(A!)' cannot have template parameters
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0588_InvalidTypeOf() {
        var text = @"
            class A { }
            return [typeof(A?)];
        ";

        var diagnostics = @"
            the typeof operator cannot be used on a nullable reference type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0588_InvalidTypeOf2() {
        var text = @"
            using H = A;
            class A { }
            return [typeof(H?)];
        ";

        var diagnostics = @"
            the typeof operator cannot be used on a nullable reference type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0588_InvalidTypeOf3() {
        var text = @"
            using H = A?;
            class A { }
            return [typeof(H)];
        ";

        var diagnostics = @"
            the typeof operator cannot be used on a nullable reference type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0589_ReverseMethodInEnum() {
        var text = @"
            enum A {
                public void M() { } state(int) { return 0; } [reverse](int p) { }
            }
        ";

        var diagnostics = @"
            enum methods cannot have a reverse clause
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0590_AttributeUsageOnNonAttributeClass() {
        var text = @"
            using System;

            \[[AttributeUsage](AttributeTargets.All)\]
            class A { }
        ";

        var diagnostics = @"
            attribute 'AttributeUsage' is only valid on classes derived from Attribute
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0591_DuplicateAttribute() {
        var text = @"
            using System;

            \[AttributeUsage(AttributeTargets.All, AllowMultiple: false)\]
            class A extends Attribute { }

            \[A\]
            \[[A]\]
            class B { }
        ";

        var diagnostics = @"
            duplicate 'A' attribute
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0592_AttributeOnBadSymbolType() {
        var text = @"
            using System;

            \[AttributeUsage(AttributeTargets.Method)\]
            class A extends Attribute { }

            \[[A]\]
            class B { }
        ";

        var diagnostics = @"
            attribute 'A' is not valid on this declaration type; it is only valid on 'method' declarations
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Reports_Error_BU0593_ModuleEmitFailure
    // Only reported is exceedingly rare cases where depending on another module that has bad types

    [Fact]
    public void Reports_Error_BU0594_InvalidAttributeParamType() {
        var text = @"
            using System;

            class A extends Attribute {
                public constructor(A a) { }
                public constructor() { }
            }
            \[[A](new A())\]
            class B { }
            ;
        ";

        var diagnostics = @"
            attribute constructor parameter 'a' has type 'A!', which is not a valid attribute parameter type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0595_BadAttributeArgument() {
        var text = @"
            class A extends System.Attribute {
                public constructor(int a) { }
            }
            \[A([B.M()])\]
            class B {
                public static int M() { return 0; }
            }
            ;
        ";

        var diagnostics = @"
            an attribute argument must be a constant expression, typeof expression, or array creation expression of an attribute parameter type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0596_UnmanagedCannotBeCalledDirectly() {
        var text = @"
            class A {
                \[Unmanaged\]
                public static void M() { }

                public static void M2() {
                    [M()];
                }
            }
            ;
        ";

        var diagnostics = @"
            'A.M()' is attributed with 'Unmanaged' and cannot be called directly; obtain an unmanaged function pointer to this method
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0597_DuplicateBehaviorSpecifier() {
        var text = @"
            void MyFunc() pure [pure] { }
            ;
        ";

        var diagnostics = @"
            behavior specifier 'pure' has already been applied to this item
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0598_MemoizeRequiresPureSpecifier() {
        var text = @"
            static void MyFunc() [memoize] { }
            ;
        ";

        var diagnostics = @"
            behavior specifier 'memoize' can only be used with the behavior specifier 'pure'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0599_InvalidBehaviorSpecifier() {
        var text = @"
            class A {
                constructor() [pure] { }
            }
            ;
        ";

        var diagnostics = @"
            behavior specifier 'pure' is not valid for this item
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0600_CannotAllocateInNoAllocContext() {
        var text = @"
            class A { }

            void F() noalloc {
                var a = [new A()];
            }
            ;
        ";

        var diagnostics = @"
            cannot allocate a new object in a 'noalloc' context
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0600_CannotAllocateInNoAllocContext2() {
        var text = @"
            void F() noalloc {
                var a = [new int\[10\]];
            }
            ;
        ";

        var diagnostics = @"
            cannot allocate a new object in a 'noalloc' context
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0600_CannotAllocateInNoAllocContext3() {
        var text = @"
            void F() noalloc {
                var a = [""test""];
            }
            ;
        ";

        var diagnostics = @"
            cannot allocate a new object in a 'noalloc' context
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0600_CannotAllocateInNoAllocContext4() {
        var text = @"
            void F() noalloc {
                var a = [{ 1, 2, 3 }];
            }
            ;
        ";

        var diagnostics = @"
            cannot allocate a new object in a 'noalloc' context
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0600_CannotAllocateInNoAllocContext5() {
        var text = @"
            void F() noalloc {
                var a = [{ 1: 1, 2: 2, 3: 3 }];
            }
            ;
        ";

        var diagnostics = @"
            cannot allocate a new object in a 'noalloc' context
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0600_CannotAllocateInNoAllocContext6() {
        var text = @"
            void F() noalloc {
                var a = [new int\[1\] { 1 }];
            }
            ;
        ";

        var diagnostics = @"
            cannot allocate a new object in a 'noalloc' context
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0601_InvalidCallInSpecifierContext() {
        var text = @"
            void F() noalloc {
                [G]();
            }
            void G() { }
            ;
        ";

        var diagnostics = @"
            cannot call method 'G()' in the current context because it is not marked 'noalloc'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0601_InvalidCallInSpecifierContext2() {
        var text = @"
            void F() pure {
                [G]();
            }
            void G() { }
            ;
        ";

        var diagnostics = @"
            cannot call method 'G()' in the current context because it is not marked 'pure'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0601_InvalidCallInSpecifierContext3() {
        var text = @"
            void F() nothrow {
                [G]();
            }
            void G() { }
            ;
        ";

        var diagnostics = @"
            cannot call method 'G()' in the current context because it is not marked 'nothrow'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }


    [Fact]
    public void Reports_Error_BU0601_InvalidCallInSpecifierContext4() {
        var text = @"
            class A {
                public static A operator +(A left, A right) {
                    return left;
                }
            }

            void M() nothrow {
                var a = [new A() + new A()];
            }
        ";

        var diagnostics = @"
            cannot call method 'A.op_Addition(A!, A!)' in the current context because it is not marked 'nothrow'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0601_InvalidCallInSpecifierContext5() {
        var text = @"
            class A {
                public static A operator +(A left) {
                    return left;
                }
            }

            void M() nothrow {
                var a = [+new A()];
            }
        ";

        var diagnostics = @"
            cannot call method 'A.op_UnaryPlus(A!)' in the current context because it is not marked 'nothrow'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0601_InvalidCallInSpecifierContext6() {
        var text = @"
            class A {
                public void operator +=(int o) { }
            }

            void M() nothrow {
                var a = new A();
                [a += 0];
            }
        ";

        var diagnostics = @"
            cannot call method 'A.op_AdditionAssignment(int!)' in the current context because it is not marked 'nothrow'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0601_InvalidCallInSpecifierContext7() {
        var text = @"
            class A {
                public void operator ++() { }
            }

            void M() nothrow {
                var a = new A();
                [a ++];
            }
        ";

        var diagnostics = @"
            cannot call method 'A.op_IncrementAssignment()' in the current context because it is not marked 'nothrow'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0602_ImpureWriteInPureContext() {
        var text = @"
            class A {
                static string a = ""test"";
                void M() pure {
                    [a] = ""test"";
                }
            }
            ;
        ";

        var diagnostics = @"
            cannot write to a member of a reference type in a method marked as 'pure'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0603_ImpureReadInPureContext() {
        var text = @"
            class A {
                int a = 0;
                int M() pure {
                    return [a];
                }
            }
            ;
        ";

        var diagnostics = @"
            cannot read from a mutable member of a reference type in a method marked as 'pure'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0604_ThrowInNoThrowContext() {
        var text = @"
            void F() nothrow {
                [throw] new System.Exception();
            }
            ;
        ";

        var diagnostics = @"
            cannot throw an uncaught exception in a 'nothrow' context
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0605_PureMethodCannotHaveReverse() {
        var text = @"
            class A {
                void [M]() pure {
                } reverse {
                }
            }
            ;
        ";

        var diagnostics = @"
            method marked as 'pure' cannot have a reverse clause
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0606_CantChangeSpecifierOnOverride() {
        var text = @"
            class A {
                public virtual void M() pure { }
            }

            class B extends A {
                public override void [M]() { }
            }

            ;
        ";

        var diagnostics = @"
            'B.M()': member must be marked 'pure' when overriding inherited member 'A.M()' because it is marked 'pure'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Warning_BU0607_DifferentSpecifierOnOverride() {
        var text = @"
            class A {
                public virtual void M() { }
            }

            class B extends A {
                public override void [M]() pure { }
            }

            ;
        ";

        var diagnostics = @"
            'B.M()': member is marked 'pure' but overridden member 'A.M()' is not
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Reports_Error_BU0608_ThisDownCastInConstructor() {
        var text = @"
            class A {
                public constructor() {
                    var v = [(B)this];
                }
            }

            class B extends A { }

            ;
        ";

        var diagnostics = @"
            cannot downcast 'this' to derived type 'B!' in a constructor
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0608_ThisDownCastInConstructor2() {
        var text = @"
            class A {
                public constructor() {
                    var v = [this is B b];
                }
            }

            class B extends A { }

            ;
        ";

        var diagnostics = @"
            cannot downcast 'this' to derived type 'B!' in a constructor
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0608_ThisDownCastInConstructor3() {
        var text = @"
            class A {
                public constructor() {
                    var v = [this as B];
                }
            }

            class B extends A { }

            ;
        ";

        var diagnostics = @"
            cannot downcast 'this' to derived type 'B!' in a constructor
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Warning_BU0609_PotentialUninitializedObjectLeak() {
        var text = @"
            class A {
                int a;

                public constructor() {
                    [Call()];
                    a = 0;
                }

                public void Call() { }
            }

            ;
        ";

        var diagnostics = @"
            call potentially leaks uninitialized object state
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Reports_Error_BU0610_PotentialThrowInNoThrowContext() {
        var text = @"
            void F() nothrow {
                var a = new int\[10\];
                var b = [a\[0\]];
            }
            ;
        ";

        var diagnostics = @"
            expression potentially throws; cannot throw an uncaught exception in a 'nothrow' context
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0610_PotentialThrowInNoThrowContext2() {
        var text = @"
            void F() nothrow {
                var a = new Buffer<int>(10);
                var b = [a\[0\]];
            }
            ;
        ";

        var diagnostics = @"
            expression potentially throws; cannot throw an uncaught exception in a 'nothrow' context
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0610_PotentialThrowInNoThrowContext3() {
        var text = @"
            void F() nothrow {
                var a = ""test"";
                var b = [a\[0\]];
            }
            ;
        ";

        var diagnostics = @"
            expression potentially throws; cannot throw an uncaught exception in a 'nothrow' context
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0610_PotentialThrowInNoThrowContext4() {
        var text = @"
            class A {
                public int a = 0;
            }

            void F() nothrow {
                var? a = new A();
                var b = [a!].a;
            }
            ;
        ";

        var diagnostics = @"
            expression potentially throws; cannot throw an uncaught exception in a 'nothrow' context
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0610_PotentialThrowInNoThrowContext5() {
        var text = @"
            void F() nothrow {
                int32 a = 0;
                uint8 b = [(uint8)a];
            }
            ;
        ";

        var diagnostics = @"
            expression potentially throws; cannot throw an uncaught exception in a 'nothrow' context
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0610_PotentialThrowInNoThrowContext6() {
        var text = @"
            void F() nothrow {
                var a = 3;
                var b = [3 / a];
            }
            ;
        ";

        var diagnostics = @"
            expression potentially throws; cannot throw an uncaught exception in a 'nothrow' context
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Warning_BU0611_UnnecessaryTryStatement() {
        var text = @"
            [try {
                int a = 0;
            } catch { }]
            ;
        ";

        var diagnostics = @"
            try statement is unnecessary as no statements within it can throw
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    // ! Reports_Warning_BU0612_FailedToEmitMetadataAttribute
    // Requires command-line arguments (--nostdlib)

    // ! Reports_Warning_BU0613_FailedToEmitAttribute
    // Requires command-line arguments (--nostdlib)

    [Fact]
    public void Reports_Error_BU0614_CompileTimeTemplateMustBeType() {
        var text = @"
            class A<[int $B]> { }
            ;
        ";

        var diagnostics = @"
            compile-time template parameter must have an underlying type of 'type!'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Warning_BU0615_UnnecessaryTemplateSpecialization() {
        var text = @"
            class A<type $B> { }

            A<[template int]> a = new();
        ";

        var diagnostics = @"
            template specialization is unnecessary because the target is marked as compile-time only
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    // ! Reports_Error_BU0616_CannotTemplateSpecializeType
    // Requires referencing a dummy DLL without template metadata

    [Fact]
    public void Reports_Error_BU0617_BufferNoDefaultValue() {
        var text = @"
            class A { }
            [Buffer<A!>]? a;
        ";

        var diagnostics = @"
            cannot use a Buffer with element type 'A!' outside of a lowlevel context because it has no default value
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0618_ConstructorConstraintFailed() {
        var text = @"
            class A<type T> where { T has constructor; } { }

            class B {
                private constructor(int a) { }
            }

            var a = new [A<B>]();
        ";

        var diagnostics = @"
            the type 'B!' must have a public parameterless constructor in order to use it as parameter 'T' in the template type or method 'A<type! T>'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Error_BU0619_ConditionalOnInterfaceMethod
    // The following require references as we don't expose a source definition for Conditional attribute
    // [Fact]
    // public void Reports_Error_BU0619_ConditionalOnInterfaceMethod() {
    //     var text = @"
    //         interface A {
    //             \[[System.Diagnostics.Conditional(""DEBUG"")]\]
    //             void M();
    //         }
    //         ;
    //     ";

    //     var diagnostics = @"
    //         the 'Conditional' attribute is not valid on interface members
    //     ";

    //     AssertDiagnostics(text, diagnostics, _writer);
    // }

    // [Fact]
    // public void Reports_Error_BU0620_ConditionalOnOverride() {
    //     var text = @"
    //         class A {
    //             public virtual void M() { }
    //         }

    //         class B extends A {
    //             \[[System.Diagnostics.Conditional(""DEBUG"")]\]
    //             public override void M() { }
    //         }
    //         ;
    //     ";

    //     var diagnostics = @"
    //         the 'Conditional' attribute is not valid on 'B.M()' because it is an override method
    //     ";

    //     AssertDiagnostics(text, diagnostics, _writer);
    // }

    // [Fact]
    // public void Reports_Error_BU0621_ConditionalOnSpecialMethod() {
    //     var text = @"
    //         class B {
    //             \[[System.Diagnostics.Conditional(""DEBUG"")]\]
    //             finalizer() { }
    //         }
    //         ;
    //     ";

    //     var diagnostics = @"
    //         the 'Conditional' attribute is not valid on 'B.Finalize()' because it is an override method
    //     ";

    //     AssertDiagnostics(text, diagnostics, _writer);
    // }

    // [Fact]
    // public void Reports_Error_BU0622_ConditionalMustReturnVoid() {
    //     var text = @"
    //         class B {
    //             \[[System.Diagnostics.Conditional(""DEBUG"")]\]
    //             int M() { return 0; }
    //         }
    //         ;
    //     ";

    //     var diagnostics = @"
    //         the 'Conditional' attribute is not valid on 'B.M()' because its return type is not void
    //     ";

    //     AssertDiagnostics(text, diagnostics, _writer);
    // }

    // [Fact]
    // public void Reports_Error_BU0623_ConditionalWithOutParam() {
    //     var text = @"
    //         class B {
    //             \[[System.Diagnostics.Conditional(""DEBUG"")]\]
    //             void M(out int a = 0) { }
    //         }
    //         ;
    //     ";

    //     var diagnostics = @"
    //         the 'Conditional' attribute is not valid on 'B.M(out int!)' because it has an out parameter
    //     ";

    //     AssertDiagnostics(text, diagnostics, _writer);
    // }

    // [Fact]
    // public void Reports_Error_BU0624_ConditionalOnLocalFunction() {
    //     var text = @"
    //         void M() {
    //             \[[System.Diagnostics.Conditional(""DEBUG"")]\]
    //             void l() { }
    //         }
    //         ;
    //     ";

    //     var diagnostics = @"
    //         local function 'l()' must be 'static' in order to use the 'Conditional' attribute
    //     ";

    //     AssertDiagnostics(text, diagnostics, _writer);
    // }

    // [Fact]
    // public void Reports_Error_BU0625_ConditionalOnNonAttributeClass() {
    //     var text = @"
    //         \[[System.Diagnostics.Conditional(""DEBUG"")]\]
    //         class A { }
    //         ;
    //     ";

    //     var diagnostics = @"
    //         attribute 'System.Diagnostics.Conditional' is only valid on methods or attribute classes
    //     ";

    //     AssertDiagnostics(text, diagnostics, _writer);
    // }

    [Fact]
    public void Reports_Error_BU0626_MemoizeRequiresStatic() {
        var text = @"
            class A {
                void M() pure [memoize] { }
            }
            ;
        ";

        var diagnostics = @"
            methods marked with 'memoize' must be static
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0627_MemoizeDisallowsPointers() {
        var text = @"
            class A {
                static void [M](int* ptr) pure memoize { }
            }
            ;
        ";

        var diagnostics = @"
            methods marked with 'memoize' cannot have pointer types in their signature
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0628_MemoizeDisallowsRef() {
        var text = @"
            class A {
                static ref int [M]() pure memoize { }
            }
            ;
        ";

        var diagnostics = @"
            methods marked with 'memoize' cannot have ref parameters or return by-reference
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0629_InlineILInPureContext() {
        var text = @"
            void M() pure {
                [il] {
                }
            }
        ";

        var diagnostics = @"
            cannot use inline IL inside of a 'pure' context
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // ! Reports_Error_BU0630_NoTypeDef
    // Requires references

    // ! Reports_Error_BU0631_NoTypeDefFromModule
    // Requires references

    [Fact]
    public void Reports_Error_BU0632_PropertyWithNoAccessor() {
        var text = @"
            class A {
                property int [a] { }
            }
            ;
        ";

        var diagnostics = @"
            'A.a': property must have at least one accessor
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0633_AutoPropertyCannotBeRefReturning() {
        var text = @"
            class A {
                property ref int [a] { get => ref field; }
            }
            ;
        ";

        var diagnostics = @"
            auto-implemented properties cannot return by reference
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0634_RefPropertyMustHaveGetAccessor() {
        var text = @"
            class A {
                property ref int [[a]] { set => [field = value]; }
            }
            ;
        ";

        var diagnostics = @"
            auto-implemented properties cannot return by reference
            properties which return by reference must have a get accessor
            must return by-reference in a method with a reference return type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0635_RefPropertyCannotHaveSetAccessor() {
        var text = @"
            class A {
                property ref int [a] { get => ref field; [set] => [field = value]; }
            }
            ;
        ";

        var diagnostics = @"
            auto-implemented properties cannot return by reference
            properties which return by reference cannot have set accessors
            must return by-reference in a method with a reference return type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0636_RefProperty() {
        var text = @"
            class A {
                public property int a => 3;
            }
            var a = new A();
            ref int b = ref [a.a];
        ";

        var diagnostics = @"
            a non ref-returning property may not be used as an out or ref value
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0637_AssignmentConstProperty() {
        var text = @"
            class A {
                public property int a => 3;
            }
            var a = new A();
            [a.a] = 4;
        ";

        var diagnostics = @"
            property 'A.a' cannot be assigned to
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // TODO Accessor modifiers
    // [Fact]
    // public void Reports_Error_BU0638_InaccessibleSetter() {
    //     var text = @"
    //         class A {
    //             public property int a { get => field; private set => field = value; }
    //         }
    //         var a = new A();
    //         [a.a] = 4;
    //     ";

    //     var diagnostics = @"
    //         the property 'A.a' cannot be used in this context because the set accessor is inaccessible
    //     ";

    //     AssertDiagnostics(text, diagnostics, _writer);
    // }

    [Fact]
    public void Reports_Error_BU0639_PropertyLacksGet() {
        var text = @"
            class A {
                public property int a { set => field = value; } = 0;
            }
            var a = new A();
            var b = [a.a];
        ";

        var diagnostics = @"
            the property 'A.a' cannot be used in this context because it lacks the get accessor
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // TODO Accessor modifiers
    // [Fact]
    // public void Reports_Error_BU0640_InaccessibleGetter() {
    //     var text = @"
    //         class A {
    //             public property int a { get => field; private set => field = value; }
    //         }
    //         var a = new A();
    //         [a.a] = 4;
    //     ";

    //     var diagnostics = @"
    //         the
    //     ";

    //     AssertDiagnostics(text, diagnostics, _writer);
    // }

    [Fact]
    public void Reports_Error_BU0641_OrRequiresResultType() {
        var text = @"
            int M() { return 0; }

            [M() or return];
        ";

        var diagnostics = @"
            'or' expressions require an operand of type 'Result<type! T, type! E>!'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0642_OrRequiresResultTypeInContainingMember() {
        var text = @"
            void M() {
                [E() or return];
            }

            Result<int, int> E() { return Result<int, int>.Success(40); }

            ;
        ";

        var diagnostics = @"
            'or return' expression requires the containing member to have a return type of 'Result<int, int>!' or a Result type with the same second template argument 'int!'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0643_CannotUnrollNonRange() {
        var text = @"
            for (c in ""str"") [unroll] ;
        ";

        var diagnostics = @"
            only range for loops can use the 'unroll' specifier
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0644_UnrollRequiresCompileTimeRange() {
        var text = @"
            var end = 10;
            for (c in [0..<end]) unroll ;
        ";

        var diagnostics = @"
            range must be compile-time to use the 'unroll' specifier
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0645_RangeCannotUseIndexLocal() {
        var text = @"
            for (i, [idx] in 0..<10) ;
        ";

        var diagnostics = @"
            range for loops cannot use an index local
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0646_UseOfUnassignedOutParameter() {
        var text = @"
            void M(out int a) {
                int b = [a];
                a = 10;
            }
        ";

        var diagnostics = @"
            use of unassigned out parameter 'a'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0647_PropertyNoDefiniteAssignment() {
        var text = @"
            class A {
                property int [a] { get => field; }
            }
            ;
        ";

        var diagnostics = @"
            cannot declare a class property without an initializer or definite constructor assignment with type 'int!' because it is non-nullable
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0648_PropertyNoDefiniteAssignmentStruct() {
        var text = @"
            class C { }
            struct A {
                property C! [a] { get => field; }
            }
            ;
        ";

        var diagnostics = @"
            cannot declare a struct property without definite constructor assignment with type 'C!' because it has no default value
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0649_DefaultValueCannotReferenceLaterParameter() {
        var text = @"
            void M(int a = [b] + 1, int b = 0) { }
            ;
        ";

        var diagnostics = @"
            default parameter value for 'a' cannot reference later parameter 'b'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0650_DefaultValueCannotReferenceParameter() {
        var text = @"
            void M(int a = [a]) { }
            ;
        ";

        var diagnostics = @"
            default parameter value for 'a' cannot reference itself
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0651_DefaultValueCannotReferenceLocals() {
        var text = @"
            void M(int a = [G()]) { }
            int G() { return 1; }
            ;
        ";

        var diagnostics = @"
            default parameter value for 'a' cannot reference local function 'G()'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0652_PropertyCantHaveVoidType() {
        var text = @"
            class A {
                property void [a] => null;
            }
            ;
        ";

        var diagnostics = @"
            'A.a': property cannot have void type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0653_InvalidCompileTimeExpressionState() {
        var text = @"
            int a = 3;
            int b = [$a];
        ";

        var diagnostics = @"
            'a': cannot reference runtime state in a compile-time expression
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0654_CompileTimeExpressionThrew() {
        var text = @"
            void M() {
                throw new System.Exception();
            }
            [$M()];
        ";

        var diagnostics = @"
            expression threw an uncaught exception when evaluating at compile time
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Info_BU0655_CompileTimeExpressionThrew() {
        var text = @"
            void M() {
                throw new System.Exception();
            }
            [$?M()];
        ";

        var diagnostics = @"
            expression threw an uncaught exception when evaluating at compile time; code will be executed at runtime
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Info);
    }

    [Fact]
    public void Reports_Error_BU0656_InvalidCompileTimeExpressionWithReason() {
        var text = @"
            static int M() { return 0; }
            var a = [$(&M)()];
        ";

        var diagnostics = @"
            expression is not computable at compile time; reason:
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0657_InvalidCompileTimeExpressionStack() {
        var text = @"
            void M() {
                M();
            }
            [$M()];
        ";

        var diagnostics = @"
            evaluation of compile-time expression caused stack overflow
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Info_BU0658_InvalidCompileTimeExpressionStack() {
        var text = @"
            void M() {
                M();
            }
            [$?M()];
        ";

        var diagnostics = @"
            evaluation of compile-time expression caused stack overflow; code will be executed at runtime
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Info);
    }

    [Fact]
    public void Reports_Error_BU0659_InvalidEntryTypeAttribute() {
        var text = @"
            \[Belte.EntryType\]
            class [A] { }
            ;
        ";

        var diagnostics = @"
            'A' cannot use the 'EntryType' attribute because it contains no methods with an entry point signature
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Warning_BU0660_UnusedParameter() {
        var text = @"
            void M(int [a]) { }
        ";

        var diagnostics = @"
            'M(int!)': unused parameter 'a'
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Reports_Warning_BU0660_UnusedParameter2() {
        var text = @"
            class A {
                void M(int [a]) { }
            }
            ;
        ";

        var diagnostics = @"
            'A.M(int!)': unused parameter 'a'
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Reports_Warning_BU0661_UnnecessaryParameterDiscard() {
        var text = @"
            void M(int a) {
                [_ = a];
                int [b] = a;
            }
        ";

        var diagnostics = @"
            unnecessary parameter discard as parameter 'a' is used elsewhere
            local 'b' is unused
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Reports_Warning_BU0661_UnnecessaryParameterDiscard2() {
        var text = @"
            class A {
                void M(int a) {
                    [_ = a];
                    int [b] = a;
                }
            }
            ;
        ";

        var diagnostics = @"
            unnecessary parameter discard as parameter 'a' is used elsewhere
            local 'b' is unused
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Reports_Warning_BU0662_UnusedLocal() {
        var text = @"
            void M() {
                int [a] = 3;
            }
        ";

        var diagnostics = @"
            local 'a' is unused
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Reports_Warning_BU0663_LocalCouldBeConst() {
        var text = @"
            void M(int p) {
                int [a] = 3 * p;
                int [b] = a;
            }
        ";

        var diagnostics = @"
            local 'a' could be marked 'const'
            local 'b' is unused
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Reports_Warning_BU0663_LocalCouldBeConst2() {
        var text = @"
            class A {
                public int field = 0;
            }

            void M() {
                var [a] = new A();
                const [b] = a.field;
            }
        ";

        var diagnostics = @"
            local 'a' could be marked 'const'
            local 'b' is unused
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Reports_Warning_BU0664_LocalCouldBeFinal() {
        var text = @"
            class A {
                public int field = 0;
            }

            void M() {
                var [a] = new A();
                a.field++;
            }
        ";

        var diagnostics = @"
            local 'a' could be marked 'final'
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Reports_Warning_BU0665_LocalCouldBeConstExpr() {
        var text = @"
            void M() {
                int [a] = 3;
                int [b] = a;
            }
        ";

        var diagnostics = @"
            local 'a' could be marked 'constexpr'
            local 'b' is unused
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Reports_Error_BU0666_NullBindingOnConstant() {
        var text = @"
            const int? a = 3;

            if (a -> [x]!) ;
        ";

        var diagnostics = @"
            null-binding target must be marked as constant if the source expression is constant
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0667_FinalAndVariable() {
        var text = @"
            final var [a] = 3;
        ";

        var diagnostics = @"
            cannot mark a data container as both final and variable
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0668_ConstExprAndVariable() {
        var text = @"
            constexpr var [a] = 3;
        ";

        var diagnostics = @"
            cannot mark a data container as both constant expression and variable
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0669_PointerCannotBeConst() {
        var text = @"
            const int* [p] = nullptr;
        ";

        var diagnostics = @"
            symbol 'p' cannot be marked as constant because it has a pointer type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0669_PointerCannotBeConst2() {
        var text = @"
            const [p] = (int*)0;
        ";

        var diagnostics = @"
            symbol 'p' cannot be marked as constant because it has a pointer type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0669_PointerCannotBeConst3() {
        var text = @"
            class A {
                const int* [p] = nullptr;
            }
            ;
        ";

        var diagnostics = @"
            symbol 'A.p' cannot be marked as constant because it has a pointer type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0669_PointerCannotBeConst4() {
        var text = @"
            class A {
                const property int* [p] => nullptr;
            }
            ;
        ";

        var diagnostics = @"
            symbol 'A.p' cannot be marked as constant because it has a pointer type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0670_PointerCannotBeConstParameter() {
        var text = @"
            void M(const int* [p]) { }
        ";

        var diagnostics = @"
            parameter 'p' cannot be marked as constant because it has a pointer type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0670_PointerCannotBeConstParameter2() {
        var text = @"
            void M(const int* [p] = nullptr) { }
        ";

        var diagnostics = @"
            parameter 'p' cannot be marked as constant because it has a pointer type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0671_ArgumentWrongConstExpr() {
        var text = @"
            void M(constexpr int a) { }
            int a = 3;
            M([a]);
        ";

        var diagnostics = @"
            argument 1: parameter requires a compile-time constant argument
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0672_ConstraintFailedToEvaluateWithSuggestion() {
        var text = @"
            class A<int T> where { T != 0; } {
                public static void M<int T2>([A<T2> a]) { }
            }
            ;
        ";

        var diagnostics = @"
            template constraint on 'A<int! T>' fails to evaluate ('T != 0') and could not be proven by the substituted constraints
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0673_NonTemplateTypeCannotHaveConstraints() {
        var text = @"
            class A [where] { } { }
            ;
        ";

        var diagnostics = @"
            non-template types cannot have constraints
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0674_CompileTimeExpressionInConstraint() {
        var text = @"
            class A<type T> where { [$true]; } { }
            ;
        ";

        var diagnostics = @"
            cannot use a compile time expression in a constraint clause
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0675_IdentityPattern() {
        var text = @"
            class A { }
            A a = new A();
            bool b = a is [A] c;
        ";

        var diagnostics = @"
            pattern type is identical to the expression type; pattern always succeeds
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0676_FloatOverflow() {
        var text = @"
            var x = [1.7976931348623157E+309];
        ";

        var diagnostics = @"
            floating-point constant '1.7976931348623157E+309' is too large
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0677_FieldInitRefNonStatic() {
        var text = @"
            class A {
                int a = 0;
                int b = [a];
            }
            ;
        ";

        var diagnostics = @"
            a field initializer cannot reference non-static member 'A.a'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0678_PreprocessorDirectiveExpected() {
        var text = @"
            #[asdf]
        ";

        var diagnostics = @"
            preprocessor directive expected
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0679_EndOfPreprocessorLineExpected() {
        var text = @"
            #if D [']
            int a = 3;
            #endif
        ";

        var diagnostics = @"
            single-line comment or end-of-line expected
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0680_CannotUseOuterByRef() {
        var text = @"
            int? a = 3; ref int? b = ref a; ref int? F() { return ref [b]; }
        ";

        var diagnostics = @"
            cannot use captured data container 'b' by-reference inside of a local function
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0680_CannotUseOuterByRef2() {
        var text = @"
            void M(ref int p) {
                ref int F() {
                    return ref [p];
                }
            }
        ";

        var diagnostics = @"
            cannot use captured data container 'p' by-reference inside of a local function
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0681_CannotEmitCompileTimeType() {
        var text = @"
            [Code?] MyFunc() { return null; }
        ";

        var diagnostics = @"
            cannot emit type 'Code'; it is a compile-time type only
        ";

        AssertDiagnostics(text, diagnostics, _writer, references: []);
    }

    [Fact]
    public void Reports_Error_BU0681_CannotEmitCompileTimeType2() {
        var text = @"
            [Location?] MyFunc() { return null; }
        ";

        var diagnostics = @"
            cannot emit type 'Location'; it is a compile-time type only
        ";

        AssertDiagnostics(text, diagnostics, _writer, references: []);
    }

    [Fact]
    public void Reports_Error_BU0682_InsertMustHaveCodeConstant() {
        var text = @"
            int a = 3;
            $insert([a]);
        ";

        var diagnostics = @"
            insert statement requires a compile-time constant of type 'Code'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0683_CannotInsertNonExpandParameter() {
        var text = @"
            void MyFunc(constexpr Code p) {
                $insert([p]);
            }
        ";

        var diagnostics = @"
            cannot insert code from parameter 'p' because 'MyFunc(constexpr Code!)' is not marked 'expand'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0684_ExpandRequiresStatic() {
        var text = @"
            class A {
                void MyFunc() [expand] { }
            }
            ;
        ";

        var diagnostics = @"
            methods marked with 'expand' must be static
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0685_NotAllPathsReturnExpand() {
        var text = @"
            class A {
                public static int MyFunc() expand {
                }
            }

            [A.MyFunc()];
        ";

        var diagnostics = @"
            not all code paths for expansion method return a value
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0686_CodeStringMustBeStatement() {
        var text = @"
            $codestr([""return 3; return 5;""]);
        ";

        var diagnostics = @"
            code string must represent a single statement
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0687_ExecExpressionMustBeCall() {
        var text = @"
            _ = $exec([3]);
        ";

        var diagnostics = @"
            exec expression must be an ordinary static non-template method call with compile-time constant arguments
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0688_InvalidExecType() {
        var text = @"
            class A {
                public static A M() { return new A(); }
            }

            _ = [$exec(A.M())];
        ";

        var diagnostics = @"
            exec expression must result in a primitive type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0689_TypeStringMustBeTypeDecl() {
        var text = @"
            _ = $type([""3;""]);
        ";

        var diagnostics = @"
            type string must represent a single type declaration
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0690_ExecExpressionFailed() {
        var text = @"
            public static class Program {
                public static void Main() {
                    [$exec(A.SomeFunc())];
                }
            }

            public static class A {
                public static void SomeFunc() {
                    int a = [true];
                }
            }
        ";

        var diagnostics = @"
            exec expression failed to execute due to errors in method 'A.SomeFunc()'
            cannot convert from type 'bool!' to 'int!'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0691_CycleInExec() {
        var text = @"
            public static class Program {
                public static void Main() {
                    [$exec(SomeFunc())];
                }

                public static void SomeFunc() {
                    int a = [true];
                }
            }
        ";

        var diagnostics = @"
            cycle in exec expression; exec expression depends on 'Program' which it is contained in
            cannot convert from type 'bool!' to 'int!'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0692_LateIdentifierMustBeInExpand() {
        var text = @"
            int a = [`b];
        ";

        var diagnostics = @"
            late-bound identifier names can only appear within methods marked 'expand'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0693_LateIdentifierNoTargetType() {
        var text = @"
            public class A {
                public static void M() expand {
                    var a = [`b];
                }
            }
            ;
        ";

        var diagnostics = @"
            there is no target type for the late-bound identifier name
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0694_LateIdentifierMustBeLocalOrParameter() {
        var text = @"
            public class A {
                public static void M() expand {
                    int a = [`b];
                }
            }
            void b() {
                A.M();
            }
            ;
        ";

        var diagnostics = @"
            late-bound identifier name must refer to a parameter or local; 'b' is a method
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0695_LateIdentifierMustBeMatchType() {
        var text = @"
            public class A {
                public static void M() expand {
                    int a = [`b];
                }
            }
            void F() {
                bool b = true;
                A.M();
            }
            ;
        ";

        var diagnostics = @"
            late-bound identifier name must refer to a parameter or local with the target type 'int!'; late-bound identifier name refers to a symbol with type 'bool!'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0696_LateIdentifierMustBeNonRefAndVariable() {
        var text = @"
            public class A {
                public static void M() expand {
                    int a = [`b];
                }
            }
            void F() {
                final int b = 3;
                A.M();
            }
            ;
        ";

        var diagnostics = @"
            late-bound identifier name must refer to a by-value variable
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0697_DiagnosticExpressionRequiresTarget() {
        var text = @"
            var a = [$warning(""test"")];
        ";

        var diagnostics = @"
            non-isolated diagnostic expression must be followed by an expression
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0698_AliasMethodMustBeStatic() {
        var text = @"
            [using M = A.M;]

            public class A {
                public void M() {}
            }
            ;
        ";

        var diagnostics = @"
            cannot alias method 'A.M()' because it is not static
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0699_TemplateNotAllowedAlias() {
        var text = @"
            using M = A.M<int>;

            public class A {
                public static void M<type T>() {}
            }

            [M<int>]();
        ";

        var diagnostics = @"
            the alias 'M' cannot be used with template arguments because it targets an already constructed method group
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0700_BadExceptionType() {
        var text = @"
            try {

            } catch ([int] a) {
            }
        ";

        var diagnostics = @"
            the type caught must be derived from 'System.Exception'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0701_ForwardOutsideNamespace() {
        var text = @"
            [forward A;]
            namespace A { }
        ";

        var diagnostics = @"
            forward directives must be within a namespace declaration
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0702_NoAliasHereForward() {
        var text = @"
            namespace D {
                forward static [B] = A;

                public static class A { }
            }
            ;
        ";

        var diagnostics = @"
            a 'forward static' directive cannot be used to declare an alias
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0703_DuplicateForward() {
        var text = @"
            namespace A {
                forward B;
                forward [B];
            }
            namespace B { }
            ;
        ";

        var diagnostics = @"
            the forward directive for 'B' appeared previously in this namespace
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0704_BadForwardNamespace() {
        var text = @"
            namespace B {
                forward [A];
                class A { }
            }
            ;
        ";

        var diagnostics = @"
            a 'forward' directive can only be applied to namespaces; 'A' is a type not a namespace; consider a 'forward static' directive instead
        ";

        AssertDiagnostics(text, diagnostics, _writer, script: false);
    }

    [Fact]
    public void Reports_Error_BU0705_BadForwardStaticType() {
        var text = @"
            namespace C {
                forward static [A];
                struct A { }
            }
            ;
        ";

        var diagnostics = @"
            'struct' type is not valid for 'forward static'; only a class can be used
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Warning_BU0706_UnnecessaryForward() {
        var text = @"
            namespace C {
                [forward B;]
                namespace B { }
            }
            ;
        ";

        var diagnostics = @"
            forward directive is unnecessary because 'B' is a direct namespace member of 'C'
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Reports_Error_BU0707_HasConstraintMustBeOnCompileTimeType() {
        var text = @"
            class A {
                void M<type T>() where { [T has void M();] } { }
            }
            ;
        ";

        var diagnostics = @"
            'has' method constraints must be on compile-time type template parameters
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Reports_Error_BU0708_HasConstraintFailed() {
        var text = @"
            class A {
                public static void M<type $T>() where { T has static void M(); } { }
            }
            [A.M<int>]();
        ";

        var diagnostics = @"
            the type 'int!' must define the method 'public static const void M()' in order to use it as parameter 'T' in the template type or method 'A.M<type! T>'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }
}
