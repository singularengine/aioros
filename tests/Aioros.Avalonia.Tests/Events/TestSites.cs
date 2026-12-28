using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using System.Xml;
using System.Xml.Linq;
using Aioros.Avalonia.Tests.Pages;
using Aioros.Runtime.Handlers;
using Avalonia.Controls;

namespace Aioros.Avalonia.Tests.Events;

/// <summary>The handler sites of the test pages, as the Aioros generator emits them for an app (GENERATOR-444): this project does not run it.</summary>
internal static class TestSites
{
    public static void Register() => HandlerSites.Register(
    [
        .. At<HandledPage>("Handled", "Hover", 'e', 'x', 't', 'd', 'k', 'c'),
        .. At<HandledPage>("Handled", "Section", 'v'),
        .. Classed<HandledPage>("Handled", "grip", 'g'),
        new(typeof(HandledPage), 'h'),
        new(typeof(HandledPage), 'r'),
        .. At<TappingPage>("Tapping", "Pad", 't'),
        .. At<ShiftedPage>("Shifted", "Tile", 't'),
        new(typeof(RevealPage), 'v') { Of = typeof(Border), Class = "reveal" },
        .. Classed<QueuePage>("Queue", "grip", 'g'),
        new(typeof(QueuePage), 'r'),
        .. At<BubblingPage>("Bubbling", "Outer", 't', 'k'),
        .. At<BubblingPage>("Bubbling", "Inner", 't'),
        .. At<BubblingPage>("Bubbling", "Tappable", 't'),
        .. At<ChatPage>("Chat", "Composer", 'F'),
        .. At<ChatPage>("Chat", "Scroller", 'E'),
        .. At<KeysPage>("Keys", "Pad", 'F'),
        .. At<MenuedPage>("Menued", "Clear", 'l'),
        .. At<MenuedPage>("Menued", "Glance", 'l'),
        .. At<MenuedPage>("Menued", "Archive", 'l'),
        .. At<ThemedPage>("Themed", "Light", 'C'),
        .. At<SwitchedPage>("Switched", "Dark", 'C'),
        .. At<LitPage>("Lit", "Lights", 'l'),
        .. At<LitPage>("Lit", "Dark", 'C'),
        .. At<LitPage>("Lit", "Idle", 'l'),
        .. At<ScopedPage>("Scoped", "Night", 'l'),
        .. At<ScopedPage>("Scoped", "Idle", 'l'),
        .. At<GriddedPage>("Gridded", "Editable", 'C'),
        .. At<GriddedPage>("Gridded", "Jump", 't'),
        new(typeof(IntoViewPage), 'B'),
        new(typeof(SnappedIntoViewPage), 'B'),
        new(typeof(OutlinePage), 'B'),
        .. At<ToggledPage>("Toggled", "Night", 'l'),
        .. At<ToggledPage>("Toggled", "Wrap", 'l'),
        .. At<ToggledPage>("Toggled", "Wide", 'l'),
        .. At<CopyingPage>("Copying", "Copy", 'l'),
        .. At<CopyingPage>("Copying", "Note", 'l'),
        .. At<GesturedPage>("Gestured", "Tile", 't', 'n'),
        .. At<GesturedPage>("Gestured", "Line", 's'),
        .. At<GesturedPage>("Gestured", "Bare", 's'),
        .. At<GesturedPage>("Gestured", "Refresher", 'f'),
        .. At<StrandPage>("Strand", "Gutter", 'V').Select(static site => site with { Leader = At<StrandPage>("Strand", "Bases", ' ').Single() }),
    ]);

    private static IEnumerable<HandlerSite> At<T>(string page, string name, params char[] kinds) =>
        Element<T>(page, element => element.Attributes().Any(attribute => attribute.Name.LocalName == "Name" && attribute.Value == name), kinds);

    private static IEnumerable<HandlerSite> Classed<T>(string page, string name, params char[] kinds) =>
        Element<T>(page, element => element.Attribute("Classes")?.Value == name, kinds);

    private static IEnumerable<HandlerSite> Element<T>(string page, Func<XElement, bool> found, char[] kinds)
    {
        var file = Path.Combine(Directory(), "Pages", page, "Page.axaml");
        var element = (IXmlLineInfo)XDocument.Load(file, LoadOptions.SetLineInfo).Descendants().First(found);
        return kinds.Select(kind => new HandlerSite(typeof(T), kind) { File = file, Line = element.LineNumber, Column = element.LinePosition });
    }

    private static string Directory([CallerFilePath] string path = "") => Path.GetDirectoryName(Path.GetDirectoryName(path))!;
}
