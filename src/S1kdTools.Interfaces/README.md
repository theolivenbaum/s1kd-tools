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

The implementation takes nothing from its surroundings — no environment variable, current directory, clock or
file of its own. Pass what it needs in an `S1kdToolsOptions`: the file system paths belong to (`IS1kdFileSystem`,
namespace `S1kdTools.IO`; Core has the disk, a rooted disk and an in-memory one), the schema provider
(`IS1kdSchemaProvider`, namespace `S1kdTools.Schemas`; by default the official S1000D schemas, embedded), extra
resources, the language and country of new objects, a temporary directory and the clock. Null members mean the
implementation's defaults.

```csharp
IS1kdTools tools = S1kdToolsRuntime.Create(new S1kdToolsOptions { FileSystem = myFileSystem });
S1kdToolsOptions used = tools.Options;
```

The editing model (`EditDocument`, `EditBlock`, `EditRun`, …), the edit commands and the palette entries are in the
`S1kdTools.Editing` namespace. `EditJson.Options` serializes them the way the S1kdTools.Editor components expect.
