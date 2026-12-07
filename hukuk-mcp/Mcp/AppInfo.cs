using System.Reflection;

namespace AcikDava.HukukMcp;

internal static class AppInfo
{
    internal const string PublicMcpName = "acik-dava-hukuk";
    internal const string PrivateMcpName = "acik-dava-hukuk-private";
    internal const string QuotesMcpName = "acik-dava-hukuk-quotes";
    internal static readonly string Version = typeof(AppInfo).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];
}
