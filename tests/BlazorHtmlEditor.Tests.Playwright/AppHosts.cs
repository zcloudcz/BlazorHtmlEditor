using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BlazorHtmlEditor.Tests.Playwright;

public sealed class AppHosts : IAsyncLifetime
{
#if DEBUG
    private const string Configuration = "Debug";
#else
    private const string Configuration = "Release";
#endif

    private Process? _server;
    private WebApplication? _wasm;
    private readonly System.Text.StringBuilder _serverLog = new();

    public static string RepoRoot { get; } = FindRoot();

    public string ServerUrl { get; private set; } = string.Empty;

    public string WasmUrl { get; private set; } = string.Empty;

    public string WasmPublishDir { get; } = Path.Combine(Path.GetTempPath(), "bhe-playwright-wasm-" + Environment.ProcessId);

    public IPlaywright Playwright { get; private set; } = default!;

    public IBrowser Browser { get; private set; } = default!;

    public string Url(string host, string path) => (host == "server" ? ServerUrl : WasmUrl) + path;

    public string ServerLog
    {
        get
        {
            lock (_serverLog)
            {
                return _serverLog.ToString();
            }
        }
    }

    public async Task InitializeAsync()
    {
        Assertions.SetDefaultExpectTimeout(20000);
        var publish = PublishWasmAsync();
        var server = StartServerAsync();
        await Task.WhenAll(publish, server);
        await StartWasmHostAsync();
        Playwright = await Microsoft.Playwright.Playwright.CreateAsync();
        Browser = await Playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true });
    }

    public async Task DisposeAsync()
    {
        if (Browser is not null)
        {
            await Browser.DisposeAsync();
        }

        Playwright?.Dispose();
        if (_wasm is not null)
        {
            await _wasm.DisposeAsync();
        }

        if (_server is { HasExited: false })
        {
            _server.Kill(entireProcessTree: true);
            await _server.WaitForExitAsync();
        }

        try
        {
            Directory.Delete(WasmPublishDir, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BlazorHtmlEditor.sln")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private async Task PublishWasmAsync()
    {
        var psi = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = RepoRoot,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var arg in new[] { "publish", Path.Combine("samples", "Demo.Wasm", "Demo.Wasm.csproj"), "-c", "Release", "-o", WasmPublishDir, "-p:CompressionEnabled=false", "--nologo" })
        {
            psi.ArgumentList.Add(arg);
        }

        using var process = Process.Start(psi)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException("Publishing Demo.Wasm failed:\n" + await output + await error);
        }
    }

    private async Task StartServerAsync()
    {
        var port = FreePort();
        ServerUrl = $"http://127.0.0.1:{port}";
        var psi = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = Path.Combine(RepoRoot, "samples", "Demo.Server"),
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var arg in new[] { "run", "--no-build", "--no-launch-profile", "-c", Configuration, "--project", "Demo.Server.csproj", "--urls", ServerUrl })
        {
            psi.ArgumentList.Add(arg);
        }

        psi.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        psi.Environment["Logging__LogLevel__Default"] = "Warning";
        _server = Process.Start(psi)!;
        _server.OutputDataReceived += (_, e) => Append(e.Data);
        _server.ErrorDataReceived += (_, e) => Append(e.Data);
        _server.BeginOutputReadLine();
        _server.BeginErrorReadLine();

        using var http = new HttpClient();
        var deadline = DateTime.UtcNow.AddMinutes(2);
        while (DateTime.UtcNow < deadline)
        {
            if (_server.HasExited)
            {
                throw new InvalidOperationException("Demo.Server exited:\n" + ServerLog);
            }

            try
            {
                var response = await http.GetAsync(ServerUrl + "/");
                if (response.IsSuccessStatusCode)
                {
                    return;
                }
            }
            catch (HttpRequestException)
            {
            }

            await Task.Delay(250);
        }

        throw new TimeoutException("Demo.Server did not start:\n" + ServerLog);
    }

    private void Append(string? line)
    {
        if (line is null)
        {
            return;
        }

        lock (_serverLog)
        {
            _serverLog.AppendLine(line);
        }
    }

    private async Task StartWasmHostAsync()
    {
        var webRoot = Path.Combine(WasmPublishDir, "wwwroot");
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { WebRootPath = webRoot, ContentRootPath = WasmPublishDir });
        builder.Logging.ClearProviders();
        builder.WebHost.UseKestrel().UseUrls("http://127.0.0.1:0");
        _wasm = builder.Build();
        var types = new FileExtensionContentTypeProvider();
        types.Mappings[".dat"] = "application/octet-stream";
        types.Mappings[".blat"] = "application/octet-stream";
        types.Mappings[".wasm"] = "application/wasm";
        var files = new PhysicalFileProvider(webRoot);
        _wasm.UseDefaultFiles(new DefaultFilesOptions { FileProvider = files });
        _wasm.UseStaticFiles(new StaticFileOptions { FileProvider = files, ContentTypeProvider = types, ServeUnknownFileTypes = true });
        _wasm.MapFallbackToFile("index.html", new StaticFileOptions { FileProvider = files });
        await _wasm.StartAsync();
        var address = _wasm.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        WasmUrl = address.TrimEnd('/');
    }
}

[CollectionDefinition(Name)]
public sealed class HostsCollection : ICollectionFixture<AppHosts>
{
    public const string Name = "hosts";
}
