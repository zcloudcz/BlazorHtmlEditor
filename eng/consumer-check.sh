#!/usr/bin/env bash
set -euo pipefail

framework="$1"
packages="$(cd "$2" && pwd)"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

package="$(ls "$packages" | grep -E '^BlazorHtmlEditor\.[0-9].*\.nupkg$' | head -n 1)"
version="${package#BlazorHtmlEditor.}"
version="${version%.nupkg}"

case "$framework" in
  net8.0) aspnet="8.0.*" ;;
  net10.0) aspnet="10.0.*" ;;
  *) echo "unsupported framework $framework" >&2; exit 2 ;;
esac

mkdir -p "$work/consumer/wwwroot"
cd "$work/consumer"
cat > nuget.config <<CONFIG
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="local" value="$packages" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
</configuration>
CONFIG
cat > Consumer.csproj <<PROJECT
<Project Sdk="Microsoft.NET.Sdk.BlazorWebAssembly">
  <PropertyGroup>
    <TargetFramework>$framework</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.AspNetCore.Components.WebAssembly" Version="$aspnet" />
    <PackageReference Include="BlazorHtmlEditor" Version="$version" />
  </ItemGroup>
</Project>
PROJECT
cat > Program.cs <<'CODE'
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<Consumer.App>("#app");
builder.Services.AddBlazorHtmlEditor();
await builder.Build().RunAsync();
CODE
cat > App.razor <<'PAGE'
@using BlazorHtmlEditor
@using BlazorHtmlEditor.Components

<HtmlCodeEditor @bind-Value="_html" Placeholders="@_placeholders" />
<TemplateEditor @bind-Value="_html" />

@code {
    private string _html = "<p>{{Name}}</p>";
    private readonly PlaceholderInfo[] _placeholders = { new("Name") };
}
PAGE
cat > wwwroot/index.html <<'HTML'
<!DOCTYPE html>
<html><head><base href="/" /></head><body><div id="app"></div><script src="_framework/blazor.webassembly.js"></script></body></html>
HTML
dotnet publish -c Release -o out >/dev/null

if find out -iname '*razorlight*' | grep -q .; then
  echo "P2 violated: RazorLight found in the published $framework WebAssembly app" >&2
  find out -iname '*razorlight*' >&2
  exit 1
fi

test -f out/wwwroot/_content/BlazorHtmlEditor/js/editor.js
test -f out/wwwroot/_content/BlazorHtmlEditor/monaco/*/vs/loader.js
echo "consumer check $framework with BlazorHtmlEditor $version: OK (no RazorLight, editor assets present)"
