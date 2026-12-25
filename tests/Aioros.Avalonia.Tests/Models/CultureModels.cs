using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Aioros.Avalonia.Tests.Models;

public sealed partial class Diary : ObservableObject
{
    public DateTime When { get; } = new(2025, 6, 12, 0, 0, 0, DateTimeKind.Unspecified);

    public double Amount { get; } = 1234.5;

    [ObservableProperty]
    public partial string? Noted { get; set; }

    [RelayCommand]
    private void Note() => Noted = CultureInfo.CurrentCulture.Name + " " + When.ToString("D", CultureInfo.CurrentCulture);
}

public sealed partial class Tongue : ObservableObject
{
    public static readonly string[] Cultures = ["en-US", "es-ES", "ja-JP"];

    public double Rating { get; } = 4.92;

    public DateTime When { get; } = new(2025, 6, 12, 0, 0, 0, DateTimeKind.Unspecified);

    [ObservableProperty]
    public partial int LanguageIndex { get; set; }

    partial void OnLanguageIndexChanged(int value)
    {
        var culture = CultureInfo.GetCultureInfo(Cultures[value]);
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
    }

    [RelayCommand]
    private void Pick(string index) => LanguageIndex = int.Parse(index, CultureInfo.InvariantCulture);

    public int Stays { get; private set; }

    [RelayCommand]
    private void Stay() => Stays++;
}
