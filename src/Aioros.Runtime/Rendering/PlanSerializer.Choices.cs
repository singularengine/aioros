using System.Collections.Immutable;
using System.Text;
using System.Text.Json;

namespace Aioros.Runtime.Rendering;

public static partial class PlanSerializer
{
    private static string? Choice(Utf8JsonWriter writer, ChoiceNode choice)
    {
        if (choice.Selection is null || (choice.Items is not null && choice.ItemsSource is null) || (choice.IsDisabled is not null && choice.Disabled is null) || (choice.Groups is not null && choice.GroupsSource is null))
        {
            return "a choice slot without a description";
        }

        writer.WriteString("t", "choice");
        Identity(writer, choice.ItemKey, choice.Listed);
        Flag(writer, "w", choice.Windowed);
        Flag(writer, "gw", choice.Grows);
        Spec(writer, "s", choice.ItemsSource);
        Spec(writer, "p", choice.Selection);
        Spec(writer, "dp", choice.Disabled);
        Spec(writer, "fd", choice.Field);
        if (choice.Fixed is { } fixedId)
        {
            writer.WriteNumber("x", fixedId);
        }

        writer.WritePropertyName("m");
        Markup(writer, choice.Markup);
        Markups(writer, "pm", choice.Positions);
        Markups(writer, "im", choice.Each);
        if (choice.AfterItems is { } after)
        {
            writer.WriteString("ai", after);
        }

        Spec(writer, "gs", choice.GroupsSource);
        if (choice.GroupHeader is { } header)
        {
            writer.WriteString("gh", header);
        }

        writer.WriteStartArray("bs");
        foreach (var body in choice.Bodies)
        {
            if (WriteNodes(writer, body) is { } failure)
            {
                return failure;
            }
        }

        writer.WriteEndArray();
        return null;
    }

    private static void Markups(Utf8JsonWriter writer, string name, ImmutableArray<ChoiceMarkup> markups)
    {
        if (markups.IsDefaultOrEmpty)
        {
            return;
        }

        writer.WriteStartArray(name);
        foreach (var markup in markups)
        {
            Markup(writer, markup);
        }

        writer.WriteEndArray();
    }

    private static void Markup(Utf8JsonWriter writer, ChoiceMarkup markup)
    {
        writer.WriteStartObject();
        writer.WriteString("o", markup.Open);
        writer.WriteString("so", markup.SelectedOpen);
        writer.WriteString("i", markup.Input);
        writer.WriteString("c", markup.Close);
        Flag(writer, "os", markup.InputOnSelected);

        writer.WriteEndObject();
    }

    private static string? TreeSelected(Utf8JsonWriter writer, TreeSelectedNode selected)
    {
        writer.WriteString("t", "tree-sel");
        writer.WriteString("x", selected.Text);
        writer.WriteString("o", selected.Otherwise);
        return null;
    }

    private static string? TreeIndex(Utf8JsonWriter writer)
    {
        writer.WriteString("t", "tree-index");
        return null;
    }
}
