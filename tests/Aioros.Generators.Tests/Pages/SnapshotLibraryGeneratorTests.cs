using System.Collections;
using System.Globalization;
using System.ComponentModel.DataAnnotations;
using static Aioros.Generators.Tests.Pages.Snapshots;

namespace Aioros.Generators.Tests.Pages;

public sealed class SnapshotLibraryGeneratorTests
{
    private const string Toolkit = """
        namespace CommunityToolkit.Mvvm.ComponentModel
        {
            using System.Collections.Generic;
            using System.ComponentModel.DataAnnotations;
            using System.Linq;

            public abstract class ObservableObject : System.ComponentModel.INotifyPropertyChanged
            {
                public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
                protected void OnPropertyChanged(string? name = null) => PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(name));
            }

            public abstract class ObservableValidator : ObservableObject, System.ComponentModel.INotifyDataErrorInfo
            {
                private readonly ValidationContext validationContext;
                private readonly Dictionary<string, List<ValidationResult>> errors = new();
                private int totalErrors;
                protected ObservableValidator() => validationContext = new ValidationContext(this);
                public event System.EventHandler<System.ComponentModel.DataErrorsChangedEventArgs>? ErrorsChanged;
                public bool HasErrors => totalErrors > 0;
                public bool Validates(object instance) => ReferenceEquals(validationContext.ObjectInstance, instance);
                public System.Collections.IEnumerable GetErrors(string? propertyName) => propertyName is not null && errors.TryGetValue(propertyName, out var found) ? found : Enumerable.Empty<ValidationResult>();
                protected void ValidateProperty(object? value, string propertyName)
                {
                    if (!errors.TryGetValue(propertyName, out var list)) { list = []; errors[propertyName] = list; }
                    totalErrors -= list.Count;
                    list.Clear();
                    if (value is string { Length: 0 }) list.Add(new ValidationResult("The " + propertyName + " field is required.", [propertyName]));
                    totalErrors += list.Count;
                    ErrorsChanged?.Invoke(this, new System.ComponentModel.DataErrorsChangedEventArgs(propertyName));
                    OnPropertyChanged(nameof(HasErrors));
                }
            }

            public abstract class ObservableRecipient : ObservableObject
            {
                private bool isActive;
                public bool IsActive
                {
                    get => isActive;
                    set { if (isActive != value) { isActive = value; if (value) OnActivated(); else OnDeactivated(); OnPropertyChanged(); } }
                }
                protected virtual void OnActivated() { }
                protected virtual void OnDeactivated() { }
            }
        }
        """;

    [Fact]
    [Trait("AC", "GENERATOR-726")]
    public void DonorALibraryBaseClassesStateIsTheModels()
    {
        var result = new GeneratorHarness()
            .Library("CommunityToolkit.Mvvm", Toolkit, Libraries.Framework)
            .Source("""
                namespace App.Models;
                using CommunityToolkit.Mvvm.ComponentModel;
                public sealed class DonorModel : ObservableValidator
                {
                    private string _name = "Ada";
                    public string Name { get => _name; set { _name = value; ValidateProperty(value, nameof(Name)); OnPropertyChanged(); } }
                }
                public sealed class InboxModel : ObservableRecipient
                {
                    public static int Wakes { get; private set; }
                    protected override void OnActivated() => Wakes++;
                }
                """)
            .Xaml("Pages/Page.axaml", "<TextBlock />", "DonorModel")
            .Xaml("Pages/inbox/Page.axaml", "<TextBlock />", "InboxModel")
            .Run();
        var pages = result.Pages(out var assembly);
        var (donor, inbox) = (pages.Single(static page => page.Route == "/"), pages.Single(static page => page.Route == "/inbox"));
        var (built, fresh) = ((dynamic)Activator.CreateInstance(assembly.GetType("App.Models.DonorModel")!)!, (dynamic)Activator.CreateInstance(assembly.GetType("App.Models.DonorModel")!)!);
        Carry(donor, (object)built, () => built.Name = string.Empty, (object)fresh);
        var (listening, woken) = ((dynamic)Activator.CreateInstance(assembly.GetType("App.Models.InboxModel")!)!, (dynamic)Activator.CreateInstance(assembly.GetType("App.Models.InboxModel")!)!);
        Carry(inbox, (object)listening, () => listening.IsActive = true, (object)woken);
        var errors = ((IEnumerable)fresh.GetErrors("Name")).Cast<ValidationResult>().ToList();

        Assert.Empty(result.Diagnostics);
        Assert.True((bool)fresh.HasErrors);
        Assert.Equal("The Name field is required.", Assert.Single(errors).ErrorMessage);
        Assert.Equal(["Name"], errors[0].MemberNames);
        Assert.True((bool)fresh.Validates((object)fresh));
        Assert.True((bool)woken.IsActive);
        Assert.Equal(2, (int)assembly.GetType("App.Models.InboxModel")!.GetProperty("Wakes")!.GetValue(null)!);
    }
    [Fact]
    [Trait("AC", "GENERATOR-727")]
    public void WicketDelegatesAModelStoresAreAIOROS106AtTheirDeclaration()
    {
        const string Models = """
            namespace App.Models;
            using System;
            using System.Collections.Generic;
            public sealed class WicketModel
            {
                private readonly Stack<Action> _undo = new();
                private readonly Dictionary<string, Func<int>> _rules = [];
                private readonly Action _ready;
                private readonly List<Action> _later = [];
                public WicketModel() => _ready = () => { };
                public int[] Cells { get; } = new int[9];
                public Func<string>? Pick { get; set; }
                public void Mark(int cell) { var old = Cells[cell]; Cells[cell] = 1; _undo.Push(() => Cells[cell] = old); }
                public void Undo() { if (_undo.Count > 0) _undo.Pop()(); }
                public void Rule(string name) { _rules[name] = () => Cells.Length; _later.Add(_ready); }
            }
            """;
        var result = new GeneratorHarness()
            .Source(Models, "Models/Models.cs")
            .Xaml("Pages/Page.axaml", "<TextBlock />", "WicketModel", " a:Web.Forget=\"_later\"")
            .Run();
        var warnings = result.Diagnostics.Where(static diagnostic => diagnostic.Id == "AIOROS106")
            .Select(static diagnostic => (Message: diagnostic.GetMessage(CultureInfo.InvariantCulture), Line: diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1, diagnostic.Location.GetLineSpan().Path)).OrderBy(static warning => warning.Line).ToList();

        Assert.Equal([6, 7], warnings.Select(static warning => warning.Line));
        Assert.All(warnings, static warning => Assert.EndsWith("Models/Models.cs", warning.Path, StringComparison.Ordinal));
        Assert.Contains("'WicketModel._undo' (System.Collections.Generic.Stack<System.Action>)", warnings[0].Message, StringComparison.Ordinal);
        Assert.Contains("'WicketModel._rules' (System.Collections.Generic.Dictionary<string, System.Func<int>>)", warnings[1].Message, StringComparison.Ordinal);
        Assert.All(warnings, static warning => Assert.Contains("not kept across web posts", warning.Message, StringComparison.Ordinal));
        Assert.All(warnings, static warning => Assert.Contains("a stack of records", warning.Message, StringComparison.Ordinal));
        Assert.Contains("a:Web.Forget=\"_undo\"", warnings[0].Message, StringComparison.Ordinal);
        Assert.Equal(2, result.Diagnostics.Length);
    }
}
