using AiorosStarter.Models;
using Microsoft.AspNetCore.Authorization;

namespace AiorosStarter.Server;

[AllowAnonymous]
public sealed class ClickFunctions(ClickCounter counter) : IClickFunctions
{
    public Task<int> CountAsync() => Task.FromResult(counter.Increment());
}
