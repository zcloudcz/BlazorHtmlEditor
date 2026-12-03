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

export NUGET_PACKAGES="$work/nuget-packages"
mkdir -p "$work/consumer/wwwroot" "$NUGET_PACKAGES"
cd "$work/consumer"
cat > nuget.config <<CONFIG
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="local" value="$packages" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="local">
      <package pattern="BlazorHtmlEditor" />
      <package pattern="BlazorHtmlEditor.*" />
    </packageSource>
    <packageSource key="nuget.org">
      <package pattern="*" />
    </packageSource>
  </packageSourceMapping>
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
dotnet restore >/dev/null
lower="blazorhtmleditor"
restored="$NUGET_PACKAGES/$lower/$version/$lower.$version.nupkg"
test -f "$restored"
expected_hash="$(sha256sum "$packages/$package" | cut -d' ' -f1)"
actual_hash="$(sha256sum "$restored" | cut -d' ' -f1)"
if [ "$expected_hash" != "$actual_hash" ]; then
  echo "Restored $restored does not match $packages/$package" >&2
  exit 1
fi
grep -q "\"path\": \"$lower/$version\"" obj/project.assets.json

dotnet publish -c Release -o out --no-restore >/dev/null

if find out -iname '*razorlight*' | grep -q .; then
  echo "P2 violated: RazorLight found in the published $framework WebAssembly app" >&2
  find out -iname '*razorlight*' >&2
  exit 1
fi

test -f out/wwwroot/_content/BlazorHtmlEditor/js/editor.js
test -f out/wwwroot/_content/BlazorHtmlEditor/monaco/*/vs/loader.js
echo "consumer check $framework with BlazorHtmlEditor $version ($actual_hash): OK (local package restored, no RazorLight, editor assets present)"
