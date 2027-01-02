using System.Collections.ObjectModel;
using Aioros.Targets.Desktop.Navigation;
using Avalonia.Controls;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;

namespace Aioros.Targets.Desktop.Tests.Navigation;

public sealed class FollowedEndTests(DesktopFixture fixture)
{
    [Fact(Timeout = 60_000)]
    [Trait("AC", "DESKTOP-180")]
    public async Task AViewerFollowingItsEndStaysThereAndScrollsThereAfterItsOwnCommandAsync()
    {
        var bound = TestContext.Current.CancellationToken;
        var transcript = new Transcript();
        var seen = await fixture.OnUiAsync(async () =>
        {
            var (window, navigator) = DesktopFixture.Open(pages: [.. DesktopFixture.Pages, DesktopFixture.Page("/transcript", "Pages/transcript/Page.axaml", _ => transcript)]);
            await navigator.NavigateAsync("/transcript");
            DesktopFixture.Settle(window);
            var viewer = window.GetVisualDescendants().OfType<ScrollViewer>().Single(static viewer => viewer.Name == "Log");
            var seen = new List<bool> { AtEnd(viewer) };
            viewer.Offset = default;
            DesktopFixture.Settle(window);
            transcript.Lines.Add("elsewhere");
            DesktopFixture.Settle(window);
            seen.Add(AtEnd(viewer));
            await PressAsync(window, navigator, "Nothing", bound);
            seen.Add(AtEnd(viewer));
            await PressAsync(window, navigator, "Send", bound);
            seen.Add(AtEnd(viewer));
            transcript.Lines.Add("grown");
            DesktopFixture.Settle(window);
            seen.Add(AtEnd(viewer));
            viewer.Offset = default;
            DesktopFixture.Settle(window);
            await PressAsync(window, navigator, "Mark", bound);
            seen.Add(AtEnd(viewer));
            window.Close();
            return seen;
        });

        Assert.Equal([true, false, false, true, true, true], seen);
    }

    private static bool AtEnd(ScrollViewer viewer) => viewer.Offset.Y + viewer.Viewport.Height >= viewer.Extent.Height - 1;

    private static async Task PressAsync(Window window, DesktopNavigator navigator, string button, CancellationToken bound)
    {
        var settled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void Handler(object? sender, bool revalidated)
        {
            navigator.CommandSettled -= Handler;
            settled.TrySetResult();
        }

        navigator.CommandSettled += Handler;
        DesktopFixture.Click(window, button);
        await settled.Task.WaitAsync(bound);
        DesktopFixture.Settle(window);
    }
}

public sealed partial class Transcript
{
    public ObservableCollection<string> Lines { get; } = ["one", "two", "three", "four", "five", "six"];

    [RelayCommand]
    private void Send() => Lines.Add("sent");

    public int Presses { get; private set; }

    [RelayCommand]
    private void Nothing() => Presses++;
}
