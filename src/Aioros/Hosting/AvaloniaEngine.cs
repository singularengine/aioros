using System.Runtime.CompilerServices;
using Aioros.Avalonia.Hosting;
using Aioros.Avalonia.Plans;
using Aioros.Runtime.Rendering;
using Aioros.Runtime.Slots;
using Microsoft.Extensions.DependencyInjection;

namespace Aioros.Hosting;

/// <summary>
/// Everything the host asks of the Avalonia adapter, kept apart so that only a method that runs touches it: the .NET
/// runtime loads an assembly when it compiles a method that names one of its types, so production, which calls only
/// <see cref="AddDeferred"/> and the fallback's loader, loads neither the adapter nor Avalonia until a page needs them.
/// Each method is kept from being inlined into its caller, which would name the adapter's types there. With the
/// <see cref="Pages.PageEngines.AvaloniaSwitch"/> feature switch off (a Native AOT publish), the trimmer removes every
/// path to Avalonia: the app serves its precompiled pages and posts only, and the desktop does not run.
/// </summary>
internal static class AvaloniaEngine
{
    private const string Unsupported = "The Avalonia engine was left out of this build (" + Pages.PageEngines.AvaloniaSwitch + " is off): only pages and posts the plans file covers are served, and the desktop does not run.";

    /// <summary>A font file of an assembly's Avalonia resources, read without starting Avalonia (the page's <c>@font-face</c> sources).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static ValueTask<byte[]?> ReadFontAsync(string assembly, string path, CancellationToken cancellationToken) =>
        AvaloniaResourceFiles.ReadFontAsync(assembly, path, cancellationToken);

    /// <summary>An image file of an assembly's Avalonia resources under its fingerprint, read without starting Avalonia (the address a page shows it from).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static ValueTask<(byte[] Bytes, string ContentType)?> ReadImageAsync(string fingerprint, string assembly, string path, string? opacity, string? flip, CancellationToken cancellationToken) =>
        AvaloniaResourceFiles.ReadImageAsync(fingerprint, assembly, path, opacity, flip, cancellationToken);

    /// <summary>Registers what the desktop host runs on: its UI thread.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void AddDesktop(IServiceCollection services)
    {
        if (!Pages.PageEngines.AvaloniaIsSupported)
        {
            throw new NotSupportedException(Unsupported);
        }

        services.AddSingleton<Pages.IUiThread, Targets.Desktop.Hosting.DesktopUiThread>();
    }

    /// <summary>Runs the desktop app until its window closes.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static int RunDesktop(Microsoft.AspNetCore.Builder.WebApplication app, AiorosApp aioros, AiorosMode mode)
    {
        if (!Pages.PageEngines.AvaloniaIsSupported)
        {
            throw new NotSupportedException(Unsupported);
        }

        return Targets.Desktop.Hosting.DesktopHost.Run(
            new Targets.Desktop.Hosting.DesktopApp(aioros.ApplicationType?.Invoke(), aioros.Assembly, app.Services, aioros.Pages, aioros.NotFound, mode.StartPath, app.StartAsync, app.StopAsync)
            {
                Error = aioros.Error,
                Stopping = app.Lifetime.ApplicationStopping,
                Scheme = aioros.Scheme,
                Installed = AiorosMode.IsInstalled,
                Updates = AiorosMode.UpdateFeed(app.Configuration[UpdatesSetting], mode.Server),
                FirstRun = mode.FirstRun,
                ProjectDirectory = aioros.ProjectDirectory,
                WindowClass = AiorosHost.WindowClass(app.Configuration, aioros),
            },
            mode.Arguments);
    }

    /// <summary>The configuration key of the installed app's Velopack feed, a URL or a folder; the server's <c>/updates/</c> by default.</summary>
    public const string UpdatesSetting = "Aioros:Updates";

    /// <summary>Runs Velopack's hooks first in an installed app's start (an install, update or uninstall exits there); <see langword="true"/> on its first run.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool StartInstalled(string[] args, string? scheme) => Targets.Desktop.Handoff.AppUpdates.Start(args, scheme);

    /// <summary>Registers the engine, started as soon as the host first asks for it (warmup or precompilation at startup), the XAML sources it shares with hot reload, and hot reload itself in development.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void AddStarted(IServiceCollection services, AiorosApp app, bool development, bool watch = true, int keptPages = KeptPagesDefault, PremountSettings? premount = null)
    {
        if (!Pages.PageEngines.AvaloniaIsSupported)
        {
            throw new NotSupportedException(Unsupported);
        }

        var sources = new XamlSources(app.Assembly, app.ProjectDirectory);
        services.AddSingleton(sources);
        services.AddSingleton(provider => DeferredPageEngine.Start(() => StartAsync(app, sources, Logger(provider), keptPages, premount)));
        if (!development)
        {
            return;
        }

        services.AddSingleton<Runtime.Design.IDesignFeed>(provider => new DesignFeed(
            async () => (AvaloniaPageEngine)await provider.GetRequiredService<DeferredPageEngine>().Engine,
            provider.GetRequiredService<Events.IEventBus>(),
            LiveSources(app),
            app.ProjectDirectory) { Sources = sources });
        if (watch)
        {
            services.AddHostedService<Development.XamlWatcher>();
        }
    }

    /// <summary>The sources the engine reads a shown text from: every page's, layout's and placed view's, and the special pages'.</summary>
    private static System.Collections.Frozen.FrozenSet<string> LiveSources(AiorosApp app) =>
        System.Collections.Frozen.FrozenSet.ToFrozenSet(
            app.Pages.Concat(new[] { app.NotFound, app.Error }.OfType<Pages.PageDefinition>())
                .SelectMany(static page => page.Sources.Concat(page.Views.Select(static view => view.View.Source))),
            StringComparer.Ordinal);

    /// <summary>
    /// Registers the engine for a precompilation: started by the first page it compiles, so the precompilation first loads
    /// every page's models as production does, before Avalonia starts (<see cref="Targets.Ssr.Pages.ProductionModels"/>).
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void AddPrecompiling(IServiceCollection services, AiorosApp app)
    {
        if (!Pages.PageEngines.AvaloniaIsSupported)
        {
            throw new NotSupportedException(Unsupported);
        }

        var sources = new XamlSources(app.Assembly, app.ProjectDirectory);
        services.AddSingleton(sources);
        services.AddSingleton(provider => new DeferredPageEngine(() => StartAsync(app, sources, Logger(provider))));
    }

    /// <summary>Whether a thread holds an Avalonia dispatcher: it created an Avalonia object.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool HoldsAvalonia(Thread thread) => AvaloniaHost.HasDispatcher(thread);

    /// <summary>Registers the engine started only when a page or a post needs it, the plan holding the app's converters until it has started (ENGINE-483).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void AddDeferred(IServiceCollection services, AiorosApp app, PremountSettings? premount = null)
    {
        Aioros.Runtime.Slots.PlanConverters.RunWhen(static () => AvaloniaHost.Started);
        services.AddSingleton(provider => new DeferredPageEngine(() => StartAsync(app, null, Logger(provider), KeptPagesDefault, premount)));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static ISlotFallback Fallback() => Pages.PageEngines.AvaloniaIsSupported ? AdapterSlotResolver.Fallback : throw new NotSupportedException(Unsupported);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Task<IPageEngine> StartAsync(AiorosApp app, XamlSources? sources, Microsoft.Extensions.Logging.ILogger logger, int keptPages = KeptPagesDefault, PremountSettings? premount = null) =>
        Pages.PageEngines.AvaloniaIsSupported ? StartedAsync(app, sources, logger, keptPages, premount) : Task.FromException<IPageEngine>(new NotSupportedException(Unsupported));

    /// <summary>How many realized pages the engine keeps between development answers when the app sets no number (<c>Aioros:KeptPages</c>).</summary>
    public const int KeptPagesDefault = 4;

    private static SharedEngine? _shared;

    private static async Task<IPageEngine> StartedAsync(AiorosApp app, XamlSources? sources, Microsoft.Extensions.Logging.ILogger logger, int keptPages, PremountSettings? premount) =>
        new AvaloniaPageEngine(
            await SharedAsync(app.ApplicationType?.Invoke() ?? typeof(DefaultApplication), logger),
            sources ?? new XamlSources(app.Assembly, app.ProjectDirectory),
            keptPages,
            premount is null ? PremountOptions.None : new PremountOptions(premount.PerPage, premount.Most, premount.HeapBytes) { Pages = premount.Pages });

    /// <summary>
    /// The process's one headless engine, started by the first host that needs it and kept for the process: Avalonia's UI
    /// dispatcher belongs to one thread for the life of the process, so every later host, even after the first has
    /// stopped, renders on it with its own XAML sources (Avalonia's <c>HeadlessUnitTestSession</c>, one per process).
    /// </summary>
    private static Task<AvaloniaHost> SharedAsync(Type application, Microsoft.Extensions.Logging.ILogger logger)
    {
        if (Volatile.Read(ref _shared) is not { } shared)
        {
            var started = new TaskCompletionSource<AvaloniaHost>(TaskCreationOptions.RunContinuationsAsynchronously);
            var mine = new SharedEngine(application, started.Task);
            shared = Interlocked.CompareExchange(ref _shared, mine, null) ?? mine;
            if (ReferenceEquals(shared, mine))
            {
                _ = StartSharedAsync(started, application, logger);
            }
        }

        return shared.Application == application
            ? shared.Host
            : Task.FromException<AvaloniaHost>(new InvalidOperationException($"The process's engine runs the Avalonia application {shared.Application.FullName}; a host of {application.FullName} cannot share it."));
    }

    private static async Task StartSharedAsync(TaskCompletionSource<AvaloniaHost> started, Type application, Microsoft.Extensions.Logging.ILogger logger)
    {
        try
        {
            started.SetResult(await AvaloniaHost.StartAsync(application, web: true, logger));
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            started.SetException(error);
        }
    }

    private sealed record SharedEngine(Type Application, Task<AvaloniaHost> Host);

    private static Microsoft.Extensions.Logging.ILogger Logger(IServiceProvider services) =>
        services.GetRequiredService<Microsoft.Extensions.Logging.ILoggerFactory>().CreateLogger("Aioros.Pages");
}

/// <summary>
/// The fallback of the runtime's slot resolver: the adapter's, loaded the first time a plan reads something no generated
/// code covers, so a production app whose plans the generated code covers never loads it.
/// </summary>
internal sealed class EngineFallback : ISlotFallback
{
    private ISlotFallback? _adapter;

    public static EngineFallback Instance { get; } = new();

    private ISlotFallback Adapter => Volatile.Read(ref _adapter) ?? Load();

    public Func<object, object?> Getter(Type owner, string member) => Adapter.Getter(owner, member);

    public ValueGetter Getter(SlotSpec spec, MemberPaths paths) => Adapter.Getter(spec, paths);

    public (Type ValueType, Action<object, object?> Set) Setter(Type owner, string member) => Adapter.Setter(owner, member);

    public ValueFormatter Formatter(SlotSpec spec, MemberPaths paths) => Adapter.Formatter(spec, paths);

    public string Format(SlotSpec spec, object value) => Adapter.Format(spec, value);

    public Func<System.Windows.Input.ICommand, object?, ValueTask> Command(Type type) => Adapter.Command(type);

    public Type Type(string name) => Adapter.Type(name);

    public FieldBinding? Binding(SlotSpec field, MemberPaths paths) => Adapter.Binding(field, paths);

    private ISlotFallback Load()
    {
        var adapter = AvaloniaEngine.Fallback();
        Volatile.Write(ref _adapter, adapter);
        return adapter;
    }
}
