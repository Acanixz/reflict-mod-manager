using System.Reflection;

namespace reflict_mod_manager
{
    internal static class AppInfo
    {
        public static string ProgramVersion { get; } =
            typeof(AppInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";
    }
}
