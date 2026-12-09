using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using SharedKernel.IntegrationTesting;
using SharedKernel.Npgsql.Testing;
using SharedKernel.Testing;
using Projects;
using ViajantesTurismo.Admin.Testing.Integration.Helpers;
using ViajantesTurismo.AppHost;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.HostedTests.Infrastructure;

/// <summary>
/// Owns the assembly's six infrastructure containers and its three application stacks.
/// Nothing starts before a test demands it: the infrastructure Aspire application is composed on the first demand with every
/// container set to explicit start, each container is then started once through <see cref="OnDemandResources{T}"/>, and each
/// application stack is one AppHost run wired to those containers. Tests share the stacks and own their data; only the tests
/// that need app-wide state of their own use the isolated stack, which their collection stops when it finishes.
/// </summary>
[SuppressMessage("Usage", "CA2213:Disposable fields should be disposed", Justification = "DisposeAsync passes every owned resource to the ordered TestCleanup.")]
public sealed class HostedTestFixture : IAsyncLifetime
{
    /// <summary>Identifies the shared Admin stack: Admin API and Catalog API tests that own their data.</summary>
    /// <remarks>The Admin profile runs no Catalog event consumer, so only tests write the Catalog inbox of this stack.</remarks>
    internal const string AdminStack = "api";
    /// <summary>Identifies the shared System stack: browser and cross-deployable tests that own their data.</summary>
    internal const string SystemStack = "system";
    /// <summary>
    /// Identifies the System stack of the tests that need app-wide state of their own: the document scenarios' Admin mutation
    /// rate-limit budget and the Management dashboard counts of Catalog evidence. <see cref="IsolatedSystemStackFixture"/> owns it.
    /// </summary>
    internal const string IsolatedSystemStack = "system-isolated";

    private const string CollectorName = "opentelemetry-collector";
    private const string ManagementWebSignInPermitsPerMinuteKey = "AppHost:ManagementWeb:SignInPermitsPerMinute";
    private const string ManagementWebSignInPermitsPerMinute = "600";
    private const string FixtureDatabaseName = "fixture";
    // Each pool keeps idle connections only briefly, so a finished test or quiet worker returns its connections to the server.
    private const int ConnectionIdleSeconds = 15;
    private const int ConnectionPruningSeconds = 5;
    // Three stacks hold about 39 application pools of three connections: 117 at most. Each running test can saturate two test
    // pools of five, so a run needs at most 117 plus 10 per parallel test: 237 at the runner's 12, and 500 still covers 24.
    private const int ApplicationPoolSize = 3;
    private const int TestPoolSize = 5;
    // The run's server is created empty and thrown away with the run, so it runs without durability. The connection limit
    // replaces the AppHost's 200 for this server only.
    private static readonly string[] ConnectionLimitArguments = ["-c", "max_connections=500"];
    private static readonly TimeSpan StartBudget = TimeSpan.FromMinutes(3);
    private static readonly string[] Stacks = [AdminStack, SystemStack, IsolatedSystemStack];
    private static readonly PostgreSqlConnectionPoolOptions TestPools = new()
    {
        MaximumPoolSize = TestPoolSize,
        ConnectionIdleLifetime = TimeSpan.FromSeconds(ConnectionIdleSeconds),
        ConnectionPruningInterval = TimeSpan.FromSeconds(ConnectionPruningSeconds),
        ApplicationName = "vt-hosted-tests",
    };

    private readonly ConcurrentDictionary<string, string> conformanceUserIds = new(StringComparer.Ordinal);
    private readonly Lazy<TestWorkspace> workspace = new(() => TestWorkspace.Create("vt-hosted"), LazyThreadSafetyMode.ExecutionAndPublication);
    private readonly OnDemandResource<AspireTestApplication> infrastructure;
    private readonly OnDemandResources<StartedContainer> containers;
    private readonly OnDemandResources<RunningStack> stacks;
    private readonly PostgreSqlTestDatabasePool databases;

    public HostedTestFixture()
    {
        infrastructure = new(CreateInfrastructure);
        containers = new(StartContainer);
        stacks = new(StartStack);
        databases = new PostgreSqlTestDatabasePool(GetPostgreSqlConnectionString, TestPools);
    }

    public AppHostTestConfiguration Configuration { get; } = AppHostTestArguments.CreateConfiguration();
    public string RunId { get; } = Guid.NewGuid().ToString("N");
    public string SeaweedAccessKey { get; } = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
    public string SeaweedSecretKey { get; } = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    /// <summary>Gets the pool of PostgreSQL test databases.</summary>
    internal PostgreSqlTestDatabasePool Databases => databases;
    private string RealmImportDirectory => workspace.Value.Folder("keycloak");

    public string Realm(string stack) => stack == AdminStack ? "viajantes" : $"hosted-{stack}-{RunId}";

    /// <summary>Gets the opaque identifier of the conformance user; valid once the identity provider has been demanded.</summary>
    public string ConformanceUserId(string stack) => conformanceUserIds.TryGetValue(stack, out var id)
        ? id
        : throw new InvalidOperationException($"The realm for stack '{stack}' is prepared when the identity provider is first demanded.");

    /// <summary>Starts nothing: the infrastructure application, its containers and the workspace are created on demand.</summary>
    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    /// <summary>Gets the server connection string with the bounded pool every test-owned database inherits.</summary>
    public async Task<string> GetPostgreSqlConnectionString(CancellationToken ct) => TestPools.ApplyTo(
        await (await containers.Get(ResourceNames.DatabaseServer, ct)).Application.GetConnectionString(FixtureDatabaseName, ct));

    public async Task<Uri> GetIdentityProviderEndpoint(CancellationToken ct) =>
        (await containers.Get(ResourceNames.IdentityProvider, ct)).Application.GetEndpoint(ResourceNames.IdentityProvider, "http");

    public async Task<Uri> GetClamAvEndpoint(CancellationToken ct) =>
        (await containers.Get(ResourceNames.ClamAv, ct)).Application.GetEndpoint(ResourceNames.ClamAv, ClamAvResource.TcpEndpointName);

    public async Task<Uri> GetSeaweedFsEndpoint(CancellationToken ct) =>
        (await containers.Get(ResourceNames.SeaweedFs, ct)).Application.GetEndpoint(ResourceNames.SeaweedFs, SeaweedFsResource.S3EndpointName);

    /// <summary>
    /// Gets the connection string of the run's Redis container in a logical database no application stack uses, so a test can own
    /// its keys there.
    /// </summary>
    public async Task<string> GetTestCacheConnectionString(CancellationToken ct)
    {
        var cache = await (await containers.Get(ResourceNames.Cache, ct)).Application.GetConnectionString(ResourceNames.Cache, ct);
        return string.Create(CultureInfo.InvariantCulture, $"{cache},defaultDatabase={Stacks.Length}");
    }

    /// <summary>Gets the application stack, starting it on the first demand; every later caller shares it until it is stopped.</summary>
    public async Task<AspireTestApplication> GetApplication(HostedProfile profile, string stack, CancellationToken ct)
    {
        var stackProfile = Profile(stack);
        if (stackProfile != profile)
        {
            throw new InvalidOperationException($"The '{stack}' stack runs the {stackProfile} profile, not {profile}.");
        }

        return (await stacks.Get(stack, ct)).Application;
    }

    /// <summary>Stops the stack and drops its databases; a later demand starts it again with new databases.</summary>
    internal async ValueTask StopApplication(string stack) => await stacks.Release(stack);

    /// <summary>Stops the application stacks, drops their databases, stops the containers, then removes the workspace.</summary>
    public async ValueTask DisposeAsync()
    {
        await TestCleanup.DisposeAll(
            null,
            stacks,
            databases,
            containers,
            infrastructure,
            workspace.IsValueCreated ? workspace.Value : null);
    }

    private static HostedProfile Profile(string stack) => stack switch
    {
        AdminStack => HostedProfile.Admin,
        SystemStack or IsolatedSystemStack => HostedProfile.System,
        _ => throw new ArgumentOutOfRangeException(nameof(stack), stack, "The hosted tests run only the Admin, System and isolated System stacks."),
    };

    private async Task<AspireTestApplication> CreateInfrastructure(CancellationToken ct)
    {
        var builder = AspireTestApplication.CreateBuilder(
            new Dictionary<string, string?>
            {
                ["Parameters:seaweedfs-access-key"] = SeaweedAccessKey,
                ["Parameters:seaweedfs-secret-key"] = SeaweedSecretKey,
                [AppHostResourceExtensions.RealmImportDirectoryConfigurationKey] = RealmImportDirectory,
            },
            [.. Configuration.Arguments]);
        var database = builder.AddDatabaseServer(includePgWeb: false).WithoutDurability().WithArgs(ConnectionLimitArguments).WithExplicitStart();
        _ = database.AddDatabase(FixtureDatabaseName);
        _ = builder.AddCache(includeRedisInsight: false).WithExplicitStart();
        _ = builder.AddClamAv(ResourceNames.ClamAv).WithFreshClam(false).WithExplicitStart();
        _ = builder.AddSeaweedFs(ResourceNames.SeaweedFs, "hosted-media").WithExplicitStart();
        var clientSecret = builder.AddParameter(ResourceNames.ManagementWebClientSecret, secret: true);
        var identity = builder.AddRunModeIdentityProvider(clientSecret)
            ?? throw new InvalidOperationException("Test identity provider was not created.");
        _ = identity.WithExplicitStart();
        // The shared gateway keeps the same privacy processors as ordinary AppHost execution.
        var observability = Path.GetFullPath(Path.Combine(builder.AppHostDirectory, "..", "..", "observability"));
        _ = builder.AddOpenTelemetryCollectorGateway(CollectorName,
            Path.Combine(observability, "otel-collector", "privacy.yaml"), Path.Combine(observability, "otel-collector", "aspire.yaml")).WithExplicitStart();
        PodmanContainerBudget.Apply(builder);
        // No resource name is awaited: explicit-start resources stay NotStarted until a test demands them. Keep project resources
        // out of this model: a WaitFor edge to a resource that never starts would block the application start.
        return await AspireTestApplication.Start(builder, [], StartBudget, ct);
    }

    private async Task<StartedContainer> StartContainer(string resourceName, CancellationToken ct)
    {
        var application = await infrastructure.Get(ct);
        if (resourceName == ResourceNames.IdentityProvider)
        {
            await PrepareRealmImports(ct);
        }

        await application.StartResource(resourceName, StartBudget, ct);
        if (resourceName == ResourceNames.DatabaseServer)
        {
            await application.WaitForHealthy([FixtureDatabaseName], StartBudget, ct);
        }

        return new StartedContainer(application);
    }

    private async Task PrepareRealmImports(CancellationToken ct)
    {
        var template = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Keycloak", "viajantes-realm.json"), ct);
        foreach (var stack in Stacks)
        {
            var realm = JsonNode.Parse(template) ?? throw new InvalidOperationException("The test realm template is empty.");
            realm["realm"] = Realm(stack);
            if (realm["users"] is JsonArray users)
            {
                foreach (var user in users.OfType<JsonObject>())
                {
                    if (stack != AdminStack)
                    {
                        user["id"] = Guid.NewGuid().ToString();
                    }

                    if (user["username"]?.GetValue<string>() == "conformance")
                    {
                        conformanceUserIds[stack] = user["id"]?.GetValue<string>()
                            ?? throw new InvalidOperationException("The conformance user needs an opaque identifier.");
                    }
                }
            }

            await File.WriteAllTextAsync(Path.Combine(RealmImportDirectory, $"{Realm(stack)}-realm.json"), realm.ToJsonString(), ct);
        }
    }

    // Every AppHost run builds the project resources it starts through Aspire's coordinated .NET build, in the shared bin and obj
    // folders of each project. Aspire orders the builds of one AppHost but not of two, so each stack holds SharedKernel's shared
    // build gate only while it builds; the rest of the starts run concurrently.
    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "The running stack owns its folder; a failed start disposes it.")]
    private async Task<RunningStack> StartStack(string stack, CancellationToken ct)
    {
        var launch = await PrepareLaunch(stack, ct);
        TestWorkspace? folder = null;
        try
        {
            folder = TestWorkspace.Create("vt-hosted-stacks");
            var configuration = new Dictionary<string, string?>(launch.Configuration, StringComparer.Ordinal)
            {
                ["Payments:GeneratedDirectory"] = Path.Combine(folder.Folder(stack), "payments"),
                // Every browser of a run signs in from this machine, so the run would exhaust the per-address sign-in limit.
                [ManagementWebSignInPermitsPerMinuteKey] = ManagementWebSignInPermitsPerMinute,
            };
            string[] healthy = launch.Profile is HostedProfile.System
                ? [ResourceNames.Api, ResourceNames.WebApp, ResourceNames.PublicWebApp]
                : [ResourceNames.Api, ResourceNames.CatalogApi];
            var application = await AspireTestApplication.Start<ViajantesTurismo_AppHost>(
                healthy, StartBudget, [.. Configuration.Arguments, .. launch.Profile.ToArguments()], configuration, CoordinatedBuildGate.Shared, ct);
            return new RunningStack(application, folder, launch.Databases);
        }
        catch (Exception failure)
        {
            await TestCleanup.DisposeAll(failure, [folder, .. launch.Databases]);
            throw;
        }
    }

    private async Task<StackLaunch> PrepareLaunch(string stack, CancellationToken ct)
    {
        var profile = Profile(stack);
        // Every stack is configured with these services; only the web apps and Catalog of the System and Full profiles use the cache
        // (see AppHostComposition), so an Admin stack never starts it.
        var includesCache = profile is not HostedProfile.Admin;
        var server = GetPostgreSqlConnectionString(ct);
        var authority = GetIdentityProviderEndpoint(ct);
        var scanner = GetClamAvEndpoint(ct);
        var storage = GetSeaweedFsEndpoint(ct);
        var telemetry = containers.Get(CollectorName, ct);
        List<Task> starts = [server, authority, scanner, storage, telemetry];
        var redis = includesCache ? containers.Get(ResourceNames.Cache, ct) : null;
        if (redis is not null)
        {
            starts.Add(redis);
        }

        // Concurrent starts take about half the time of sequential ones.
        await Task.WhenAll(starts);
        var identityProviderEndpoint = await authority;
        var clamAvEndpoint = await scanner;
        var seaweedFsEndpoint = await storage;
        List<PostgreSqlTestDatabaseLease> leases = [];
        try
        {
            leases.Add(await Databases.Create(ct));
            leases.Add(await Databases.Create(ct));
            leases.Add(await Databases.Create(ct));
        }
        catch (Exception failure)
        {
            await TestCleanup.DisposeAll(failure, [.. leases]);
            throw;
        }

        var stackPools = TestPools with
        {
            MaximumPoolSize = ApplicationPoolSize,
            ApplicationName = $"vt-stack-{stack}",
        };
        var values = new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["HostedTests:SharedInfrastructure"] = "true",
            [$"ConnectionStrings:{ResourceNames.AdminDatabase}"] = stackPools.ApplyTo(leases[0].ConnectionString),
            [$"ConnectionStrings:{ResourceNames.CatalogDatabase}"] = stackPools.ApplyTo(leases[1].ConnectionString),
            [$"ConnectionStrings:{ResourceNames.SecurityDatabase}"] = stackPools.ApplyTo(leases[2].ConnectionString),
            ["AppHost:External:IdentityProvider:Authority"] = $"{identityProviderEndpoint.ToString().TrimEnd('/')}/realms/{Realm(stack)}",
            ["AppHost:External:ClamAv:Host"] = clamAvEndpoint.Host,
            ["AppHost:External:ClamAv:Port"] = clamAvEndpoint.Port.ToString(CultureInfo.InvariantCulture),
            ["AppHost:External:SeaweedFs:Endpoint"] = seaweedFsEndpoint.GetLeftPart(UriPartial.Authority),
            ["AppHost:External:SeaweedFs:AccessKey"] = SeaweedAccessKey,
            ["AppHost:External:SeaweedFs:SecretKey"] = SeaweedSecretKey,
            ["AppHost:External:SeaweedFs:Bucket"] = $"{stack}-{RunId}",
            ["AppHost:External:Otlp:Endpoint"] = (await telemetry).Application.GetEndpoint(CollectorName, "grpc").ToString(),
        };
        if (redis is not null)
        {
            // The run owns one Redis container; each stack keeps its keys, such as visitor quotas, in a logical database of its own.
            var cache = await (await redis).Application.GetConnectionString(ResourceNames.Cache, ct);
            values[$"ConnectionStrings:{ResourceNames.Cache}"] = string.Create(
                CultureInfo.InvariantCulture, $"{cache},defaultDatabase={Array.IndexOf(Stacks, stack)}");
        }

        return new StackLaunch(profile, values, leases);
    }

    /// <summary>The infrastructure application once one of its containers is healthy; disposing it is the infrastructure's job.</summary>
    private sealed record StartedContainer(AspireTestApplication Application);

    /// <summary>The profile, AppHost configuration and leased databases of a stack whose containers are ready.</summary>
    private sealed record StackLaunch(
        HostedProfile Profile,
        IReadOnlyDictionary<string, string?> Configuration,
        IReadOnlyList<PostgreSqlTestDatabaseLease> Databases);

    /// <summary>A started stack: stopping it stops the AppHost and removes its folder, then drops its databases.</summary>
    private sealed record RunningStack(
        AspireTestApplication Application,
        TestWorkspace Folder,
        IReadOnlyList<PostgreSqlTestDatabaseLease> Databases) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync() => await TestCleanup.DisposeAll(null, [Application, Folder, .. Databases]);
    }
}
