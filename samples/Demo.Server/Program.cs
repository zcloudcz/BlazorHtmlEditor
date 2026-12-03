using BlazorHtmlEditor;
using Demo.Server;
using Demo.Server.Components;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddBlazorHtmlEditorRazorLight(o => o.Theme = EditorTheme.Light);

var app = builder.Build();

const string ContentSecurityPolicy =
    "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data: https:; " +
    "font-src 'self' data:; connect-src 'self' ws: wss:; worker-src 'self'; frame-src 'self'; " +
    "base-uri 'self'; object-src 'none'; form-action 'self'";

var allowRemote = DemoAccess.AllowRemote(app.Configuration);

app.Use(async (context, next) =>
{
    if (!DemoAccess.IsAllowed(context.Connection.RemoteIpAddress, allowRemote))
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        await context.Response.WriteAsync("This demo compiles Razor templates typed by the visitor and only accepts local requests. Set BHE_DEMO_ALLOW_REMOTE=1 to override.");
        return;
    }

    context.Response.Headers.ContentSecurityPolicy = ContentSecurityPolicy;
    await next();
});

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}

app.UseAntiforgery();
app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .AddAdditionalAssemblies(typeof(Demo.Shared.Samples).Assembly);

app.Run();

public partial class Program;
