using System.ComponentModel;

namespace FluentAssertions.Intellenum;

/// <summary>
/// Called by Fluent Assertions before the first assertion, through an assembly attribute that the NuGet package adds
/// to the project that references it.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class IntellenumInitializer
{
    /// <summary>
    /// Adds the support for Intellenum to the global configuration of Fluent Assertions.
    /// </summary>
    public static void Initialize() => AssertionConfiguration.Current.Equivalency.Plan.AddIntellenum();
}
