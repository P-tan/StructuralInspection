using System.Reflection;
using System.Runtime.CompilerServices;

internal static class Surface
{
    [ModuleInitializer]
    internal static void Measure()
    {
        if (Environment.GetEnvironmentVariable("TRIAL_SURFACE") is not { } file) return;
        var lines = new List<string>();
        foreach (var type in typeof(Surface).Assembly.GetExportedTypes())
        {
            if (type.Namespace != "TypedSpike" && !type.IsNested) continue;
            lines.Add("type " + type.FullName);
            const BindingFlags flags = BindingFlags.Public | BindingFlags.DeclaredOnly |
                BindingFlags.Instance | BindingFlags.Static;
            foreach (var member in type.GetMembers(flags))
                if (member is PropertyInfo or MethodInfo { IsSpecialName: false } ||
                    member is MethodInfo && member.Name.StartsWith("op_", StringComparison.Ordinal))
                    lines.Add("member " + type.FullName + "." + member.Name);
        }
        File.WriteAllLines(file, lines.Order(StringComparer.Ordinal));
    }
}
