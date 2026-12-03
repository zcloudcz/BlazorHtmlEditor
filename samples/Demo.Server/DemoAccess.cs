using System.Net;

namespace Demo.Server;

public static class DemoAccess
{
    public const string AllowRemoteVariable = "BHE_DEMO_ALLOW_REMOTE";

    public static bool AllowRemote(IConfiguration configuration) =>
        string.Equals(configuration[AllowRemoteVariable], "1", StringComparison.Ordinal);

    public static bool RazorEnabled(IHostEnvironment environment, IConfiguration configuration) =>
        environment.IsDevelopment() || AllowRemote(configuration);

    public static bool IsAllowed(IPAddress? remote, bool allowRemote) =>
        allowRemote || (remote is not null && IPAddress.IsLoopback(remote));
}
