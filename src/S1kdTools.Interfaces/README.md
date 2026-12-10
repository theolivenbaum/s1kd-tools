# S1kdTools.Interfaces

The public interfaces of S1kdTools: editing S1000D objects by blocks, merging concurrent edits, BREX checking and
rendering.

Reference this package and ask for an implementation at run time:

```csharp
IS1kdTools? tools = S1kdToolsRuntime.TryCreate();

if (tools is not null)
{
    var view = tools.Editing.Project(xml);   // view.Model is an EditDocument
}
```

`TryCreate` returns null when [S1kdTools.Core](https://www.nuget.org/packages/S1kdTools.Core), the implementation,
is not available. It finds Core among the loaded assemblies, or loads it by name.

The editing model (`EditDocument`, `EditBlock`, `EditRun`, …), the edit commands and the palette entries are in the
`S1kdTools.Editing` namespace. `EditJson.Options` serializes them the way the S1kdTools.Editor components expect.
