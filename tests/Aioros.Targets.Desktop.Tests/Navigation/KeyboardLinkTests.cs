using Aioros.Pages;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace Aioros.Targets.Desktop.Tests.Navigation;

public sealed class KeyboardLinkTests(DesktopFixture fixture)
{
    private static readonly PageDefinition[] Pages = [.. DesktopFixture.Pages, DesktopFixture.Page("/keys", "Pages/keys/Page.axaml", static _ => null)];

    [Fact(Timeout = 60_000)]
    [Trait("AC", "DESKTOP-172")]
    public async Task ALinkButtonFollowsItsAddressOnEnterAndSpaceAsync()
    {
        var bound = TestContext.Current.CancellationToken;
        var paths = await fixture.OnUiAsync(async () =>
        {
            var (window, navigator) = DesktopFixture.Open(pages: Pages);
            var reached = new List<string>();
            foreach (var name in (string[])["Hyperlink", "Linked"])
            {
                foreach (var key in (Key[])[Key.Enter, Key.Space])
                {
                    await navigator.NavigateAsync("/keys");
                    var navigated = DesktopFixture.NextNavigationAsync(navigator, bound);
                    Press(window, name, key, RawInputModifiers.None);
                    reached.Add(await navigated);
                }
            }

            window.Close();
            return reached;
        });

        Assert.Equal(["/about", "/about", "/items/7", "/items/7"], paths);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "DESKTOP-173")]
    public async Task AClickOnALinkButtonNavigatesOnceAsync()
    {
        var bound = TestContext.Current.CancellationToken;
        var (reached, back) = await fixture.OnUiAsync(async () =>
        {
            var (window, navigator) = DesktopFixture.Open(pages: Pages);
            await navigator.NavigateAsync("/keys");
            var reached = new List<string>();
            navigator.Navigated += (_, path) => reached.Add(path);
            var navigated = DesktopFixture.NextNavigationAsync(navigator, bound);
            DesktopFixture.Click(window, "Item button");
            await navigated;
            DesktopFixture.Settle(window);
            var seen = reached.ToList();
            await navigator.BackAsync(bound);
            var back = navigator.Current;
            window.Close();
            return (seen, back);
        });

        Assert.Equal(["/items/7"], reached);
        Assert.Equal("/keys", back);
    }

    [Fact(Timeout = 60_000)]
    [Trait("AC", "DESKTOP-174")]
    public async Task AFocusableElementWithAnAddressFollowsItOnEnterAndNotOnSpaceAsync()
    {
        var bound = TestContext.Current.CancellationToken;
        var (afterSpace, afterControl, reached, back) = await fixture.OnUiAsync(async () =>
        {
            var (window, navigator) = DesktopFixture.Open(pages: Pages);
            await navigator.NavigateAsync("/keys");
            var reached = new List<string>();
            navigator.Navigated += (_, path) => reached.Add(path);
            Press(window, "Card", Key.Space, RawInputModifiers.None);
            DesktopFixture.Settle(window);
            var afterSpace = navigator.Current;
            Press(window, "Card", Key.Enter, RawInputModifiers.Control);
            DesktopFixture.Settle(window);
            var afterControl = navigator.Current;
            var navigated = DesktopFixture.NextNavigationAsync(navigator, bound);
            Press(window, "Card", Key.Enter, RawInputModifiers.None);
            await navigated;
            DesktopFixture.Settle(window);
            var seen = reached.ToList();
            await navigator.BackAsync(bound);
            var back = navigator.Current;
            window.Close();
            return (afterSpace, afterControl, seen, back);
        });

        Assert.Equal(("/keys", "/keys"), (afterSpace, afterControl));
        Assert.Equal(["/about"], reached);
        Assert.Equal("/keys", back);
    }

    private static void Press(Window window, string name, Key key, RawInputModifiers modifiers)
    {
        DesktopFixture.Settle(window);
        var target = window.GetVisualDescendants().OfType<Control>().First(control => control.Name == name);
        Assert.True(target.Focus(NavigationMethod.Tab));
        var physical = key == Key.Enter ? PhysicalKey.Enter : PhysicalKey.Space;
        var symbol = key == Key.Enter ? "\r" : " ";
        window.KeyPress(key, modifiers, physical, symbol);
        window.KeyRelease(key, modifiers, physical, symbol);
    }
}
