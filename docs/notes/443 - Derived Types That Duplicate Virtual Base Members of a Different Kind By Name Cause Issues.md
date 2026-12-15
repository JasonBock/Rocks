First approach:

If we find a member that is hiding - that is, it's marked with `new` as a modifier, then any members that we've found with that same name must be removed. If the current member is `virtual`, we include that as we would.

Maybe one idea is to go through the hierarchy manually for **all** symbols. At each level, we look for symbols that are methods, properties, constructors, and events, with the same name but a different symbol kind. That mean it's being hidden, so we remove those. Whatever list we get back, we pass that to the `MockableXYZResult` type, filtered for the symbol kind they want. May need to keep the hierarchy in place in some way because it's used in the discovery work already in place.

Here's the idea. Create a symbol list. Go through the hierarchy, and as I go down, I look for existing members in the list that have the same name, but they're a different symbol kind. Those are removed from the list, added to a "do not use" or "hidden" list, and the current symbol is added to the symbol list. Once I'm done, pass the "do not use" list to all of the `MockableXYZResult` objects, so they can filter out members that are being hidden. This feels like the most straightforward way to do it, and it should also be the easiest way to back out the change if it doesn't work (basically set the "do not use" list to empty so it doesn't filter anything out).

TODO:
* DONE - Ensure fix is with both types:
    * DONE - Create
    * DONE - Make
* Add tests to cover fix
    * Unit
    * Integration

FUTURE:
* `GetInheritanceHierarchy()` doesn't work with interfaces. Need to find some way to make it work.