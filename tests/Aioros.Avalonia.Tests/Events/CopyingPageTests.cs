using System.Text.RegularExpressions;
using Aioros.Avalonia.Tests.Controls;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;

namespace Aioros.Avalonia.Tests.Events;

public sealed class CopyingPageTests(EngineFixture fixture)
{
    [Fact]
    [Trait("AC", "ENGINE-782")]
    public async Task TextThePagesCodePutsOnTheClipboardIsTheAnswersToCopyAsync()
    {
        var page = PageServer.Page("/copying", "Copying", _ => new Handling());
        var html = EngineFixture.Body(await fixture.RenderAsync(page, "light", new Handling()), new Handling());
        string Pressed(string header) => Regex.Match(html, "name=\"_btn\" value=\"([^\"]+)\" role=\"menuitem\"[^>]*><span class=\"mh olt\">" + header + "</span>").Groups[1].Value;
        var (copying, noting) = (new Handling(), new Handling());

        var copied = await fixture.PostInOrderAsync(page, copying, ("_btn", Pressed("Copy")));
        var noted = await fixture.PostInOrderAsync(page, noting, ("_btn", Pressed("Note")));

        Assert.Equal(["copied"], copying.Log);
        Assert.Equal("relay-7@mail.test", copied.Copied);
        Assert.Equal(["noted"], noting.Log);
        Assert.Null(noted.Copied);
    }
}
