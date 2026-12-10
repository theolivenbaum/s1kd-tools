# S1kdTools.Interfaces

The public interfaces of S1kdTools — editing S1000D objects by blocks, merging concurrent edits, BREX checking and
rendering — and the run-time discovery of an implementation. MIT licensed.

An application references this package only and asks for an implementation when it runs:

```csharp
IS1kdTools? tools = S1kdToolsRuntime.TryCreate();

if (tools is null)
{
    // S1kdTools.Core is not installed
}
else
{
    var view = tools.Editing.Project(xml);   // view.Model is an EditDocument
}
```

The editing model (`EditDocument`, `EditBlock`, `EditRun`, …), the edit commands and the palette entries are part of
this package, in the `S1kdTools.Editing` namespace, so they cross the interfaces as types. `EditJson.Options`
serializes them as the S1kdTools.Editor browser components read and send them.

The implementation is [S1kdTools.Core](https://www.nuget.org/packages/S1kdTools.Core), which is licensed
**GPL-3.0-or-later**. It names its glue class with `[assembly: S1kdToolsProvider(typeof(...))]`, and
`S1kdToolsRuntime` finds it among the loaded assemblies, or loads it by name when it was deployed with the
application. Installing S1kdTools.Core is a decision about the GPL, not just about a dependency: understand its terms
before you distribute an application that loads it.
