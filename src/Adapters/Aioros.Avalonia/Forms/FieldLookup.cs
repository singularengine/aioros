using System.Collections.Immutable;
using System.Globalization;
using Aioros.Avalonia.Controls;
using Aioros.Avalonia.Html;
using Aioros.Avalonia.Html.Variants;
using Aioros.Avalonia.Html.Writers;
using Aioros.Runtime.Rendering;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using Calendar = Avalonia.Controls.Calendar;

namespace Aioros.Avalonia.Forms;

/// <summary>
/// The fields a post names, found by their structural ids (<see cref="FieldIdentity"/>) on the realized page instead of
/// writing the page, as a router resolves only the path it is asked for. A post the walk cannot answer exactly is left to
/// the page's write: a name no shown control holds alone, a name of a list item, a view or a slot, a page whose lists or
/// grids hold items the tree does not show, or a field the post leaves out whose control a missing value would change (a
/// checked box). While <see cref="Verifying"/>, every answer is checked against the page's write.
/// </summary>
internal static class FieldLookup
{
    private static int _verifying;

    /// <summary>Whether each lookup is checked against the fields the page's write finds, failing the post on a difference.</summary>
    public static bool Verifying
    {
        get => Volatile.Read(ref _verifying) == 1;
        set => Volatile.Write(ref _verifying, value ? 1 : 0);
    }

    /// <summary>The fields the post names, or nothing when only the page's write can name them.</summary>
    public static FormFields? Of(Window window, PostedForm posted)
    {
        if (!posted.Files.IsEmpty)
        {
            return null;
        }

        ListedFields.Realize(window);
        if (PageTree.Of(window) is not { } tree)
        {
            return null;
        }

        if (Names(posted.Values) is not { } names)
        {
            return ListedFields.Of(tree, posted.Values);
        }

        var found = new FormFields();
        if (tree.InOrder(names.Fields) is not { } controls || !controls.TrueForAll(each => found.Add(each.Control) == each.Id) || (names.Button is { } pressed && !Pressed(tree, found, pressed)))
        {
            return null;
        }

        var named = names.Fields.ToHashSet();
        return tree.Controls.TrueForAll(control => control.TemplatedParent is not null || (tree.Id(control) is { } id && named.Contains(id)) || Keeps(control)) ? found : null;
    }

    /// <summary>Adds the button the post presses, when one shown control holds its id and it posts the parameter the post carries.</summary>
    internal static bool Pressed(PageTree tree, FormFields found, (string Token, int Id, string Value) pressed) =>
        tree.Button(pressed.Id) is { } button && found.Add(button, button: true) == pressed.Id
        && (Drag.IsTarget(button) || (button is ICommandSource source && PlanForms.ButtonValue(pressed.Token, source.CommandParameter) == pressed.Value));

    /// <summary>Checks a lookup against the fields the page's write found for the same post, failing on any difference.</summary>
    public static void Verify(FormFields found, FormFields written, PostedForm posted)
    {
        var problems = Named(found, written).Concat(Ordered(found, written)).Concat(LeftOut(written, posted.Values)).Concat(Shaped(found, written)).ToList();
        if (problems.Count > 0)
        {
            throw new InvalidOperationException("The field lookup differs from the page's write: " + string.Join("; ", problems));
        }
    }

    private static IEnumerable<string> Named(FormFields found, FormFields written)
    {
        for (var index = 0; index < found.Count; index++)
        {
            var token = found.Token(index);
            var button = found.IsButton(index);
            var match = Enumerable.Range(0, written.Count).FirstOrDefault(each => written.IsButton(each) == button && !written.IsInert(each) && written.Target(each) == ViewTarget.Page && written.Named(each, token), -1);
            if (match < 0 || !ReferenceEquals(written[match], found[index]))
            {
                yield return $"{token} names {Describe(found[index])}, the write {(match < 0 ? "nothing" : Describe(written[match]))}";
            }
            else if (written.Listed(match) != found.Listed(index))
            {
                yield return $"{token} ({Describe(found[index])}) is {(found.Listed(index) ? string.Empty : "not ")}in a list, in the write {(written.Listed(match) ? string.Empty : "not ")}";
            }
        }
    }

    /// <summary>The differences in the page's lists: their mark, and the fields the write numbers in them that the lookup does not hold.</summary>
    private static IEnumerable<string> Shaped(FormFields found, FormFields written)
    {
        if (found.ShapeOf(ViewTarget.Page) is not { } mark)
        {
            yield break;
        }

        if (mark != written.ShapeOf(ViewTarget.Page))
        {
            yield return $"the lists' mark is {mark}, the write's {written.ShapeOf(ViewTarget.Page) ?? "none"}";
        }

        foreach (var index in Enumerable.Range(0, written.Count).Where(index => written.Listed(index) && written.Target(index) == ViewTarget.Page && !found.Contains(written[index])))
        {
            yield return $"{written.Token(index)} ({Describe(written[index])}) is in the write's lists, not in the lookup's";
        }
    }

    private static IEnumerable<string> Ordered(FormFields found, FormFields written)
    {
        var places = Enumerable.Range(0, found.Count).Where(index => !found.IsButton(index))
            .Select(index => Enumerable.Range(0, written.Count).FirstOrDefault(each => ReferenceEquals(written[each], found[index]) && !written.IsButton(each), -1)).ToList();
        return places.SequenceEqual(places.Order()) ? [] : ["the fields are bound in another order than the write's"];
    }

    private static IEnumerable<string> LeftOut(FormFields written, ImmutableDictionary<string, string> form) =>
        Enumerable.Range(0, written.Count)
            .Where(index => !written.IsButton(index) && !written.IsInert(index) && written.Target(index) == ViewTarget.Page && !form.ContainsKey("f" + written.Token(index)) && !form.ContainsKey("f" + written.BareToken(index))
                && (written.Slot(index) is { Bind: not null } || !Keeps(written[index])))
            .Select(index => $"{written.Token(index)} ({Describe(written[index])}) is left out of the post and changes without its value");

    private static string Describe(Control control) => control.GetType().Name + (control.Name is { } name ? "#" + name : string.Empty);

    /// <summary>The structural ids a post names (its fields and its button), or nothing when it names anything else.</summary>
    private static (List<int> Fields, (string Token, int Id, string Value)? Button)? Names(ImmutableDictionary<string, string> form)
    {
        var fields = new List<int>();
        (string, int, string)? button = null;
        foreach (var (name, value) in form)
        {
            if (name.StartsWith('f') && Structural(name[1..]) is { } id)
            {
                fields.Add(id);
            }
            else if (name == PlanForms.ButtonField && value.IndexOf('|', StringComparison.Ordinal) is var bar and > 0 && Structural(value[..bar]) is { } pressed)
            {
                button = (value[..bar], pressed, value);
            }
            else if (!(name == PlanForms.ChangeField && Structural(value) is not null) && !PlanForms.IsState(name))
            {
                return null;
            }
        }

        return (fields, button);
    }

    internal static int? Structural(string token) =>
        int.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out var id) && id >= ListItemPosts.Structural ? id : null;

    /// <summary>Whether binding no value into the control (a field the post leaves out) leaves it as it is.</summary>
    internal static bool Keeps(Control control)
    {
        if (BrowserModals.Property(control) is { } open)
        {
            return !BrowserFlags.Posted(control, open) || control.GetValue(open) is false;
        }

        if (ChoiceLists.Property(control) is not null)
        {
            return false;
        }

        if (PagerWriters.IsStep(control))
        {
            return true;
        }

        return control switch
        {
            CommandBarToggleButton bar => bar.IsChecked == false,
            CheckBox check => !check.IsEffectivelyEnabled || check.IsChecked == false || (!check.IsThreeState && check.IsChecked is null),
            RadioButton => true,
            ToggleButton toggle => !toggle.IsEffectivelyEnabled || toggle.IsChecked == false,
            ToggleSplitButton split => !split.IsEffectivelyEnabled || !split.IsChecked,
            Expander expander => !expander.IsExpanded,
            TreeViewItem item => !item.IsExpanded,
            DataGrid or TreeView => true,
            SplitView split => !split.IsPaneOpen,
            Panel panel => BrowserFlags.Property(panel) is not { } flag || panel.GetValue(flag) is false,
            ListBox { SelectionMode: var mode } box when mode.HasFlag(SelectionMode.Multiple) => box.Selection.Count == 0,
            TextBox or AutoCompleteBox or NumericUpDown or ColorPicker or ComboBox or SelectingItemsControl or PipsPager or Slider
                or CalendarDatePicker or DatePicker or TimePicker or ButtonSpinner or TabbedPage or GridSplitter or Calendar => true,
            _ => !FieldBinders.All.Any(binder => binder.Handles(control)),
        };
    }
}
