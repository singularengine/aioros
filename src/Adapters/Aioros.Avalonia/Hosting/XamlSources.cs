using Aioros.Markup;
using System.Collections.Immutable;
using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Markup.Xaml;

namespace Aioros.Avalonia.Hosting;

/// <summary>
/// The app's XAML: its compiled pages, the edits hot reload has loaded over them, and XAML loaded at run time, each element
/// with its position in its file (<c>XamlSourceInfo</c>), which runs from <paramref name="projectDirectory"/> when given.
/// </summary>
public sealed class XamlSources(Assembly assembly, string? projectDirectory = null)
{
    static XamlSources() => System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(Web).TypeHandle);

    private ImmutableDictionary<string, string> _overrides = ImmutableDictionary<string, string>.Empty.WithComparers(StringComparer.Ordinal);
    private ImmutableDictionary<string, Control> _prepared = ImmutableDictionary<string, Control>.Empty.WithComparers(StringComparer.Ordinal);
    private readonly PushedBuilds _builds = new();
    private ImmutableDictionary<Type, PushedControl> _controls = ImmutableDictionary<Type, PushedControl>.Empty;
    private int _watching;

    private static readonly AttachedProperty<PushedControl?> ShownProperty = AvaloniaProperty.RegisterAttached<XamlSources, Control, PushedControl?>("Shown");

    public Assembly Assembly { get; } = assembly;

    public Control Load(string source)
    {
        if (ImmutableInterlocked.TryRemove(ref _prepared, source, out var prepared))
        {
            return Pushed(prepared);
        }

        return Pushed(_overrides.TryGetValue(source, out var xaml)
            ? Parse(xaml, source)
            : (Control)AvaloniaXamlLoader.Load(Address(source)));
    }

    /// <summary>
    /// Loads XAML at run time with its elements' positions (<c>XamlSourceInfo</c>, as the build's XAML compiler records them
    /// in Aioros apps), named after <paramref name="source"/>, so a plan that fails names the line that made it fail.
    /// </summary>
    public Control Parse(string xaml, string? source = null) => (Control)ParseAny(xaml, source);

    public object ParseAny(string xaml, string? source = null) =>
        _builds.Load(source ?? string.Empty, xaml, () => RuntimeCompiler.Load(new RuntimeXamlLoaderDocument(source is null ? null : Address(source), ForRuntime(xaml)) { Document = File(source) }, Configuration));

    /// <summary>How many texts were compiled at run time, each load of a text not compiled before.</summary>
    internal int Compiles => _builds.Compiles;

    public void Populate(string xaml, object root) =>
        RuntimeCompiler.Load(new RuntimeXamlLoaderDocument(null, root, ForRuntime(xaml)), Configuration);

    private RuntimeXamlLoaderConfiguration Configuration => field ??= new() { LocalAssembly = Assembly, CreateSourceInfo = true };

    private Uri Address(string source) => new($"avares://{AssemblyName}/{source}");

    private string AssemblyName => field ??= Assembly.GetName().Name ?? string.Empty;

    /// <summary>The file a source is loaded from, by its full path, as the build's XAML compiler names it.</summary>
    public string? FileOf(string source) => File(source);

    /// <summary>The text of a source as an edit loaded it, or null for a source still as the app was compiled.</summary>
    public string? TextOf(string source) => _overrides.GetValueOrDefault(source);

    /// <summary>The text the loader reads for <paramref name="xaml"/>, whose element positions its controls record.</summary>
    public string Positioned(string xaml) => ForRuntime(xaml);

    private string? File(string? source) =>
        source is null ? null : Path.GetFullPath(Path.Combine(projectDirectory ?? Path.GetTempPath(), source));

    /// <summary>Names, in each <c>using:</c> namespace, the assembly that defines the types the XAML uses through it (<see cref="RuntimeNamespaces"/>).</summary>
    private string ForRuntime(string xaml) => Namespaces.Rewrite(xaml);

    private RuntimeNamespaces Namespaces => field ??= new RuntimeNamespaces(Assembly);

    /// <summary>
    /// Loads an edited source over the compiled one: a page, layout or view is loaded from it from now on, and
    /// <c>App.axaml</c> replaces the application's styles and resources. A page, layout or view is first attached to a
    /// window and laid out, so XAML that loads but fails there (a missing static resource, a control that throws while
    /// measured) leaves the last valid text in place; why it failed, with its line and column, when it did. The checked
    /// control is not the one the page's next render takes: attached, it has already run what it does when it joins a
    /// window (an entrance's transitions), so the render builds the text again. Without <paramref name="laidOut"/> the
    /// page is only parsed and handed to the next render, for a caller that lays it out where it shows it and calls
    /// <see cref="Restore"/> when that fails.
    /// </summary>
    public XamlError? Reload(string source, string xaml, bool laidOut = true)
    {
        if (IsLibrary(source))
        {
            return ReloadControl(source, xaml);
        }

        object parsed;
        try
        {
            parsed = ParseAny(xaml, source);
            if (laidOut && parsed is Control control)
            {
                LaidOut(control);
            }
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            return XamlErrors.Of(error, xaml);
        }

        if (parsed is Application && Application.Current is { } application)
        {
            application.Styles.Clear();
            application.Resources = new ResourceDictionary();
            Populate(xaml, application);
        }
        else
        {
            Override(source, xaml, laidOut ? null : parsed as Control);
        }

        return null;
    }

    /// <summary>Attaches a control to a window of its own, styles, realizes and measures it, and detaches it again for its page.</summary>
    private static void LaidOut(Control control)
    {
        var (window, _) = PageWindows.Mount(() => control, "light");
        try
        {
            PageWindows.Settle(window);
            Realization.Measure(window);
        }
        finally
        {
            window.Content = null;
            window.Close();
        }
    }

    /// <summary>Whether an edited source changes the looks other XAML takes: the application, or a style or a control theme.</summary>
    public static bool Restyles(string xaml) =>
        xaml.Contains("<Application", StringComparison.Ordinal) || xaml.Contains("<Style", StringComparison.Ordinal) || xaml.Contains("ControlTheme", StringComparison.Ordinal);

    /// <summary>Puts a source back to the text an edit loaded before, or to the compiled one when <paramref name="xaml"/> is null.</summary>
    public void Restore(string source, string? xaml)
    {
        ImmutableInterlocked.TryRemove(ref _prepared, source, out _);
        if (xaml is null)
        {
            ImmutableInterlocked.TryRemove(ref _overrides, source, out _);
        }
        else
        {
            Reload(source, xaml, laidOut: false);
        }
    }

    /// <summary>Lays out a window that shows edited XAML, as <see cref="Reload"/> lays out a page before taking it; why it failed, when it did.</summary>
    public static XamlError? LayOut(Window window, string xaml)
    {
        try
        {
            window.UpdateLayout();
            return null;
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            return Failure(error, xaml);
        }
    }

    /// <summary>Why edited XAML failed, with its line and column when the error names them.</summary>
    public static XamlError Failure(Exception error, string xaml) => XamlErrors.Of(error, xaml);

    public bool IsCurrent(string source, string xaml) => _overrides.TryGetValue(source, out var current) && current == xaml;

    public void Override(string source, string xaml, Control? prepared = null)
    {
        ImmutableInterlocked.AddOrUpdate(ref _overrides, source, xaml, (_, _) => xaml);
        if (prepared is not null)
        {
            ImmutableInterlocked.AddOrUpdate(ref _prepared, source, prepared, (_, _) => prepared);
        }
    }

    /// <summary>
    /// Whether <paramref name="source"/> lies outside the app's folder, in a project the app references: its text is a
    /// control's (<c>x:Class</c>), shown in every instance of that control rather than loaded as a page.
    /// </summary>
    public bool IsLibrary(string source) => projectDirectory is not null && Runtime.Design.ProjectSources.PathOf(projectDirectory, source) is null;

    /// <summary>
    /// Loads a library control's edited text: a fresh instance of its class is populated with it and laid out, so a failure
    /// leaves the last valid text in place; then each instance a page shows from now on is populated with it, as HotAvalonia
    /// populates a changed control's live instances, and those already shown take it when they are loaded again.
    /// </summary>
    private XamlError? ReloadControl(string source, string xaml)
    {
        Type type;
        try
        {
            type = ClassOf(xaml);
            var control = (Control)Activator.CreateInstance(type)!;
            PopulateControl(source, xaml, control);
            LaidOut(control);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            return XamlErrors.Of(error, xaml);
        }

        ImmutableInterlocked.AddOrUpdate(ref _overrides, source, xaml, (_, _) => xaml);
        var pushed = new PushedControl(source, xaml);
        ImmutableInterlocked.AddOrUpdate(ref _controls, type, pushed, (_, _) => pushed);
        if (Interlocked.Exchange(ref _watching, 1) == 0)
        {
            Control.LoadedEvent.AddClassHandler<Control>((control, _) => Show(control), RoutingStrategies.Direct);
        }

        return null;
    }

    private Type ClassOf(string xaml)
    {
        var name = System.Xml.Linq.XDocument.Parse(xaml).Root?.Attribute(System.Xml.Linq.XName.Get("Class", "http://schemas.microsoft.com/winfx/2006/xaml"))?.Value
            ?? throw new XamlLoadException("The control's root declares no x:Class.");
        return Namespaces.TypeOf(name) is { } type && typeof(Control).IsAssignableFrom(type)
            ? type
            : throw new XamlLoadException($"Unable to resolve the control class {name}.");
    }

    /// <summary>Populates <paramref name="control"/> with its class's edited text, in its library's assembly, and points the fields its build named (<c>x:Name</c>) at the new elements.</summary>
    private void PopulateControl(string source, string xaml, Control control)
    {
        var type = control.GetType();
        RuntimeCompiler.Load(
            new RuntimeXamlLoaderDocument(new Uri($"avares://{type.Assembly.GetName().Name}/{Resource(source)}"), control, ForRuntime(xaml)) { Document = File(source) },
            new RuntimeXamlLoaderConfiguration { LocalAssembly = type.Assembly, CreateSourceInfo = true });
        NamedElements.Refresh(control);
    }

    /// <summary>The control's file inside its project, as the project's build names its XAML resource: from the folder holding the nearest project file.</summary>
    private string Resource(string source)
    {
        var file = File(source)!;
        for (var folder = Path.GetDirectoryName(file); folder is not null; folder = Path.GetDirectoryName(folder))
        {
            if (Directory.Exists(folder) && Directory.EnumerateFiles(folder, "*.csproj").Any())
            {
                return Path.GetRelativePath(folder, file).Replace(Path.DirectorySeparatorChar, '/');
            }
        }

        return Path.GetFileName(file);
    }

    /// <summary>Populates every instance of a pushed library control in <paramref name="root"/> with its edited text.</summary>
    private Control Pushed(Control root)
    {
        if (!_controls.IsEmpty)
        {
            foreach (var control in root.GetSelfAndLogicalDescendants().OfType<Control>().ToList())
            {
                Show(control);
            }
        }

        return root;
    }

    private void Show(Control control)
    {
        if (!_controls.TryGetValue(control.GetType(), out var pushed) || ReferenceEquals(control.GetValue(ShownProperty), pushed))
        {
            return;
        }

        control.SetValue(ShownProperty, pushed);
        PopulateControl(pushed.Source, pushed.Xaml, control);
        foreach (var inner in control.GetLogicalDescendants().OfType<Control>().ToList())
        {
            Show(inner);
        }
    }
}

/// <summary>A library control's edited text, and the source it was pushed as.</summary>
internal sealed record PushedControl(string Source, string Xaml);
