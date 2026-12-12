using NUnit.Framework;

namespace Rocks.Tests;

internal static class RefStructArgumentTests
{
	[Test]
	public static void CreateViaAny()
	{
		var arg = new RefStructArgument<Test>();

		Assert.That(arg.IsValid(new()), Is.True);
	}

	[Test]
	public static void CreateViaValidate()
	{
		var arg = new RefStructArgument<Test>(_ => _.Value == 3);

		using (Assert.EnterMultipleScope())
		{
			Assert.That(arg.IsValid(new Test { Value = 3 }), Is.True);
			Assert.That(arg.IsValid(new Test { Value = 2 }), Is.False);
		}
	}

	[Test]
	public static void CreateViaIsDefaultWithMatch()
	{
		var arg = new RefStructArgument<Test>((value, defaultValue) => value.Value == defaultValue.Value);

		Assert.That(arg.IsValid(default, default), Is.True);
	}

	[Test]
	public static void CreateViaIsDefaultWithMatchViaEquality()
	{
		var arg = new RefStructArgument<Test>((value, defaultValue) => value.Value == defaultValue.Value);

		Assert.That(arg.IsValid(new(), default), Is.True);
	}

	[Test]
	public static void CreateViaIsDefaultWithNoMatch()
	{
		var arg = new RefStructArgument<Test>((value, defaultValue) => value.Value == defaultValue.Value);

		Assert.That(arg.IsValid(new Test { Value = 2 }, default), Is.False);
	}
}

file ref struct Test
{
	public int Value { get; set; }
}