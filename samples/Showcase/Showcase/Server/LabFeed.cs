using System.Globalization;
using Aioros.Functions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Showcase.Games;

/// <summary>Invalidates <c>lab</c> twice a second, so every live lab page reruns its loader and reads a fresh snapshot.</summary>
public sealed class LabFeed(IDataKeys keys, TimeProvider time) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(500), time);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            keys.Invalidate("lab");
        }
    }
}
