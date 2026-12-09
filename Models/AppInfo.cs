using System.Reflection;

namespace RsyncUi.Models;

public static class AppInfo
{
    /// <summary>The app version from the project file, e.g. "0.1.0" (any "+build" suffix removed).</summary>
    public static string Version { get; } =
        (Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
         ?? "0.0.0").Split('+')[0];
}
