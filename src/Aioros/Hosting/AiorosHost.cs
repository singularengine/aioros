using System.Collections.Immutable;
using System.Globalization;
using Aioros.Development;
using Aioros.Events;
using Aioros.Navigation;
using Aioros.Runtime.Caching;
using Aioros.Runtime.Pages;
using Aioros.Runtime.Events;
using Aioros.Runtime.Rendering;
using Aioros.Runtime.Slots;
using Aioros.Targets.Ssr.Documents;
using Aioros.Targets.Ssr.Hosting;
using Aioros.Targets.Ssr.Pages;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Aioros.Hosting;

public static partial class AiorosHost
{
    public const string FontsPath = "/_aioros/fonts";

    /// <summary>Where the images of an app's Avalonia resources are served, under the fingerprint of their bytes.</summary>
    public const string ImagesPath = "/_aioros/images";

    /// <summary>
    /// The only settings file an installed client ships and reads, layered over <c>appsettings.json</c> and under the
    /// environment and the command line. Everything in it reaches every user of the installed app, so it holds no secret.
    /// </summary>
    public const string ClientSettingsFile = "appsettings.Client.json";

    /// <summary>The configuration key of the page cache's size in bytes; 0 turns the page cache off.</summary>
    public const string PageCacheSetting = "Aioros:PageCacheBytes";

    /// <summary>Where the native-only stand-in's "Download" link points, <c>/download</c> unless set.</summary>
    public const string DownloadSetting = "Aioros:Download";

    public const string UploadLimitSetting = "Aioros:UploadLimit";

    /// <summary>The configuration key of the live streams' heartbeat in seconds, 15 unless set; 0 turns it off.</summary>
    public const string LiveHeartbeatSetting = "Aioros:LiveHeartbeat";

    public const string LiveWindowSetting = "Aioros:LiveWindow";

    public const string LiveDataBytesSetting = "Aioros:LiveDataBytes";

    /// <summary>The configuration key of the bytes the installed app's streams keep, all together, as the bases of their text deltas (32 MiB unless set).</summary>
    public const string LiveHeldBytesSetting = "Aioros:LiveHeldBytes";

    /// <summary>How many realized pages the engine keeps between development answers once XAML was reloaded (4 by default; 0 keeps none).</summary>
    public const string KeptPagesSetting = "Aioros:KeptPages";

    /// <summary>
    /// The section of how many pages the engine keeps mounted ahead of the posts that leave the plan: <c>PerPage</c> for
    /// each page posted to off the plan (0, none, unless set), <c>Most</c> in all (16), none added over <c>HeapMiB</c> of
    /// managed heap (512), and <c>Pages:{route}</c> for a route's own number (<c>Aioros__Premount__Pages__/orders=2</c>).
    /// </summary>
    public const string PremountSetting = "Aioros:Premount";

    /// <summary>Whether a prompt left open with its command waiting keeps its page live on the engine for its next post (<c>true</c>; off unless set).</summary>
    public const string LivePromptsSetting = "Aioros:LivePrompts";

    /// <summary>The theme a visitor who has chosen none gets: <c>light</c>, <c>dark</c> or <c>system</c>; unset, the theme the app's <c>App.axaml</c> asks for (<see cref="AiorosApp.RequestedTheme"/>), else <c>light</c>.</summary>
    public const string ThemeSetting = "Aioros:Theme";

    /// <summary>
    /// The configuration key of the cultures the website's pages render in, separated by commas, the first being the
    /// default (<c>Aioros__Cultures=en-US,fr-FR</c>): ASP.NET Core's request localization over those cultures, as the app
    /// would configure it with <c>AddRequestLocalization</c>. The desktop app keeps the operating system's culture.
    /// </summary>
    public const string CulturesSetting = "Aioros:Cultures";

    /// <summary>The configuration key of the desktop window's class, its X11 <c>WM_CLASS</c> and Wayland <c>app_id</c>; <c>builder.DesktopWindowClass</c> sets it in code.</summary>
    public const string WindowClassSetting = "Aioros:WindowClass";

    /// <summary>The desktop window's class: <see cref="WindowClassSetting"/> when set, otherwise the app's assembly name.</summary>
    public static string? WindowClass(IConfiguration configuration, AiorosApp app)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(app);
        return configuration[WindowClassSetting] is { } configured && !string.IsNullOrWhiteSpace(configured) ? configured : app.Assembly.GetName().Name;
    }

    /// <summary>
    /// Creates the app's builder from its arguments and adds Aioros to it (<see cref="AddAioros"/>). An app published as an
    /// installer takes its folder as its content root, where its settings files are, whatever directory it was started
    /// from, as <c>UseWindowsService</c> and <c>UseSystemd</c> do for a service.
    /// </summary>
    public static WebApplicationBuilder CreateBuilder(string[] args, AiorosApp app)
    {
        ArgumentNullException.ThrowIfNull(app);
        var firstRun = AiorosMode.IsInstalled && AvaloniaEngine.StartInstalled(args, app.Scheme);
        return CreateBuilder(args, app, AiorosMode.IsInstalled ? AppContext.BaseDirectory : null, firstRun);
    }

    internal static WebApplicationBuilder CreateBuilder(string[] args, AiorosApp app, string? installedFolder, bool firstRun = false) =>
        WithServer(Add(WebApplication.CreateBuilder(new WebApplicationOptions { Args = AiorosMode.Settings(args), ContentRootPath = installedFolder }), args, app, firstRun), app);

    /// <summary>
    /// Adds Aioros to a builder the app created itself, with its own configuration sources and services, as
    /// <see cref="CreateBuilder"/> adds it to the builder it creates: <paramref name="args"/> are the app's arguments, which
    /// say whether it runs on the desktop or precompiles (<c>--desktop</c>, <c>--precompile=</c>). An installed app that
    /// creates its own builder sets its content root to <see cref="AppContext.BaseDirectory"/> itself, as
    /// <see cref="CreateBuilder(string[], AiorosApp)"/> does, to find its settings files whatever directory it starts in.
    /// </summary>
    public static WebApplicationBuilder AddAioros(WebApplicationBuilder builder, string[] args, AiorosApp app)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(app);
        return WithServer(Add(builder, args, app, AiorosMode.IsInstalled && AvaloniaEngine.StartInstalled(args, app.Scheme)), app);
    }

    /// <summary>Runs the app's server entry point, after the framework's registrations as a registration in <c>Program.cs</c> would, except in the installed client.</summary>
    private static WebApplicationBuilder WithServer(WebApplicationBuilder builder, AiorosApp app)
    {
        if (Mode(builder).Role != AiorosRole.Client)
        {
            app.ServerServices?.Invoke(builder);
        }

        return builder;
    }

    private static WebApplicationBuilder Add(WebApplicationBuilder builder, string[] args, AiorosApp app, bool firstRun)
    {
        var development = builder.Environment.IsDevelopment();
        var mode = AiorosMode.From(args, builder.Configuration, app.Server, development, AiorosMode.IsInstalled) with { FirstRun = firstRun };
        ClientSettings.Add(builder, mode);
        var services = builder.Services;
        services.AddSingleton(app);
        services.AddSingleton(mode);
        services.AddSingleton<IEventBus, EventBus>();
        services.TryAddSingleton<TimeProvider>(new PostClock(TimeProvider.System));
        GeneratedCode.Register(app);
        if (RoleServices.Add(builder, app, mode))
        {
            return builder;
        }

        DevelopmentAddress.Add(builder, development);
        var options = Options(app, development, builder.Configuration[PageCacheSetting], builder.Configuration[DownloadSetting]);
        options.Icon = Icon(builder.Environment);
        options.UploadLimit = Bytes(builder.Configuration[UploadLimitSetting], SsrOptions.DefaultUploadLimit);
        options.LiveHeartbeat = TimeSpan.FromSeconds(Bytes(builder.Configuration[LiveHeartbeatSetting], (long)SsrOptions.DefaultLiveHeartbeat.TotalSeconds));
        options.LiveWindow = TimeSpan.FromMilliseconds(Bytes(builder.Configuration[LiveWindowSetting], 0));
        options.LiveDataBytes = (int)Math.Min(Bytes(builder.Configuration[LiveDataBytesSetting], SsrOptions.DefaultLiveDataBytes), int.MaxValue);
        options.LiveHeldBytes = Bytes(builder.Configuration[LiveHeldBytesSetting], SsrOptions.DefaultLiveHeldBytes);
        options.Theme = builder.Configuration[ThemeSetting] is { } theme && theme is "light" or "dark" or "system" ? theme : app.RequestedTheme ?? "light";
        options.FormFactors = app.FormFactors;
        options.LivePrompts = string.Equals(builder.Configuration[LivePromptsSetting], "true", StringComparison.OrdinalIgnoreCase);
        options.DevelopmentToken = development ? builder.Configuration[DevelopmentTokenSetting] : null;
        options.ProjectDirectory = development ? app.ProjectDirectory : null;
        services.AddAiorosPages(options);
        Cultures(services, builder.Configuration[CulturesSetting]);
        AddEngine(services, app, development && !string.Equals(builder.Configuration[WatchSourcesSetting], "false", StringComparison.OrdinalIgnoreCase), development, mode, builder.Configuration);
        Engine(services);
        PageReadiness.Add(services);
        services.AddSingleton<IFieldResolver>(new PlanSlotResolver(EngineFallback.Instance));
        services.AddHostedService<PlanInvalidation>();
        if (development)
        {
            services.AddHostedService<CodeForwarding>();
            WatchDevelopmentTool(services, options, builder.Configuration[DevelopmentToolSetting]);
        }

        services.AddResponseCompression(options =>
        {
            options.EnableForHttps = true;
            options.Providers.Add<BrotliCompressionProvider>();
            options.Providers.Add<GzipCompressionProvider>();
        });
        services.Configure<BrotliCompressionProviderOptions>(options => options.Level = System.IO.Compression.CompressionLevel.Optimal);
        return builder;
    }

    /// <summary>The configuration key of the token <c>aioros dev</c> gives the app to post the build's errors, read in development only.</summary>
    public const string DevelopmentTokenSetting = "Aioros:DevelopmentToken";

    /// <summary>The configuration key that turns the source watchers off (<c>false</c>) for a tool that feeds the app's sources itself, read in development only.</summary>
    public const string WatchSourcesSetting = "Aioros:WatchSources";

    /// <summary>The configuration key of the process id of the <c>aioros dev</c> that started the app, read in development only.</summary>
    public const string DevelopmentToolSetting = "Aioros:DevelopmentTool";

    private static void WatchDevelopmentTool(IServiceCollection services, SsrOptions options, string? tool)
    {
        if (int.TryParse(tool, NumberStyles.None, CultureInfo.InvariantCulture, out var process))
        {
            options.DevelopmentTool = process;
            services.AddHostedService<Targets.Ssr.Development.DevelopmentToolWatch>();
        }
    }

    private static SsrOptions Options(AiorosApp app, bool development, string? pageCacheBytes, string? download) => new()
    {
        NativeOnly = app.NativeOnly,
        Download = download ?? "/download",
        Development = development,
        ExternalCss = !development,
        HeadCss = WebFonts.Css(FontsPath),
        NotFound = app.NotFound,
        Error = app.Error,
        AppScheme = app.Scheme,
        Contracts = development ? app.Contracts : System.Collections.Immutable.ImmutableDictionary<string, Pages.PageDesign>.Empty,
        PageCacheBytes = Bytes(pageCacheBytes, Targets.Ssr.Caching.PageCache.DefaultMaxBytes),
    };

    private static void Cultures(IServiceCollection services, string? setting)
    {
        if (setting?.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) is not { Length: > 0 } names)
        {
            return;
        }

        services.AddRequestLocalization(options => options.SetDefaultCulture(names[0]).AddSupportedCultures(names).AddSupportedUICultures(names));
    }

    private static string? Icon(Microsoft.AspNetCore.Hosting.IWebHostEnvironment environment) =>
        Targets.Ssr.Search.AppIcon.Find(name => environment.WebRootFileProvider.GetFileInfo(name).Exists);

    private static PremountSettings Premount(IConfigurationSection section) =>
        new(
            (int)Math.Clamp(Bytes(section["PerPage"], 0), 0, int.MaxValue),
            (int)Math.Clamp(Bytes(section["Most"], PremountSettings.MostDefault), 0, int.MaxValue),
            Math.Max(0, Bytes(section["HeapMiB"], PremountSettings.HeapMiBDefault)) << 20,
            section.GetSection("Pages").GetChildren().ToImmutableDictionary(static page => page.Key, static page => (int)Math.Clamp(Bytes(page.Value, 0), 0, int.MaxValue), StringComparer.Ordinal));

    private static long Bytes(string? setting, long fallback) =>
        long.TryParse(setting, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var bytes) ? bytes : fallback;

    internal static AiorosApp App(WebApplicationBuilder builder) => Registered<AiorosApp>(builder);

    internal static AiorosMode Mode(WebApplicationBuilder builder) => Registered<AiorosMode>(builder);

    private static T Registered<T>(WebApplicationBuilder builder)
        where T : class =>
        builder.Services.LastOrDefault(service => service.ServiceType == typeof(T))?.ImplementationInstance as T
        ?? throw Missing<T>();

    /// <summary>The failure of a builder or an app that Aioros was never added to.</summary>
    internal static InvalidOperationException Missing<T>() =>
        new($"The builder has no {typeof(T).Name}; create it with AiorosApplication.CreateBuilder or add Aioros to it with builder.AddAioros(args).");

    private static void AddEngine(IServiceCollection services, AiorosApp app, bool watch, bool development, AiorosMode mode, ConfigurationManager configuration)
    {
        var keptPages = (int)Math.Min(Bytes(configuration[KeptPagesSetting], AvaloniaEngine.KeptPagesDefault), int.MaxValue);
        var premount = Premount(configuration.GetSection(PremountSetting));
        if (mode.Precompile is { } target)
        {
            services.AddSingleton<Microsoft.AspNetCore.Hosting.Server.IServer, NoServer>();
            AvaloniaEngine.AddPrecompiling(services, app);
            services.AddHostedService(provider => new PlanExport(target, provider.GetRequiredService<AiorosApp>(), provider, provider.GetRequiredService<PageHandler>(), provider.GetRequiredService<IHostApplicationLifetime>(), provider.GetRequiredService<Microsoft.Extensions.Logging.ILogger<PlanExport>>()));
            return;
        }

        var precompiled = !development && File.Exists(PlanExport.PlansPath);
        if (precompiled)
        {
            AvaloniaEngine.AddDeferred(services, app, premount);
            services.AddHostedService<PlanLoad>();
        }
        else
        {
            AvaloniaEngine.AddStarted(services, app, development, watch, keptPages, premount);
        }

        services.AddHostedService<PlanWarmup>();
    }

    private sealed partial class PlanWarmup(AiorosApp app, IServiceProvider services, PageHandler handler, IHostApplicationLifetime lifetime, Microsoft.Extensions.Logging.ILogger<PlanWarmup> log) : BackgroundService
    {
        public override Task StartAsync(CancellationToken cancellationToken)
        {
            Warmup.Announce(PlanExport.Pages(app), handler);
            return base.StartAsync(cancellationToken);
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            WaitingForStart(log);
            var running = new TaskCompletionSource();
            using (stoppingToken.Register(() => running.TrySetCanceled(stoppingToken)))
            using (lifetime.ApplicationStarted.Register(() => running.TrySetResult()))
            {
                try
                {
                    await running.Task;
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    return;
                }
            }

            var clock = services.GetService<TimeProvider>() ?? TimeProvider.System;
            var started = clock.GetTimestamp();
            await using var scope = services.CreateAsyncScope();
            try
            {
                var outcomes = await Runtime.Rendering.BackgroundWork.RunAsync(() => Warmup.RunAsync(PlanExport.Pages(app), scope.ServiceProvider, handler, posts: true, stoppingToken));
                Warmup.Report(log, outcomes, clock.GetElapsedTime(started));
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
            }
        }

        [Microsoft.Extensions.Logging.LoggerMessage(Level = Microsoft.Extensions.Logging.LogLevel.Debug, Message = "The warm-up waits for the app's hosted services to start")]
        private static partial void WaitingForStart(Microsoft.Extensions.Logging.ILogger log);
    }

    /// <summary>
    /// Loads the plans file before the host starts, and begins the engine's start when its plans run the app's converters
    /// (ENGINE-487), then renders the first page that runs one (ENGINE-488), stopped with the host.
    /// </summary>
    private static void Engine(IServiceCollection services)
    {
        services.AddSingleton<IPageEngine>(provider => provider.GetRequiredService<DeferredPageEngine>());
        services.AddSingleton<Pages.IUiThread>(provider => provider.GetRequiredService<DeferredPageEngine>());
        services.AddSingleton<IEngineDrain>(provider => provider.GetRequiredService<DeferredPageEngine>());
        services.AddSingleton<IPageCapture>(provider => provider.GetRequiredService<DeferredPageEngine>());
    }

    private sealed class PlanLoad(AiorosApp app, PlanCache cache, SsrOptions options, DeferredPageEngine engine, PageHandler handler, IServiceProvider services, IHostApplicationLifetime lifetime, Microsoft.Extensions.Logging.ILogger<PlanLoad> log) : IHostedLifecycleService
    {
        public async Task StartingAsync(CancellationToken cancellationToken)
        {
            var plans = new PlanSlotResolver(EngineFallback.Instance);
            var pages = await PlanExport.ReadAsync(plans, cancellationToken);
            var definitions = PlanExport.Pages(app);
            cache.Preload(pages, definitions, options);
            var converting = ConverterEngineStart.FirstConverting(pages, definitions);
            var clock = services.GetService<TimeProvider>() ?? TimeProvider.System;
            _ = ConverterEngineStart.BeginAsync(plans, engine, log, converting is null ? null : () => ConverterEngineStart.RenderAsync(handler, services, converting, log, clock, lifetime.ApplicationStopping));
        }

        public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task StartedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task StoppingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task StoppedAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class CodeForwarding(IEventBus bus) : BackgroundService
    {
        protected override Task ExecuteAsync(CancellationToken stoppingToken) => Development.CodeUpdates.ForwardAsync(bus, stoppingToken);
    }

    private sealed class PlanInvalidation(IEventBus bus, PlanCache cache) : BackgroundService
    {
        protected override Task ExecuteAsync(CancellationToken stoppingToken) =>
            Targets.Ssr.Development.DevelopmentChannel.InvalidateAsync(bus, cache, stoppingToken);
    }

}
