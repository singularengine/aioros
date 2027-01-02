# Getting started

This guide takes you from nothing to a page running in the browser and in a native window. It takes a few minutes, and the only thing you need beforehand is the [.NET 11 SDK](https://dotnet.microsoft.com/download). The packages target .NET 11 and .NET 10, the long-term support release: the template creates a .NET 11 app, and `--framework net10.0` creates one on .NET 10, which the .NET 10 SDK can build.

> [!NOTE]
> Aioros is in public preview. Its APIs can change between versions, and it is not ready for production yet.

## Create an app

Install the template and create an app:

```bash
dotnet new install Aioros.Templates@0.1.0-preview.19
dotnet new aioros -n MyApp
cd MyApp
```

An app is a folder with its own solution. `MyApp/MyApp.slnx` opens in Rider, Visual Studio or VS Code, and the project itself is `MyApp/MyApp/MyApp.csproj`, so tests or an Aspire host can sit next to it later.

## Run it

```bash
dotnet watch --project MyApp
```

Open <http://localhost:3000>. You will see a heading, a **Count** button and a line of text that counts the clicks.

## Change something

Open `MyApp/Pages/Page.axaml`, change the text of the heading and save. The open tab updates in place, and it keeps what you typed, the scroll position and the focus. The same happens when you save a C# file. If .NET Hot Reload cannot apply an edit, the app restarts and the tab refreshes on its own.

## What the template gave you

| File | What it does |
| --- | --- |
| `Program.cs` | Registers what every host runs and starts the app |
| `Program.Server.cs` | Registers what only the server runs: the counter and its server function |
| `App.axaml` | The application's theme and shared styles |
| `Pages/Layout.axaml` | The header that wraps every page |
| `Pages/Page.axaml` | The page at `/` |
| `Pages/Page.Loader.cs` | Loads the data for that page |
| `Pages/about/Page.axaml` | The page at `/about` |
| `Pages/NotFound.axaml`, `Pages/Error.axaml` | The pages shown for a missing route and for an error |
| `Models/HomeModel.cs` | The view model of the home page |
| `Models/IClickFunctions.cs` | The server function the page's button calls: its contract, which the client and the server share |
| `Server/ClickFunctions.cs`, `Server/ClickCounter.cs` | The server function's implementation and the count it keeps: server code |

`Program.cs` is short:

```csharp
var builder = AiorosApplication.CreateBuilder(args);

var app = builder.Build();
app.MapAioros();
return app.RunAioros();
```

What only the server runs goes in `Program.Server.cs`, and the server function's implementation under `Server/`. Every Aioros app keeps its server code in these server files, so an installed client can be built without it, and the build fails when client code reaches it (see [client and server code](concepts.md#client-and-server-code)):

```csharp
using AiorosStarter.Models;
using AiorosStarter.Server;

static partial class AiorosApplication
{
    static partial void Server(WebApplicationBuilder builder)
    {
        builder.Services.AddSingleton<ClickCounter>();
        builder.AddServerFunction<IClickFunctions, ClickFunctions>("clicks");
    }
}
```

An app that already creates its own builder adds Aioros to it instead:

```csharp
var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddJsonFile("custom.json", optional: true);
builder.AddAioros(args);
```

To serve the app under a sub-path, such as `https://example.com/shop/`, call `app.UsePathBase("/shop")` before `app.MapAioros()`. Links written as `/about` in XAML, and the framework's own scripts, styles and fonts, are then served under `/shop`.

The home page is ordinary XAML. Its `x:DataType` says which view model it uses, and the bindings are compiled:

```xml
<UserControl xmlns="https://github.com/avaloniaui" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:m="using:AiorosStarter.Models" x:DataType="m:HomeModel">
  <StackPanel Spacing="16">
    <TextBlock Classes="h1" Text="Welcome to Aioros" />
    <TextBlock TextWrapping="Wrap" Text="Edit Pages/Page.axaml and save: the browser updates in place." />
    <StackPanel Orientation="Horizontal" Spacing="12">
      <Button Classes="accent" Content="Count" Command="{Binding CountCommand}" />
      <TextBlock VerticalAlignment="Center" Text="{Binding Message}" />
    </StackPanel>
  </StackPanel>
</UserControl>
```

The view model is plain MVVM. It knows nothing about the web, and it reaches the server only through the function's interface:

```csharp
using CommunityToolkit.Mvvm.Input;

namespace AiorosStarter.Models;

public sealed record Clicks(int Count);

public sealed partial class HomeModel(Clicks clicks, IClickFunctions functions)
{
    public string Message { get; } = $"Clicked {clicks.Count} times.";

    [RelayCommand]
    private Task CountAsync() => functions.CountAsync();
}
```

The implementation is server code. Anyone may count, so it says so with `[AllowAnonymous]`; a function that needs a signed-in user takes `[Authorize]`:

```csharp
using AiorosStarter.Models;
using Microsoft.AspNetCore.Authorization;

namespace AiorosStarter.Server;

[AllowAnonymous]
public sealed class ClickFunctions(ClickCounter counter) : IClickFunctions
{
    public Task<int> CountAsync() => Task.FromResult(counter.Increment());
}
```

## Add a page

Create `MyApp/Pages/hello/Page.axaml`:

```xml
<UserControl xmlns="https://github.com/avaloniaui" xmlns:a="https://aioros.dev" a:Page.Title="Hello">
  <TextBlock Classes="h1" Text="Hello from a new page" />
</UserControl>
```

Open <http://localhost:3000/hello>. The folder is the route, and there is nothing to register.

## Run it on the desktop

The same app runs as a native window, with the same pages, view models and services. There is no browser inside it:

```bash
dotnet run --project MyApp -- --desktop
```

On Linux, the window's class (X11 `WM_CLASS`, Wayland `app_id`) is the app's assembly name, which window manager rules match on. To choose another, call `builder.DesktopWindowClass("my-app")` in `Program.cs`, or set `Aioros:WindowClass`.

## Build for production

The command line tool wraps the common tasks:

```bash
dotnet tool install -g Aioros.Cli --prerelease
```

Run these from the app's folder:

| Command | What it does |
| --- | --- |
| `aioros dev` | Runs the app with hot reload |
| `aioros dev --desktop` | Runs it as a native window |
| `aioros routes` | Lists the app's routes |
| `aioros build` | Publishes the app and precompiles its pages |
| `aioros start` | Runs the published app |

`aioros build` compiles every page to a render plan, so production serves them without starting the XAML engine. If a page cannot become a plan, the build fails and names the XAML element responsible.

`aioros build --installer` builds the desktop app's installer. With `--server=https://your.site`, it builds an installed client that works against your website and is compiled without your server code: read [client and server code](concepts.md#client-and-server-code) before you ship one.

To export its plans, the build starts the published app once in `Production`. On a machine without production settings, such as a CI runner, pick another environment with `aioros build --environment=Staging`, or skip a production-only check while the plans are exported:

```csharp
if (builder.Environment.IsProduction() && !builder.Precompiling)
{
    _ = builder.Configuration.GetConnectionString("Main") ?? throw new InvalidOperationException("ConnectionStrings:Main is required.");
}
```

## Deploy it

The server lays pages out with Avalonia and Skia, so on Linux it needs one native library, fontconfig. The .NET container images (`mcr.microsoft.com/dotnet/aspnet:11.0`, `sdk:11.0`) ship neither fontconfig nor a font; add it to your image:

```dockerfile
FROM mcr.microsoft.com/dotnet/aspnet:11.0
RUN apt-get update && apt-get install -y --no-install-recommends libfontconfig1 && rm -rf /var/lib/apt/lists/*
```

On Alpine, `apk add fontconfig`. Without it, the XAML engine fails to start with `DllNotFoundException: libSkiaSharp` and every page that needs the engine answers `500`. The server measures text as a native window on the same host draws it: with the fonts your app bundles, the host's fonts and the host's default family, falling back to the bundled Inter on a host with no font. Install the families your pages name (`fonts-liberation2` for `Arial`, `fonts-noto-cjk` for Chinese and Japanese) to have them measured in their own faces.

If your pages use only fonts your app bundles, you can skip fontconfig by swapping Skia's native library for the one without dependencies, in the app's project file:

```xml
<ItemGroup>
  <PackageReference Include="SkiaSharp.NativeAssets.Linux" Version="3.119.4" ExcludeAssets="all" />
  <PackageReference Include="SkiaSharp.NativeAssets.Linux.NoDependencies" Version="3.119.4" />
</ItemGroup>
```

That library finds fonts only by file under `/usr/share/fonts`, without fontconfig's aliases and fallbacks: `Arial`, `monospace` or `sans-serif` are measured in the default family, and characters your fonts lack (Chinese, Japanese, emoji) are measured as missing glyphs, so keep fontconfig when your pages name system fonts.

Point your orchestrator's readiness probe at your health checks. Aioros adds one, `aioros-pages`, tagged `ready`, which fails while the XAML engine is starting or after it failed to start, so a server that cannot render is taken out of rotation instead of answering `500`:

```csharp
builder.Services.AddHealthChecks();
// ...
app.MapHealthChecks("/health");
app.MapHealthChecks("/alive", new HealthCheckOptions { Predicate = check => check.Tags.Contains("live") });
```

Use `/health` as the readiness probe and `/alive` as the liveness probe: the liveness check stays cheap and never restarts a server that is only starting. A precompiled app's probe passes without starting the engine.

## Next steps

Read [Concepts](concepts.md) to learn how routes, loaders and commands fit together, or run one of the samples in the repository, such as `samples/Lumen/Lumen`, a complete SaaS app.
