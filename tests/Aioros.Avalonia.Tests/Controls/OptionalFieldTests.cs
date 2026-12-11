using Aioros.Avalonia.Plans;
using Aioros.Avalonia.Tests.Hosting;
using Aioros.Avalonia.Tests.Models;
using Aioros.Runtime.Rendering;

namespace Aioros.Avalonia.Tests.Controls;

public sealed class OptionalFieldTests(EngineFixture fixture)
{
    private const string Body = """
        <StackPanel>
          <ButtonSpinner Content="Spin" />
          <a:FilePicker Content="Photo" />
          <ColorPicker Color="#e81123" IsEnabled="False" />
          <ListBox SelectionMode="Multiple">
            <ListBoxItem IsSelected="True">Read</ListBoxItem>
            <ListBoxItem>Write</ListBoxItem>
          </ListBox>
        </StackPanel>
        """;

    [Fact]
    [Trait("AC", "ENGINE-467")]
    public async Task FieldsAPostMayLeaveOutArePlannedOptionalAsync()
    {
        var page = await fixture.CompileAsync(Body, new Disclosure());
        var write = PlanSerializer.TryWrite(page.Plan.Body);
        var read = page.Plan with { Body = PlanSerializer.Read(write.Json ?? "[]", new AdapterSlotResolver()) };

        var planned = PlanForms.Fields(page.Plan, [new Disclosure()]).Fields.Select(static field => (field.Field is null, field.Optional)).ToList();
        var readBack = PlanForms.Fields(read, [new Disclosure()]).Fields.Select(static field => field.Optional).ToList();

        Assert.True(page.Reusable, page.Failure);
        Assert.Null(write.Failure);
        Assert.Equal([(true, true), (true, true), (true, true), (true, true), (false, false)], planned);
        Assert.Equal(planned.Select(static field => field.Optional), readBack);
    }
}
