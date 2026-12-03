# 4 Namespaces, Classes, and Objects

- [4.1](#41-classes) Classes
  - [4.1.1](#411-declaring-and-using-classes) Declaring And Using Classes
  - [4.1.2](#412-inheritance) Inheritance
  - [4.1.3](#413-base-access) Base Access
- [4.2](#42-members) Members
  - [4.2.1](#421-fields) Fields
    - [4.2.1.1](#4211-definite-assignment) Definite Assignment
  - [4.2.2](#422-methods) Methods
    - [4.2.2.1](#4221-overloading) Overloading
    - [4.2.2.2](#4222-state-and-reverse-clauses) State and Reverse Clauses
    - [4.2.2.3](#4223-behavior-specifiers) Behavior Specifiers
  - [4.2.3](#423-operators) Operators
    - [4.2.3.1](#4231-operator-overloading) Operator Overloading
    - [4.2.3.2](#4232-casts) Casts
    - [4.2.3.3](#4233-user-defined-literals) User-Defined Literals
  - [4.2.4](#424-properties) Properties
    - [4.2.4.1](#4241-definite-assignment) Definite Assignment
- [4.3](#43-modifiers) Modifiers
  - [4.3.1](#431-accessibility-modifiers) Accessibility Modifiers
  - [4.3.2](#432-overriding-modifiers) Overriding Modifiers
  - [4.3.3](#433-static-and-constexpr) Static and ConstExpr
  - [4.3.4](#434-const) Const
  - [4.3.5](#435-sealed-and-abstract) Sealed and Abstract
- [4.4](#44-constructors-and-finalizers) Constructors and Finalizers
- [4.5](#45-templates) Templates
  - [4.5.1](#451-constraint-clauses) Constraint Clauses
    - [4.5.1.1](#4511-expression-constraints) Expression Constraints
    - [4.5.1.2](#4512-special-constraints) Special Constraints
    - [4.5.1.3](#4513-method-constraints) Method Constraints
  - [4.5.2](#452-compile-time-type-template-parameters) Compile-Time Type Template Parameters
  - [4.5.3](#453-reified-generics-versus-compile-time-templates) Reified Generics versus Compile-Time Templates
- [4.6](#46-enums) Enums
  - [4.6.1](#461-flags) Flags
  - [4.6.2](#462-implicit-enum-fields) Implicit Enum Fields
  - [4.6.3](#463-bit-testing) Bit Testing
  - [4.6.4](#464-methods) Methods
  - [4.6.5](#465-anonymous-enums) Anonymous Enums
- [4.7](#47-namespaces) Namespaces
- [4.8](#48-using-directives) Using Directives
  - [4.8.1](#481-aliasing) Aliasing
  - [4.8.2](#482-global-disambiguation) Global Disambiguation
  - [4.8.3](#483-global-using-directive) Global Using Directive
- [4.9](#49-structs) Structs
  - [4.9.1](#491-unions) Unions
- [4.10](#410-interfaces) Interfaces
- [4.11](#411-attributes) Attributes
- [4.12](#412-non-template-constraints) Non-Template Constraints
- [4.13](#413-forward-directives)

## 4.1 Classes

Classes are structures that contain data and functionality in the form of fields and methods. Fields are similar to
variables, and methods are similar to functions both in syntax and functionality.

### 4.1.1 Declaring and Using Classes

Classes are declared using the `class` keyword:

```belte
class MyClass {
  // Members
}
```

An object is an instance of a class, and can be created using the `new` keyword:

```belte
new MyClass();
```

The containing instance can be accessed within a method using the `this` keyword:

```belte
class MyClass {
  int a;

  int GetA() {
    return this.a;
  }
}
```

When the target type of the object creation is clear from context, the type can be omitted. Alternatively, implicit
typing can be used. The follow are all equivalent:

```belte
MyClass a = new MyClass();
MyClass a = new ();
var a = new MyClass();
```

Similar to namespaces, a class can be file scoped so that all members following the declaration are members of the
class:

```belte
class MyClass;

int a;

int GetA() {
  return this.a
}
```

Unlike normal classes, members will default to being public instead of private if no accessibility modifier is
specified. Additionally, members inside of a static file-scoped class will also be static even if the static modifier is
not specified:

```belte
static class Program;

void Main(string[]! args) {
  // ...
}
```

In the above example, `Main` is public and static and is a valid entry point.

Because file-scoped classes use a different default accessibility and modifier rules, they are not intended to be used
for general class programming. Instead, they are mean't to reduce boiler plate in procedural areas of a codebase where
accessibility is not applicable. As such, regular class declarations should be preferred.

### 4.1.2 Inheritance

The `extends` keyword is used to specify that a class inherits from another, meaning it adopts all of that classes
fields and methods. If a base type is not specified, classes will inherit directly from `Object`.

```belte
var myB = new B();
myB.M();

class A {
  public void M() { }
}

class B extends A { }
```

Members can interact with inheritance through [certain modifiers](#432-overriding-modifiers).

Classes can restrict or necessitate inheritance through the [sealed and abstract modifiers](#435-sealed-and-abstract).

Classes can also implement interfaces with an interface list following the `implements` keyword which must be placed
between the base type and constraints list:

```belte
class A implements I { }
class A extends B implements I { }
class A<type T> extends B implements I { }
class A<type T> extends B implements I where { /* ... */ } { }
```

When implementing multiple interfaces they are comma separated:

```belte
class A implements I1, I2, I3 { }
```

See also [interfaces](#410-interfaces).

### 4.1.3 Base Access

In the case of a base type containing a member of the same name as a derived class, the more derived member will take
precedence. To access the base member, the `base` keyword can be used similar to `this`.

```belte
class A {
  public virtual int M() {
    return 10;
  }
}

class B extends A {
  public override int M() {
    return 3;
  }

  public void F() {
    var num = M(); // num = 3
  }
}
```

```belte
class A {
  public virtual int M() {
    return 10;
  }
}

class B extends A {
  public override int M() {
    return 3;
  }

  public void F() {
    var num = base.M(); // num = 10
  }
}
```

## 4.2 Members

Members of an instance can be accessed externally using a member accession:

```belte
myInstance.member;
```

Members can also be accessed internally (i.e. inside of a method) using the `this` keyword:

```belte
this.member;
```

If no local symbol names conflict, the `this` keyword can be omitted:

```belte
member;
```

### 4.2.1 Fields

Fields are similar to [locals](Data.md#33-data-containers). They are declared as such:

```belte
class MyClass {
  int myField1 = 0;
  string myField2 = "Starting Value";
  // etc.
}
```

#### 4.2.1.1 Definite Assignment

Non-nullable fields without an initializer require definite constructor assignment:

```belte
class MyClass {
  int myField;

  public constructor(int p) {
    myField = p;
  }
}
```

This analysis assumes the constructors exit normally, meaning this is also okay even though there are paths where the
field is not assigned:

```belte
class MyClass {
  int myField;

  public constructor(int p) {
    if (p < 0)
      throw new ArgumentException();

    myField = p;
  }
}
```

If a constructor calls a method that initializes fields, that method can be marked with an `initializes` clause to
forward it's definite assignments:

```belte
class MyClass {
  int myField;

  public constructor(int p) {
    if (p < 0)
      throw new ArgumentException();

    Init(p);
  }

  private void Init(int p) initializes(p) {
    myField = p;
  }
}
```

### 4.2.2 Methods

Methods are similar to [functions](ControlFlow.md#21-functions) and generally allow the same features. They are declared
as such:

```belte
class MyClass {
  public void MyMethod(int param1) {
    // ...
  }
}
```

When accessing a method, it must be called:

```belte
var myInstance = new MyClass();
myInstance.MyMethod();
```

### 4.2.2.1 Overloading

As long as the signatures are different, it is valid to declare multiple methods with the same name (overloads). When
calling a method with that name, the "best" overload is chosen.

```belte
class A {
  public static void MyMethod() { }

  public static void MyMethod(int param) { }
}

A.MyMethod(3); // This calls the second overload because it expects an argument, while the first overload does not.
```

The [`const` modifier on a parameter](ControlFlow.md#212-const-parameters) does not affect overload resolution, meaning
two methods with otherwise the same signature will conflict:

```belte
class A {
  public static void M(const List<int> list) { }

  public static void M(List<int> list) { } // Error
}
```

#### 4.2.2.2 State and Reverse Clauses

A method with a reverse clause will automatically run that code when exiting a
[with expression or statement](ControlFlow.md#27-with-expressions-and-statements)

For example:

```belte
var stack = new Stack<int>();

with (stack.Push(3)) {
  // ...
}

public class Stack<type T> {
  public void Push(T item) {
    // ...
  } reverse {
    Pop();
  }

  public T Pop() {
    // ...
  }
}
```

In the above example, the method `Stack<T>.Push(T)` defines a reverse clause that will run at the end of the above
`with` statement.

The reverse clause can optionally accept a single parameter that automatically passes the return value of the target
method to communicate data between the two.

For example:

```belte
class A {
  public int Func(int val) {
    return val;
  } reverse (p) {
    // ...
  }
}

var a = new A();

with (a.Func(10)) {
  // ...
}
```

In the above example, the reverse clause will be executed with `p = 10`. The reverse parameter can also be explicitly
typed to any type that the return type of the target method can implicitly cast to:

```belte
class A {
  public int Func(int val) {
    return val;
  } reverse (decimal p) {
    // ...
  }
}
```

A state clause can be added to a method where when the data needed to reverse an operation does not naturally derive
from the operation's return value. State clauses can also be used to avoid polluting a method with a return value only
used in reversal when the method would otherwise have a void return.

For example, a method that appends an element to a list and is reversible:

```belte
public class List<type T> {
  public void Append(T value) {
    if (_res > _length) {
      _array[_length] = value;
      _length++;
      return;
    }

    ExpandStorage();
    _array[_length] = value;
    _length++;
  } state (int) {
    return _length - 1;
  } reverse (index) {
    RemoveAt(index);
  }
}
```

When calling `List<T>.Append()` normally, it has a void return. But when used in a with statement or expression, the
return value of the state clause will be stored and passed to the reverse clause when reversing:

```belte
List<int> myList = { 1, 2, 3 };

with (myList.Append(4)) {
  // myList = { 1, 2, 3, 4 }
  // ...
}

// myList = { 1, 2, 3}
```

The state clause can use any values of the target method (parameters and locals) as long as all code paths have assigned
a value to those values.

#### 4.2.2.3 Behavior Specifiers

Methods allow various behavior specifies which constrain behavior and allow certain optimizations to take
place. They are placed between the parameter list and body (before
[template constraint clauses](#451-constraint-clauses) if any).

```belte
int MyMethod(int arg) pure memoize {
  // ...
}
```

The following is a list of all the behavior specifiers. Some may be composed with each other:

| Specifier | Behavior | Composability |
| - | - | - |
| `memoize` | Compiler may cache results of the pure function using a map | Must be used with the `pure` specifier |
| `noalloc` | Heap allocations are not allowed (i.e. no `new` expressions) | Can be used with any other specifiers |
| `nothrow` | Exceptions cannot be thrown (i.e. no uncaught `throw` expressions) | Can be used with any other specifiers |
| `pure` | Method is a pure function (i.e. method has no side effects) | Can be used with any other specifiers |
| `expand` | Method is always inlined | Can be used with any other specifiers |

One example of an optimization that may take place is the caching of pure function calls to avoid performing duplicate
work. Consider the following method definition:

```belte
int PureFunc(int arg) pure { /* ... */ }
```

Because it is pure, the following code:

```belte
int myNum = PureFunc(10) * PureFunc(10);
```

May be rewritten into the following by the compiler:

```belte
int temp = PureFunc(10);
int myNum = temp * temp;
```

Specific types of functions may prohibit the use of certain specifiers. The following is a list of function types and
what behavior specifiers they allow:

| | [Ordinary Method](#422-methods) | [Local Function](ControlFlow.md#21-functions) | [Ordinary Operator](#4231-operator-overloading) | [Conversion Operator](#4232-casts) | [Literal Operator](#4233-user-defined-literals) | [Constructor](#44-constructors-and-finalizers) | [Destructor](ControlFlow.md#291-destructors) | [Finalizer](#44-constructors-and-finalizers) | [Reverse Funclet](#4222-state-and-reverse-clauses) | [State Funclet](#4222-state-and-reverse-clauses) |
| - | - | - | - | - | - | - | - | - | - | - |
| `memoize` | ✓ | ✓ | ✓ | ✓ | ✓ | ✗ | ✗ | ✗ | ✗ | ✗ |
| `noalloc` | ✓ | ✓ | ✓ | ✓ | ✓ | ✗ | ✓ | ✓ | ✗ | ✗ |
| `nothrow` | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✗ | ✗ |
| `pure` | ✓ | ✓ | ✓ | ✓ | ✓ | ✗ | ✗ | ✗ | ✗ | ✗ |
| `expand` | ✓ | ✗ | ✗ | ✗ | ✗ | ✗ | ✗ | ✗ | ✗ | ✗ |

Note that `memoize` is purely an optimization suggestion and does not guarantee the compiler will cache calls to that
function. Note additional restrictions apply, for example, memoization will not occur if the function signature contains
pointers to avoid stale cache hits.

Note that `nothrow` includes all potential managed exceptions (throw expressions, array accessing out of bounds,
invalid casts, etc.) but **does not include corrupted state exceptions** (such as pointer related segfaults).

Note that `pure` cannot be used on methods that have a [reverse clause](#4222-state-and-reverse-clauses).

Note that `pure` can read from instance data but cannot write to it. As such `pure` implies the
[method modifier `const`](#434-const). This means mutations to the underlying object can change the results of the
`pure` call as the object can be treated as though it was implicitly passed as an argument. To avoid stale cache hits,
`memoize` cannot be specified on non-static methods.

Note that `expand` is used to enable [inserting code from constant-expression parameters](Data.md#373-code-and-insert).

### 4.2.3 Operators

#### 4.2.3.1 Operator Overloading

Operators are similar to methods. They are declared as such:

```belte
class MyClass {
  public static MyClass operator+(MyClass left, MyClass right) {
    // ...
  }
}
```

Operator overloading is used to allow custom classes to use syntactical operators. Compound assignment and certain
increment operators must be public while all other operators must be both public and static.

| Operators | Notes |
| - | - |
| `+x`, `-x`, `!x`, `~x`, `++`, `--`, `x[]` | |
| `x + y`, `x - y`, `x * y`, `x / y`, `x ** y`, `x /\ y`, `x \/ y`, `x % y`, `x & y`, `x \| y`, `x ^ y`, `x << y`, `x >> y`, `x >>> y` | Must be static |
| `x == y`, `x != y`, `x < y`, `x > y`, `x <= y`, `x >= y` | Must be overloaded in the following pairs: `==` and `!=`, `<` and `>`, `<=` and `>=` |
| `+=`, `-=`, `*=`, `/=`, `**=`, `/\=`, `\/=`, `%=`, `&=`, `\|=`, `^=`, `<<=`, `>>=`, `>>>=` | Must be non-static |

The increment (`++` and `--`) operators have a static and non-static variant. If both are defined for a type, the
instance version is preferred:

```belte
MyClass myClass = /* ... */;
myClass++; // Instance increment is used

class MyClass {
  public static MyClass operator ++(MyClass operand) {
    // ...
  }

  public void operator ++() {
    // ...
  }
}
```

Operators can be templated as long as one of the parameters matches the containing type exactly:

```belte
class MyClass<type T> {
  public static MyClass<TOther> operator<type TOther> +(MyClass<TOther> left, MyClass<T> right) {
    // ...
  }
}
```

These operators will infer their template arguments from usage:

```belte
MyClass<int> a = /* ... */;
MyClass<bool> b = /* ... */;
MyClass<int> c = a + b; // Okay
```

#### 4.2.3.2 Casts

Explicit and implicit casts from or to the class type can be declared as such:

Implicit cast from `A` to `int`:

```belte
class MyClass {
  public static implicit operator int(A a) {
    // ...
  }
}
```

Explicit cast from `int` to `A`:

```belte
class MyClass {
  public static explicit operator A(int a) {
    // ...
  }
}
```

These casts are automatically applied when casting like normal:

```belte
A a = (A)3;
```

```belte
int a = new A();
```

Like operators, user-defined casts can be templated as long as either the parameter type or return type matches the
containing type exactly:

```belte
class MyClass<type T> {
  public static implicit operator<type TOther> MyClass<TOther>(MyClass<T> operand) {
    // ...
  }
}
```

Also like operators, their template arguments will be inferred from usage:

```belte
MyClass<int> a = /* ... */;
MyClass<bool> b = a; // Okay
```

Template argument inference will account for constraints. Consider this slightly more complex example with a bounded
integer type:

```belte
public struct Int<int Min = Int64.MinValue, int Max = Int64.MaxValue>
    where { Min <= Max; } {
  private int64 _value;

  public constructor(int64 value) {
    if (value < Min || value > Max)
      throw new ValueOutOfRangeException(value, Min, Max);

    _value = value;
  }

  public static implicit operator Int<Min, Max>(int64 value) {
    return new(value);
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
```

The last two user-defined casts on the type have identical signatures apart from their constraints, as such those
constraints will determine which call is used (note that implicit casts are always preferred over explicit casts):

```belte
Int<0, 5> a = 3;
Int<0, 6> b = a; // Implicit because the target bounds fully encompass the source bounds

Int<0, 5> a = 3;
Int<0, 3> b = (Int<0, 3>)a; // Explicit because the target bounds don't fully encompass the source bounds

Int<0, 5> a = 3;
Int<6, 10> b = a; // Invalid because neither cast allows bounds with no overlap
```

#### 4.2.3.3 User-Defined Literals

Similar to [user-defined casts](#4232-casts), custom literal suffixes can be defined:

```belte
struct Time {
  int milliseconds;

  constructor(int milliseconds) {
    this.milliseconds = milliseconds;
  }

  static Time literal ms(int milliseconds) {
    return new Time(milliseconds);
  }

  static Time literal s(int seconds) {
    return new Time(seconds * 1000);
  }
}
```

A custom literal conversion is a public static method that returns the containing type, uses the `literal` keyword, and
whose name is the desired literal suffix. Literal methods must have exactly 1 parameter. The parameter type must be a
type represented by a literal: this includes all numeric types, `char`, and `string`. `uint8*` and `char*` are also
valid because of [c-string literals](LowLevelFeatures.md#614-c-strings). Suffixes are case-sensitive.

With the above struct definition, the following can be done:

```belte
Time myTime = 3s; // myTime.milliseconds = 3000
Time myOtherTime = 30ms; // myOtherTime.milliseconds = 30
```

Another example:

```belte
Sleep(500ms);

void Sleep(Time time) { /* ... */ }
```

Prefixed literals (such as interpolated strings and hexadecimal numerics) also support suffixes:

```belte
var myNum = 10;
A myA = f"num is {myNum}"a; // myA.str = "num is 10A"

class A {
  public string str = "";

  public static A literal a(string str) {
    return new A()..str = (str + "A");
  }
}
```

### 4.2.4 Properties

Properties are members that are accessed similarly to fields but behave more like methods. They consist of a getter
and setter method that is called when the property is read from or assigned to respectively. If a getter is not defined,
the property cannot be read from. Likewise, if a setter is not defined, the property cannot be assigned to. Accessors
without a body automatically read/write to a backing field. The following declarations are equivalent:

```belte
class A {
  private int _backingField = 0;

  public property int myProperty {
    get {
      return _backingField;
    }
    set {
      _backingField = value;
    }
  }
}
```

```belte
class A {
  private int _backingField = 0;

  public property int myProperty {
    get => _backingField;
    set => _backingField = value;
  }
}
```

```belte
class A {
  public property int myProperty { get; set; }
}
```

In setters, a local `value` is defined which acts as the value being assigned:

```belte
myA.myProperty = 3; // value = 3

class A {
  private int _backingField = 0;

  public property int myProperty {
    get => _backingField;
    set => _backingField = value;
  }
}
```

In both accessors, a field expression can be used to read/write to a backing field without explicitly defining one. The
following declarations are equivalent:

```belte
class A {
  private int _backingField = 0;

  public property int myProperty {
    get => _backingField;
    set => _backingField = value;
  }
}
```

```belte
class A {
  public property int myProperty {
    get => field;
    set => field = value;
  }
}
```

Like methods, properties can be overridden. Properties can also be marked `const` meaning they do not affect instance
data like in methods marked likewise. Properties cannot be `final` or `constexpr`.

A read-only property (one that cannot be assigned to and does not have it's own backing storage) can be written
concisely as such:

```belte
class A {
  public property int myProperty => GetSomeData();

  private int GetSomeData() {
    // ...
  }
}
```

As the properties do not have inherent storage, the value of the property is recalculated for every read:

```belte
var myA = new A();
var local1 = myA.myProperty; // local1 = 0
var local2 = myA.myProperty; // local2 = 1
var local3 = myA.myProperty; // local3 = 2

class A {
  private int _backingField = 0;

  public property int myProperty => GetSomeData();

  private int GetSomeData() {
    return _backingField++;
  }
}
```

#### 4.2.4.1 Definite Assignment

Non-nullable properties that use an implicit backing field without an initializer require definite constructor
assignment:

```belte
class MyClass {
  property int myProperty { get => field; }

  public constructor(int p) {
    myProperty = p;
  }
}
```

Property definite assignment analysis uses the same rules as [field definite assignment](#4211-definite-assignment).

Properties can instead have an initializer:

```belte
class MyClass {
  property int myProperty { get => field; } = 0;

  public constructor() {
    // No constructor assignment necessary
  }
}
```

## 4.3 Modifiers

Fields can be marked `const`, `final`, and `constexpr` which shares the same meaning as when those modifiers are applied
to locals, which can be [read about here](Data.md#331-modifiers). Fields can also be references which can be
[read about here](Data.md#35-references).

### 4.3.1 Accessibility Modifiers

Most symbols (types, fields, methods, etc.) have an accessibility modifier that describes which symbols can refer to it.

An explicit accessibility modifier is not required. Struct, interface, and file-scoped class members default to public,
namespace members default to internal, and everything else defaults to private.

For example:

```belte
public class A {
  // Both f1 and f2 are private
  private int f1;
  int f2;

  public int f3;

  protected int f4;

  internal int f5;

  // `internal | protected` is a single accessibility
  internal | protected int f6;

  // `internal & protected` is a single accessibility
  internal & protected int f7;
}
```

The accessibilities are:

| Modifier | Accessibility |
| - | - |
| `public` | Anything can access the symbol |
| `internal` | Anything in the same assembly can access the symbol |
| `protected` | The enclosing type and inheritors can access the symbol |
| `private` | The enclosing type can access the symbol |
| `internal \| protected` | Anything in the same assembly can access the symbol and inheritors of the enclosing type can access the symbol |
| `internal & protected` | The enclosing type and inheritors in the same assembly can access the symbol |

Certain members have additional restrictions. For example, [operators](#423-operators) must be public, and namespace
must be public or internal.

### 4.3.2 Overriding Modifiers

By default, members cannot be overridden. To allow a member to be overridden, it can be marked `virtual`. Virtual
members still require a definition. To override a virtual member, the override can be marked `override`. To instead
hide a member without overriding, a member can be marked `new`. A member cannot be marked as both `override` and `new`
or `virtual`.

An overriding member can be marked `sealed` to prevent classes deriving from it to override the member again.

Similar to `virtual`, a member can be marked `abstract`. Abstract members must be overridden in all non-abstract child
implementations, and as such abstract members do not have a definition when declared.

Currently, these modifiers only apply to methods.

### 4.3.3 Static and ConstExpr

Class members are instance members by default, meaning they require an instance to access. With the `static` and
`constexpr` keywords methods and fields respectively can be accessed without an instance.

```belte
class MyClass {
  public constexpr int a = 3;

  public static void B() { }
}

var myA = MyClass.a;
MyClass.B();
```

Classes themselves can also be marked as `static`, meaning that all contained members must also be static or constant
expressions.

Static fields can be accessed without an instance and refer to a global singleton of the containing class. A private
static constructor can be defined for a class that will run the first time a static field is accessed.

### 4.3.4 Const

Methods marked as `const` cannot modify instance data or call instance methods not marked `const`.

```belte
class A {
  int a = 0;

  public const int M1() {
    return a; // Allowed, read from instance data
  }

  public const void M2() {
    a = 1; // Disallowed, write to instance data
  }

  public const void M3() {
    ConstMethod(); // Allowed, call to const method
  }

  public const void M5() {
    NonConstMethod(); // Disallowed, call to non-const method
  }

  public void NonConstMethod() {
    // ...
  }

  public const void ConstMethod() {
    // ...
  }
}
```

A `const` local of a class type can only read fields and call `const` methods.

```belte
const myA = new A();
myA.ConstMethod(); // Allowed
myA.NonConstMethod(); // Disallowed
```

### 4.3.5 Sealed and Abstract

Classes can be marked as `sealed` to indicate that they cannot be derived.

```belte
sealed class A { }
```

Classes can be marked as `abstract` to indicate that they must be derived.

```belte
abstract class A { }
```

## 4.4 Constructors and Finalizers

When creating an object, values can be passed to modify the creation process. By default, no values are passed:

```belte
class MyClass { }

new MyClass();
```

But with a constructor data can be allowed to be passed when creating the object. Constructors are declared similar to
methods, but do not have a return type and they use the `constructor` keyword in place of an identifier.

```belte
class MyClass {
  int myField;

  public constructor(int a) {
    this.myField = a;
  }
}

new MyClass(4);
```

Finalizers run when the garbage collector cleans up the memory used by an object. One can be defined per class to run
some code right before the garbage collector does this:

```belte
class MyClass {
  finalizer() {
    // Cleanup ...
  }
}
```

## 4.5 Templates

Classes can be declared as templates and take in template arguments that change how the class operates at runtime.
Template arguments can either be compile-time constants or types (similar to C++ templates and C# generics).

To demonstrate this concept, a simplified definition for a List type is shown:

```belte
class List<type t> {
  t[] array;
  int length;

  public constructor(t[] array) {
    this.array = array;
    length = array.Length())
  }

  public static ref t operator[](List<t> list, int index) {
    return ref list.array[index];
  }
}
```

This List template can be used to create List objects of different types:

```belte
var myList = new List<int>(
  { 1, 2, 3 }
);

var myList = new List<string>(
  { "Hello", "world!" }
);

var myList = new List<bool[]>(
  {
    { true, false },
    { false },
    { true, true, false }
  }
);
```

These types are not limited to primitives:

```belte
var myList = new List<List<int>>({
  new List<int>({ 1, 2, 3 }),
  new List<int>({ 3 }),
  new List<int>({ 3, 3, 2, 45 })
});
```

Template parameters can have default values similar to method or function parameters:

```belte
class A<int T = 10> { }

A a; // Same as `A<10> a;`
```

For default types, a `typeof(<type>)` expression can be used:

```belte
class A<type T = typeof(int)> { }

A a; // Same as `A<int> a;`
```

### 4.5.1 Constraint Clauses

Templates can be constrained at compile-time to ensure intended functionality. These constraints are defined within a
single `where` block in the class header.

#### 4.5.1.1 Expression Constraints

These expressions are enforced at compile-time, and as such they must be computable at compile time. To be computable
at compile time, the set of allowed expressions is limited:

| Expression | Additional Restrictions |
| - | - |
| Unary | |
| Binary | |
| Ternary | |
| Cast | Only compiler-computable casts; only casts between primitives |
| Index | Only constant indexes on constant initializer lists |
| Member access | Only when accessing members that are compile-time constants, meaning the accessed expression does not need to be a compile-time constant |
| Extend | Only on type template parameters |
| Initializer list | Only when every item is a compile-time constant |
| Literal | |
| Variable | Only template parameters |

Given the class definition:

```belte
class Int<int min, int max> where { min <= max; } {
  // ...
}
```

Then we can see the following examples:

```belte
Int<0, 10>
Int<5, 5>
Int<10, 0> // Compile error
```

#### 4.5.1.2 Special Constraints

The following constraints only apply to type template parameters:

A `T extends C` constraint ensures template parameter `T` is or derives from class `C`.

A `T implements I` constraint ensures template parameter `T` implements interface `I`. This constraint can include
multiple interface types, i.e. `T implements I1, I2, I3` ensures template parameter `T` implements interfaces `I1`,
`I2`, and `I3`.

A `T has default` constraint ensures template parameter `T` has a default value (i.e. can use the
[`default` literal](Data.md#315-default-literal) on it).

A `T has constructor` constraint ensures template parameter `T` has a public parameterless constructor (i.e. can create
using `new T()`).

A `T is struct` constraint ensures template parameter `T` is a value type (struct or primitive).

A `T is class` constraint ensures template parameter `T` is a reference type (class or array).

A `T is notnull` constraint constrains the template parameter `T` to being a non-nullable type. Non-nullable annotations
are disallowed on type template parameters, so this constraint is required for the template class to know the template
parameter is a non-nullable type.

These constraints can usually be combined, which the exception that a template parameter cannot be constrained to both
a reference type and a value type, and cannot have conflicting extend constraints. For an example of combining
constraints:

```belte
class A<type T> where { T is struct; T has default; T is notnull; } {
  public static T GetDefault() {
    return default;
  }
}

var s = A<S>.GetDefault();
Console.PrintLine(s.a); // 0

struct S {
  int a;
}
```

#### 4.5.1.3 Method Constraints

A compile-time type template parameter can use method constraints to enforce the definition of a method on that type.
This allows interface-like behavior without needing template arguments to be aware of a particular interface.

For example:

```belte
class A {
  public static int Transform<type $T>(int p) where { T has static int TransformImpl(int p); } {
    return T.TransformImpl(10);
  }
}

class B {
  public static int TransformImpl(int p) { return p; }
}

A.Transform<B>(10);
```

Method constraints take the form `<template parameter> has <method signature>;` where the method signature has a default
accessibility of `public`, does not allow a body, and otherwise is identical to ordinarily defining a method. Method
constraints allow static and instance ordinary methods, as well as constructors, destructors, finalizers, operators,
conversions, and literal operators.

For example:

```belte
class A {
  public static T Add<type $T>(T a, T b) where { T has static T operator+(T a, T b); } {
    return a + b;
  }
}

class B {
  public static B operator+(B a, B b) {
    // ...
  }
}

var left = new B();
var right = new B();
A.Add(left, right);
```

### 4.5.2 Compile-Time Type Template Parameters

By default, all type template parameters are reified generics that resolve at runtime. To instead have type template
parameters expand at compile time like non-type template parameters do, they can be marked:

```belte
// '$' indicates the type template parameter should be evaluated at compile time
class A<type $T> { }
```

Alternatively, given a declaration that has runtime type template parameters, a specific instantiation can be expanded
at compile time using the `template` keyword:

```belte
class A<type T> { }

A<template int> a = new();
```

This is useful for when using types that are normally reified generics in performance critical code.

Note that template specialization can only be performed in the type in question is defined in the same assembly, or the
reference assembly has valid template metadata that can be read from to instantiate it. (For example, a DLL compiled
with the [*--notemplatemetadata* flag](../Buckle.md#--notemplatemetadata) does not create template metadata so no types
from it can be specialized or instantiated unless they only have runtime type template parameters.)

### 4.5.3 Reified Generics versus Compile-Time Templates

By default, all type template parameters are implemented as .NET reified generics, a.k.a. normal C# generics. This means
they are better for binary size, dynamic code, C# interoperability, and public APIs.

All other template parameters are implemented as compile-time templates, similar to C++. This means each unique
instantiation will add a completely new type definition to the assembly, increasing binary size. This also means they
are not treated like generics when using .NET Reflection. Templates should be used either when the underlying template
parameter type is not a type, or in specialized cases.

When creating public APIs, reified generics should be preferred. Consider:

```belte
class List<type $T> { ... }
```

and

```belte
class List<type T> { ... }
```

The second definition is most likely better because it uses reified generics which is better for general purpose use
cases.

Also consider using template specialization instead of compile-time templates in the declaration if possible. In other
words, prefer:

```belte
class List<type T> { ... }

List<template int> myList = new();
```

over:

```belte
class List<type $T> { ... }

List<int> myList = new();
```

Both options result in the same code for the particular instantiation used by `myList`, but the former keeps the type
definition reified for general use cases.

## 4.6 Enums

Enums are value types that contain a list of integral constants. Enum field values implicitly start at 0 and count up,
but explicit values can be specified. The underlying integral type defaults to `int` but can be specified:

```belte
enum MyEnum extends uint8 {
  Field1,
  Field2,
  // ...
}
```

Where `Field1` equals 0 and `Field2` equals 1. Explicitly declaring field values can be done as such:

```belte
enum MyEnum {
  Field1 = 300,
  Field2 = 400,
  // ...
}
```

Creating an instance of an enum type is done by initializing to a field of the enum:

```belte
MyEnum myLocal = MyEnum.Field1;

enum MyEnum {
  Field1,
  // ...
}
```

Instances of enum types can interact with their underlying integral type implicitly:

```belte
int myLocal = MyEnum.Field1 + 10;
// myLocal = 20

enum MyEnum {
  Field1 = 10
}
```

### 4.6.1 Flags

The `flags` keyword can be used to signal to other developers that the enum is meant to be used with multiple fields
at the same time. For example:

```belte
var myLocal = MyEnum.Field1 | MyEnum.Field2;

enum flags MyEnum {
  None,
  Field1,
  Field2,
}
```

Beyond documentation, the `flags` keyword also changes the default value behavior of enum fields. Instead of
incrementally counting up from 0, enum fields will count up in powers of 2 starting at 1 (1, 2, 4, 8, etc.) so that when
the fields are combined their bits do not conflict. You can still give fields explicit values like normal.

Additionally, flags enums string cast will display each field component of the value. For example:

```belte
var myLocal = MyEnum.Field1 | MyEnum.Field2;
var myString = (string)myLocal; // myString = "Field1, Field2"

enum flags MyEnum {
  Field1,
  Field2,
}
```

If a default flag at 0 is created the fields will still count up by powers of 2:

```belte
enum flags MyEnum {
  None = 0,
  Field1, // 1
  Field2, // 2
  Field3, // 4
}
```

### 4.6.2 Implicit Enum Fields

In target typed expressions, an implicit enum field expression can be used which omits the enum type name. The following
are equivalent:

```belte
var myLocal = MyEnum.Field1;
MyEnum myLocal = .Field1;
```

Any target typed expression context supports this shorthand, which also includes method arguments:

```belte
Func(.Field1);

void Func(MyEnum param) { /* ... */ }
```

Binary operators also support one or both operands being an implicit enum field. If one side is an implicit enum field,
it is target typed to the type of the other operand. If both operands are implicit enum fields, they are both target
typed to the result of the entire expression:

```belte
enum flags MyEnum {
  A,
  B,
  C
}

// type of '.A' is inferred from right operand 'MyEnum.B'
var local1 = .A | MyEnum.B;

// type of '.A' and '.B' are both inferred from the left side of the assignment 'local2'
MyEnum local2 = .A | .B;
```

Nested binary operators are also supported:

```belte
MyEnum myLocal = .A | .B | .C;
```

### 4.6.3 Bit Testing

The traditional way to test for the presence of a enum field is to use a bit test:

```belte
var f = F.B;

if (f & F.B != 0) { /* ... */ }

enum flags F {
  None,
  A,
  B,
  C
}
```

To simplify this, enum fields can be qualified with an instance receiver in which case the bit test will be performed
implicitly:

```belte
var f = F.B;

if (f.B) { /* ... */ }
```

### 4.6.4 Methods

Enums don't contain methods in metadata, but methods can be written inside of an enum for convenience.

A static method is treated the same as an ordinary static method where it is qualified with the enum name. A non-static
method is called off of a receiver that is of the enclosing enum type. Inside of a non-static enum method, `this` refers
to an instance of the enum (that is, the value type).

For example:

```belte
var f = F.B;
return f.IsAOrB(); // true

enum flags F {
  None,
  A,
  B,
  C,

  public bool IsAOrB() {
    return this == .A || this == .B;
  }
}
```

Note that by using the [bit testing shorthand](#463-bit-testing) the method `IsAOrB` could also be written:

```belte
public bool IsAOrB() {
  return this.A || this.B;
}
```

Methods inside of an enum can inter-splice the enum fields, but note that any preceding fields must include a trailing
comma for the method to be parsed correctly:

```belte
enum E {
  public static void M1() { }

  A,
  B,

  public static void M2() { }

  C,

  public static void M3() { }
}
```

### 4.6.5 Anonymous Enums

Anonymous enums can be defined in any type location. Fields of anonymous enums must be referenced through
[implicit enum field expressions](#462-implicit-enum-fields).

```belte
enum { A, B, C } local = .A;
```

```belte
var local = (enum { A, B, C })0;
```

```belte
class A {
  enum { A, B, C } field = default;
}
```

Anonymous enums cannot contain methods. Anonymous enums can be marked as `flags` and can specify an underlying type:

```belte
enum flags extends uint16 { A, B, C } local = .A | .B;
```

## 4.7 Namespaces

Namespaces can optionally be defined in a source file to organize types. Namespace names allow periods.

```belte
namespace MyNamespace {
  class A {
    // ...
  }

  // ...
}
```

Instead of using enclosing curly braces, namespaces can be scoped to the entire source file. Only one namespace can be
used per file if they are file scoped:

```belte
namespace MyNamespace;

class A {
  // ...
}
```

## 4.8 Using Directives

Using directives can be used to access namespace or class members without needing to type the qualifier when outside of
the container. Using namespace directives follow the format `using <namespace name>;`.

```belte
namespace MyNamespace {
  public class A { }
}
```

```belte
using MyNamespace;

var a = new A();
```

Using class directives follow the format `using static <class name>;`.

```belte
public class A {
  public class B { }
}
```

```belte
using static A;

var b = new B();
```

Using directives can be tied to the source file or to a namespace:

```belte
namespace A {
  using /* ... */;
}
```

### 4.8.1 Aliasing

An alias can be defined to allow referencing a symbol with another name, typically for brevity or clarity:

```belte
using D = A.B.C.D;

namespace A {
  namespace B {
    namespace C {
      public class D { }
    }
  }
}

var a = new D();
```

Aliases can contain [nullability annotations](Data.md#34-annotations):

```belte
using Num = int?;
```

When using the alias, additional annotations can be used:

```belte
using Num = int?;

// type is 'int?'
Num num1 = 0;
// type is 'int!'
Num! num2 = 0;
```

In addition to namespaces and types, aliases can be methods. Method aliases represent the entire method group:

```belte
using M = A.M;

public static class A {
  public static void M() { }
  public static void M(int a) { }
}

M();
M(10);
```

The alias method group can be constructed or unconstructed:

```belte
using M = A.M<int>;

public static class A {
  public static void M<type T>() { }
}

M();
```

```belte
using M = A.M;

public static class A {
  public static void M<type T>() { }
}

M<int>();
```

### 4.8.3 Global Using Directive

A `global using` directive can be used to apply a using directive to an entire project instead of only in the source
file where the directive is placed.

### 4.8.2 Global Disambiguation

A `global::` qualifier can be used to disambiguate cases where it is not clear what member is being referred to due to
the usage of using directives:

```belte
using N;

class A { }

namespace N {
  public class A { }
}

var a = new A(); // ambiguous
var a = new global::A(); // clear
```

## 4.9 Structs

Structs are similar to classes. Unlike classes, structs are value types (passed by value). Structs are a collection of
ordered fields:

```belte
struct A {
  int a;
  bool b;
}
```

Structs always have a parameterless constructor that sets every member to it's default value. From there, fields can be
set. Unlike class fields, struct fields are assigned a default value instead of requiring definite assignment. As such,
struct fields must be of a type that has a default value (e.g. non-nullable reference types are not allowed).

```belte
var myStruct = new A();
myStruct.a = 3;
myStruct.b = true;

struct A {
  int a;
  bool b;
}
```

A [cascade expression](Data.md#3241-xy) can be used to simplify this process:

```belte
var myStruct = new A()
  ..a = 3
  ..b = true;

struct A {
  int a;
  bool b;
}
```

Because struct fields cannot have explicit initializers, structs can only contain fields of types with a default value.

Accessibility modifiers can still be used in structs to make members private:

```belte
struct A {
  private int a;
}
```

Similar to classes, structs can contain members such as constructors and methods or other nested types:

```belte
struct A {
  int a;

  public constructor() {
    a = 3;
  }
}
```

Note that any parameterless struct constructors must be made public, but this is the default accessibility modifier so
the following is also correct:

```belte
struct A {
  int a;

  constructor() {
    a = 3;
  }
}
```

While normal fields cannot contain initializers, static or constexpr fields still can:

```belte
struct A {
  static const int f1 = 3; // OK
  constexpr int f2 = 10; // OK
  int f3 = 3; // Invalid
}
```

Structs can implement [interfaces](#410-interfaces) but cannot explicitly inherit:

```belte
struct A implements I1, I2 { /* ... */ }
```

### 4.9.1 Unions

A union struct is a struct where all of the fields overlap in memory. Because of this, assigning to any field in the
union may effect the other fields:

```belte
var myUnion = new A();
myUnion.a = 5;
Console.PrintLine(myUnion.b); // 5

union A {
  int32 a;
  int16 b;
}
```

An anonymous union can be used inside of a struct to align certain fields together:

```belte
var myStruct = new A()
  ..a = 3
  ..c = 10;

Console.PrintLine(myStruct.b); // 10

struct A {
  int32 a;

  union {
    int32 b;
    int16 c;
  }
}
```

In this example, the fields `b` and `c` are overlapping with each other but not with `a`.

## 4.10 Interfaces

Interfaces can be used to compose functionality in classes by defining methods that the derived classes must implement:

```belte
interface MyInterface {
  void Method();
}

class Class1 implements MyInterface {
  public override void Method() {
    // ...
  }
}

class Class2 implements MyInterface {
  public override void Method() {
    // ...
  }
}
```

Unlike [abstract classes](#435-sealed-and-abstract), an interface cannot define behavior. Additionally, a class can
implement (derive from) multiple interfaces while it can only extend (inherit) one class. Structs can implement
interfaces but cannot explicitly inherit.

A data container can be typed to an interface:

```belte
MyInterface a = new Class1();
```

The [`is`, `isnt`, and `as` operators](Data.md#323-isisntas-operators) also work with interfaces the same way they work
with classes.

### 4.10.1 Explicit Implementations

In cases when implementing multiple interfaces with members with the same signature, or in cases where copying down all
type template parameter constraint clauses is verbose, an explicit interface specifier can be used. The following are
equivalent (note that with explicit interface specifiers, accessibility modifiers become disallowed):

```belte
interface A {
  void M<type T>(T t) where { T has constructor; };
}

class C implements A {
  public void M<type T>(T t) where { T has constructor; } { }
}
```

```belte
interface A {
  void M<type T>(T t) where { T has constructor; };
}

class C implements A {
  void A.M<type T>(T t) { }
}
```

## 4.11 Attributes

There are currently a small number of attributes recognized by the compiler: `DllImport`, `Unmanaged`, and
`MustUseReturnValue`.

The `MustUseReturnValue` attribute causes calls of target method to raise an error if the return value is completely
ignored. Discarding the return value is still permitted:

```belte
class A {
  [MustUseReturnValue]
  public static bool M() { /* ... */ }
}

A.M(); // Error
_ = A.M(); // Okay
```

Methods returning void cannot use the `MustUseReturnValue` attribute.

- See also [`DllImport` attribute](LowLevelFeatures.md#67-extern-methods).
- See also [`Unmanaged` attribute](LowLevelFeatures.md#672-unmanaged-methods).

## 4.12 Non-Template Constraints

Non-template methods can have [expression constraint clauses](#4511-expression-constraints):

```belte
void SafeDiv(int left, constexpr int right) where { right != 0; } {
  return left / right;
}

SafeDiv(10, 5); // Okay
SafeDiv(10, 0); // Compile-time error
```

## 4.13 Forward Directives

Forward directives are very similar to [using directives](#48-using-directives), except instead of adding symbols to
the scope they specify what symbols to add to the scope if the enclosing namespace is targeting by a using directive.
Forward directives can be thought of as namespace exports.

Forward directives can target namespaces, classes, or be aliases. Forward directives must be within an explicit
namespace declaration (i.e. not allowed in the global namespace).

For example:

```belte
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
```

In this example, namespace `P` does not explicitly target namespace `B` with a using directive, but it is implicitly
added to scope by the `forward B;` directive inside of namespace `A` which is targeting by a using directive.

```belte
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
```

As seen in the above example, classes can be forwarded by using `forward static` similar to
[`using static`](#48-using-directives).

```belte
namespace A {
  forward D = C;
  forward M = C.M1;

  public class C {
    public static void M1() { }
    public static void M1(int p) { }
  }
}

namespace P {
  using A;

  public static class Program {
    public static void Main() {
      var a = new D();
      M();
      M(10);
    }
  }
}
```

The above example shows forwarding aliases.
