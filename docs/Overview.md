## Table of Contents
- [Introduction](#introduction)
  - [Background and History](#background-and-history)
  - [Creating Mocks](#creating-mocks)
    - [API Generation](#api-generation)
    - [Mocking Simple Methods](#mocking-simple-methods)
    - [Code Generation Accessibility](#gode-generation-accessibility)
    - [Parameter Verification](#parameter-verification)
    - [Method Call Counts](#method-call-counts)
    - [Implementing Handled Methods](#implementing-handled-methods)
    - [Returning Values](#returning-values)
    - [Passing Constructor Arguments to a Mock](#passing-constructor-arguments-to-a-mock)
    - [Mocking Generic Methods and Types](#mocking-generic-methods-and-types)
    - [Mocking Methods with `ref/out/in` Parameters or `ref readonly` Return Values](#mocking-methods-with-refoutin-parameters-or-ref-readonly-return-values)
    - [Mocking Properties](#mocking-properties)
    - [Mocking Indexers](#mocking-indexers)
    - [Mocking Events](#mocking-events)
    - [Default Interface Members](#default-interface-members)
    - [Optional Arguments](#optional-arguments)
    - [Handling Asynchronous Code](#handling-asynchronous-code)
    - [`dynamic` Types](#dynamic-types)
    - ["Special" Types](#special-types)
    - [Replacements](#replacements)
  - [Using Makes](#using-makes)
  - [Manually Creating Intermediary Types](#manually-creating-intermediary-types)
  - [Unhandled Situations](#unhandled-situations)
- [Conclusion](#conclusion)
  
# Introduction

New to Rocks? In this page, we'll cover the essentials of what Rocks can do so you can get up to speed on the API with little effort. We'll go through creating mocks and how you handle methods, properties and events.  We'll demonstrate how you can test asynchronous code, and use `dynamic` and "special" types. We'll show what "makes" are and where they're useful.

If something is unclear after reading the documentation, you can always browse the tests in source to see specific examples of a case that may not be covered in detail here. If you are still unable to determine how something works, feel free to drop a message in the [Discord server](https://discord.gg/ZXMhkKsMRb), or add an issue [here](https://github.com/JasonBock/Rocks/issues).

## Background and History

There are great mocking libraries out there, like [Moq](https://github.com/moq/moq "Moq mocking framework on GitHub") and [NSubstitute](http://nsubstitute.github.io/ "NSubstitute: A friendly substitute for .NET mocking libraries"), so why did I decide to create YAML (yet another mocking library) in 2015? There are essentially two reasons.

The first reason relates to how code generation is typically done with mocking libraries. Most (if not all) used an approach that ends up using `System.Reflection.Emit` to create a mock type on the fly, which requires knowledge of IL, or a library like [`Castle.DynamicProxy`](https://github.com/castleproject/Core) to facilitate the mock generation with IL. This is not a trivial endeavour. Furthermore, the generated code can't be stepped into during a debugging process. I wanted to write a mocking library with the new Compiler APIs (Roslyn) to see if I could make the code generation process for the mock much easier and allow a developer to step into that code if necessary.

The other reason was being able to pre-generate the mocks for a given assembly, rather than dynamically generate them in a test. This is what the [Microsoft Fakes Library](https://docs.microsoft.com/en-us/visualstudio/test/code-generation-compilation-and-naming-conventions-in-microsoft-fakes?view=vs-2019 "Microsoft Fakes: Generate & compile code; naming conventions - Visual Studio (Windows) | Microsoft Docs") can do, but I wanted to be able to do it where I could easily modify a project file and automatically generate those mocks.

This is what Rocks can do. Mocks are created by generating C# code on the fly and compiling it with the Compiler APIs via a source generator. This makes it trivial to step into the mock code. Since the mock is generated C# code, **any** language feature in C# can be supported, such as optional parameters and pointer values. So, feel free to test Rocks out, and see what you think. Even if you don't use it as your primary mocking library, you may see just how easy it to generate code on the fly with the new Compiler APIs. Enjoy!

## Creating Mocks

There's a lot of scenarios that can be encountered when you want to create a mock. In this section we'll cover all of them.

### API Generation

When you want to create a mock using Rocks, you'll follow this typical flow:

* Add an instance of the `[Rock]` or `[RockPartial]` attribute, targeting the type to mock
* Create an instance of `RockContext` to manage mock creation and verification
* Make an instance of the expectations object through the `Create()` method on `RockContext`
* Create a set of expectations first through the "Setups" property on the expectations instance
* Create an instance of the mock via the `Instance()` method
* Use the mock with the code under test.

The following sections will clarify different aspects of this flow.

Keep in mind that Rocks should let you override or implement any member on the type you are targeting if it can (e.g. the given type is not `sealed`). That is one of the core design goals of Rocks. As of `9.0.0`, the only known feature that Rocks does not support is static abstract members in interfaces, but there is an [issue](https://github.com/JasonBock/Rocks/issues/311) to track work to make this happen.

> [!NOTE]
> If you use Rocks and you get an error akin to having a `Microsoft.CodeAnalysis` version mismatch, you may need to update the version of the .NET SDK you have installed.

### Mocking Simple Methods

Creating a mock in Rocks is pretty easy. Let's say you have an interface defined like this:

```csharp
public interface IAmSimple
{
  void TargetAction();
  int TargetFunc();
}
```

There's two ways you can create a mock for this type. The first one uses `RockAttribute`. You define expected interactions, use the mock, and verify the expectations:

```csharp
[assembly: Rock(typeof(IAmSimple), BuildType.Create)]

var expectations = new IAmSimpleCreateExpectations();
var setups = expectations.Setups;
setups.TargetAction();
setups.TargetFunc().ReturnValue(44);

var mock = expectations.Instance();
mock.TargetAction();
var result = mock.TargetFunc();
// result is equal to 44
expectations.Verify();
```

The mocking process starts by instantiating an `IAmSimpleCreateExpectations` object. When `RockAttribute` is added, Rocks will interrogate the type provided in the first constructor parameter. It will then create a property called "Setups" that contains members that mimic the mockable members on the target type. In the example, you can call `TargetAction()` and `TargetFunc()` to state that you expect these members to be called. For `TargetFunc()`, you can also specify the return value via the `ReturnValue()` method. You can also specify `BuildType.Make` to create a "make" type. Makes will be covered later on in this document. 

To be clear, you are **not** invoking these members on a mock instance at this point. You're simply setting expectations on members that you expect to be used when code is under test. These members are synthesized by Rocks to look like the members on the target type. Also, you don't have to create a variable called `setups` to reference the `Setups` property value, but if you're doing a number of expectation definitions for a mock, this may make code a bit easier to read. In the rest of the examples in this document, we'll use both the `Setups` property on the expectations instance directly as well as set the `Setups` property to a local variable used for multiple setups.

`RockAttribute` can only exist at the assembly level. If you have multiple instances of these attributes defined in a project targeting the same type to mock, only one expectations class will be generated. The names of the generated expectation types follow these patterns:

* `Rock(typeof(MyType), BuildType.Create)` generates `MyTypeCreateExpectations`
* `Rock(typeof(MyType), BuildType.Make)` generates `MyTypeMakeExpectations`
* `Rock(typeof(MyType), BuildType.Create | BuildType.Make)` generates both `MyTypeCreateExpectations` and `MyTypeMakeExpectations`

In other words, the naming pattern is `{Mock type name}{Mock kind}Expectations`. The expectation type is generated within the same namespace that the mock type resides within (if one exists).

There's another way to generate the mocking infrastructure, and that's through partial types:

```c#
[RockPartial(typeof(IAmSimple), BuildType.Create)]
public sealed partial class SimpleExpectations;

var expectations = new SimpleExpectations();
expectations.Setups.TargetAction();
expectations.Setups.TargetFunc().ReturnValue(44);

var mock = expectations.Instance();
mock.TargetAction();
var result = mock.TargetFunc();
// result is equal to 44
expectations.Verify();
```

With `RockPartialAttribute`, you can define the name of the expectations type, its' visibility, etc. The choice to use `RockAttribute` or `RockPartialAttribute` is up to you. Both approaches will generate the same code, just with different names.

Once you set your expectations, you can create an instance of the mock from the generated `Instance()` method. If the target type has multiple constructors with different parameters, `Instace()` methods will generated for each constructor - constructors will be covered in detail in [this section](#passing-constructor-arguments-to-a-mock).

> [!NOTE]
> All mocks generated with Rocks are strict. That is, if you didn't set up an expectation for the `TargetAction()` call, the `Verify()` call would fail with a `VerificationException`. This exception type provided details on why verification failed.

With 9.1.0, Rocks now includes a refactoring that makes it easier to create a `[Rock]` definition when you're in an IDE like Visual Studio or Rider. If your cursor is on an identifier name, a type definition, or other elements in your code, you can use your IDE to invoke a refactoring. The following screenshot shows you what this looks like in Visual Studio:

![using refactoring in VS](./Refactoring%20in%20Visual%20Studio.png)

The target type will depend on where your cursor is in the file.

You can define a `<RocksAttributeFile>` project property to specify a file that the `[Rock]` definition will be created (you'll also need to define that property name using `<CompilerVisibleProperty>`). If you don't do this, the new definition will be created in the same file where the refactoring was invoked. For an example, look at the `Rocks.Scenarios.csproj` file in the `Rocks.Scenarios` solution with the Rocks repository.

### Code Generation Accessibility

In 10.3.0, you can now specify the accessibility of the generated mock members. This is useful if you're building a library that's used by other testing libraries and you want to easily share the generated code that Rocks make. To do this using `RockAttribute`, you set the `codeAccessibility` parameter:

```c#
[assembly: Rock(typeof(IAmSimple), BuildType.Create, CodeAccessibility.Public)]
```

The default value is `CodeAccessibility.Internal` as that's what Rocks did before 10.3.0. Setting it to `CodeAccessibility.Public` will make **all** generated types and their members needed for mocking `public`. Setting it to `CodeAccessibility.Internal` makes them `internal`.

For `RockPartialAttribute`, the accessibility of the partial type dictates the accessibility of the generated members:

```c#
[RockPartial(typeof(IAmSimple), BuildType.Create)]
internal sealed partial class SimpleExpectations;
```

In this case, all of the generated code will have `internal` accessibility.

### Parameter Verification

If your method has parameters, there are a couple of ways you can set up expectations on what should be passed into the method. Here's an interface with a method that takes an integer:

```csharp
public interface IHaveParameterExpectations
{
  void Target(int a);
}
```

You can verify that `Target()` will be called with an exact value by passing in that value when you set up the expectation:

```csharp
[assembly: Rock(typeof(IHaveParameterExpectations), BuildType.Create)]

var expectations = new IHaveParameterExpectationsCreateExpectations();
expectations.Setups.Target(44);

var mock = expectations.Instance();
mock.Target(44);

expectations.Verify();
```

If you don't care what the value is, you use `Arg.Any<>()`:

```csharp
[assembly: Rock(typeof(IHaveParameterExpectations), BuildType.Create)]

var expectations = new IHaveParameterExpectationsCreateExpectations();
expectations.Setups.Target(Arg.Any<int>());

var mock = expectations.Instance();
mock.Target(44);

expectations.Verify();
```

If you want to specify logic to validate the given value, you use `Arg.Validate<>()`:

```csharp
[assembly: Rock(typeof(IHaveParameterExpectations), BuildType.Create)]

var expectations = new IHaveParameterExpectationsCreateExpectations();
expectations.Setups.Target(Arg.Validate<int>(a => a > 20 && a < 50));

var mock = expectations.Instance();
mock.Target(44);

expectations.Verify();
```

You can also specify multiple expectations:

```csharp
[assembly: Rock(typeof(IHaveParameterExpectations), BuildType.Create)]

var expectations = new IHaveParameterExpectationsCreateExpectations();
var setups = expectations.Setups;
setups.Target(Arg.Validate<int>(a => a > 20 && a < 50));
setups.Target(10);

var mock = expectations.Instance();
mock.Target(44);
mock.Target(10);

expectations.Verify();
```

### Method Call Counts

You may want to verify that code under test calls a method a specific number of times. You can do that by specifying an expected call count via `ExpectedCallCount()`:

```csharp
[assembly: Rock(typeof(IAmSimple), BuildType.Create)]

var expectations = new IAmSimpleCreateExpectations();
expectations.Setups.TargetAction().ExpectedCallCount(2);

var mock = expectations.Instance();
mock.TargetAction();
mock.TargetAction();

expectations.Verify();
```

This also works with multiple expectations:

```csharp
[assembly: Rock(typeof(IHaveParameterExpectations), BuildType.Create)]

var expectations = new IHaveParameterExpectationsCreateExpectations();
var setups = expectations.Setups;
setups.Target(44).ExpectedCallCount(2);
setups.Target(22).ExpectedCallCount(3);

var mock = expectations.Instance();
mock.Target(22);
mock.Target(44);
mock.Target(22);
mock.Target(44);
mock.Target(22);

expectations.Verify();
```

We haven't covered properties yet, but the same process is in place with them as well.

### Implementing Handled Methods

You can provide a lambda via the `Callback()` method that will be called when a method is invoked so you can do things like capture method argument values:

```csharp
[assembly: Rock(typeof(IHaveParameterExpectations), BuildType.Create)]

var value = 0;

var expectations = new IHaveParameterExpectationsCreateExpectations();
expectations.Setups.Target(Arg.Validate<int>(i => i > 10))
  .Callback(a => value = a);

var mock = expectations.Instance();
mock.Target(44);

// value would be equal to 44 here.

expectations.Verify();
```

A callback can also be used if the member usage should throw an exception as expected behavior:

```csharp
expectations.Setups.Target(Arg.Validate<int>(i => i > 10))
  .Callback(_ => throw new NotSupportedException());
```

In 10.3.0, you can now use `Throws()` to specify the exception:

```csharp
expectations.Setups.Target(Arg.Validate<int>(i => i > 10))
  .Throws<NotSupportedException>();
```

If you use `Throws()`, using `Callback()` and/or `ReturnValue()` are irrelevant and they are ignored in the mock.

### Returning Values

If a method returns a value, you can use `ReturnValue()`:

```csharp
[assembly: Rock(typeof(IAmSimple), BuildType.Create)]

var expectations = new IAmSimpleCreateExpectations();
expectations.Setups.TargetFunc().ReturnValue(44);

var mock = expectations.Instance();
var x = mock.TargetFunc();

// x is equal to 44.

expectations.Verify();
```

> [!TIP]
> If a method returns a value, you only need to call `Callback()` or `ReturnValue()`. Rocks will look to see if a callback has been given, and if it has, it uses that delegate to get the return value - it'll ignore the return value specified with `ReturnValue()`. If no callback is given, then you must call `ReturnValue()` to provide a return value. 

### Passing Constructor Arguments to a Mock

If you want to mock a class with virtual members where the class only has constructors with multiple arguments, you can do it. You pass the constructor arguments to `Instance()`. Rocks will generate an override of `Instance()` for each constructor that exists on the target type. Here's an example:

```csharp
public class MockedClass
{
  public MockedClass(int value) { }

  public virtual void Target() { }
}

// ...

[assembly: Rock(typeof(MockedClass), BuildType.Create)]

var expectations = new MockedClassCreateExpectations();
expectations.Setups.Target();

var mock = expectations.Instance(44);
mock.Target();

expectations.Verify();
```

### Mocking Generic Methods and Types

If generics are in play, Rocks can handle that by specifying an open generic:

```csharp
public interface IHaveGenerics<T>
{
  void Target<Q>(T a, Q b);
}

// ...

[assembly: Rock(typeof(IHaveGenerics<>), BuildType.Create)]

var expectations = new IHaveGenericsCreateExpectations<string>();
expectations.Setups.Target<int>("a", 44));

var mock = expectations.Instance();
mock.Target("a", 44);

expectations.Verify();
```

This allows for more flexibility, in that only one set of supporting types are generated for the target type.

> [!NOTE]
> With 8.3.0, if you declare a closed generic, Rocks will create a `ROCK14` diagnostic as a warning. In 9.0.0, this becomes an error.

### Mocking Methods with `ref/out/in` Parameters or `ref readonly` Return Values

Methods with either `ref`, `out`, or `in` parameters are supported. A delegate is created for you so you can easily create a callback method to handle the parameters if you want:

```csharp
public interface IHaveRefs
{
  void Target(ref int a);
}

// ...

[assembly: Rock(typeof(IHaveRefs), BuildType.Create)]

public void MyTestMethod()
{
  static void TargetCallback(ref int a) => a = 4;

  var expectations = new IHaveRefsCreateExpectations();
  expectations.Setups.Target(3).Callback(TargetCallback);

  var mock = expectations.Instance();
  var value = 3;
  mock.Target(ref value);

  // value is 4 here.

  expectations.Verify();
}
```

Since the `Action` and `Func` delegate types do not support `ref` and `out`, you have to declare the callback method yourself, but with local functions this is straightforward to do. You can use any method declaration technique you'd like - the callback method just needs to match the signature of the target method.

`in` parameters do not require any special handling as Rocks doesn't change the value of parameters. `ref readonly` also work in Rocks and require no extra work on your behalf. You can return your own values from methods if you want, and Rocks handles the requirement of having a field available to return by reference.

### Mocking Properties

Mocking properties is a breeze in Rocks. Let's say you have a property you want to set two expectations on, one for it being retrieved, and the other when it's set:

```csharp
public interface IHaveAProperty
{
  string GetterAndSetter { get; set; }
}
```

Here's how you set up the expectations:

```csharp
[assembly: Rock(typeof(IHaveAProperty), BuildType.Create)]

var setupValue = Guid.NewGuid().ToString();

var expectations = new IHaveAPropertyCreateExpectations();
var setups = expectations.Setups;
setups.GetterAndSetter.Gets();
setups.GetterAndSetter.Sets(setupValue);

var mock = expectations.Instance();
mock.GetterAndSetter = setupValue;
var value = mock.GetterAndSetter;

expectations.Verify();
```

In this case, when the getter is used for `GetterAndSetter`, it'll return the default value for a `string`. You can also set up callbacks and expected call counts just like you can with methods.

The `init` feature was added with C# 9, and `required` properties were added with C# 11. Starting with Rocks `7.0.0`, there's a way to set these properties when the mock is created. A type called `ConstructorProperties` is created that contains all of the `required` and `init` properties, and an instance of this type can be given as the first argument to the generated `Instance()` methods:

```csharp
public class RequiredAndInit
{
  public virtual void Foo() { }
  
  public string InitData { get; init; }
  public required string RequiredData { get; set; }
}

[assembly: Rock(typeof(RequiredAndInit), BuildType.Create)]

var expectations = new RequiredAndInitCreateExpectations();
expectations.Setups.Foo();

var mock = expectations.Instance(new() { InitData = "a", RequiredData = "b" });
```

This will set `InitData` to `"a"` and `RequiredData` to `"b"` on the mock instance.

`ConstructorProperties` will contain properties that are both virtual and non-virtual. If there are no `required` properties, the `constructorProperties` parameter will be nullable.

Note that this will work with `init` indexers as well. `required` indexers is currently not possible in C#.

### Mocking Indexers

Indexers are not something a lot of .NET developers use, but if you do, you can mock them in Rocks. You use the indexer syntax off of the `Setups` property:

```csharp
public interface IHaveIndexer
{
  int this[int a] { get; set; }
}

// ...

[assembly: Rock(typeof(IHaveIndexer), BuildType.Create)]

var expectations = new IHaveIndexerCreateExpectations();
var setups = expectations.Setups;
setups[3].Gets();
setups[3].Sets(4);

var mock = expectations.Instance();
var propertyValue = mock[3];
mock[3] = 4;

expectations.Verify();
```

### Mocking Events

If there's an event on the mock, you can raise it as part of a member's usage:

```csharp
public interface IHaveAnEvent
{
  void Target(int a);

  event EventHandler TargetEvent;
}

// ...

[assembly: Rock(typeof(IHaveAnEvent), BuildType.Create)]

var expectations = new IHaveAnEventCreateExpectations();
expectations.Setups.Target(1).RaiseTargetEvent(EventArgs.Empty);

var wasEventRaised = false;
var mock = expectations.Instance();
mock.TargetEvent += (s, e) => wasEventRaised = true;

// wasEventRaised is still false
mock.Target(1);
// wasEventRaised is now equal to true

expectations.Verify();
```

Rocks generates extension methods for every adornments object (which is returned when an expectation is set). The naming pattern is `Raise{Event name}`. There is an `AddRaiseEvent()` method you can call directly, but the extension methods makes it convenient to pass in the right event name and its' corresponding event argument value.

Keep in mind that these extension methods won't be created if the mock type is generic, an open generic is requested, and there are events on the mock type. This is due to the way the extension methods are created. This situation should be relative rare, and `AddRaiseEvent()` can still be used in this case. (This limitation is being tracked with [this issue](https://github.com/JasonBock/Rocks/issues/309) - hopefully this will be resolved in the future.)

### Default Interface Members

In C# 8, a feature was added called [*default interface members*](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/keywords/interface#default-interface-members), or DIMs. This allows an author of an interface to provide an implementation of a member. A class that derives from this interface does not need to provide an implementation for that member. This makes versioning easier with interfaces as it does not force current implementations to recompile when a new member with a DIM is added.

However, unlike a `virtual` method in a class, C# does not have a way to call the interface's implementation using the `base` keyword:

```c#
public interface IWork
{
  void NoWork();
  void Work() => Console.WriteLine("IWork.Work");
}

public class VirtualWork
{
  public virtual void FakeWork() => Console.WriteLine("VirtualWork.Work");
}

public class Work
  : VirtualWork, IWork
{
  public void NoWork() { }

  void IWork.Work()
  {
    Console.WriteLine("Work.Work");
    // This next line will not compile
    base.Work();
  }

  public override void FakeWork()
  {
    Console.WriteLine("Work.FakeWork");
    base.FakeWork();
  }
}
```

This is important in Rocks because virtual members do not require setups if you're fine with the target type's implementation defined in the `virtual` member. With DIMs, it becomes complicated with explicit interface implementation, casting, etc. Fortunately, Rocks handles all of this for you underneath the scenes by generating *shim types*. You can chose to either provide a setup for a DIM, or you can let Rocks call the interface's implementation for you. Here's a description of how it works - keep in mind that this is an implementation detail and it's not required for you to know these mechanics.

Let's say you wanted to mock `IWork`:

```c#
[assembly: Rock(typeof(IWork), BuildType.Create)]
```

Here's what Rocks generates as the mock type for `IWork`:

```c#
private sealed class Mock
  : global::IWork
{
  private readonly global::IWork shimForShimIWork;
  
  public Mock(global::IWorkCreateExpectations @expectations)
  {
    (this.Expectations, this.shimForShimIWork) = (@expectations, new ShimIWork(this));
  }
  
  [global::Rocks.MemberIdentifier(0)]
  public void NoWork()
  {
    if (this.Expectations.handlers0 is not null)
    {
      var @handler = this.Expectations.handlers0;
      @handler.CallCount++;
      if (@handler.Exception is not null) { throw @handler.Exception; }
      @handler.Callback?.Invoke();
    }
    else
    {
      this.Expectations.WasExceptionThrown = true;
      throw new global::Rocks.Exceptions.ExpectationException(
        $"""
        No handlers were found for {this.GetType().GetMemberDescription(0)}
        """);
    }
  }
  
  [global::Rocks.MemberIdentifier(1)]
  public void Work()
  {
    if (this.Expectations.handlers1 is not null)
    {
      var @handler = this.Expectations.handlers1;
      @handler.CallCount++;
      if (@handler.Exception is not null) { throw @handler.Exception; }
      @handler.Callback?.Invoke();
    }
    else
    {
      this.shimForShimIWork.Work();
    }
  }
  
  private sealed class ShimIWork
    : global::IWork
  {
    private readonly Mock mock;
    
    public ShimIWork(Mock @mock) =>
      this.mock = @mock;
    
    public void NoWork() =>
      ((global::IWork)this.mock).NoWork();
  }
  
  private global::IWorkCreateExpectations Expectations { get; }
}
```

The mock implements both `Work()` and `NoWork()`. Since `NoWork()` has no implementation, the user must provide a setup for this method invocation - otherwise an exception will be raised. However, for `Work()`, if no setup is found, Rocks routes the call to `this.shimForShimIWork.Work()`. `ShimIWork` also implements `IWork` but it does not provide an implementation for `Work()`. Therefore, what happens is that when `Work()` is invoked on an instance of the shim, the implementation on `IWork()` is invoked.

This allows you to either provide a setup:

```c#
using var context = new RockContext();
var expectations = context.Create<IWorkCreateExpectations>();
expectations.Setups.Work();
expectations.Setups.NoWork();

var mock = expectations.Instance();
mock.Work();
mock.NoWork();
```

Or not:

```c#
using var context = new RockContext();
var expectations = context.Create<IWorkCreateExpectations>();
expectations.Setups.NoWork();

var mock = expectations.Instance();
mock.Work();
mock.NoWork();
```

In both scenarios, no exceptions will be raised.

> [!NOTE]
> There is [a proposal](https://github.com/dotnet/csharplang/issues/406) to allow developers to call DIMs directly, potentially with syntax that looks like this: `base(IWork).Work();`. However, as of C# 14, this feature does not exist. If it's added to the language, Rocks will be updated to take advantage of this feature to remove the shim type generation and simplify calling DIMs.

### Optional Arguments

If your method or indexer has optional arguments, you can handle them just like other arguments. You can also use `Arg.IsDefault()` if you want to use the default argument no matter what it is (or if it changes in the future). Here's what that looks like:

```csharp
public interface IHaveOptionalArguments
{
  void Foo(int a, string b = "b", double c = 3.2);
  int this[int a, string b = "b"] { get; set; }
}

// ...

[assembly: Rock(typeof(IHaveOptionalArguments), BuildType.Create)]

var returnValue = 3;
var expectations = new IHaveOptionalArgumentsCreateExpectations();
var setups = expectations.Setups;
// In this case, we're assuming b will be set to "b",
// and c will be set to 3.2
setups.Foo(1);
// With the indexer getter, we assume b will be set to "b"
setups[2].Gets().ReturnValue(returnValue);
// Setters on indexers works as well.
setups[3].Sets(52);

var mock = expectations.Instance();
mock.Foo(1);
var value = mock[2];
mock[3] = 52;

expectations.Verify();

Assert.That(value, Is.EqualTo(returnValue));
```

If the parameter type is a `ref struct`, there is a way to validate if the parameter value is the same as the default value, but it takes a bit of work for you to do. There is no generalized way to determine if two `ref struct` values are equal, so you need to do that yourself. The way to handle this is to use `RefStructArgument`'s constructor that takes a `Func<T, T, bool>`:

```c#
[assembly: Rock(typeof(IUseDefaultTest), BuildType.Create)]

using var context = new RockContext();
var expectations = context.Create<IUseDefaultTestCreateExpectations>();
expectations.Setups.Foo(
  new RefStructArgument<Test>((value, defaultValue) => value.Value == defaultValue.Value));

var mock = expectations.Instance();
mock.Foo();

public ref struct Test
{
  public int Value { get; set; }
}

public interface IUseDefaultTest
{
  void Foo(Test test = default);
}
```

Rocks will pass in the default value as the 2nd parameter. It's up to you to determine how a `ref struct` type is considered "equal", but at least you have the option to do so.

### Handling Asynchronous Code

If your mock returns a `Task`, `Task<T>`, `ValueTask`, or a `ValueTask<T>`, or you're using that returned value with `async/await`, you can create mocks that will allow you to test it:

```csharp
public interface IAmAsync
{
  Task<int> GoAsync();
}

public class UsesAsync
{
  private readonly IAmAsync amAsync;

  public UsesAsync(IAmAsync amAsync)
  {
    this.amAsync = amAsync;
  }

  public async Task<int> RunGoAsync()
  {
    return await this.amAsync.GoAsync();
  }
}

[assembly: Rock(typeof(IAmAsync), BuildType.Create)]

var expectations = new IAmAsyncCreateExpectations();
expectations.Setups.GoAsync().ReturnValue(Task.FromResult(44));

var uses = new UsesAsync(expectations.Instance());
await uses.RunGoAsync().ConfigureAwait(false);

expectations.Verify();
```

### `dynamic` Types

It's not a common thing to see `dynamic` used, but Rocks supports it just fine:

```csharp
public interface IHaveDynamic
{
  void Foo(dynamic d);
}

[assembly: Rock(typeof(IHaveDynamic), BuildType.Create)]

var expectations = new IHaveDynamicCreateExpectations();
expectations.Setups.Foo(Arg.Is<dynamic>("b"));

var mock = expectations.Instance();
mock.Foo("b");

expectations.Verify();
```

### "Special" Types

Rocks can mock members with certain kinds of types, such as pointer types and ref structs like `Span<T>`. So if you have an interface like this:

```csharp
public unsafe interface IHavePointers
{
  void PointerParameter(int* value);
}
```

You can mock it like this:

```csharp
var value = 10;

[assembly: Rock(typeof(IHavePointers), BuildType.Create)]

var expectations = new IHavePointersCreateExpectations();
expectations.Setups.PointerParameter(new()).Callback(_ => *_ = 20);

var mock = expectations.Instance();
mock.PointerParameter(&value);

expectations.Verify();
```

In this code, `value` would be equal to 20 after `PointerParameter()` is called.

> [!WARNING]
> Unmanaged function pointers are supported, as the code generated by Rocks allows you to do pointer comparisons for verification by disabling the `CS8909` warning. However, this may not work as expected, as you may get different pointer values for the same function. Please refer to the following links for more information:
> * https://github.com/dotnet/docs/issues/28782 (see "Comment 5")
> * https://github.com/dotnet/roslyn/issues/48919

### Replacements

Most of the time, mocks are set up and used by the code under test. Sometimes, though, you may have a suite of tests where the majority of the tests use the same exact setups except for a few tests. As of 10.3.0, you can now replace individual setups or an entire expectation object from a `RockContext` instance. Here's an example using NUnit:

```c#
using RetrieveAdornment = ICustomerServiceCreateExpectations.Adornments.RetrieveAdornments14C3B8D6;

public sealed record Customer(string Name);

public interface ICustomerService
{
  Customer Retrieve(uint id);
}

[NonParallelizable]
internal sealed class RemovalTests
{
  private RockContext context;
  private ICustomerServiceCreateExpectations customerExpectations;
  private RetrieveAdornment retrieveAdornments;

  [SetUp]
  public void SetUp()
  {
    this.context = new();
    this.customerExpectations = this.context.Create<ICustomerServiceCreateExpectations>();
    this.retrieveAdornments = this.customerExpectations.Setups.Retrieve(123).ReturnValue(new Customer("Jane"));
  }

  [Test]
  public void RetrieveCustomer()
  {
    var customerService = this.customerExpectations.Instance();
    Assert.That(customerService.Retrieve(123).Name, Is.EqualTo("Jane"));
  }

  [Test]
  public void RetrieveDifferentCustomerViaAdornmentChange()
  {
    this.customerExpectations.Remove(this.retrieveAdornments);
    this.retrieveAdornments = this.customerExpectations.Setups.Retrieve(456).ReturnValue(new Customer("Joe"));
    var customerService = this.customerExpectations.Instance();
    Assert.That(customerService.Retrieve(456).Name, Is.EqualTo("Joe"));
  }

  [Test]
  public void RetrieveDifferentCustomerViaExpectationsChange()
  {
    this.context.Remove(this.customerExpectations);
    this.customerExpectations = this.context.Create<ICustomerServiceCreateExpectations>();
    this.customerExpectations.Setups.Retrieve(789).ReturnValue(new Customer("John"));
    var customerService = this.customerExpectations.Instance();
    Assert.That(customerService.Retrieve(789).Name, Is.EqualTo("John"));
  }

  [TearDown]
  public void TearDown() => this.context.Dispose();
}
```

In this case, the adornments are captured in `Setup()` so they can be removed in the `RetrieveDifferentCustomerViaAdornmentChange()` test. Note that the adornments name uses a hash code at the end to ensure the name stays the same even if the target mock type changes. `RetrieveDifferentCustomerViaExpectationsChange()` shows that an entire expectation object can be removed and replaced with a new one.

> [!NOTE]
> You have always been able to change the adornments of a setup (e.g. the `ReturnValue()`) whenever you want. In 10.3.0, a small bug was fixed to prevent the adornments from changing once the mock is made.

## Using Makes

There are times when your mock needs to return a value where you want to ensure that the return value is a specific instance. As you've seen with these Rocks examples, you define a `[Rock(..., BuildType.Create)]` or `[RockPartial(..., BuildType.Create)]` attribute instance, create a new expectations instance, set up expectations, and then call `Instance()`. If you need a mock with no expectations, you create a "make" by changing the flag value to `BuildType.Make`:

```csharp
public interface IValue { }

public interface IProduceValue
{
  IValue Produce();
}

public class UsesProducer
{
  private readonly IProduceValue producer;

  public UsesProducer(IProduceValue producer)
  {
    this.producer = producer;
  }

  public IValue GetValue()
  {
    return this.producer.Produce();
  }
}

// ...

[assembly: Rock(typeof(IProduceValue), BuildType.Create)]
[assembly: Rock(typeof(IValue), BuildType.Make)]

var valueMock = new IValueMakeExpectations().Instance();

var produceExpectations = new IProduceValueCreateExpectations();
produceExpectations.Setups.Produce().ReturnValue(valueMock);

var uses = new UsesProducer(produceExpectations.Instance());

var producedValue = uses.GetValue();

// producedValue and valueMock are the same references.
```

> [!NOTE] 
> Makes do no have any expectations set up on them so they can't be verified. If you call a method on a make that returns a value, it'll return the default value of the return type - the same thing applies for getters on properties and indexers.

## Manually Creating Intermediary Types

There are occasions where either you'll run into a case where Rocks doesn't provide a feature another mocking library provides, or Rocks doesn't seem like it can handle a given type. In these cases, before you submit an issue on the Rocks repository, you may want to consider creating your own type to address these scenarios.

For example, let's say you had a number of interfaces that you wanted to mock at the same time:

```c#
public interface IA { }

public interface IB { }

public interface IC { }
```

Moq [has a feature](https://github.com/devlooped/moq/wiki/Quickstart#advanced-features) that lets you specify all of these through the `As()` method. Rocks does not have that same feature, but all you need to do is simply create your own intermediate type:

```c#
[assembly: Rock(typeof(IAllOfThem), BuildType.Create)]

public interface IAllOfThem
  : IA, IB, IC 
{ }

var expectations = new IAllOfThemCreateExpectations();
// ...
```

Another example revolves around the [Curiously Repeating Generic Parameter](https://blog.stephencleary.com/2022/09/modern-csharp-techniques-1-curiously-recurring-generic-pattern.html). Long story short, trying to mock a type that uses CRGP can't be done in Rocks, but you can define your own intermediary type to make it work:

```c#
public interface IProcessor<TProcessor>
  where TProcessor : IProcessor<TProcessor>
{
  void Process();
}

public interface IStuffProcessor
  : IProcessor<IStuffProcessor>
{ }

[RockPartial(typeof(IStuffProcessor), BuildType.Create)]
public sealed partial class StuffExpectations;

internal static class Stuff
{
  [Test]
  public static void Create()
  {
    var expectations = new StuffExpectations();
    expectations.Setups.Process();

    var mock = expectations.Instance();
    mock.Process();

    expectations.Verify();
  }
}
```

One more example revolves around inaccessible nested type usage. Let's say you wanted to mock this type, which exists in an assembly you don't own:

```c#
public abstract class Holder
{
  protected Holder() { }

  protected abstract void ProcessData(Data data);

  protected internal class Data { }
}

[assembly: Rock(typeof(Holder), BuildType.Create | BuildType.Make)]
```

In this case, Rocks can't mock `Holder` because `ProcessData()` uses a nested type that is `protected` and also `internal` but in an assembly that does not `[InternalsVisibleTo]` for our test assembly. Because we don't own it, we can't add that. While the mock type can see `Data`, other members that are generated by Rocks can't, so this will end up giving the `ROCK8` diagnostic.

However, using an intermediary type, there is a way around this:

```c#
public class TargetHolder
  : Holder
{
  protected override sealed void ProcessData(Data data) { }
}

[assembly: Rock(typeof(TargetHolder), BuildType.Create | BuildType.Make)]
```

> [!NOTE] 
> This approach only works with `10.3.3` and up. A bug was fixed in `10.3.3` to address this nested type issue.

Now Rocks will effectively ignore `ProcessData()` as an inaccesible abstract member. You'll need to put in whatever functionality you want for this overridden method, but anything else on the target type is still mockable and available for expectation setups. You'll also need to "hide" any constructors that use these inaccessible nested types in your intermediary type if they exist.

## Unhandled Situations

There are number of cases where Rocks will not be able to mock a given type (or Rocks won't due to technical reasons). Following are brief descriptions of those situations:

* Sealed Types - Types that are sealed cannot be inherited from, as Rocks must create a type that derives from the target type.
* Obsolete Members - Members marked with `[Obsolete]` as an error cannot be mocked.
* Obsolete Usage - Types with members that use obsolete types (e.g. as a parameter type) cannot be mocked.
* No Mockable Members - Types that do not have any `abstract` or `virtual` members cannot have any members set up with expectations.
* No Accessible Constructors - If the target type is a class that has no accessible constructor, Rocks can't create it.
* Special Types - Enums, value types, and delegates cannot be mocked.
* Interface With Static Abstract Members - Right now, Rocks does not handle this, but there is [an issue](https://github.com/JasonBock/Rocks/issues/311) to try and support this case.
* No Accessible Members - If the target type has no accessible members, Rocks won't create it - there is no point.
* Closed Generics - If a type is generic, use the open form as the type in the `[Rock]` or `[RockPartial]` attributes. Closed types are not allowed.
* `ref struct` and `ref` or `ref readonly` Returns - If an interface has a type parameter with the `allows ref struct` constraint, and that type parameter is used as the type of a return value and it's `ref` or `ref readonly`, Rocks won't mock it.

There are more details behind each of these - you're welcome to peruse to code to dive deeper if you'd like. If you think there's way to broaden Rocks' horizons, [add a discussion](https://github.com/JasonBock/Rocks/discussions) with your proposal. If it looks legitimate, an issue will be added, and if you want, you can make the PR!

# Conclusion

You've now seen the majority of cases that Rocks can handle. Remember to peruse the tests within `Rocks.IntegrationTests` in case you get stuck. If you'd like, feel free to submit a PR to update this document to improve its contents. If you run into any issues, please submit an issue. Happy coding!
