namespace Aioros.Generators.Tests.Pages;

public sealed class BuiltListGeneratorTests
{
    [Fact]
    [Trait("AC", "GENERATOR-683")]
    public void AMemberWhoseHooksBuildAListOfViewModelsItCannotCreateIsAlwaysReplayed()
    {
        var result = new GeneratorHarness()
            .Source("""
                namespace CommunityToolkit.Mvvm.ComponentModel
                {
                    [System.AttributeUsage(System.AttributeTargets.Field | System.AttributeTargets.Property)]
                    public sealed class ObservablePropertyAttribute : System.Attribute { }
                }
                """)
            .Source("""
                namespace App.Models;
                using System.Collections.Generic;
                using System.Collections.ObjectModel;
                using CommunityToolkit.Mvvm.ComponentModel;
                public sealed partial class OptionToggle(string name)
                {
                    public string Id => Name;
                    public string Name { get; } = name;
                    [ObservableProperty] public partial bool IsOn { get; set; }
                }
                public sealed partial class Pick
                {
                    [ObservableProperty] public partial bool IsOn { get; set; }
                }
                public sealed partial class RegisterModel
                {
                    [ObservableProperty] public partial string CustomizingId { get; set; } = "";
                    [ObservableProperty] public partial int Size { get; set; }
                    public ObservableCollection<OptionToggle> Options { get; } = [];
                    public List<Pick> Picks { get; } = [];
                    partial void OnCustomizingIdChanged(string value)
                    {
                        Options.Clear();
                        Options.Add(new OptionToggle(value));
                    }
                    partial void OnSizeChanged(int value)
                    {
                        Picks.Clear();
                        Picks.Add(new Pick());
                    }
                }
                """)
            .Generated("""
                namespace App.Models;
                public sealed partial class OptionToggle
                {
                    public partial bool IsOn { get => field; set => field = value; }
                }
                public sealed partial class Pick
                {
                    public partial bool IsOn { get => field; set => field = value; }
                }
                public sealed partial class RegisterModel
                {
                    public partial string CustomizingId { get => field; set { if (field != value) { field = value; OnCustomizingIdChanged(value); } } }
                    public partial int Size { get => field; set { if (field != value) { field = value; OnSizeChanged(value); } } }
                    partial void OnCustomizingIdChanged(string value);
                    partial void OnSizeChanged(int value);
                }
                """)
            .Xaml("Pages/Page.axaml", "<StackPanel />", "RegisterModel")
            .Run();
        var members = result.Pages(out _).Single().Kept.ToDictionary(static member => member.Path);

        Assert.Empty(result.Diagnostics);
        Assert.Equal((true, true, "Options"), (members["CustomizingId"].Replay is not null, members["CustomizingId"].Replays, string.Join(",", members["CustomizingId"].Builds)));
        Assert.Equal((true, false, "Picks"), (members["Size"].Replay is not null, members["Size"].Replays, string.Join(",", members["Size"].Builds)));
    }
}
