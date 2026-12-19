// SPDX-License-Identifier: MIT

using System.Reflection;

namespace S1kdTools;

/// <summary>
/// Creates the <see cref="IS1kdTools"/> an implementation supplies. An implementation assembly names its glue class with
/// <see cref="S1kdToolsProviderAttribute"/>; <see cref="S1kdToolsRuntime"/> finds it by reflection.
/// </summary>
public interface IS1kdToolsProvider
{
    /// <summary>A new instance of the implementation.</summary>
    /// <summary>
    /// An implementation working with <paramref name="options"/> (file system, schemas, resources,
    /// defaults, clock); null: the implementation's defaults.
    /// </summary>
    IS1kdTools Create(S1kdToolsOptions? options = null);
}

/// <summary>Names the class of an assembly that implements <see cref="IS1kdToolsProvider"/>, which needs a public parameterless constructor.</summary>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = false)]
public sealed class S1kdToolsProviderAttribute(Type providerType) : Attribute
{
    /// <summary>The glue class.</summary>
    public Type ProviderType { get; } = providerType ?? throw new ArgumentNullException(nameof(providerType));
}

/// <summary>
/// Finds an implementation of <see cref="IS1kdTools"/> at run time, so an application references this package alone and
/// uses S1kdTools.Core only where it has been installed beside it.
/// </summary>
/// <remarks>
/// <para>
/// An assembly qualifies when it carries <see cref="S1kdToolsProviderAttribute"/> naming a class that implements
/// <see cref="IS1kdToolsProvider"/>. The search covers the assemblies given, or every assembly loaded in the process
/// (whatever its load context); with none of those qualifying it then tries to load <see cref="ImplementationAssemblyName"/>
/// by name, which finds S1kdTools.Core when it was deployed with the application.
/// </para>
/// <para>
/// Nothing is cached: an implementation can arrive after start-up (a plugin, a package installed at run time) and leave
/// again, so a caller keeps the instance for as long as it wants it and asks again after that changes.
/// </para>
/// </remarks>
public static class S1kdToolsRuntime
{
    /// <summary>The assembly name of the implementation that ships with S1kdTools.</summary>
    public const string ImplementationAssemblyName = "S1kdTools.Core";

    /// <summary>An implementation from the loaded assemblies, or from <see cref="ImplementationAssemblyName"/>; null when there is none.</summary>
    public static IS1kdTools? TryCreate(S1kdToolsOptions? options = null) => TryCreate(AppDomain.CurrentDomain.GetAssemblies(), loadByName: true, options);

    /// <summary>An implementation from <paramref name="assemblies"/>; null when none of them has one.</summary>
    /// <param name="assemblies">The assemblies to search, in order.</param>
    /// <param name="loadByName">Also try to load <see cref="ImplementationAssemblyName"/> when none of <paramref name="assemblies"/> qualifies.</param>
    /// <param name="options">The options the implementation works with; null: its defaults.</param>
    public static IS1kdTools? TryCreate(IEnumerable<Assembly> assemblies, bool loadByName = false, S1kdToolsOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(assemblies);

        foreach (var assembly in assemblies)
        {
            var tools = TryCreate(assembly, options);

            if (tools is not null) return tools;
        }

        if (!loadByName) return null;

        Assembly loaded;

        try
        {
            loaded = Assembly.Load(new AssemblyName(ImplementationAssemblyName));
        }
        catch (Exception e) when (e is FileNotFoundException or FileLoadException or BadImageFormatException)
        {
            return null;
        }

        return TryCreate(loaded, options);
    }

    /// <summary>The implementation <paramref name="assembly"/> names with <see cref="S1kdToolsProviderAttribute"/>, or null.</summary>
    /// <exception cref="InvalidOperationException">The attribute names a class that is not a usable provider.</exception>
    public static IS1kdTools? TryCreate(Assembly assembly, S1kdToolsOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(assembly);

        if (assembly.IsDynamic) return null;

        S1kdToolsProviderAttribute? attribute;

        try
        {
            attribute = assembly.GetCustomAttribute<S1kdToolsProviderAttribute>();
        }
        catch (Exception e) when (e is TypeLoadException or FileNotFoundException or FileLoadException)
        {
            return null;
        }

        if (attribute is null) return null;

        if (!typeof(IS1kdToolsProvider).IsAssignableFrom(attribute.ProviderType))
        {
            throw new InvalidOperationException($"{assembly.GetName().Name} names {attribute.ProviderType.FullName} as its S1kdTools provider, which does not implement {nameof(IS1kdToolsProvider)}. Is it built against another version of S1kdTools.Interfaces?");
        }

        var provider = (IS1kdToolsProvider)Activator.CreateInstance(attribute.ProviderType)!;

        return provider.Create(options);
    }

    /// <summary>As <see cref="TryCreate(S1kdToolsOptions?)"/>, but throws when there is no implementation.</summary>
    /// <exception cref="S1kdToolsNotAvailableException">S1kdTools.Core is not loaded and cannot be loaded.</exception>
    public static IS1kdTools Create(S1kdToolsOptions? options = null) => TryCreate(options) ?? throw new S1kdToolsNotAvailableException($"No implementation of S1kdTools is available. Add the {ImplementationAssemblyName} package to the application.");
}
