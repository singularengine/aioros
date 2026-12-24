namespace Aioros.Avalonia.Tests.Models;

public sealed class TurnModel
{
    public double Angle { get; set; } = 30;

    public double Offset { get; set; } = 10;

    public double Scale { get; set; } = 1.5;
}

public sealed class PriceModel
{
    public string Price { get; set; } = "$24";
}
