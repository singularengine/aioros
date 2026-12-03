using System.Collections.Immutable;
using System.Security.Claims;
using Aioros.Runtime.Functions;
using Aioros.Runtime.SignIn;
using Aioros.Targets.Ssr.Functions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Aioros.Targets.Ssr.Tests.Pages;

public interface IVault
{
    Task<string> AdminAsync();
}

public sealed class Vault : IVault
{
    public int Calls { get; private set; }

    public Task<string> AdminAsync()
    {
        Calls++;
        return Task.FromResult("ran");
    }
}

public sealed class GuardedVault(IVault vault) : IVault, IGuardedCalls
{
    private static readonly ImmutableArray<ServerFunctionAccess> AdminRules = [new ServerFunctionAccess("admins", null)];

    public IFunctionAccess? Access { get; set; }

    public async Task<string> AdminAsync()
    {
        if (Access is { } access)
        {
            await access.CheckAsync(AdminRules);
        }

        return await vault.AdminAsync();
    }
}

public sealed class FunctionAccessTests
{
    private static readonly ServerFunctionGroup Group = new(
        typeof(IVault),
        "vault",
        "v1",
        [new ServerFunctionRoute("admin", async (service, _, _) => await ((IVault)service).AdminAsync()) { Access = [new ServerFunctionAccess("admins", null)] }],
        _ => throw new InvalidOperationException("The vault has no client in these tests."))
    {
        InProcess = static vault => new GuardedVault((IVault)vault),
    };

    [Fact]
    [Trait("AC", "FUNCTIONS-27")]
    public async Task InProcessCallsCheckTheRequestsUserAsync()
    {
        var services = new ServiceCollection().AddLogging();
        services.AddAuthorizationCore(options => options.AddPolicy("admins", policy => policy.RequireRole("admin")));
        services.AddServerFunction<IVault, Vault>([Group], server: null);
        await using var provider = services.BuildServiceProvider();

        async Task<(Exception? Error, int Calls)> CallAsync(ClaimsPrincipal? user)
        {
            await using var scope = provider.CreateAsyncScope();
            var accessor = scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>();
            accessor.HttpContext = user is null ? null : new DefaultHttpContext { User = user, RequestServices = scope.ServiceProvider };
            var error = await Record.ExceptionAsync(() => scope.ServiceProvider.GetRequiredService<IVault>().AdminAsync());
            accessor.HttpContext = null;
            return (error, scope.ServiceProvider.GetRequiredService<Vault>().Calls);
        }

        var anonymous = await CallAsync(new ClaimsPrincipal(new ClaimsIdentity()));
        var member = await CallAsync(User("member"));
        var admin = await CallAsync(User("admin"));
        var outside = await CallAsync(null);

        Assert.Equal(("The server asks for a sign-in before this call.", 0), (Assert.IsType<SignInRequiredException>(anonymous.Error).Message, anonymous.Calls));
        Assert.Equal(("The server refused the call (403).", 0), (Assert.IsType<UnauthorizedAccessException>(member.Error).Message, member.Calls));
        Assert.Equal((null, 1), (admin.Error, admin.Calls));
        Assert.Equal((null, 1), (outside.Error, outside.Calls));
    }

    private static ClaimsPrincipal User(string role) =>
        new(new ClaimsIdentity([new Claim(ClaimTypes.Name, "ada"), new Claim(ClaimTypes.Role, role)], "test"));
}
