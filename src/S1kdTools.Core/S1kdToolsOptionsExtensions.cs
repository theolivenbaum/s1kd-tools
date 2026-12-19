// SPDX-License-Identifier: MIT

using S1kdTools.IO;
using S1kdTools.Schemas;

namespace S1kdTools;

/// <summary>The defaults this implementation gives the members of <see cref="S1kdToolsOptions"/> left null.</summary>
public static class S1kdToolsOptionsExtensions
{
    /// <summary>The file system: <see cref="S1kdToolsOptions.FileSystem"/>, else <see cref="PhysicalFileSystem.Default"/>.</summary>
    public static IS1kdFileSystem GetFileSystem(this S1kdToolsOptions? options) => options?.FileSystem ?? PhysicalFileSystem.Default;

    /// <summary>The schema provider: <see cref="S1kdToolsOptions.Schemas"/>, else the embedded <see cref="S1000DSchemas.Default"/>.</summary>
    public static IS1kdSchemaProvider GetSchemas(this S1kdToolsOptions? options) => options?.Schemas ?? S1000DSchemas.Default;

    /// <summary>The extra resources: <see cref="S1kdToolsOptions.Resources"/>, else <see cref="ResourceResolvers.None"/>.</summary>
    public static IResourceResolver GetResources(this S1kdToolsOptions? options) => options?.Resources ?? ResourceResolvers.None;

    /// <summary>The clock: <see cref="S1kdToolsOptions.Clock"/>, else <see cref="TimeProvider.System"/>.</summary>
    public static TimeProvider GetClock(this S1kdToolsOptions? options) => options?.Clock ?? TimeProvider.System;

    /// <summary>The clock's local date and time.</summary>
    public static DateTimeOffset LocalNow(this S1kdToolsOptions? options) => options.GetClock().GetLocalNow();
}
