using Aspire.Hosting.Dotnet;

var builder = DistributedApplication.CreateBuilder(args);

var postgres = builder.AddPostgres("postgres").WithDataVolume();
var games = postgres.AddDatabase("games");
var signIn = postgres.AddDatabase("signin");

var web = builder.AddDotnetProject("web", "../Showcase/Showcase.csproj")
    .WithReference(games)
    .WithReference(signIn)
    .WaitFor(games)
    .WaitFor(signIn)
    .WithHttpHealthCheck("/health");

Port(builder.AddDotnetProject("kartova", "../../Kartova/Kartova/Kartova.csproj"));
Port(builder.AddDotnetProject("advancedtodolist", "../../AdvancedToDoList/AdvancedToDoList/AdvancedToDoList.csproj"));
Port(builder.AddDotnetProject("stylet", "../../Stylet/StyletSamples/StyletSamples.csproj"));
Port(builder.AddDotnetProject("reactiverouting", "../../ReactiveRouting/ReactiveRouting/ReactiveRouting.csproj"));

builder.Build().Run();

void Port(IResourceBuilder<DotnetProjectResource> port) => web.WithEnvironment($"Ports__{port.Resource.Name}", port.WithHttpHealthCheck("/").GetEndpoint("http"));
