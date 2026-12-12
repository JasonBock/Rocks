So, we can't have a `Transform()` on `RefStructArgument` for many reason (the type itself isn't a `ref struct`, we can't hold on to a value passed in because of that, blah, blah, blah).

But what we **might** be able to do is have a transform that takes the default value, but initialize a new `RefStructArgument` with `validation` set to `DefaultValue`. Actually, no, we can't do that, that's not what "default" means here, I'm conflating `default` with a default value.

After thinking about it more, I think the right thing to do is this:

* Don't do a `Transform()` call for parameters that are `ref struct`.
    * `MethodExpectationsMethodBuilder.BuildParameterSetting()`
    * `IndexerExpectationsIndexerBuilder`
        * `BuildGetter`
        * `BuildSetter`
* Document that a user can't do something like `Arg.IsDefault()` for `ref struct` parameters. They'll have to do a validation to check to see if the value is equal to whatever the default value is for that parameter
* Add tests to show this.


```c#
void ProcessIndexes(ReadOnlySpan<int> indexes = default(ReadOnlySpan<int>));


@handler.@indexes.IsValid(@indexes, default(ReadOnlySpan<int>));
```

Actually, I think I have a better solution ...

First, get rid of `Transform()` altogether.

Next, change `IsValid()` in both `Argument` and `RefStructArgument` to take a 2nd optional value:
* `Argument`: `T? defaultValue = default`
* `RefStructArgument`: `T? defaultValue = default`

Well, we can't do this with `ref struct` because equality check becomes a nightmare. But it's still doable with `Argument`, so maybe I just do that there.

So I think I still go with Plan A, but add in an issue (feature) to do this for the `Argument` path.

Could I do something like this?

```c#
	private readonly Func<T, T, bool>? defaultValueEvaluation;

	public RefStructArgument(Func<T, T, bool> @defaultValueEvaluation) =>
		(this.defaultValueEvaluation, this.validation) =
			(@defaultValueEvaluation, ValidationState.DefaultValue);
```

This way, a developer could say they'll evaluate if a value is equal to the default value. Rocks would pass in the argument value and the default value. The user is still responsible for figuring out if they're equal, but at least we provide them a way to do that.

So, here's the things to do:

* DONE - Change the `Argument` path such that there's no more `Transform()` method, and `IsValid()` has a 2nd optional argument that takes the default value. `DefaultValue` doesn't throw anymore, it'll compare the given value and the default value
    * DONE - `MockMethodBuilder`
    * DONE - `MockPropertyBuilder`
    * DONE - `MockIndexerBuilder`
* DONE - Make sure all tests pass
* DONE - Add the constructor above to `RefStructArgument`, and then support checking the default value
* DONE - When `isGeneratedWithDefaults` is set, we need to change if the value is a `ref struct` that it passes in `new()` - in other words, a new instance of `RefStructArgument<>`, rather than the parameter value itself because there is no way to convert it.
    * DONE - `MethodExpectationsMethodBuilder`
    * DONE - `IndexerExpectationsIndexerBuilder`
* DONE - Add unit and integration tests to verify this
    * DONE - Unit
    * DONE - Integration
* DONE - Run code gen tests to see that the current bug is gone
* DONE - Clean up unit that have small delta failures, they just need updates because of the `Transform()` and `IsValid()` changes.
* DONE - Update changelog
* DONE - Update overview docs to explain how `ref struct`s and default values for parameters work.