using NUnit.Framework;

namespace Rocks.Tests;

public static class ArgumentTests
{
	[Test]
	public static void CreateViaAny()
	{
		var arg = Arg.Any<int>();

		Assert.That(arg.IsValid(33), Is.True);
	}

	[Test]
	public static void CreateViaIs()
	{
		var arg = Arg.Is(3);

		using (Assert.EnterMultipleScope())
		{
			Assert.That(arg.IsValid(3), Is.True);
			Assert.That(arg.IsValid(5), Is.False);
		}
	}

	[Test]
	public static void CreateViaValidate()
	{
		var arg = Arg.Validate<int>(_ => _ % 2 == 0);

		using (Assert.EnterMultipleScope())
		{
			Assert.That(arg.IsValid(2), Is.True);
			Assert.That(arg.IsValid(3), Is.False);
		}
	}

	[TestCase(2, false)]
	[TestCase(default(int), true)]
	public static void CreateViaIsDefault(int value, bool expectedResult)
	{
		var arg = Arg.IsDefault<int>();

		Assert.That(arg.IsValid(value, default), Is.EqualTo(expectedResult));
	}
}