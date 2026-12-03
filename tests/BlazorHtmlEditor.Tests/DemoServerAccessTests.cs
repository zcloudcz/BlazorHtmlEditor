using System.Net;
using Demo.Server;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace BlazorHtmlEditor.Tests;

public class DemoServerAccessTests
{
    [Theory]
    [InlineData("127.0.0.1", false, true)]
    [InlineData("::1", false, true)]
    [InlineData("203.0.113.9", false, false)]
    [InlineData("192.168.1.20", false, false)]
    [InlineData("203.0.113.9", true, true)]
    public void T4_demo_server_only_serves_loopback_clients_by_default(string address, bool allowRemote, bool allowed)
    {
        DemoAccess.IsAllowed(IPAddress.Parse(address), allowRemote).ShouldBe(allowed);
        DemoAccess.IsAllowed(null, false).ShouldBeFalse();
    }

    [Theory]
    [InlineData("203.0.113.9", "/razor", HttpStatusCode.Forbidden)]
    [InlineData("203.0.113.9", "/_blazor/negotiate", HttpStatusCode.Forbidden)]
    [InlineData("127.0.0.1", "/", HttpStatusCode.OK)]
    public async Task T4_demo_server_refuses_remote_requests(string address, string path, HttpStatusCode expected)
    {
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseEnvironment("Production"));
        var context = await factory.Server.SendAsync(c =>
        {
            c.Connection.RemoteIpAddress = IPAddress.Parse(address);
            c.Request.Method = "GET";
            c.Request.Path = path;
        });

        ((HttpStatusCode)context.Response.StatusCode).ShouldBe(expected);
    }

    [Fact]
    public void T4_demo_server_binds_to_localhost_by_default()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "BlazorHtmlEditor.sln")))
        {
            root = root.Parent;
        }

        var settings = File.ReadAllText(Path.Combine(root!.FullName, "samples", "Demo.Server", "appsettings.json"));
        settings.ShouldContain("\"Urls\": \"http://localhost:5000\"");
    }
}
