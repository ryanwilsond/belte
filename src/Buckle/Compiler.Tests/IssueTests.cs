using System;
using System.IO;
using Buckle.Diagnostics;
using Diagnostics;
using Xunit;
using Xunit.Abstractions;
using static Buckle.Tests.Assertions;

namespace Buckle.Tests;

/// <summary>
/// Tests that were added in result to a bug.
/// </summary>
public sealed class IssueTests {
    private readonly ITestOutputHelper _writer;

    public IssueTests(ITestOutputHelper writer) {
        _writer = writer;
    }

    [Fact]
    public void NullCoalescing_NotDefinedForNullOperand() {
        var text = @"
            [null ?? 2];
        ";

        var diagnostics = @"
            binary operator '??' is not defined for operands of types '<null>' and 'int!'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void ConditionalOr_NotDefinedForNullOperand() {
        var text = @"
            [null || true];
        ";

        var diagnostics = @"
            binary operator '||' is not defined for operands of types '<null>' and 'bool!'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void VariableDeclaration_UndefinedSymbol() {
        var text = @"
            ref int? a = ref [b];
        ";

        var diagnostics = @"
            undefined symbol 'b'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void InitializerList_AllowsNull() {
        var text = @"
            lowlevel {
                var! a = { 1, 2, 3 };
                a = { [null], 2, 3 };
            }
        ";

        var diagnostics = @"
            cannot convert null to 'int!' because it is a non-nullable type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void TernaryExpression_AllowsNull() {
        var text = @"
            null ? 3 : 5;
        ";

        AssertExceptions(text, _writer, new BelteNullReferenceException(null));
    }

    [Fact]
    public void CastExpression_NonNullableOnNull() {
        var text = @"
            [(int!)null];
        ";

        var diagnostics = @"
            cannot convert null to 'int!' because it is a non-nullable type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void CastExpression_Versus_ParenthesizedExpression() {
        var text = @"
            int? x = 3;
            int? y = (x) + 1;
            return y;
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
        AssertValue(text, 4);
    }

    [Fact]
    public void ReferenceExpression_CannotConvert() {
        var text = @"
            class A {
                public int? num;
            }

            void MyFunction(A a) {
                a.num = 5;
            }

            void MyFunction2() {
                var a = new A();
                MyFunction([ref a]);
            }
        ";

        var diagnostics = @"
            argument 1 may not be passed with the 'ref' keyword
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void AssignmentExpression_CannotAssignConstReference() {
        var text = @"
            int? x = 3;
            const ref int? y = ref x;
            [y] = ref x;
        ";

        var diagnostics = @"
            left side of ref assignment must be a ref variable, ref field, ref parameter, or ref indexer
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void AssignmentExpression_CannotAssignConst() {
        var text = @"
            const x = 3;
            [x] = 56;
        ";

        var diagnostics = @"
            left side of assignment operation must be a variable, parameter, field, or indexer
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Classes_NoImplicitTyping() {
        var text = @"
            class A {
                [var] num;
            }
        ";

        var diagnostics = @"
            fields cannot be implicitly typed
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Classes_ReassignNull() {
        var text = @"
            class A {
                public int? num;
            }

            var? x = new A();
            x?.num = 3;
            x = null;
            return x?.num;
        ";

        AssertValue(text, null);
    }

    [Fact]
    public void IfStatement_AllowsNull() {
        var text = @"
            if (null) {
                Console.PrintLine(3);
            }
        ";

        AssertExceptions(text, _writer, new BelteNullConditionException(null));
    }

    [Fact]
    public void CompoundExpression_Undefined() {
        var text = @"
            var? x = 10;
            [x += false];
        ";

        var diagnostics = @"
            binary operator '+=' is not defined for operands of types 'int?' and 'bool!'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void CompoundExpression_Assignment_NonDefinedVariable_Undefined() {
        var text = @"
            [x] += 10;
        ";

        var diagnostics = @"
            undefined symbol 'x'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void CompoundDeclarationExpression_CannotAssign() {
        var text = @"
            {
                const int? x = 10;
                [x] += 1;
            }
        ";

        var diagnostics = @"
            left side of assignment operation must be a variable, parameter, field, or indexer
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void InvokeFunctionArguments_NoInfiniteLoop() {
        var text = @"Console.PrintLine(""Hi""[=]);";

        var diagnostics = @"
            unexpected token '='
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void InvokeFunctionArguments_Missing() {
        var text = @"
            void myFunc(int? a) { }
            [myFunc]();
        ";

        var diagnostics = @"
            there is no argument given that corresponds to the required parameter 'a' of 'myFunc(int?)'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void InvokeFunctionArguments_Exceeding() {
        var text = @"
            void myFunc(int? a) { }
            [myFunc](1, 2, 3);
        ";

        var diagnostics = @"
            no overload for method 'myFunc' takes 3 arguments
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void FunctionParameters_NoInfiniteLoop() {
        var text = @"
            void hi(string? name=[)] {
                Console.PrintLine(""Hi "" + name + ""!"");
            }
        ";

        var diagnostics = @"
            expected expression
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void FunctionReturn_Missing() {
        var text = @"
            int? [add](int? a, int? b) {
            }
        ";

        var diagnostics = @"
            not all code paths return a value
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Block_NoInfiniteLoop() {
        var text = @"
            {[]
            )[]
        ";

        var diagnostics = @"
            expected token '}'
            expected '}' at end of input
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Block_MinimalDiagnostics() {
        var text = @"
            {[]
            )
            }
        ";

        var diagnostics = @"
            expected token '}'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void IfStatement_CannotConvert() {
        var text = @"
            var x = 0;
            if ([10])
                x = 1;
        ";

        var diagnostics = @"
            cannot convert from type 'int!' to 'bool?'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void WhileStatement_CannotConvert() {
        var text = @"
            var x = 0;
            while ([10]) { x = 10; }
        ";

        var diagnostics = @"
            cannot convert from type 'int!' to 'bool?'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void DoWhileStatement_CannotConvert() {
        var text = @"
            var x = 0;
            do { x = 10; } while ([10]);
        ";

        var diagnostics = @"
            cannot convert from type 'int!' to 'bool?'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void ForStatement_CannotConvert() {
        var text = @"
            for (int? i = 0; [i]; i++) {}
        ";

        var diagnostics = @"
            cannot convert from type 'int?' to 'bool?'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void VariableDeclaration_Redeclaration() {
        var text = @"
            var x = 10;
            var y = 100;
            {
                var [x] = 10;
            }
            var [x] = 5;
        ";

        var diagnostics = @"
            cannot declare a local with the name 'x' because that name is already used by a parameter in an enclosing scope
            a local or local function with the name 'x' has already been declared in this scope
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void NameExpression_Undefined() {
        var text = @"
            [x] * 10;
        ";

        var diagnostics = @"
            undefined symbol 'x'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void NameExpression_NoErrorForInsertedToken() {
        AssertDiagnostics("", "", _writer);
    }

    [Fact]
    public void AssignmentExpression_Undefined() {
        var text = @"
            [x] = 10;
        ";

        var diagnostics = @"
            undefined symbol 'x'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void AssignmentExpression_Readonly() {
        var text = @"
            const int? x = 10;
            [x] = 0;
        ";

        var diagnostics = @"
            left side of assignment operation must be a variable, parameter, field, or indexer
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void AssignmentExpression_CannotConvert() {
        var text = @"
            var? x = 10;
            x = [false];
        ";

        var diagnostics = @"
            cannot convert from type 'bool!' to 'int?'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void CallExpression_Undefined() {
        var text = @"
            [foo]();
        ";

        var diagnostics = @"
            undefined symbol 'foo'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void CallExpression_CannotCall() {
        var text = @"
            var foo = 4;
            [foo]();
        ";

        var diagnostics = @"
            called object is not a method
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Function_ShouldNotReturnValue() {
        var text = @"
            void func() {
                [return] 5;
            }
        ";

        var diagnostics = @"
            cannot return a value in a method returning void
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Function_ShouldNotReturnVoid() {
        var text = @"
            int? func() {
                [return];
            }
        ";

        var diagnostics = @"
            cannot return without a value in a method returning non-void
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Script_Return() {
        var text = @"
            return;
        ";

        AssertValue(text, null);
    }

    [Fact]
    public void Expression_MustHaveValue() {
        var text = @"
            void func() {}
            [var x = func()];
        ";

        var diagnostics = @"
            cannot assign void to an implicitly-typed local
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Break_Invalid() {
        var text = @"
            [break;]
        ";

        var diagnostics = @"
            break and continue statements can only be used within a loop
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Parameter_AlreadyDeclared() {
        var text = @"
            void func(int? a, int? [a]) {}
        ";

        var diagnostics = @"
            the parameter name 'a' is a duplicate
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Function_WrongArgumentType() {
        var text = @"
            void func(int? a) {}
            func([false]);
        ";

        var diagnostics = @"
            argument 1: cannot convert from type 'bool!' to 'int?'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void InvalidType() {
        var text = @"
            void func([invalidType] a) {}
        ";

        var diagnostics = @"
            the type or namespace name 'invalidType' could not be found
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void UnaryOperator_Undefined() {
        var text = @"
            [+true];
        ";

        var diagnostics = @"
            unary operator '+' is not defined for type 'bool!'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void BinaryOperator_Undefined() {
        var text = @"
            [10+true];
        ";

        var diagnostics = @"
            binary operator '+' is not defined for operands of types 'int!' and 'bool!'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Function_CanDeclare() {
        var text = @"
            void myFunction(int? num1, int? num2) {
                Console.Print(num1 + num2 / 3.14159);
            }
            myFunction(1, 2);
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Function_CanCall() {
        var text = @"
            void myFunction(int? num) {
                Console.Print(num ** 2);
            }
            myFunction(2);
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void CallExpression_ExpectedTokens() {
        var text = @"
            Console.Print(num ** 2 ([][][]
        ";

        var diagnostics = @"
            expected ')' at end of input
            expected ')' at end of input
            expected ';' at end of input
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void MethodInvoke_DoNotPopLocalsInStatic() {
        var text = @"
            class A {
                public static void Util() {
                    Console.PrintLine(""123"");
                }
                public void Test() {
                    Util();
                    A.Util();
                }
            }
            var a = new A();
            a.Test();
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void ClassDefinition_SeeSubClasses() {
        var text = @"
            class A {
                class B { }
                B b = new B();
            }
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void IndexExpression_NotTreatedAsTypeClause() {
        var text = @"
            lowlevel {
                int a = 1;
                int?\[\] b = {1, 2, 3};
                b\[a\] = 3;
            }
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void MemberAccessExpression_NestedCalls() {
        var text = @"
            class A {
                public void Test() { }
            }
            class B {
                public A First() { return new A(); }
            }
            var myB = new B();
            myB.First().Test();
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void CallExpression_ExceedingArgumentsOnZero() {
        var text = @"
            void Test() {}
            [Test](,);
        ";

        var diagnostics = @"
           no overload for method 'Test' takes 2 arguments
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void PostfixExpression_AllowedOnRef() {
        var text = @"
            int? x = 3;
            ref var y = ref x;
            y++;
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void CallExpression_CorrectErrorFormattingOnNonMethod() {
        var text = @"
            [3]();
        ";

        var diagnostics = @"
            called object is not a method
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void FieldDeclaration_CorrectErrorOnInvalidType() {
        var text = @"
            class A {
                [coasdf] G = 4;
            }
        ";

        var diagnostics = @"
            the type or namespace name 'coasdf' could not be found
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Cast_CannotConvertConstRefToRef() {
        var text = @"
            void Test(ref int? a) { a++; }
            const int? a = 3;
            Test([ref a]);
        ";

        var diagnostics = @"
            argument 1: cannot pass a reference to a constant to a parameter expecting a reference to a variable
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Assignment_HonorsConstantMemberAccess() {
        var text = @"
            class A {
                public int? a = 3;
            }
            const a = new A();
            [a.a]++;
        ";

        var diagnostics = @"
            left side of increment or decrement operation must be a variable, parameter, field, or indexer
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void MethodBody_StaticMethodCannotAccessMembers() {
        var text = @"
            class A {
                int? a;
                static int? Test() { return [a]; }
            }
        ";

        var diagnostics = @"
            an object reference is required for non-static member 'A.a'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void MethodBody_StaticMethodCannotAccessMethods() {
        var text = @"
            class A {
                int? Test() { return 3; }
                static int? Test1() { return [Test](); }
            }
        ";

        var diagnostics = @"
            an object reference is required for non-static member 'A.Test()'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Constexpr_AllowsImplicitTyping() {
        var text = @"
            constexpr y = 3;
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void ReferenceExpression_NoInfiniteLoop() {
        var text = @"
            ref int? y;
            y = ref y;
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void TypeExpression_NotAllowedInContext() {
        var text = @"
            static class A { }
            return [A];
        ";

        var diagnostics = @"
            'A' is a type but is used like a variable
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void CallExpression_NonInvocableType() {
        var text = @"
            static class A { }
            return [A]();
        ";

        var diagnostics = @"
            non-invocable member 'A' cannot be used like a method
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void ClassDeclaration_StaticCanSeeTemplates() {
        var text = @"
            class A<int? a> {
                public static A<a> operator~(A<a> a) {
                    return a;
                }
            }
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void OperatorOverloading_ReturnsCorrectType() {
        var text = @"
            class A<type t> {
                public int? v = 3;

                public static A<t> operator+(int? a, A<t> b) {
                    b.v = 7;
                    return b;
                }
            }

            var myA = new A<string?>();
            var c = 6 + (3 + myA);
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Structs_InitializesProperly() {
        var text = @"
            lowlevel struct A<type T> where { T has default; } {
                T a;
            }

            var a = new A<int?>();
            a.a = 3;
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Casts_CorrectlyParses() {
        var text = @"
            class A { }
            A a = (A)new A();
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Function_ParametersCanUseTemplates() {
        var text = @"
            void M<type T>(T x) { }
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Template_TemplatesSeeConstraints() {
        var text = @"
            string? M<type T>(T x) where { T extends Object; } {
                return x?.ToString();
            }
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void ElseStatement_NotReachableCode_Warning() {
        var text = @"
            int test() {
                if (true)
                    return 1;
                else
                    [return 0;]
            }
        ";

        var diagnostics = @"
            unreachable code
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void WhileStatement_NotReachableCode_Warning() {
        var text = @"
            void test() {
                while (false) {
                    [continue;]
                }
            }
        ";

        var diagnostics = @"
            unreachable code
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void IfStatement_NotReachableCode_Warning() {
        var text = @"
            void test() {
                constexpr int x = 4 * 3;
                if (x > 12) {
                    [Console.PrintLine(""x"");]
                } else {
                    Console.PrintLine(""x"");
                }
            }
        ";

        var diagnostics = @"
            unreachable code
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Enum_ArgumentAllowsImplicitField() {
        var text = @"
            M(.B);
            void M(A a) { }
            enum A { B }
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void BinaryExpression_DoesNotParseAsTemplate() {
        var text = @"
            var ch = '0';
            var b = ((ch < 'A' || ch > 'Z') && (ch < 'a' || ch > 'z'));
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void BinaryExpression_DoesNotParseAsTemplate2() {
        var text = @"
            struct A { int f; }
            var a = new A();
            var b = new A();
            var c = b.f < 0 || a.f > b.f;
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void BinaryExpression_DoesNotParseAsTemplate3() {
        var text = @"
            struct A { int f; }
            var a = new A();
            var c = (a.f < 21 && a.f > -7);
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void ConditionalOperator_GetsTargetTyped() {
        var text = @"
            int? M() {
                var cond = true;
                return cond ? 3 : null;
            }
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void ImplicitTyping_CannotConvert() {
        var text = @"
            int? M() {
                int a = 3;
                ref const? b = ref [a];
            }
        ";

        var diagnostics = @"
            the expression must be of type 'int?' because it is being assigned by reference
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Assignment_NoInfiniteLoop() {
        var text = @"
            var a = [a];
        ";

        var diagnostics = @"
            cannot use local 'a' before it is declared
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void IndexExpression_NoCrashOnNoIndex() {
        var text = @"
            int\[\] a = { 1 };
            var b = [a\[\]];
        ";

        var diagnostics = @"
            wrong number of indices inside []; expected 1
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void StackallocLocal_NoCrashOnNoIndex() {
        var text = @"
            int a[\[\]];
        ";

        var diagnostics = @"
            a stackalloc expression or local requires a type with a single array size specifier
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void TypeDeclaration_MissingClosingBraceMinimalDiagnostics() {
        var text = @"
            class A {
                public int M() {
                    return 3;[]

                public int B() {
                    return 10;
                }
            }
        ";

        var diagnostics = @"
            expected token '}'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void UsingDirective_AllowsPlacementBetweenMembers() {
        var text = @"
            using static A;

            class A {
                public int a = default;
            }

            using B = A;

            var a = new B();
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void ForEach_AllowsModification() {
        var text = @"
            class Elem {
                public int e;

                public constructor(int e) {
                    this.e = e;
                }
            }

            Elem\[\] a = { new (10), new (20), new (30) };

            for (num in a)
                num.e = 5;
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void MisplacedKeyword_MinimalDiagnostics() {
        var text = @"
            var [out] = 3;
        ";

        var diagnostics = @"
            unexpected token 'out', expected identifier
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    // TODO It would be more ideal if this actually mentioned the issue of using `a` before being declared
    [Fact]
    public void DeconstructAssignment_NoInfiniteLoop() {
        var text = @"
            (var [a], var [b]) = a;
        ";

        var diagnostics = @"
            cannot infer the type of implicitly-typed deconstruction variable 'a'
            cannot infer the type of implicitly-typed deconstruction variable 'b'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Parameter_AcceptsKnownImmutableArgument() {
        var text = @"
            class A { }

            void Func(A a) { }

            const a = new A();
            Func(a);
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void NestedStruct_BakesWithoutCrashing() {
        var text = @"
            class C {
                struct S {
                    int32 f\[10\];
                }
            }
            ;
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void LocalFunction_CanCallInConstMethod() {
        var text = @"
            class C {
                public const void M() {
                    F();
                    void F() { }
                }
            }
            ;
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void NullCoalescing_DoesNotAllowNonNull() {
        var text = @"
            int a = [3 ?? 5];
        ";

        var diagnostics = @"
            binary operator '??' is not defined for operands of types 'int!' and 'int!'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void NullAssert_PreventsStructAssignment() {
        var text = @"
            class A {
                public S? b;

                public struct S {
                    public int? a;
                }
            }

            var a = ((A?)new A())?..b = (new A.S()..a = 4);
            [a?.b!.a] = 10;
            return a?.b!.a;
        ";

        var diagnostics = @"
            left side of assignment operation must be a variable, parameter, field, or indexer
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Struct_PassesCopy() {
        var text = @"
            void Func(int? num) {
                num = 10;
            }

            int? a = 5;
            Func(a);
            return a!;
        ";

        AssertValue(text, 5);
    }

    [Fact]
    public void Template_WorksWithRecursion() {
        var text = @"
            abstract class Comparable<type T> {
                abstract public int compareTo(T other);
            }

            class Int extends Comparable<Int> {
                public int value;

                public constructor(int value) {
                    this.value = value;
                }

                override public int compareTo(Int other) {
                    return this.value - other.value;
                }
            }

            class Tree<type T> where { T extends Comparable<T>; } { }

            var i1 = new Int(10);
            var i2 = new Int(15);
            return i1.compareTo(i2);
        ";

        AssertValue(text, -5);
    }

    [Fact]
    public void Template_ErrsWithRecursion() {
        var text = @"
            abstract class Comparable<type T> {
                abstract public int compareTo(T other);
            }

            class Tree<[Comparable<T> T]> { }

            ;
        ";

        var diagnostics = @"
            template parameter underlying type must be 'type' or a primitive
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Override_ReturnIsNullabilitySensitive() {
        var text = @"
            class A {
                public virtual bool M() { return false; }
            }
            class B extends  A {
                public override bool? [M]() { return false; }
            }
            ;
        ";

        var diagnostics = @"
            'B.M()': return type must be 'bool!' to match overridden member 'A.M()'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Override_ParametersAreNullabilitySensitive() {
        var text = @"
            class A {
                public virtual void M(bool b) { }
            }
            class B extends  A {
                public override void [M](bool? b) { }
            }
            ;
        ";

        var diagnostics = @"
            'B.M(bool?)': no suitable method found to override
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Method_AllowsConstRefConstParameter() {
        var text = @"
            class A {
                public void M(const ref const bool b) { }
            }
            ;
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Interface_SeesTemplateSubstitution() {
        var text = @"
            interface A<type T> {
                void B(T t);
            }
            class C implements A<int> {
                public void B(int t) { }
            }
            ;
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Conversion_AllowsDownCast() {
        var text = @"
            abstract class Decl { }

            class TDecl extends Decl { }

            Decl decl = new TDecl();
            TDecl tdecl = (TDecl)decl;
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void ScopedStatement_AllPathsReturn() {
        var text = @"
            class A { destructor() { } }

            int M() {
                scoped var a = new A();
                scoped var b = new A();
                return 0;
            }
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Interface_BakesWithoutErr() {
        var text = @"
            class A implements I { }
            interface I { }
            ;
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void TemplateParameter_BindsSelfReferentialTypeWithoutOverflow() {
        var text = @"
            class A<[T<T> T]> { }
            ;
        ";

        var diagnostics = @"
            template parameter underlying type must be 'type' or a primitive
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void TemplateConstraint_AllowsNullableReferenceType() {
        var text = @"
            class A { }
            class B extends A { }

            void Func<type T>() where { T extends A; } { }

            Func<B>();
            Func<B?>();
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void IsPattern_TypeIsChecked() {
        var text = @"
            int a = 3;
            bool b = a is [not] int;
        ";

        var diagnostics = @"
            the type or namespace name 'not' could not be found
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void TemplateConstraint_BogusConstraintDoesntEffectInstantiation() {
        var text = @"
            class A<int M> where { M < [N]; } { }
            A<10> a = new();
        ";

        var diagnostics = @"
            undefined symbol 'N'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void NonTypeTemplate_SubstitutesField() {
        var text = @"
            class A<int M> {
                int a = M;

                public int GetA() {
                    return a;
                }
            }
            var a = new A<10>();
            return a.GetA();
        ";

        AssertValue(text, 10);
    }

    [Fact]
    public void NonTypeTemplate_SubstitutesParameters() {
        var text = @"
            public static class Int64 {
                public constexpr int64 MinValue = -9223372036854775808;
                public constexpr int64 MaxValue = 9223372036854775807;
            }

            public sealed class ValueOutOfRangeException extends System.Exception {
                public constructor()
                    : base(""Value was out of the range of valid values."") { }

                public constructor(any value, any min, any max)
                    : base(f""Value '{value}' was out of the range of valid values [{min}..{max}]."") { }
            }

            public struct Int<int Min = Int64.MinValue, int Max = Int64.MaxValue>
                where { Min <= Max; Min >= Int64.MinValue; Max <= Int64.MaxValue; } {
                private int64 _value;

                public constructor(int64 value) {
                    if (value < Min || value > Max)
                        throw new ValueOutOfRangeException(value, Min, Max);

                    _value = value;
                }

                public static Int<Min, Max> operator +(Int<Min, Max> left, Int<Min, Max> right) {
                    return new(left._value + right._value);
                }

                public static implicit operator Int<Min, Max>(int64 value) {
                    return new(value);
                }
            }

            Int<0, 10> a = 11;
        ";

        var exceptions = @"
            Value '11' was out of the range of valid values [0..10].
        ";

        AssertExceptions(text, _writer, exceptions);
    }

    [Fact]
    public void Field_AllowsExpressionTemplateArgumentInType() {
        var text = @"
            public sealed class A<int M> {
                A<M + 1>? a;
            }
            ;
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Field_AllowsCompileTimeExpressionAsConstExpr() {
        var text = @"
            class A {
                public constexpr int a = $Calc();

                private static int Calc() {
                    return 10;
                }
            }

            constexpr int local = A.a;
            return local;
        ";

        AssertValue(text, 10);
    }

    [Fact]
    public void Field_AllowsCompileTimeExpressionAsConstExpr2() {
        var text = @"
            class A {
                public constexpr int a = $Calc() + B.b;

                private static int Calc() {
                    return 10;
                }
            }

            class B {
                public constexpr int b = $Calc();

                private static int Calc() {
                    return 5;
                }
            }

            constexpr int local = A.a + 3;
            return local;
        ";

        AssertValue(text, 18);
    }

    [Fact]
    public void Buffer_BogusElementTypeDoesntCrash() {
        var text = @"
            struct Data {
                public int item1;
                public int item2;
            }
            Buffer<Data> data = new Buffer<[Entry]>(3);
        ";

        var diagnostics = @"
            undefined symbol 'Entry'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void CompileTimeExpression_ReportsDiagnostics() {
        var text = @"
            class A {
                public constexpr string a = $Calc();

                private static string Calc() {
                    return ""asdf"";
                }
            }

            constexpr uint8 local = (uint8)[A.a];
            return local;
        ";

        var diagnostics = @"
            constant value 'asdf' cannot be converted to 'uint8!'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Cast_LiteralShrinkingSeesThroughCompileTimeExpression() {
        var text = @"
            uint8 a = $10;
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void CompileTimeExpression_AvoidsEvaluatorIfPossible() {
        var text = @"
            class A {
                public constexpr string a = $Calc();

                private static string Calc() {
                    return ""asdf"";
                }
            }

            constexpr uint8 local = $(uint8)[A.a];
            return local;
        ";

        var diagnostics = @"
            constant value 'asdf' cannot be converted to 'uint8!'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void SimpleName_HonorsTemplateDefaultValues() {
        var text = @"
            class A<int T = 3> {
                public int GetT() {
                    return T;
                }
            }
            A a = new ();
            return a.GetT();
        ";

        AssertValue(text, 3);
    }

    [Fact]
    public void TemplateName_HonorsTemplateWithCloserArity() {
        var text = @"
            class A<int T1 = 3, int T2 = 5> {
                public int GetT() {
                    return T1 + T2;
                }
            }

            class A<int T = 3> {
                public int GetT() {
                    return T;
                }
            }

            A<10> a = new ();
            return a.GetT();
        ";

        AssertValue(text, 10);
    }

    [Fact]
    public void TemplateParameter_AllowsTypeOfDefaultValue() {
        var text = @"
            class A<type T = typeof(int)> where { T has default; } {
                public T a = default;
            }

            var a = new A();
            return a.a;
        ";

        AssertValue(text, 0);
    }

    [Fact]
    public void TemplateParameter_AllowsTypeOfDefaultValue2() {
        var text = @"
            static class A {
                public static T Get<type T = typeof(int)>() where { T has default; } {
                    return default;
                }
            }

            return A.Get();
        ";

        AssertValue(text, 0);
    }

    [Fact]
    public void SimpleCall_HonorsTemplateDefaultValues() {
        var text = @"
            static class A {
                public static T Get<type T = typeof(int)>() where { T has default; } {
                    return default;
                }
            }

            return A.Get();
        ";

        AssertValue(text, 0);
    }

    [Fact]
    public void SimpleCall_HonorsTemplateDefaultValues2() {
        var text = @"
            static class A {
                public static T Get<type T = typeof(int)>(int _) where { T has default; } {
                    return default;
                }
            }

            return A.Get(10);
        ";

        AssertValue(text, 0);
    }

    [Fact]
    public void Conversions_AllowTemplate() {
        var text = @"
            class A<type T> {
                public int value;

                public constructor(int value) {
                    this.value = value;
                }

                public static implicit operator<type TOther> A<TOther>(A<T> a) {
                    return new (a.value);
                }
            }

            A<int> a = new (10);
            A<bool> b = a;
            return b.value;
        ";

        AssertValue(text, 10);
    }

    [Fact]
    public void Conversions_AllowTemplate2() {
        var text = @"
            class A<int T> {
                public int value;

                public constructor(int value) {
                    this.value = value;
                }

                public static implicit operator<int TOther> A<TOther>(A<T> a) {
                    return new (a.value);
                }
            }

            A<2> a = new (10);
            A<3> b = a;
            return b.value;
        ";

        AssertValue(text, 10);
    }

    [Fact]
    public void Constraints_SubstitutionSeesSameShapeConstraint() {
        var text = @"
            class A<int T> where { T != 0; } {
                public static void Create<int TOther>() where { TOther != 0; } {
                    var a = new A<TOther>();
                }
            }
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void MethodConstraints_ExpressionConstraintsAreCompiled() {
        var text = @"
            class A {
                public static void M<int TOther>() where { [TOther != false]; } { }
            }
        ";

        var diagnostics = @"
            binary operator '!=' is not defined for operands of types 'int!' and 'bool!'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Template_InfersOperatorAndExpandsTemplateMethodNestedInTemplateType() {
        var text = @"
            public static class Int64 {
                public constexpr int64 MinValue = -9223372036854775808;
                public constexpr int64 MaxValue = 9223372036854775807;
            }

            public sealed class ValueOutOfRangeException extends System.Exception {
                public constructor()
                    : base(""Value was out of the range of valid values."") { }

                public constructor(any value, any min, any max)
                    : base(f""Value '{value}' was out of the range of valid values [{min}..{max}]."") { }
            }

            public struct TInt<int Min = Int64.MinValue, int Max = Int64.MaxValue>
                where { Min <= Max; Min >= Int64.MinValue; Max <= Int64.MaxValue; } {
                private int64 _value;

                public constructor(int64 value) {
                    if (value < Min || value > Max)
                        throw new ValueOutOfRangeException(value, Min, Max);

                    _value = value;
                }

                public static TInt<Min, Max> operator +(TInt<Min, Max> left, TInt<Min, Max> right) {
                    return new(left._value + right._value);
                }

                public static implicit operator TInt<Min, Max>(int64 value) {
                    return new(value);
                }

                public static implicit operator int64(TInt<Min, Max> value) {
                    return value._value;
                }

                public static explicit operator<int TMin, int TMax> TInt<TMin, TMax>(TInt<Min, Max> bigger)
                    where {
                        TMin <= TMax; TMin > Min || TMax < Max;
                        TMin >= Int64.MinValue; TMax <= Int64.MaxValue;
                    } {
                    return new TInt<TMin, TMax>(bigger._value);
                }

                public static implicit operator<int TMin, int TMax> TInt<TMin, TMax>(TInt<Min, Max> smaller)
                    where {
                        TMin <= TMax; TMin <= Min; TMax >= Max;
                        TMin >= Int64.MinValue; TMax <= Int64.MaxValue;
                    } {
                    return new TInt<TMin, TMax>(smaller._value);
                }

                public override string? ToString() {
                    return (string)_value;
                }
            }

            TInt<0, 5> a = 5;
            TInt b = a;
            return (int)b;
        ";

        AssertValue(text, 5);
    }

    [Fact]
    public void MethodConstraints_ConstraintsAreChecked() {
        var text = @"
            class A {
                public static void M<int T>() where { T != 0; } { }
            }
            [A.M<0>]();
        ";

        var diagnostics = @"
            template constraint on 'A.M<int! T>' fails ('T != 0')
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Template_SeesTemplateExplicitConversion() {
        var text = @"
            public static class Int64 {
                public constexpr int64 MinValue = -9223372036854775808;
                public constexpr int64 MaxValue = 9223372036854775807;
            }

            public sealed class ValueOutOfRangeException extends System.Exception {
                public constructor()
                    : base(""Value was out of the range of valid values."") { }

                public constructor(any value, any min, any max)
                    : base(f""Value '{value}' was out of the range of valid values \[{min}..{max}\]."") { }
            }

            public struct Int<int Min = Int64.MinValue, int Max = Int64.MaxValue>
                where { Min <= Max; Min >= Int64.MinValue; Max <= Int64.MaxValue; } {
                private int64 _value;

                public constructor(int64 value) {
                    if (value < Min || value > Max)
                        throw new ValueOutOfRangeException(value, Min, Max);

                    _value = value;
                }

                public static Int<Min, Max> operator +(Int<Min, Max> left, Int<Min, Max> right) {
                    return new(left._value + right._value);
                }

                public static implicit operator Int<Min, Max>(int64 value) {
                    return new(value);
                }

                public static implicit operator int64(Int<Min, Max> value) {
                    return value._value;
                }

                public static explicit operator<int TMin, int TMax> Int<TMin, TMax>(Int<Min, Max> bigger)
                    where {
                        TMin <= TMax; TMin > Min || TMax < Max;
                        TMin >= Int64.MinValue; TMax <= Int64.MaxValue;
                    } {
                    return new Int<TMin, TMax>(bigger._value);
                }

                public static implicit operator<int TMin, int TMax> Int<TMin, TMax>(Int<Min, Max> smaller)
                    where {
                        TMin <= TMax; TMin <= Min; TMax >= Max;
                        TMin >= Int64.MinValue; TMax <= Int64.MaxValue;
                    } {
                    return new Int<TMin, TMax>(smaller._value);
                }

                public override string? ToString() {
                    return (string)_value;
                }
            }

            Int<0, 5> a = 5;
            Int<0, 3> b = [a];
        ";

        var diagnostics = @"
            cannot convert from type 'Int<0, 5>!' to 'Int<0, 3>!' implicitly; an explicit conversion exists (are you missing a cast?)
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void UserDefinedOperator_CanDefineCombinedTokenOps() {
        var text = @"
            class A {
                public static A operator >>>(A left, A right) {
                    return left;
                }
            }
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void UserDefinedOperator_IncrementsProperly() {
        var text = @"
            class A {
                int _value;

                public constructor(int value) { _value = value; }

                public static A operator +(A left, A right) {
                    return new (left._value + right._value);
                }

                public static implicit operator int(A a) {
                    return a._value;
                }

                public static implicit operator A(int a) {
                    return new (a);
                }
            }

            var a = new A(4);
            int b = a++;
            return b;
        ";

        AssertValue(text, 4);
    }

    [Fact]
    public void UserDefinedOperator_PrefersInstanceIncrementOverOtherOps() {
        var text = @"
            class A {
                int _value;

                public constructor(int value) { _value = value; }

                public static A operator +(A left, A right) {
                    return new (30);
                }

                public static A operator ++(A op) {
                    return new (20);
                }

                public void operator ++() {
                    _value = 10;
                }

                public static implicit operator int(A a) {
                    return a._value;
                }

                public static implicit operator A(int a) {
                    return new (a);
                }
            }

            var a = new A(4);
            a++;
            return (int)a;
        ";

        AssertValue(text, 10);
    }

    [Fact]
    public void UserDefinedOperator_IncrementsProperly2() {
        var text = @"
            class A {
                int _value;

                public constructor(int value) { _value = value; }

                public static A operator +(A left, A right) {
                    return new (left._value + right._value);
                }

                public static implicit operator int(A a) {
                    return a._value;
                }

                public static implicit operator A(int a) {
                    return new (a);
                }
            }

            var a = new A(4);
            int b = a++;
            return b;
        ";

        AssertValue(text, 4);
    }

    [Fact]
    public void UserDefinedOperator_IncrementsProperly3() {
        var text = @"
            class A {
                int _value;

                public constructor(int value) { _value = value; }

                public static A operator ++(A left) {
                    return new (left._value + 1);
                }

                public static implicit operator int(A a) {
                    return a._value;
                }

                public static implicit operator A(int a) {
                    return new (a);
                }
            }

            var a = new A(4);
            int b = a++;
            return b;
        ";

        AssertValue(text, 4);
    }

    [Fact]
    public void UserDefinedOperator_IncrementsProperly4() {
        var text = @"
            class A {
                int _value;

                public constructor(int value) { _value = value; }

                public void operator ++() {
                    _value++;
                }

                public static implicit operator int(A a) {
                    return a._value;
                }

                public static implicit operator A(int a) {
                    return new (a);
                }
            }

            var a = new A(4);
            int b = a++;
            return b;
        ";

        AssertValue(text, 4);
    }

    [Fact]
    public void UserDefinedOperator_IncrementsProperly5() {
        var text = @"
            class A {
                int _value;

                public constructor(int value) { _value = value; }

                public static A operator +(A left, A right) {
                    return new (left._value + right._value);
                }

                public static implicit operator int(A a) {
                    return a._value;
                }

                public static implicit operator A(int a) {
                    return new (a);
                }
            }

            var a = new A(4);
            a++;
            return (int)a;
        ";

        AssertValue(text, 5);
    }

    [Fact]
    public void UserDefinedOperator_IncrementsProperly6() {
        var text = @"
            class A {
                int _value;

                public constructor(int value) { _value = value; }

                public static A operator ++(A left) {
                    return new (left._value + 1);
                }

                public static implicit operator int(A a) {
                    return a._value;
                }

                public static implicit operator A(int a) {
                    return new (a);
                }
            }

            var a = new A(4);
            a++;
            return (int)a;
        ";

        AssertValue(text, 5);
    }

    [Fact]
    public void UserDefinedOperator_IncrementsProperly7() {
        var text = @"
            class A {
                int _value;

                public constructor(int value) { _value = value; }

                public void operator ++() {
                    _value++;
                }

                public static implicit operator int(A a) {
                    return a._value;
                }

                public static implicit operator A(int a) {
                    return new (a);
                }
            }

            var a = new A(4);
            a++;
            return (int)a;
        ";

        AssertValue(text, 5);
    }

    [Fact]
    public void UserDefinedOperator_IncrementsProperly8() {
        var text = @"
            struct A {
                int _value;

                public constructor(int value) { _value = value; }

                public static A operator +(A left, A right) {
                    return new (left._value + right._value);
                }

                public static implicit operator int(A a) {
                    return a._value;
                }

                public static implicit operator A(int a) {
                    return new (a);
                }
            }

            var a = new A(4);
            a++;
            return (int)a;
        ";

        AssertValue(text, 5);
    }

    [Fact]
    public void UserDefinedOperator_IncrementsProperly9() {
        var text = @"
            struct A {
                int _value;

                public constructor(int value) { _value = value; }

                public static A operator ++(A left) {
                    return new (left._value + 1);
                }

                public static implicit operator int(A a) {
                    return a._value;
                }

                public static implicit operator A(int a) {
                    return new (a);
                }
            }

            var a = new A(4);
            a++;
            return (int)a;
        ";

        AssertValue(text, 5);
    }

    [Fact]
    public void UserDefinedOperator_IncrementsProperly10() {
        var text = @"
            struct A {
                int _value;

                public constructor(int value) { _value = value; }

                public void operator ++() {
                    _value++;
                }

                public static implicit operator int(A a) {
                    return a._value;
                }

                public static implicit operator A(int a) {
                    return new (a);
                }
            }

            var a = new A(4);
            a++;
            return (int)a;
        ";

        AssertValue(text, 5);
    }

    [Fact]
    public void UserDefinedOperator_AllOperatorsAreParsed() {
        var text = @"
            public static class Int64 {
                public constexpr int64 MinValue = -9223372036854775808;
                public constexpr int64 MaxValue = 9223372036854775807;
            }

            public sealed class ValueOutOfRangeException extends System.Exception {
                public constructor()
                    : base(""Value was out of the range of valid values."") { }

                public constructor(any value, any min, any max)
                    : base(f""Value '{value}' was out of the range of valid values \[{min}..{max}\]."") { }
            }

            public struct Int<int Min = Int64.MinValue, int Max = Int64.MaxValue> where { Min <= Max; } {
                private int64 _value;

                public constructor(int64 value) {
                    if (value < Min || value > Max)
                        throw new ValueOutOfRangeException(value, Min, Max);

                    _value = value;
                }

                public static Int<Min, Max> operator +(Int<Min, Max> left, Int<Min, Max> right) {
                    return new(left._value + right._value);
                }

                public void operator +=(Int<Min, Max> right) {
                    _value += right._value;
                    CheckValueOutOfRange();
                }

                public static Int<Min, Max> operator -(Int<Min, Max> left, Int<Min, Max> right) {
                    return new(left._value - right._value);
                }

                public void operator -=(Int<Min, Max> right) {
                    _value -= right._value;
                    CheckValueOutOfRange();
                }

                public static Int<Min, Max> operator *(Int<Min, Max> left, Int<Min, Max> right) {
                    return new(left._value * right._value);
                }

                public void operator *=(Int<Min, Max> right) {
                    _value *= right._value;
                    CheckValueOutOfRange();
                }

                public static Int<Min, Max> operator /(Int<Min, Max> left, Int<Min, Max> right) {
                    return new(left._value / right._value);
                }

                public void operator /=(Int<Min, Max> right) {
                    _value /= right._value;
                    CheckValueOutOfRange();
                }

                public static Int<Min, Max> operator **(Int<Min, Max> left, Int<Min, Max> right) {
                    return new(left._value ** right._value);
                }

                public void operator **=(Int<Min, Max> right) {
                    _value **= right._value;
                    CheckValueOutOfRange();
                }

                public static Int<Min, Max> operator %(Int<Min, Max> left, Int<Min, Max> right) {
                    return new(left._value % right._value);
                }

                public void operator %=(Int<Min, Max> right) {
                    _value %= right._value;
                    CheckValueOutOfRange();
                }

                public static bool operator <(Int<Min, Max> left, Int<Min, Max> right) {
                    return left._value < right._value;
                }

                public static bool operator <=(Int<Min, Max> left, Int<Min, Max> right) {
                    return left._value <= right._value;
                }

                public static bool operator >(Int<Min, Max> left, Int<Min, Max> right) {
                    return left._value > right._value;
                }

                public static bool operator >=(Int<Min, Max> left, Int<Min, Max> right) {
                    return left._value >= right._value;
                }

                public static Int<Min, Max> operator <<(Int<Min, Max> left, Int<Min, Max> right) {
                    return new(left._value << right._value);
                }

                public void operator <<=(Int<Min, Max> right) {
                    _value <<= right._value;
                    CheckValueOutOfRange();
                }

                public static Int<Min, Max> operator >>(Int<Min, Max> left, Int<Min, Max> right) {
                    return new(left._value >> right._value);
                }

                public void operator >>=(Int<Min, Max> right) {
                    _value >>= right._value;
                    CheckValueOutOfRange();
                }

                public static Int<Min, Max> operator >>>(Int<Min, Max> left, Int<Min, Max> right) {
                    return new(left._value >>> right._value);
                }

                public void operator >>>=(Int<Min, Max> right) {
                    _value >>>= right._value;
                    CheckValueOutOfRange();
                }

                public static Int<Min, Max> operator &(Int<Min, Max> left, Int<Min, Max> right) {
                    return new(left._value & right._value);
                }

                public void operator &=(Int<Min, Max> right) {
                    _value &= right._value;
                    CheckValueOutOfRange();
                }

                public static Int<Min, Max> operator |(Int<Min, Max> left, Int<Min, Max> right) {
                    return new(left._value | right._value);
                }

                public void operator |=(Int<Min, Max> right) {
                    _value |= right._value;
                    CheckValueOutOfRange();
                }

                public static Int<Min, Max> operator ^(Int<Min, Max> left, Int<Min, Max> right) {
                    return new(left._value ^ right._value);
                }

                public void operator ^=(Int<Min, Max> right) {
                    _value ^= right._value;
                    CheckValueOutOfRange();
                }

                public static Int<Min, Max> operator /\(Int<Min, Max> left, Int<Min, Max> right) {
                    return new(left._value /\ right._value);
                }

                public void operator /\=(Int<Min, Max> right) {
                    _value /\= right._value;
                }

                public static Int<Min, Max> operator \/(Int<Min, Max> left, Int<Min, Max> right) {
                    return new(left._value \/ right._value);
                }

                public void operator \/=(Int<Min, Max> right) {
                    _value \/= right._value;
                }

                public static Int<Min, Max> operator +(Int<Min, Max> operand) {
                    return operand;
                }

                public static Int<Min, Max> operator -(Int<Min, Max> operand) {
                    return new(-operand._value);
                }

                public static Int<Min, Max> operator ~(Int<Min, Max> operand) {
                    return new(~operand._value);
                }

                public static Int<Min, Max> operator ++(Int<Min, Max> operand) {
                    return new(operand._value + 1);
                }

                public static Int<Min, Max> operator --(Int<Min, Max> operand) {
                    return new(operand._value - 1);
                }

                public void operator ++() {
                    _value++;
                    CheckValueOutOfRange();
                }

                public void operator --() {
                    _value--;
                    CheckValueOutOfRange();
                }

                public static implicit operator Int<Min, Max>(int64 value) {
                    return new(value);
                }

                public static implicit operator int64(Int<Min, Max> value) {
                    return value._value;
                }

                public static explicit operator<int TMin, int TMax> Int<TMin, TMax>(Int<Min, Max> bigger)
                    where { !(TMax < Min || TMin > Max); TMin <= TMax; } {
                    return new Int<TMin, TMax>(bigger._value);
                }

                public static implicit operator<int TMin, int TMax> Int<TMin, TMax>(Int<Min, Max> smaller)
                    where { TMax >= Max; TMin <= TMax; TMin <= Min; } {
                    return new Int<TMin, TMax>(smaller._value);
                }

                public override string? ToString() {
                    return (string)_value;
                }

                public static bool operator ==(Int<Min, Max> left, Int<Min, Max> right) {
                    return left._value == right._value;
                }

                public static bool operator !=(Int<Min, Max> left, Int<Min, Max> right) {
                    return left._value != right._value;
                }

                public override bool Equals(Object? object) {
                    if (object is Int<Min, Max> number)
                        return _value == number._value;

                    return false;
                }

                public override int32 GetHashCode() {
                    return LowLevel.GetHashCode(_value);
                }

                private void CheckValueOutOfRange() {
                    if (_value < Min || _value > Max)
                        throw new ValueOutOfRangeException(_value, Min, Max);
                }
            }
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void UserDefinedOperator_SeesTemplates() {
        var text = @"
            class A<type T> {
                public static A<TOther> operator<type TOther> +(A<TOther> left, A<T> right) {
                    return left;
                }
            }

            A<int> a = new();
            A<bool> b = new();
            A<int> c = a + b;
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void UserDefinedOperator_AllowsTemplateConstantInReturnType() {
        var text = @"
            public static class Int64 {
                public constexpr int64 MinValue = -9223372036854775808;
                public constexpr int64 MaxValue = 9223372036854775807;
            }

            public sealed class ValueOutOfRangeException extends System.Exception {
                public constructor()
                    : base(""Value was out of the range of valid values."") { }

                public constructor(any value, any min, any max)
                    : base(f""Value '{value}' was out of the range of valid values [{min}..{max}]."") { }
            }

            public struct Int<int Min = Int64.MinValue, int Max = Int64.MaxValue> where { Min <= Max; } {
                public int64 _value;

                public constructor(int64 value) {
                    if (value < Min || value > Max)
                        throw new ValueOutOfRangeException(value, Min, Max);

                    _value = value;
                }

                public static Int<Min + TMin, Max + TMax> operator<int TMin, int TMax> +(Int<Min, Max> left, Int<TMin, TMax> right)
                    where {
                        Min + TMin >= Int64.MinValue;
                        Max + TMax <= Int64.MaxValue;
                        Min + TMin <= Max + TMax;
                        TMin <= TMax;
                    } {
                    return new(left._value + right._value);
                }

                public static explicit operator<int TMin, int TMax> Int<TMin, TMax>(Int<Min, Max> bigger)
                    where { !(TMax < Min || TMin > Max); TMin <= TMax; } {
                    return new Int<TMin, TMax>(bigger._value);
                }

                public static implicit operator<int TMin, int TMax> Int<TMin, TMax>(Int<Min, Max> smaller)
                    where { TMax >= Max; TMin <= TMax; TMin <= Min; } {
                    return new Int<TMin, TMax>(smaller._value);
                }
            }

            Int<0, 5> a = new (5);
            Int<0, 5> b = new (5);
            var c = a + b;
            return c._value;
        ";

        AssertValue(text, 10);
    }

    [Fact]
    public void UserDefinedOperator_HexadecimalReduces() {
        var text = @"
            class A {
                public static implicit operator A(int64 num) {
                    return new();
                }
            }
            A a = 0x0;
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void TemplateArgument_ParsesErrorTypeNotAsExpression() {
        var text = @"
            class A<type T> where { T has default; } {
                public static T Method() {
                    return default(T);
                }
            }
            A<[FileStream]!>.Method();
        ";

        var diagnostics = @"
            the type or namespace name 'FileStream' could not be found
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void ImplicitBaseInitializer_ReportsAccessibility() {
        var text = @"
            class A {
                constructor() { }
            }

            class [B] extends A { }

            ;
        ";

        var diagnostics = @"
            'A..ctor()' is inaccessible due to its protection level
        ";

        AssertDiagnostics(text, diagnostics, _writer, script: false);
    }

    [Fact]
    public void AsOperator_AllowsDownCast() {
        var text = @"
            class A { }

            class B extends A { }

            var a = new A();
            var b = a as B;
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void NoThrow_AllowsThrowingInTry() {
        var text = @"
            void F1() { }

            void F2() nothrow {
                try {
                    F1();
                } catch {

                }
            }
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void NoThrow_AllowsPotentialThrowingInTry() {
        var text = @"
            void F1() { }

            void F2() nothrow {
                try {
                    int32 a = 0;
                    uint8 b = (uint8)a;
                } catch {

                }
            }
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void BaseList_AllowsNonSimpleName() {
        var text = @"
            namespace A {
                public class B { }
            }
            class C extends A.B { }
            ;
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void BufferArgument_InfersType() {
        var text = @"
            void F(Buffer<string?>? arg) { }

            F({ ""test"" });
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Deconstruction_AllowsUsingPriorLocals() {
        var text = @"
            int a = 3;
            int b = 0;
            (a, b) = (4, 5);
            return a;
        ";

        AssertValue(text, 4);
    }

    [Fact]
    public void Deconstruction_AllowsUsingPriorDeconstructionLocals() {
        var text = @"
            (int a, int b) = (6, 7);
            (a, b) = (4, 5);
            return a;
        ";

        AssertValue(text, 4);
    }

    [Fact]
    public void Method_LowLevelModifierApplies() {
        var text = @"
            class A {
                lowlevel Buffer<A!>? M() {
                    return null;
                }
            }
            ;
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void TryStatement_BreakOutOfTry() {
        var text = @"
            for (var i = 0; i < 10; i++) {
                try {
                    break;
                } catch { }
            }

            return 5;
        ";

        AssertValue(text, 5);
    }

    [Fact]
    public void InlineIL_CallCanFindSignature() {
        var text = @"
            float64 a = 0;

            il {
                ldc.r8 3.5;
                call Math.Sin : (float64);
                stloc.0;
            }

            return a;
        ";

        AssertValue(text, -0.35078322768961984, evaluator: false);
    }

    [Fact]
    public void Property_GetIsTypeChecked() {
        var text = @"
            class A {
                property ref int a { get => [3]; }
            }
            ;
        ";

        var diagnostics = @"
            must return by-reference in a method with a reference return type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Property_ValueIsDefined() {
        var text = @"
            class A {
                property int a { set => field = value; } = 0;
            }
            ;
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Property_CanAssign() {
        var text = @"
            class A {
                public property int a { get => field; set => field = value; } = 0;
            }
            var a = new A();
            a.a = 3;
            return a.a;
        ";

        AssertValue(text, 3);
    }

    [Fact]
    public void Property_LowLevelModifierApplies() {
        var text = @"
            class A {
                lowlevel property Buffer<A!>? a => null;
            }
            ;
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Property_LowLevelModifierApplies2() {
        var text = @"
            class A {
                lowlevel property Buffer<A!>? a => new Buffer<A!>(10);
            }
            ;
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Property_ConstModifierApplies() {
        var text = @"
            class A {
                int a = 0;
                const property int p => [a]++;
            }
            ;
        ";

        var diagnostics = @"
            cannot assign to an instance member in a method marked as constant
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Property_MissingTypeMinimalDiagnostics() {
        var text = @"
            class A {
                int a = 0;
                const property p [=>] a++;
            }
            ;
        ";

        var diagnostics = @"
            expected identifier
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Conditional_InfersTypeWithException() {
        var text = @"
            var a = true ? 3 : throw new System.Exception();
            return a;
        ";

        AssertValue(text, 3);
    }

    [Fact]
    public void Conditional_InfersTypeWithException2() {
        var text = @"
            try {
                var a = false ? 3 : throw new System.Exception();
            } catch {
                return 5;
            }

            return 0;
        ";

        AssertValue(text, 5);
    }

    [Fact]
    public void DefiniteAssignment_DoesntReportIfOtherDiagnostics() {
        var text = @"
            public struct packed([3]) A<type T> {
                T a;
            }
            ;
        ";

        var diagnostics = @"
            struct pack alignment must be 1, 2, 4, 8, 16, 32, 64, or 128
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void InitializerList_InfersTypeToApplyUserConversion() {
        var text = @"
            int XorList(const List<int> arr) {
                var result = 0;

                for (item in arr)
                    result ^= item;

                return result;
            }

            List<int> PartitionList(const List<int> list, int lsb) {
                final result = new List<int>();

                for (item in list) {
                    if ((item & lsb) == 0)
                        result.Append(item);
                }

                return result;
            }

            List<int> FindDoubleMissing(const List<int> given, const List<int> total) {
                const uv = XorList(given) ^ XorList(total);
                const lsb = uv & ~(uv - 1);
                const par0 = PartitionList(given, lsb);
                const par1 = PartitionList(total, lsb);
                const u = XorList(par0) ^ XorList(par1);
                const v = uv ^ u;
                return { u, v };
            }

            final result = FindDoubleMissing({ 1, 2, 3, 4, 5, 6 }, { 1, 3, 4, 6 });
            return result[0] + result[1];
        ";

        AssertValue(text, 7);
    }

    [Fact]
    public void DefiniteAssignment_SeesPropertyInitializer() {
        var text = @"
            class A {
                property int a { get => field; } = 3;
            }
            ;
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void DefaultValue_SeesExpressionDefaultValue() {
        var text = @"
            int M(int a, int b = a + 1) {
                return b;
            }

            return M(3);
        ";

        AssertValue(text, 4);
    }

    [Fact]
    public void Type_DisallowsVoidArray() {
        var text = @"
            [void]\[\]? a;
        ";

        var diagnostics = @"
            cannot use void as a type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Type_DisallowsNullableVoid() {
        var text = @"
            [void]? a;
        ";

        var diagnostics = @"
            cannot use void as a type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Type_DisallowsNullableVoid2() {
        var text = @"
            [void]! a = null;
        ";

        var diagnostics = @"
            cannot use void as a type
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Buffer_TargetTypesToUserDefinedConversion() {
        var text = @"
            List<decimal> a = { 1, 2, 3 };
            return a[0];
        ";

        AssertValue(text, 1);
    }

    [Fact]
    public void List_CanBeIndexed() {
        var text = @"
            List<decimal> a = { 1, 2, 3 };
            int idx = 0;
            decimal o = 0;
            bool b = o > a[idx];
            return b;
        ";

        AssertValue(text, false);
    }

    [Fact]
    public void BufferLength_TargetTypesInBinary() {
        var text = @"
            Buffer<int> a = { 1, 2, 3 };
            var b = a.Length - 1;
            return b;
        ";

        AssertValue(text, 2);
    }

    [Fact]
    public void BufferLength_TargetTypesInBinary2() {
        var text = @"
            Buffer<int> a = { 1, 2, 3 };
            if (a.Length < 1) ;
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void NestedArray_IsNonNullable() {
        var text = @"
            int\[\]\[\] a = new int\[\]\[\] { };
            int b = a\[0\]\[0\];
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Array_CanRemoveElement() {
        var text = @"
            int[] a = new int[] { 1, 2, 3 };
            a.Remove(0);
            return a[0];
        ";

        var exceptions = @"
            Operation is not valid due to the current state of the object.
        ";

        AssertExceptions(text, _writer, exceptions);
    }

    [Fact]
    public void DefiniteAssignment_IgnoresInaccessibleInitializesFields() {
        var text = @"
            class A {
                private int a;

                public constructor() {
                    Init();
                }

                protected void Init() initializes(a) {
                    a = 0;
                }
            }

            class B extends A {
                public constructor() {
                    Init();
                }
            }

            ;
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Array_CanIterateExisting() {
        var text = @"
            var a = new int[3];
            a[1] = 5;
            a[2] = 2;
            var sum = 0;

            for (item in a.Existing()) sum += item;

            return sum;
        ";

        AssertValue(text, 7);
    }

    [Fact]
    public void Array_ThrowsWhenIteratingNonExisting() {
        var text = @"
            var a = new int[3];
            for (item in a) ;
        ";

        var exceptions = @"
            Operation is not valid due to the current state of the object.
        ";

        AssertExceptions(text, _writer, exceptions);
    }

    [Fact]
    public void Dictionary_CanIterate() {
        var text = @"
            var a = {0: 5, 1: 6, 2: 7};
            var keySum = 0;
            var valueSum = 0;

            for (pair in a) {
                keySum += pair.key;
                valueSum += pair.value;
            }

            return keySum + valueSum;
        ";

        AssertValue(text, 21);
    }

    [Fact]
    public void ValueType_CanCallGetHashCode() {
        var text = @"
            Object a = 3;
            return a.GetHashCode();
        ";

        AssertValue(text, 3);
    }

    [Fact]
    public void UnusedParameter_HonorsDiscardConvention() {
        var text = @"
            void M(int _) { }
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void UnusedParameter_HonorsDiscardAssignment() {
        var text = @"
            void M(int a) {
                _ = a;
            }
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void LocalUsage_SeesArrayModification() {
        var text = @"
            void M() {
                final Buffer<int> a = new Buffer<int>(10);
                a\[0\] = 4;
            }
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void ScopedStatement_DoesntAllowNonVar() {
        var text = @"
            class A { destructor() {} }

            scoped const A [a] = new A();
        ";

        var diagnostics = @"
            modifier 'const' is not valid for this item
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Local_DisallowsFinalAndConst() {
        var text = @"
            final const [a] = 3;
        ";

        var diagnostics = @"
            cannot mark symbol as both final and const
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Local_DisallowsFinalAndConstExpr() {
        var text = @"
            final constexpr [a] = 3;
        ";

        var diagnostics = @"
            cannot mark symbol as both final and constexpr
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void LocalUsage_IgnoresDeconstructionLocals() {
        var text = @"
            void M() {
                (int a, int b) = (3, 3);
            }
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void ArrayGet_UsesRef() {
        var text = @"
            struct A {
                public int x;
                public constructor(int x) { this.x = x; }
            }

            var arr = new A[1];
            arr[0] = new (1);
            arr[0].x *= 5;
            return arr[0].x;
        ";

        AssertValue(text, 5);
    }

    [Fact]
    public void RefReturn_UsesRef() {
        var text = @"
            struct A {
                public int x;
                public constructor(int x) { this.x = x; }
            }

            int M() {
                var a = new A(5);
                GetA(ref a).x *= 10;
                return a.x;
            }

            ref A GetA(ref A a) {
                return ref a;
            }

            return M();
        ";

        AssertValue(text, 50);
    }

    [Fact]
    public void ConstraintsCheck_ChecksImmediateType() {
        var text = @"
            class A<type T> where { typeof(T) != typeof(int); } {

            }
            class B {
                public static void M<type T>([A<T> a]) { }
            }
            ;
        ";

        var diagnostics = @"
            template constraint on 'A<type! T>' fails to evaluate ('typeof(T) != typeof(int)') and could not be proven by the substituted constraints
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void ConstraintsCheck_CanImplyConstraintWithTypeOfInside() {
        var text = @"
            class A<type T> where { typeof(T) != typeof(int); } {

            }
            class B {
                public static void M<type T>(A<T> a) where { typeof(T) != typeof(int); } { }
            }
            ;
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void ConstraintsCheck_EvaluatesConstExprParameter() {
        var text = @"
            class _None {
                private constructor() { }
            }

            class A {
                public static int SafeDiv<type _ = typeof(_None)>(int left, constexpr int right) where { right != 0; } {
                    return left / right;
                }
            }

            return [A.SafeDiv](10, 0);
        ";

        var diagnostics = @"
            template constraint on 'A.SafeDiv<type! _>' fails ('right != 0')
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void ConstraintsCheck_EvaluatesConstExprParameter2() {
        var text = @"
            class _None {
                private constructor() { }
            }

            class A {
                public static int SafeDiv<type _ = typeof(_None)>(int left, constexpr int right) where { right != 0; } {
                    return left / right;
                }
            }

            return A.SafeDiv(10, 2);
        ";

        AssertValue(text, 5);
    }

    [Fact]
    public void ConstraintsCheck_EvaluatesConstExprParameter3() {
        var text = @"
            class _None {
                private constructor() { }
            }

            class A {
                public static int SafeDiv<type $_ = typeof(_None)>(int left, constexpr int right) where { right != 0; } {
                    return left / right;
                }
            }

            return A.SafeDiv(10, 2);
        ";

        AssertValue(text, 5);
    }

    [Fact]
    public void ConstraintsCheck_ChecksConstraintsOnNonTemplateMethod() {
        var text = @"
            class A {
                public static int SafeDiv(int left, constexpr int right) where { right != 0; } {
                    return left / right;
                }
            }

            return [A.SafeDiv](10, 0);
        ";

        var diagnostics = @"
            template constraint on 'A.SafeDiv' fails ('right != 0')
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void ConstraintsCheck_ChecksConstraintsOnLocalFunction() {
        var text = @"
            int SafeDiv(int left, constexpr int right) where { right != 0; } {
                return left / right;
            }

            return [SafeDiv](10, 0);
        ";

        var diagnostics = @"
            template constraint on 'SafeDiv' fails ('right != 0')
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void BindsExpression_SubstitutesInConstraint() {
        var text = @"
            class A<type T> {
                public static T M() where { binds(default(T)); } {
                    lowlevel {
                        return lowlevel default;
                    }
                }
            }

            A<int>.M();
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void BindsExpression_SubstitutesInConstraint2() {
        var text = @"
            class A<type T> {
                public static T M() where { binds(default(T)); } {
                    lowlevel {
                        return lowlevel default;
                    }
                }
            }

            class B { }

            [A<B!>.M]();
        ";

        var diagnostics = @"
            template constraint on 'A.M' fails ('binds(default(T))')
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void BindsExpression_SkipsSubstitutionIfCompileTime() {
        var text = @"
            class A<type T> {
                public static T M() where { $binds(default(T)); } {
                    lowlevel {
                        return lowlevel default;
                    }
                }
            }

            [A<int>.M]();
        ";

        var diagnostics = @"
            template constraint on 'A.M' fails ('$binds(default(T))')
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void DeconstructionAssignment_ChecksConstraintsOnNonTemplate() {
        var text = @"
            class A<type T> {
                public static implicit operator (int, int)(A<T> a) where { binds(default(T)); } {
                    return (0, 0);
                }
            }

            class B { }

            (var a, var b) = [new A<B!>()];
        ";

        var diagnostics = @"
            template constraint on 'A.op_Implicit' fails ('binds(default(T))')
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Range_AllowsSmallerInt() {
        var text = @"
            for (i in (uint16)0..<10)
                return LowLevel.GetType(i) == typeof(uint16);

            return false;
        ";

        AssertValue(text, true);
    }

    [Fact]
    public void ConstraintsCheck_SeesNonZeroConstraintForNoThrowChecking() {
        var text = @"
            void M(constexpr int p) nothrow where { p != 0; } {
                var a = 3 / p;
            }
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Division_NoThrowIgnoresConstantNonZeroRHS() {
        var text = @"
            void M() nothrow {
                var a = 3 / 3;
            }
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void ConstraintsCheck_SeesGreaterConstraintForNoThrowChecking() {
        var text = @"
            void M(constexpr int p) nothrow where { p > 5; } {
                var a = 3 / p;
            }
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Block_ErrorChecksModifiers() {
        var text = @"
            lowlevel [lowlevel] { }
        ";

        var diagnostics = @"
            modifier 'lowlevel' has already been applied to this item
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Block_ErrorChecksModifiers2() {
        var text = @"
            const lowlevel [{] }
        ";

        var diagnostics = @"
            modifier 'const' is not valid for this item
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Checked_ChecksCast() {
        var text = @"
            checked {
                int a = 0xFFFF;
                uint8 b = (uint8)a;
            }
        ";

        var exceptions = @"
            Arithmetic operation resulted in an overflow.
        ";

        AssertExceptions(text, _writer, exceptions);
    }

    [Fact]
    public void Checked_ChecksBinaryOperator() {
        var text = @"
            checked {
                int a = Int64.MaxValue;
                int b = a + 1;
            }
        ";

        var exceptions = @"
            Arithmetic operation resulted in an overflow.
        ";

        AssertExceptions(text, _writer, exceptions);
    }

    [Fact]
    public void IsPattern_DefiniteAssignmentSeesGuard() {
        var text = @"
            any a = 3;
            bool b = a is int c && c == 3;
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void IsPattern_DefiniteAssignmentSeesGuard2() {
        var text = @"
            any a = 3;
            bool b = a is int c && c == 3;
            int d = [c];
        ";

        var diagnostics = @"
            use of unassigned local 'c'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void IsPattern_DefiniteAssignment() {
        var text = @"
            int a = 3;
            bool b = a is any c && c == c;
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void IsPattern_DefiniteAssignment2() {
        var text = @"
            int a = 3;
            bool b = a is any c && c == c;
            any d = [c];
        ";

        var diagnostics = @"
            use of unassigned local 'c'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void IsPattern_DefiniteAssignment3() {
        var text = @"
            int? a = 3;
            bool b = a is int c && c == 3;
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void IsPattern_DefiniteAssignment4() {
        var text = @"
            int? a = 3;
            bool b = a is int c && c == 3;
            int? d = [c];
        ";

        var diagnostics = @"
            use of unassigned local 'c'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void IsPattern_DefiniteAssignment5() {
        var text = @"
            class A { }
            any a = new A();
            bool b = a is A c && c == c;
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void IsPattern_DefiniteAssignment6() {
        var text = @"
            class A { }
            any a = new A();
            bool b = a is A c && c == c;
            A d = [c];
        ";

        var diagnostics = @"
            use of unassigned local 'c'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void IsPattern_DefiniteAssignment7() {
        var text = @"
            class A { }
            A? a = new A();
            bool b = a is A c && c == c;
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void IsPattern_DefiniteAssignment8() {
        var text = @"
            class A { }
            A? a = new A();
            bool b = a is A c && c == c;
            A d = [c];
        ";

        var diagnostics = @"
            use of unassigned local 'c'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void IsPattern_DefiniteAssignment9() {
        var text = @"
            any a = 3;

            if (a is int c) {
                int d = c;
            }
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void IsPattern_DefiniteAssignment10() {
        var text = @"
            int a = 3;

            if (a is any c) {
                any d = c;
            }
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void IsPattern_DefiniteAssignment11() {
        var text = @"
            int? a = 3;

            if (a is int c) {
                int d = c;
            }
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void NewT_Evaluates() {
        var text = @"
            class A<type T> where { T has constructor; } {
                public static T Create() {
                    return new();
                }
            }

            return A<int>.Create();
        ";

        AssertValue(text, 0);
    }

    [Fact]
    public void NewT_Evaluates2() {
        var text = @"
            class A<type T> where { T has constructor; } {
                public static T Create() {
                    return new();
                }
            }

            return A<int?>.Create();
        ";

        AssertValue(text, null);
    }

    [Fact]
    public void NewT_Evaluates3() {
        var text = @"
            class B {
                public int field;

                public constructor() {
                    field = 5;
                }
            }

            class A<type T> where { T has constructor; } {
                public static T Create() {
                    return new();
                }
            }

            var b = A<B>.Create();
            return b.field;
        ";

        AssertValue(text, 5);
    }

    [Fact]
    public void NewT_Evaluates4() {
        var text = @"
            class B {
                public int field;

                public constructor() {
                    field = 5;
                }
            }

            class A<type T> where { T has constructor; } {
                public static T Create() {
                    return new();
                }
            }

            var b = A<B?>.Create();
            return b?.field;
        ";

        AssertValue(text, 5);
    }

    [Fact]
    public void ConstructorConstraint_DisallowsNullable() {
        var text = @"
            class A {
                public constructor(int _) { }
            }
            class B<type T> where { T has constructor; } {
                public static T M() {
                    return new T();
                }
            }
            [B<A?>].M();
        ";

        var diagnostics = @"
            the type 'A?' must have a public parameterless constructor in order to use it as parameter 'T' in the template type or method 'B<type! T>'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Unreachable_CorrectMessage() {
        var text = @"
            unreachable;
        ";

        var exceptions = @"
            This program location is thought to be unreachable.
        ";

        AssertExceptions(text, _writer, exceptions);
    }

    [Fact]
    public void Unreachable_CorrectMessage2() {
        var text = @"
            unreachable(3);
        ";

        var exceptions = @"
            Unexpected value '3'.
        ";

        AssertExceptions(text, _writer, exceptions);
    }

    [Fact]
    public void TemplateExpander_SeesTemplateNestedInNullable() {
        var text = @"
            public struct Int<int Min = Int64.MinValue> { }
            Int? b;
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Unreachable_EmitsProperly() {
        var text = @"
            int M() {
                return 0;
                unreachable;
            }

            return M();
        ";

        AssertValue(text, 0);
    }

    [Fact]
    public void Unreachable_EmitsProperly2() {
        var text = @"
            int M() {
                return 0;
                unreachable(0);
            }

            return M();
        ";

        AssertValue(text, 0);
    }

    [Fact]
    public void Enum_DoesntSkipFieldsAfterMethod() {
        var text = @"
            enum A {
                B,
                C,
                void M() {}
                D,
            }

            var a = A.D;
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Property_ChecksConstantCall() {
        var text = @"
            class A { int a = 0; }

            class B {
                const property A a { get => field; } = new();
            }

            var b = new B();
            _ = [b.a.ToString]();
        ";

        var diagnostics = @"
            cannot call non-constant method 'Object.ToString()' on constant
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void ConstantCheck_ChecksRefConst() {
        var text = @"
            class A { int a = 0; }

            class B {
                const A _c = new();
                ref const A c;

                public constructor() {
                    c = ref _c;
                }
            }

            var b = new B();
            _ = [b.c.ToString]();
        ";

        var diagnostics = @"
            cannot call non-constant method 'Object.ToString()' on constant
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void ConstantCheck_ChecksMethods() {
        var text = @"
            class A { int a = 0; }

            class B {
                static A c = new();

                public static ref const A M() {
                    return ref c;
                }
            }

            _ = [B.M().ToString]();
        ";

        var diagnostics = @"
            cannot call non-constant method 'Object.ToString()' on constant
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void BinaryOnImplicitFields_BetterDiagnostic() {
        var text = @"
            var l = [.A] | [.B];
        ";

        var diagnostics = @"
            there is no target type for the implicit enum field
            there is no target type for the implicit enum field
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void DefiniteAssignment_DoesntDoubleCountTryBodies() {
        var text = @"
            void M() {
                try {
                    int a;
                    int b = [a];
                } finally { }
            }
        ";

        var diagnostics = @"
            use of unassigned local 'a'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void IfDirective_SeesEndif() {
        var text = @"
            #if !EVALUATING
                int a = 3;
            #else
                int a = 10;
            #endif
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void IfDirective_SeesEndif2() {
        var text = @"
            #define D
            #if D
            int a = [false];
            #endif
        ";

        var diagnostics = @"
            cannot convert from type 'bool!' to 'int!'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void ForEachRange_ReportsUnreachableStepOnRange() {
        var text = @"
            for (i in [0..<10]) return 0;
            return 0;
        ";

        var diagnostics = @"
            unreachable code
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void ForEachArray_ReportsUnreachableStepOnArray() {
        var text = @"
            Buffer<int> a = new Buffer<int>(10);

            for (i in [a]) return 0;
            return 0;
        ";

        var diagnostics = @"
            unreachable code
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void ForEachEnumerator_ReportsUnreachableStepOnEnumerator() {
        var text = @"
            class MyIter extends Enumerator<int> {
                private int count = -1;
                public override void Reset() { count = -1; }
                public override bool MoveNext() { return count++ < 5;}
                public override int Current() { return count * 2; }
            }
            var t = new MyIter();

            for (i in [t]) return 0;
            return 0;
        ";

        var diagnostics = @"
            unreachable code
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void ForEachLength_ReportsUnreachableStepOnLength() {
        var text = @"
            class MyList {
                public static int operator\[\](MyList _, int index) { return index * 2; }
                public static int operator length(MyList _) { return 5; }
            }
            var a = new MyList();

            for (i in [a]) return 0;
            return 0;
        ";

        var diagnostics = @"
            unreachable code
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void ForEachIter_ReportsUnreachableStepOnIter() {
        var text = @"
            class MyList {
                public static Enumerator<int>! operator iter(MyList _) { return new MyIter(); }

                class MyIter extends Enumerator<int> {
                    private int count = -1;
                    public override bool MoveNext() { return count++ < 5;}
                    public override int Current() { return count * 2; }
                }
            }
            var t = new MyList();

            for (i in [t]) return 0;
            return 0;
        ";

        var diagnostics = @"
            unreachable code
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void BadDirective_DoesntReportBadTokens() {
        var text = @"
            #[asdf]'
        ";

        var diagnostics = @"
            preprocessor directive expected
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Handle_InsertsText() {
        var text = @"
            using Buckle;
            using Buckle.CodeAnalysis;
            using Buckle.CodeAnalysis.Syntax;

            #handle HandleClass

            class HandleClass {
                private static bool _ran = false;

                private static void Handler(Message msg, CompilerContext context) {
                    if (_ran || msg.Kind() != .Bound)
                        return;

                    _ran = true;

                    context.AddSourceText(""""""
                        class A {
                            public static int M() {
                                return 10;
                            }
                        }
                        """"""
                    );
                }
            }

            return A.M();
        ";

        AssertValue(text, 10, evaluator: false, executor: true,
            references: [Path.Join(Compiler.GetCompilerBaseDirectory(), "Compiler.dll")]
        );
    }

    [Fact]
    public void Unary_EvaluatorEvaluatesUnaryPlus() {
        var text = @"
            int a = 3;
            int b = +a;
            return b;
        ";

        AssertValue(text, 3);
    }

    [Fact]
    public void Unary_EvaluatorEvaluatesUnaryPlus2() {
        var text = @"
            int16 a = 3;
            int32 b = +a;
            return b;
        ";

        AssertValue(text, 3);
    }

    [Fact]
    public void Unary_EvaluatorEvaluatesFloat32Minus() {
        var text = @"
            float32 a = 3;
            float32 b = -a;
            return b;
        ";

        AssertValue(text, -3.0f);
    }

    [Fact]
    public void NullAssert_CanBeExpressionStatement() {
        var text = @"
            int? a = 3;
            a!;
            return a!;
        ";

        AssertValue(text, 3);
    }

    [Fact]
    public void NullAssert_CanBeExpressionStatement2() {
        var text = @"
            int? a = 3;
            a!;
            int b = a;
            return b;
        ";

        AssertValue(text, 3);
    }

    [Fact]
    public void NullAssert_CanBeExpressionStatement3() {
        var text = @"
            class A {
                public int f = 5;
            }
            var? a = new A();
            a!;
            return a.f;
        ";

        AssertValue(text, 5);
    }

    [Fact]
    public void NullAssert_CanBeExpressionStatement4() {
        var text = @"
            int M(int? a) {
                a!;
                return a;
            }

            return M(3);
        ";

        AssertValue(text, 3);
    }

    [Fact]
    public void NullAssert_EvaluatorGetsDefaultOnSilentAssert() {
        var text = @"
            int? a = null;
            return a!!;
        ";

        AssertValue(text, 0);
    }

    [Fact]
    public void CompileTime_ReturnsBuffer() {
        var text = @"
            Buffer<int32> CreateBuffer() {
                return { 1, 2, 3, 4, 5 };
            }

            var buffer = $CreateBuffer();
            return buffer[2];
        ";

        AssertValue(text, 3);
    }

    [Fact]
    public void NullAssert_SeesThroughBinary() {
        var text = @"
            int? a = 3;
            int? b = 10;

            if (a isnt null && b isnt null) {
                int c = a + b;
                return c;
            } else {
                return 0;
            }
        ";

        AssertValue(text, 13);
    }

    [Fact]
    public void NullAssert_SeesThroughIf() {
        var text = @"
            int? a = 3;

            if (a is null)
                return 0;

            int c = a;
            return c;
        ";

        AssertValue(text, 3);
    }

    [Fact]
    public void TopLevelReturns_ReportsErrorsInNonScript() {
        var text = @"
            int? a = 3;

            if (a is null)
                [return];

            int c = a;
            return c;
        ";

        var diagnostics = @"
            cannot return without a value in a method returning non-void
        ";

        AssertDiagnostics(text, diagnostics, _writer, script: false);
    }

    [Fact]
    public void TypesWithSameName_Executes() {
        var text = @"
            class A { }
            class A<type T> { }
            class A<type T1, type T2> { }
            return 0;
        ";

        AssertValue(text, 0);
    }

    [Fact]
    public void NullAssert_AddsFactsWhenSubExpression() {
        var text = @"
            int? a = 3;
            int b = a!;
            int c = a;
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void ObjectLeak_DoesntReportTwiceOnSameCall() {
        var text = @"
            class A {
                int f;
                property int a { get => field; }
                constructor() {
                    [Call()];
                    f = 0;
                    a = 0;
                }

                void Call() { }
            }
        ";

        var diagnostics = @"
            call potentially leaks uninitialized object state
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void PropertySet_UsesGetIfRefProperty() {
        var text = @"
            class A {
                public int f = 0;
                public property ref int a { get => ref f; }
                public constructor() {
                    a = 5;
                }
            }

            var a = new A();
            return a.a;
        ";

        AssertValue(text, 5);
    }

    [Fact]
    public void ExpressionList_SpillsInCorrectOrder() {
        var text = @"
            class A {
                public int f = 0;
            }

            int g = 0;

            int Call1() {
                g = 1;
                return 0;
            }

            A? Call2() {
                g = 2;
                return new();
            }

            void Call(int a, int b) { }

            Call(Call1(), Call2()?.f!);
            return g;
        ";

        AssertValue(text, 2);
    }

    [Fact]
    public void ArrayCreation_ExpandsSizes() {
        var text = @"
            int? a = 1;
            var b = new int[a?];
            return 0;
        ";

        AssertValue(text, 0);
    }

    [Fact]
    public void InsertStatement_ReplacesParameterWithArgument() {
        var text = @"
            class A {
                public static int MyFunc(constexpr Code p, int a) expand {
                    a += 2;
                    $insert(p);
                }
            }

            return A.MyFunc($code(return a + 5;), 10);
        ";

        AssertValue(text, 17);
    }

    [Fact]
    public void InsertStatement_SeesCorrectPosition() {
        var text = @"
            constexpr Add = $code(return a + b;);

            int a = 3;
            int b = 5;
            $insert(Add);
            return 0;
        ";

        AssertValue(text, 8);
    }

    [Fact]
    public void ExecExpression_ReportsUncaughtExceptions() {
        var text = @"
            public static class Program {
                public static void Main() {
                    constexpr T = $type([$exec(A.Func())]);
                }
            }

            public static class A {
                public static string Func() {
                    throw new System.Exception(""some error message"");
                }
            }
        ";

        var diagnostics = @"
            expression threw an uncaught exception when evaluating at compile time
        ";

        AssertDiagnostics(text, diagnostics, _writer, references: []);
    }

    [Fact]
    public void InsertStatement_AllowsBlocks() {
        var text = @"
            constexpr Code a = $code({
                Console.PrintLine(10);
                Console.PrintLine(15);
            });

            $insert(a);
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void InsertStatement_AllowsBlocks2() {
        var text = @"
            constexpr Code a = $code({
                int b = 10;
                return b;
            });

            $insert(a);
            return 0;
        ";

        AssertValue(text, 10);
    }

    [Fact]
    public void Expand_SeesCodeDefinedLocal() {
        var text = @"
            static class Program;

            int32 Main() {
                var result = Expand(10, 5, $code(cond = a > 5;));
                return result ? (int32)10 : (int32)5;
            }

            bool Expand(int a, int b, constexpr Code condition) expand {
                bool cond = false;
                $insert(condition);
                return a > b && cond;
            }
        ";

        AssertValue(text, 10);
    }

    [Fact]
    public void Expand_SeesCodeDefinedLocal2() {
        var text = @"
            static class Program;

            int32 Main() {
                var result = Expand(10, 5, $code(bool cond = a > 5;));
                return result ? (int32)10 : (int32)5;
            }

            bool Expand(int a, int b, constexpr Code condition) expand {
                $insert(condition);
                return a > b && (bool)`cond;
            }
        ";

        AssertValue(text, 10);
    }

    [Fact]
    public void NestedTemplateTypes_CanSpecialize() {
        var text = @"
            public class A<int T> {
                public class B<int T2> {
                    public int M() {
                        return T + T2;
                    }
                }
            }
            var a = new A<10>.B<20>();
            return a.M();
        ";

        AssertValue(text, 30);
    }

    [Fact]
    public void MethodConversion_BetterDiagnostic() {
        var text = @"
            static void M() { }
            var a = [(int)M];
        ";

        var diagnostics = @"
            cannot convert from type 'method' to 'int!'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void MethodConversion_ConvertsToAny() {
        var text = @"
            static void M() { }
            var a = (any)M;
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Cast_AllowsCastToFunctionType() {
        var text = @"
            static void M() { }
            var a = (void())M;
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void FunctionLoad_PreservedAcrossCast() {
        var text = @"
            static int M() { return 1; }
            var a = (any)M;
            var m = (int())a;
            return m();
        ";

        AssertValue(text, 1);
    }

    [Fact]
    public void FunctionType_ChecksRuntimeVariance() {
        var text = @"
            static void M(Object a) { }
            var a = (void(Object?))M;
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void FunctionType_ChecksRuntimeVariance2() {
        var text = @"
            static void M(Object? a) { }
            var a = [(void(Object))M];
        ";

        var diagnostics = @"
            no overload for 'M' matches function 'void(Object!)'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Alias_AllowsMethod() {
        var text = @"
            using M = A.M;

            public static class A {
                public static void M() { }
            }

            M();
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Alias_AllowsMethod2() {
        var text = @"
            using M = A.M;

            public static class A {
                public static void M() { }
                public static void M(int a) { }
            }

            M();
            M(2);
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Alias_AllowsMethod3() {
        var text = @"
            global using M = A.M;

            public static class A {
                public static void M() { }
                public static void M(int a) { }
            }

            M();
            M(2);
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Alias_AllowsMethodTemplate() {
        var text = @"
            using M = A.M<int>;

            public class A {
                public static void M<type T>() { }
            }

            M();
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Alias_AllowsMethodTemplate2() {
        var text = @"
            using M = A.M;

            public class A {
                public static void M<type T>() { }
            }

            M<int>();
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void CatchBlock_CapturesException() {
        var text = @"
            int code = 0;

            try {
                throw new System.Exception(""7"");
            } catch (System.Exception e) {
                code = (int)e.Message;
            }

            return code;
        ";

        AssertValue(text, 7);
    }

    [Fact]
    public void Interpolation_NotTreatedAsMultiline() {
        var text = @"
            var id = 10;
            var a = f""{id} "";
            return a;
        ";

        AssertValue(text, "10 ");
    }

    [Fact]
    public void ForwardDirective_ForwardsClass() {
        var text = @"
            namespace A {
                forward static B;

                public static class B {
                    public static void M() { }
                }
            }

            namespace P {
                using A;

                public static class Program {
                    public static void Main() {
                        M();
                    }
                }
            }
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void ForwardDirective_ForwardsNamespace() {
        var text = @"
            namespace A {
                forward B;
            }

            namespace B {
                public class C { }
            }

            namespace P {
                using A;

                public static class Program {
                    public static void Main() {
                        var a = new C();
                    }
                }
            }
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void ForwardDirective_ForwardsAlias() {
        var text = @"
            namespace A {
                forward D = C;

                public class C { }
            }

            namespace P {
                using A;

                public static class Program {
                    public static void Main() {
                        var a = new D();
                    }
                }
            }
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void ForwardDirective_PreventsCycleInGlobalUsing() {
        var text = @"
            global using A;

            namespace A {
                forward B;
            }

            namespace B { }

            ;
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void NullAssert_SeesThroughTernary() {
        var text = @"
            int? a = 3;
            int b = a is null ? 10 : Func(a);
            return b;

            int Func(int p) { return p; }
        ";

        AssertValue(text, 3);
    }

    [Fact]
    public void HasConstraint_OrdinaryStaticMethod() {
        var text = @"
            class A {
                public static int M<type $T>() where { T has static int M(); } {
                    return T.M();
                }
            }
            class H {
                public static int M() {
                    return 10;
                }
            }
            return A.M<H>();
        ";

        AssertValue(text, 10);
    }

    [Fact]
    public void HasConstraint_OrdinaryInstanceMethod() {
        var text = @"
            class A {
                public static int M<type $T>(T p) where { T has int M(); T is notnull; } {
                    return p.M();
                }
            }
            class H {
                public int M() {
                    return 10;
                }
            }
            return A.M<H>(new());
        ";

        AssertValue(text, 10);
    }

    [Fact]
    public void HasConstraint_Constructor() {
        var text = @"
            class A {
                public static T M<type $T>(int p) where { T has constructor(int a); T is notnull; } {
                    return new T(p);
                }
            }
            class H {
                public const int p;
                public constructor(int p) {
                    this.p = p;
                }
            }
            return A.M<H>(10).p;
        ";

        AssertValue(text, 10);
    }

    [Fact]
    public void HasConstraint_Operator() {
        var text = @"
            class A {
                public static T M<type $T>(T a, T b) where { T has static T operator+(T a, T b); T is notnull; } {
                    return a + b;
                }
            }
            class H {
                public const int p;
                public constructor(int p) {
                    this.p = p;
                }
                public static H operator+(H left, H right) {
                    return new (left.p + right.p);
                }
            }
            return A.M<H>(new(10), new(15)).p;
        ";

        AssertValue(text, 25);
    }

    [Fact]
    public void HasConstraint_Conversion() {
        var text = @"
            class A {
                public static int M<type $T>(T p) where { T has static explicit operator int(T); T is notnull; } {
                    return (int)p;
                }
            }
            class H {
                public static explicit operator int(H h) {
                    return 10;
                }
            }
            return A.M<H>(new());
        ";

        AssertValue(text, 10);
    }

    [Fact]
    public void Insert_DuplicateLocalsErr() {
        var text = @"
            var a = 10;
            $insert($codestr(""var a = 10;""));
        ";

        var diagnostics = @"
            cannot declare a local with the name 'a' because that name is already used by a parameter in an enclosing scope
        ";

        AssertDiagnostics(text, diagnostics, _writer, checkLocations: false);
    }

    [Fact]
    public void Forward_ErrorMethodDoesNotCrashDiagnosticPass() {
        var text = @"
            namespace C {
                forward A = [B].C;
            }

            namespace P {
                using C;

                public static class Program {
                    public static void Main() {
                        A();
                    }
                }
            }
        ";

        var diagnostics = @"
            the type or namespace name 'B' could not be found
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void DiagnosticPass_WarnsToMakeLocalFinal() {
        var text = @"
            class A {
                int a = 0;
            }

            void C() {
                var [a] = new A();
                M(a);
            }

            void M(A? a) {
                _ = a;
            }
        ";

        var diagnostics = @"
            local 'a' could be marked 'final'
        ";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void DiagnosticPass_AllowsNonConstCallOnImmutableType() {
        var text = @"
            constexpr str = ""text"";
            _ = str.StartsWith(""te"");
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void DiagnosticPass_AllowsNonConstCallOnImmutableType2() {
        var text = @"
            const str = ""text"";
            _ = str.StartsWith(""te"");
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void DiagnosticPass_AllowsNonConstCallOnImmutableType3() {
        var text = @"
            constexpr str = ""text"";
            M(str);

            void M(string s) { }
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void DiagnosticPass_AllowsNonConstCallOnImmutableType4() {
        var text = @"
            const str = ""text"";
            M(str);

            void M(string s) { }
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void ConditionalCall_DoesntReportUseOfUnassignedTemp() {
        var text = @"
            public class A {
                public int f = 0;

                destructor() {}
            }

            public static class Program {
                public static A? a;

                public static void Main() {
                    a = new();
                    a?.Dispose();
                }
            }
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Buffer_ConvertsToIEnumerable() {
        var text = @"
            Buffer<uint8> a = { 1, 2, 3 };
            System.Collections.Generic.IEnumerable<uint8> b = a;
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Buffer_DoesntAllowCovariance() {
        var text = @"
            Buffer<uint8> a = { 1, 2, 3 };
            Buffer<char> b = [a];
        ";

        var diagnostics = @"
            cannot convert from type 'Buffer<uint8!>!' to 'Buffer<char!>!'
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Char_DoesntImplicitConvertFromNumerics() {
        var text = @"
            uint8 a = 10;
            char b = [a];
        ";

        var diagnostics = @"
            cannot convert from type 'uint8!' to 'char!' implicitly; an explicit conversion exists (are you missing a cast?)
        ";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void Char_AllowsComparison() {
        var text = @"
            char a = 'a';
            char b = 'b';
            return a < b;
        ";

        AssertValue(text, true);
    }

    [Fact]
    public void DiagnosticPass_AnalyzesConstructorArgumentUsage() {
        var text = @"
            public class A {
                public int a = 0;
            }

            public class B {
                public constructor(A _) { }
            }

            final a = new A();
            const b = new B(a);
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void ForEach_RangeAllowsNullTypes() {
        var text = @"
            Buffer<uint8> a = { };

            for (i in 0..<a.Length) ;
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer);
    }

    [Fact]
    public void ObjectCreation_RearrangesConstructorArguments() {
        var text = @"
            public class A {
                public int r = 0;

                public constructor(int a, int b) {
                    r = a - b;
                }
            }

            var a = new A(b: 1, a: 10);
            return a.r;
        ";

        AssertValue(text, 9);
    }

    // ! TODO This test should be wrong once we add `out const a` and `out final a`
    [Fact]
    public void DiagnosticPass_DoesntWarnOnOutVariables() {
        var text = @"
            void C() {
                M(out var a);
            }

            void M(out int a) {
                a = 10;
            }
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }

    [Fact]
    public void DiagnosticPass_DoesntWarnOnCatchVariables() {
        var text = @"
            void C() {
                try {
                } catch (System.Exception e) {
                }
            }
        ";

        var diagnostics = @"";

        AssertDiagnostics(text, diagnostics, _writer, minimumSeverity: DiagnosticSeverity.Warning);
    }
}
