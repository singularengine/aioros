using System.Collections.Immutable;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading.Channels;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Showcase.Games;

public sealed record TrafficEvent(string Kind, double Milliseconds, long Bytes, bool Failed, string? Player = null, int GameId = 0);

public sealed record FeedItem(string Text, string Detail, bool Buy);

public sealed record TopSeller(string Title, int Sales, string Art);

public sealed record TrafficPoint(DateTime At, double Value);

public sealed record TrafficSnapshot(
    int Players,
    double PagesPerSecond,
    double PostsPerSecond,
    double P50,
    double P99,
    double MegabytesPerSecond,
    long Total,
    long Errors,
    int Threads,
    ImmutableArray<TrafficPoint> Throughput,
    ImmutableArray<TrafficPoint> Latency,
    ImmutableArray<FeedItem> Feed,
    ImmutableArray<TopSeller> Top)
{
    public static TrafficSnapshot Idle { get; } = new(0, 0, 0, 0, 0, 0, 0, 0, 0, [], [], [], []);
}
