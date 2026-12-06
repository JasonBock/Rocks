This test shows that we are picking up `required` properties: `GenerateWhenConstructorHasParameterNameThatMatchesConstructorPropertiesAsync()`.

Going through the entire inheritance hierachy seems to be the fix - in `TypeMockModel`'s constructor.

TODO:
* DONE - All unit tests pass
* DONE - Add integration test
* DONE - All integration tests pass
* DONE - All code-gen tests "pass" - that is, this error should go away, others unrelated may still exist.