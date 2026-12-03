using BlazorHtmlEditor;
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

app.Use(async (context, next) =>
{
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
