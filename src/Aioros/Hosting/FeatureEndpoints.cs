using Microsoft.AspNetCore.Builder;

namespace Aioros.Hosting;

/// <summary>Endpoints a package the app added maps among the framework's own (<c>MapAioros</c>), such as the installed app's sign-in.</summary>
internal sealed record FeatureEndpoints(Action<WebApplication, Microsoft.AspNetCore.Routing.IEndpointRouteBuilder, AiorosApp> Map);
