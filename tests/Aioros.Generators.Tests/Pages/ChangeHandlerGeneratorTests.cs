namespace Aioros.Generators.Tests.Pages;

public sealed class ChangeHandlerGeneratorTests
{
    private static readonly string[] Handled = ["Lambda", "Group", "Local", "Field", "Count", "Tally"];

    private static readonly string[] Validated = ["Annotated", "Calm", "Custom", "Loud", "Painted", "Missing", "Whole"];

    private const string Handlers = """
        using System.ComponentModel;
        using CommunityToolkit.Mvvm.ComponentModel;
        using CommunityToolkit.Mvvm.Input;

        namespace App.Models
        {
            public sealed partial class LambdaModel : ObservableObject
            {
                public LambdaModel() => PropertyChanged += (_, _) => Avalonia.Threading.Dispatcher.UIThread.Post(() => { });

                [ObservableProperty]
                public partial int Page { get; set; }

                [RelayCommand]
                private void Next() => Page++;
            }

            public sealed partial class GroupModel : ObservableObject
            {
                public GroupModel() => PropertyChanged += Paint;

                [ObservableProperty]
                public partial int Page { get; set; }

                [RelayCommand]
                private void Next() => Page++;

                private void Paint(object? sender, PropertyChangedEventArgs e) => _ = new Avalonia.Controls.Window();
            }

            public sealed partial class LocalModel : ObservableObject
            {
                public LocalModel()
                {
                    PropertyChanged += Post;

                    static void Post(object? sender, PropertyChangedEventArgs e) => Avalonia.Threading.Dispatcher.UIThread.Post(() => { });
                }

                [ObservableProperty]
                public partial int Page { get; set; }

                [RelayCommand]
                private void Next() => Page++;
            }

            public sealed partial class FieldModel : ObservableObject
            {
                private readonly PropertyChangedEventHandler _handler = (_, _) => { };

                public FieldModel() => PropertyChanged += _handler;

                [ObservableProperty]
                public partial int Page { get; set; }

                [RelayCommand]
                private void Next() => Page++;
            }

            public sealed partial class PickModel : ObservableObject
            {
                [ObservableProperty]
                public partial bool IsPicked { get; set; }
            }

            public sealed partial class CountModel : ObservableObject
            {
                public CountModel() => Pick.PropertyChanged += Recount;

                public PickModel Pick { get; } = new();

                public string Picked => Pick.IsPicked ? "1 picked" : "none";

                [ObservableProperty]
                public partial int Page { get; set; }

                [RelayCommand]
                private void Next() => Pick.IsPicked = !Pick.IsPicked;

                private void Recount(object? sender, PropertyChangedEventArgs e) => OnPropertyChanged(nameof(Picked));
            }

            public sealed partial class TallyModel : ObservableObject
            {
                public TallyModel()
                {
                    PropertyChanged += Recount;

                    void Recount(object? sender, PropertyChangedEventArgs e)
                    {
                        if (e.PropertyName == nameof(Page))
                        {
                            OnPropertyChanged(nameof(Tally));
                        }
                    }
                }

                public int Tally => Page * 2;

                [ObservableProperty]
                public partial int Page { get; set; }

                [RelayCommand]
                private void Next() => Page++;
            }
        }
        """;

    private const string Validations = """
        using System.ComponentModel.DataAnnotations;
        using CommunityToolkit.Mvvm.ComponentModel;
        using CommunityToolkit.Mvvm.Input;

        namespace App.Models
        {
            public sealed class CalmAttribute : ValidationAttribute
            {
                public override bool IsValid(object? value) => value is not -1;
            }

            public sealed class LoudAttribute : ValidationAttribute
            {
                public override bool IsValid(object? value)
                {
                    Avalonia.Threading.Dispatcher.UIThread.Post(() => { });
                    return true;
                }
            }

            public static class Checks
            {
                public static ValidationResult? Even(int value) => value % 2 == 0 ? ValidationResult.Success : new ValidationResult("Odd.");

                public static ValidationResult? Painted(int value) => new Avalonia.Controls.Window() is null ? null : ValidationResult.Success;
            }

            public sealed partial class AnnotatedModel : ObservableValidator
            {
                [ObservableProperty]
                [NotifyDataErrorInfo]
                [Required]
                [Range(0, 100)]
                public partial int Page { get; set; }

                [RelayCommand]
                private void Next() => Page++;
            }

            public sealed partial class CalmModel : ObservableValidator
            {
                [ObservableProperty]
                [NotifyDataErrorInfo]
                [Calm(ErrorMessage = "Not -1.")]
                public partial int Page { get; set; }

                [RelayCommand]
                private void Next() => Page++;
            }

            public sealed partial class CustomModel : ObservableValidator
            {
                [ObservableProperty]
                [NotifyDataErrorInfo]
                [CustomValidation(typeof(Checks), nameof(Checks.Even))]
                public partial int Page { get; set; }

                [RelayCommand]
                private void Next() => Page++;
            }

            public sealed partial class LoudModel : ObservableValidator
            {
                [ObservableProperty]
                [NotifyDataErrorInfo]
                [Loud]
                public partial int Page { get; set; }

                [RelayCommand]
                private void Next() => Page++;
            }

            public sealed partial class PaintedModel : ObservableValidator
            {
                [ObservableProperty]
                [NotifyDataErrorInfo]
                [CustomValidation(typeof(Checks), nameof(Checks.Painted))]
                public partial int Page { get; set; }

                [RelayCommand]
                private void Next() => Page++;
            }

            public sealed partial class MissingModel : ObservableValidator
            {
                [ObservableProperty]
                [NotifyDataErrorInfo]
                [CustomValidation(typeof(Checks), "Missing")]
                public partial int Page { get; set; }

                [RelayCommand]
                private void Next() => Page++;
            }

            [NotifyDataErrorInfo]
            public sealed partial class WholeModel : ObservableValidator
            {
                [ObservableProperty]
                [Loud]
                public partial int Page { get; set; }

                [RelayCommand]
                private void Next() => Page++;
            }

            public sealed partial class CheckedModel : ObservableValidator
            {
                [Loud]
                public int Score { get; set; }

                [RelayCommand]
                private void Next() => ValidateAllProperties();
            }
        }
        """;

    [Fact]
    [Trait("AC", "GENERATOR-428")]
    public void AModelsOwnChangeHandlersArePartOfItsCommands()
    {
        var pages = Run(Handlers, Handled, "PickModel", "IsPicked").Pages(out _);

        Assert.Equal(["/count", "/tally"], pages.Where(page => page.AnywhereCommands.SequenceEqual(["NextCommand"])).Select(page => page.Route).Order(StringComparer.Ordinal));
        Assert.All(pages.Where(page => page.Route is not ("/count" or "/tally")), page => Assert.Empty(page.AnywhereCommands));
    }

    [Fact]
    [Trait("AC", "GENERATOR-429")]
    public void AValidatedChangeRunsItsValidationAttributes()
    {
        var pages = Run(Validations, [.. Validated, "Checked"]).Pages(out _);

        Assert.Equal(["/annotated", "/calm", "/custom"], pages.Where(page => page.AnywhereCommands.SequenceEqual(["NextCommand"])).Select(page => page.Route).Order(StringComparer.Ordinal));
        Assert.All(pages.Where(page => page.Route is not ("/annotated" or "/calm" or "/custom")), page => Assert.Empty(page.AnywhereCommands));
    }

    private static GeneratorResult Run(string models, string[] pages, params string[] picked)
    {
        var generated = string.Concat(pages.Where(model => model != "Checked").Select(model => Partial(model + "Model", "int", "Page"))) + (picked is [var type, var name] ? Partial(type, "bool", name) : string.Empty);
        var harness = ToolkitStubs.Project([models, generated]).ReferencedSource("Models.cs", models);
        foreach (var model in pages)
        {
            harness = harness.Xaml($"Pages/{model.ToLowerInvariant()}/Page.axaml", """<Button Command="{Binding NextCommand}" />""", model + "Model");
        }

        return harness.Run();
    }

    private static string Partial(string model, string type, string name) => $$"""
        namespace App.Models
        {
            public sealed partial class {{model}}
            {
                private {{type}} _{{name.ToLowerInvariant()}};
                public partial {{type}} {{name}} { get => _{{name.ToLowerInvariant()}}; set => SetProperty(ref _{{name.ToLowerInvariant()}}, value); }
            }
        }
        """;
}
