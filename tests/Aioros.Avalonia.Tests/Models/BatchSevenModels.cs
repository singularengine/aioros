using CommunityToolkit.Mvvm.ComponentModel;

namespace Aioros.Avalonia.Tests.Models;

/// <summary>A boat waiting at the lock: its crew, held to its berths (Lock's boat page).</summary>
public sealed partial class Mooring(decimal berths) : ObservableObject
{
    public decimal Berths { get; } = berths;

    [ObservableProperty]
    public partial decimal? Crew { get; set; } = 2;
}

/// <summary>A booking whose title joins its day and session (Hall's title).</summary>
public sealed partial class Booking : ObservableObject
{
    [ObservableProperty]
    public partial string Day { get; set; } = "Saturday";

    [ObservableProperty]
    public partial string Session { get; set; } = "Evening";

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void Pick(string session) => Session = session;
}
