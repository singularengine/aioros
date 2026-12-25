using System.Globalization;

namespace Aioros.Runtime.Rendering;

/// <summary>
/// The culture pages render in on the current flow, as ASP.NET Core's request localization sets it for a request: the
/// current culture and UI culture, and the key under which the plans and answers of that culture are kept. An app that
/// does not localize renders in its own culture under the empty key, whatever the process's culture is.
/// </summary>
public static class PageCultures
{
    private static readonly AsyncLocal<string?> Chosen = new();

    private static readonly AsyncLocal<ChosenCulture?> Followed = new();

    /// <summary>The key of the culture the current flow renders in, or the empty key when no culture was chosen.</summary>
    public static string Key => Chosen.Value ?? string.Empty;

    /// <summary>What the view models of the current request chose as its culture, followed since <see cref="Follow"/>, or nothing.</summary>
    public static ChosenCulture? Following
    {
        get => Followed.Value;
        set => Followed.Value = value;
    }

    /// <summary>The key of a culture and a UI culture: the name they share, or both names.</summary>
    public static string KeyOf(CultureInfo culture, CultureInfo uiCulture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        ArgumentNullException.ThrowIfNull(uiCulture);
        return culture.Name == uiCulture.Name ? culture.Name : culture.Name + "|" + uiCulture.Name;
    }

    /// <summary>Renders the rest of the current flow in the culture and the UI culture, under their key.</summary>
    public static void Use(CultureInfo culture, CultureInfo uiCulture)
    {
        Chosen.Value = KeyOf(culture, uiCulture);
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = uiCulture;
    }

    /// <summary>
    /// Follows, for the rest of the current flow, the culture the view models' own code sets while they are created,
    /// bound and run, which an awaited method would otherwise undo when it returns, so the render that follows takes it,
    /// as Avalonia's UI thread keeps the culture a view model set for what it draws next.
    /// </summary>
    public static ChosenCulture Follow() => Followed.Value = new ChosenCulture(CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);

    /// <summary>The culture and UI culture the current flow is in, before the view models' code runs.</summary>
    public static (CultureInfo Culture, CultureInfo UICulture) Mark() => (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);

    /// <summary>Notes the culture the current flow is in as the one the followed request chose, when the view models' code changed it since <paramref name="mark"/>.</summary>
    public static void NoteSince((CultureInfo Culture, CultureInfo UICulture) mark)
    {
        if (Followed.Value is { } followed && (!Equals(mark.Culture, CultureInfo.CurrentCulture) || !Equals(mark.UICulture, CultureInfo.CurrentUICulture)))
        {
            followed.Note(CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        }
    }

    /// <summary>Marks the current culture, and notes it, when the view models' code changed it, as the scope ends (<see cref="NoteSince"/>).</summary>
    public static CultureWatch Watch() => new(Mark());
}

/// <summary>A scope that notes the culture the view models' code chose in it (<see cref="PageCultures.Watch"/>).</summary>
public readonly struct CultureWatch((CultureInfo Culture, CultureInfo UICulture) mark) : IDisposable
{
    /// <inheritdoc/>
    public void Dispose() => PageCultures.NoteSince(mark);
}

/// <summary>The culture a request's view models chose while it was answered (<see cref="PageCultures.Follow"/>).</summary>
public sealed class ChosenCulture
{
    private (CultureInfo Culture, CultureInfo UICulture)? _noted;

    internal ChosenCulture(CultureInfo culture, CultureInfo started)
    {
        StartedCulture = culture;
        Started = started;
    }

    /// <summary>The UI culture the request started in.</summary>
    public CultureInfo Started { get; }

    /// <summary>The culture, which formats values, the request started in.</summary>
    public CultureInfo StartedCulture { get; }

    /// <summary>The language the current flow answers in when it is another than the request started in, else nothing.</summary>
    public string? Language => CultureInfo.CurrentUICulture.Name is var name && name != Started.Name ? name : null;

    /// <summary>Notes a culture and a UI culture a view model chose as the request's.</summary>
    public void Note(CultureInfo culture, CultureInfo uiCulture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        ArgumentNullException.ThrowIfNull(uiCulture);
        _noted = (culture, uiCulture);
    }

    /// <summary>Puts the current flow in the culture a view model chose last, when one did.</summary>
    public void Adopt()
    {
        if (_noted is var (culture, uiCulture))
        {
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = uiCulture;
        }
    }
}
