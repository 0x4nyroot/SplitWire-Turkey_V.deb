using System.Reflection;

namespace SplitWireTurkey.Core.Helpers;

public static class VersionHelper
{
    public static string GetAssemblyVersion()
    {
        try
        {
            var assembly = Assembly.GetEntryAssembly() ?? Assembly.GetExecutingAssembly();
            return assembly.GetName().Version?.ToString() ?? "1.6.0.0";
        }
        catch
        {
            return "1.6.0.0";
        }
    }

    public static string GetProductVersion()
    {
        try
        {
            var assembly = Assembly.GetEntryAssembly() ?? Assembly.GetExecutingAssembly();
            var infoAttr = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>();
            return infoAttr?.InformationalVersion ?? GetAssemblyVersion();
        }
        catch
        {
            return GetAssemblyVersion();
        }
    }
}
