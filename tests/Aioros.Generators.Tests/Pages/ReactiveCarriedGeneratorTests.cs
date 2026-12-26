using System.ComponentModel;

namespace Aioros.Generators.Tests.Pages;

public sealed class ReactiveCarriedGeneratorTests
{
    private const string Reactive = """
        namespace ReactiveUI
        {
            public static class WhenAnyMixin
            {
                public static System.IObservable<TRet> WhenAnyValue<TSender, TRet>(this TSender sender, System.Func<TSender, TRet> property) => null!;
            }
        }
        namespace App.Tools
        {
            public static class Watch
            {
                public static System.IObservable<TRet> WhenAnyValue<TSender, TRet>(this TSender sender, System.Func<TSender, TRet> property) => null!;
            }
        }
        """;

    [Fact]
    [Trait("AC", "GENERATOR-655")]
    public void AMemberAReactiveUIPipelineOfItsModelObservesIsReplayedThroughItsSetter()
    {
        var result = new GeneratorHarness()
            .Source(Reactive)
            .Source("""
                namespace App.Models;
                using System.ComponentModel;
                using ReactiveUI;
                public sealed class SearchModel : INotifyPropertyChanged
                {
                    private readonly System.IObservable<string> _query;
                    private readonly System.IObservable<int> _band;
                    private readonly System.IObservable<string> _hint;
                    private string _text = "";
                    public SearchModel()
                    {
                        _query = this.WhenAnyValue(x => x.Query);
                        _band = this.WhenAnyValue(x => x.Band.Length);
                        _hint = App.Tools.Watch.WhenAnyValue(this, x => x.Hint);
                    }
                    public event PropertyChangedEventHandler? PropertyChanged;
                    public string Query
                    {
                        get => _text;
                        set { _text = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Query))); }
                    }
                    public string Band { get; set; } = "";
                    public string Hint { get; set; } = "";
                    public int Plain { get; set; }
                }
                """)
            .Xaml("Pages/Page.axaml", "<StackPanel />", "SearchModel")
            .Run();
        var page = result.Pages(out var assembly).Single();
        var model = assembly.GetType("App.Models.SearchModel")!;
        var members = page.Kept.ToDictionary(static member => member.Path);
        var replayed = (INotifyPropertyChanged)Activator.CreateInstance(model)!;
        var written = (INotifyPropertyChanged)Activator.CreateInstance(model)!;
        var raised = new List<string>();
        replayed.PropertyChanged += (_, e) => raised.Add("replayed " + e.PropertyName);
        written.PropertyChanged += (_, e) => raised.Add("written " + e.PropertyName);

        Assert.Empty(result.Diagnostics);
        Assert.Equal((true, true), (members["Query"].Replay is not null, members["Query"].Replays));
        Assert.Equal((true, true), (members["Band"].Replay is not null, members["Band"].Replays));
        Assert.Null(members["Hint"].Replay);
        Assert.Null(members["Plain"].Replay);
        Assert.True(members["Query"].Replay!(replayed, members["Query"].Read(written)));
        Assert.True(members["Query"].Write(written, members["Query"].Read(replayed)));
        Assert.Equal(["replayed Query"], raised);
    }
}
