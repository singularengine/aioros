using System.Globalization;
using Aioros.Generated;
using Aioros.Functions;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.AspNetCore.Authorization;

namespace Showcase.Models;

public sealed record Tick(DateTime At, double Value);

public sealed record Candle(DateTime Day, double Open, double High, double Low, double Close);

public sealed record Slice(string Name, double Weight, string Share);

public sealed record Quote(string Symbol, string Name, string Price, string Change, bool Up, IReadOnlyList<Tick> History);

public sealed record Trade(string Time, string Symbol, string Side, string Size, string Price, bool Buy);

/// <summary>The finance dashboard at one moment, the same for every visitor.</summary>
public sealed record FinanceData(
    IReadOnlyList<Candle> Candles,
    IReadOnlyList<Tick> Prices,
    IReadOnlyList<Tick> Average,
    IReadOnlyList<Tick> Portfolio,
    IReadOnlyList<Quote> Watchlist,
    IReadOnlyList<Trade> Trades,
    string Price,
    string Change,
    bool Up,
    string Value,
    string DayChange,
    string Updated);

public interface IFinanceFunctions
{
    Task<FinanceData> SnapshotAsync();
}

public sealed partial class FinanceModel : ObservableObject
{
    public FinanceModel(FinanceData data) => Receive(data);

    public string Xaml { get; } = AiorosSources.Text("Pages/finance/Page.axaml") ?? string.Empty;

    public IReadOnlyList<Slice> Allocation { get; } =
    [
        new("Technology", 42, "42%"), new("Healthcare", 18, "18%"), new("Energy", 15, "15%"),
        new("Logistics", 13, "13%"), new("Cash", 12, "12%"),
    ];

    [ObservableProperty]
    public partial IReadOnlyList<Candle> Candles { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<Tick> Prices { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<Tick> Average { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<Tick> Portfolio { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<Quote> Watchlist { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<Trade> Trades { get; set; } = [];

    [ObservableProperty]
    public partial string Price { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Change { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool Up { get; set; }

    [ObservableProperty]
    public partial bool Down { get; set; }

    [ObservableProperty]
    public partial string Value { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string DayChange { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Updated { get; set; } = string.Empty;

    public string Cash { get; } = "$48,210";

    public string Positions { get; } = "6 holdings";

    public void Receive(FinanceData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        Candles = data.Candles;
        Prices = data.Prices;
        Average = data.Average;
        Portfolio = data.Portfolio;
        Watchlist = data.Watchlist;
        Trades = data.Trades;
        Price = data.Price;
        Change = data.Change;
        Up = data.Up;
        Down = !data.Up;
        Value = data.Value;
        DayChange = data.DayChange;
        Updated = data.Updated;
    }
}
