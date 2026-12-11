using System.Collections.Immutable;
using Microsoft.Extensions.DependencyInjection;

namespace Aioros.Runtime.Rendering;

/// <summary>
/// The services a post's models are loaded from: a scope of its own, opened for the post and disposed after its answer
/// unless the engine keeps the models alive past it (a prompt left open with its command waiting), which then owns the
/// scope until it lets the page go, as Blazor's circuit owns the scope it opened for its components. Handed from the
/// request to the engine and back through awaits only, so one of them owns it at a time.
/// </summary>
public sealed class PostScope : IAsyncDisposable
{
    private static readonly AsyncLocal<PostScope?> Ambient = new();
    private readonly AsyncServiceScope _scope;
    private ImmutableList<IAsyncDisposable> _adopted = [];
    private bool _kept;

    private PostScope(AsyncServiceScope scope, string? visitor)
    {
        _scope = scope;
        Visitor = visitor;
    }

    /// <summary>The scope of the post running in this flow, if it opened one.</summary>
    public static PostScope? Current => Ambient.Value;

    public IServiceProvider Services => _scope.ServiceProvider;

    /// <summary>
    /// Who sent the post (the signed-in user, or the browser a cookie names), compared ordinally: a page the engine keeps
    /// with a scope takes another post only from the same visitor (ENGINE-501); none when the post names no one.
    /// </summary>
    public string? Visitor { get; }

    /// <summary>Opens a scope for the post running in this flow, its <see cref="Current"/> until the flow returns.</summary>
    public static PostScope Open(IServiceScopeFactory factory) => Open(factory, null);

    /// <summary>Opens a scope for a post this visitor sent, its <see cref="Current"/> until the flow returns.</summary>
    public static PostScope Open(IServiceScopeFactory factory, string? visitor)
    {
        ArgumentNullException.ThrowIfNull(factory);
        var scope = new PostScope(factory.CreateAsyncScope(), visitor);
        Ambient.Value = scope;
        return scope;
    }

    /// <summary>Hands the scope to whoever keeps the post's models alive past its answer, who disposes it; null once handed.</summary>
    public IAsyncDisposable? Keep()
    {
        if (_kept)
        {
            return null;
        }

        _kept = true;
        return _scope;
    }

    /// <summary>Takes another scope whose models this post's answer is written from, disposed with this one.</summary>
    public void Adopt(IAsyncDisposable other) => _adopted = _adopted.Add(other);

    public async ValueTask DisposeAsync()
    {
        foreach (var adopted in _adopted)
        {
            await adopted.DisposeAsync();
        }

        if (!_kept)
        {
            await _scope.DisposeAsync();
        }
    }
}
