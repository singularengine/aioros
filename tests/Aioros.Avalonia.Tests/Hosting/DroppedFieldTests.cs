using Aioros.Avalonia.Html;
using Avalonia.Controls;
using CommunityToolkit.Mvvm.Input;

namespace Aioros.Avalonia.Tests.Hosting;

public sealed class DroppedFieldTests(EngineFixture fixture)
{
    [Fact(Timeout = 60_000)]
    [Trait("AC", "ENGINE-801")]
    public async Task AButtonWrittenAfterFieldsAWriteDropsRunsItsOwnCommandAsync()
    {
        var (home, save) = (new RelayCommand(static () => { }), new RelayCommand(static () => { }));

        var (clicked, saved) = await fixture.Host.InvokeAsync(() =>
        {
            var fields = new FormFields();
            var mark = fields.Mark();
            fields.Add(new Button { Command = home }, button: true, structural: false);
            fields.Rewind(mark);
            fields.Add(new Button(), button: true, structural: false);
            fields.Add(new Button { Command = save }, button: true, structural: false);
            return (fields.Command(0), fields.Command(1));
        }, TestContext.Current.CancellationToken);

        Assert.Null(clicked);
        Assert.Same(save, saved);
    }
}
