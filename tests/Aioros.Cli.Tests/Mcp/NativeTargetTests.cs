using System.Collections.Concurrent;
using System.Text.Json;
using Aioros.Mcp.Editing;
using Aioros.Mcp.Preview;
using ModelContextProtocol.Protocol;

namespace Aioros.Cli.Tests.Mcp;

public sealed class NativeTargetTests
{
    private const string Home = "Pages/Page.axaml";

    private static readonly byte[] NativePng = [0x89, 0x50, 0x4E, 0x47, 9, 9, 9];

    [Fact]
    [Trait("AC", "MCP-30")]
    public async Task APushAnswersTheNativeTargetsFrameAsync()
    {
        await using var app = await DesignedApp.StartAsync();
        var native = new FakeNative();
        await using (var mcp = await McpHarness.ServeAsync(app.Tools(native: native)))
        {
            var (shown, answer) = await mcp.CallAsync("xaml_push", new() { ["source"] = Home, ["xaml"] = DesignedApp.Page("pushed") });
            native.Error = new DraftError("Unexpected end of file.", 2, 7);
            var (_, failed) = await mcp.CallAsync("xaml_push", new() { ["source"] = Home, ["xaml"] = DesignedApp.Page("broken"), ["frames"] = "none" });

            var target = answer.GetProperty("targets").GetProperty("native");
            Assert.True(target.GetProperty("shown").GetBoolean());
            Assert.True(target.GetProperty("tookMs").GetDouble() >= 0);
            var image = Assert.IsType<ImageContentBlock>(shown.Content[target.GetProperty("imageIndex").GetInt32()]);
            Assert.Equal(NativePng, image.DecodedData.ToArray());
            var error = failed.GetProperty("targets").GetProperty("native").GetProperty("error");
            Assert.Equal(("Unexpected end of file.", 2, 7), (error.GetProperty("message").GetString(), error.GetProperty("line").GetInt32(), error.GetProperty("column").GetInt32()));
            Assert.False(failed.GetProperty("targets").GetProperty("native").TryGetProperty("imageIndex", out _));
        }

        Assert.Equal([(Home, DesignedApp.Page("pushed"), "/", true), (Home, DesignedApp.Page("broken"), "/", false)], native.Shown);
        await using var without = await McpHarness.ServeAsync(app.Tools());
        var (_, alone) = await without.CallAsync("xaml_push", new() { ["source"] = Home, ["xaml"] = DesignedApp.Page("alone"), ["frames"] = "none" });
        Assert.False(alone.GetProperty("targets").TryGetProperty("native", out _));
    }

    private sealed class FakeNative : INativePreview
    {
        public ConcurrentQueue<(string Source, string Xaml, string Path, bool Frame)> Shown { get; } = new();

        public DraftError? Error { get; set; }

        public bool Running => true;

        public ValueTask<NativeShown> ShowAsync(string source, string xaml, string path, bool frame, CancellationToken cancellationToken)
        {
            Shown.Enqueue((source, xaml, path, frame));
            return ValueTask.FromResult(new NativeShown(Error, frame && Error is null ? NativePng : null));
        }
    }
}
