using System.Security.Cryptography;
using System.Text;
using RazorLight;

namespace BlazorHtmlEditor.Services;

public static class RazorLightEngines
{
    private static readonly Lazy<IRazorLightEngine> SharedEngine = new(Create, LazyThreadSafetyMode.ExecutionAndPublication);

    public static IRazorLightEngine Shared => SharedEngine.Value;

    public static IRazorLightEngine Create() => new RazorLightEngineBuilder()
        .UseMemoryCachingProvider()
        .Build();

    public static IRazorLightEngine Create(System.Reflection.Assembly operatingAssembly) => new RazorLightEngineBuilder()
        .SetOperatingAssembly(operatingAssembly)
        .UseMemoryCachingProvider()
        .Build();

    public static string TemplateKey(string template) =>
        "bhe_" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(template)));
}
