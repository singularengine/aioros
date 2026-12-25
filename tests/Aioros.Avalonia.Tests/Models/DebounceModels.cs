using CommunityToolkit.Mvvm.ComponentModel;

namespace Aioros.Avalonia.Tests.Models;

public sealed partial class DebouncedSearch(TimeProvider clock, TaskCompletionSource<Aioros.Runtime.Rendering.PostTimers?> waiting) : ObservableObject
{
    [ObservableProperty]
    public partial string Query { get; set; } = "";

    [ObservableProperty]
    public partial string Found { get; set; } = "nothing yet";

    partial void OnQueryChanged(string value) => _ = SearchLaterAsync(value);

    private async Task SearchLaterAsync(string query)
    {
        var fired = new TaskCompletionSource();
        await using var timer = clock.CreateTimer(static state => ((TaskCompletionSource)state!).TrySetResult(), fired, TimeSpan.FromMilliseconds(250), Timeout.InfiniteTimeSpan);
        waiting.TrySetResult(Aioros.Runtime.Rendering.PostClock.Current);
        await fired.Task;
        Found = "found " + query;
    }
}
