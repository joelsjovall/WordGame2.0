using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Npgsql;
using WordGame.Api.Authentication;
using WordGame.Api.Endpoints;
using WordGame.Api.Errors;
using WordGame.Api.Friends;
using WordGame.Api.OpenApi;
using WordGame.Api.Sessions;
using WordGame.Application.Accounts;
using WordGame.Application.Categories;
using WordGame.Application.Challenges;
using WordGame.Application.Daily;
using WordGame.Application.Friends;
using WordGame.Application.Games;
using WordGame.Application.Lobbies;
using WordGame.Application.Matchmaking;
using WordGame.Application.Sessions;
using WordGame.Application.Statistics;
using WordGame.Application.Synchronization;
using WordGame.Application.Words;
using WordGame.Domain;
using WordGame.Infrastructure.Accounts;
using WordGame.Infrastructure.Categories;
using WordGame.Infrastructure.Database;
using WordGame.Infrastructure.Friends;
using WordGame.Infrastructure.Players;
using WordGame.Infrastructure.Sessions;
using WordGame.Infrastructure.Statistics;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.AddDebug();

builder.Services.AddProblemDetails();
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
    options.SerializerOptions.RespectNullableAnnotations = true;
    options.SerializerOptions.RespectRequiredConstructorParameters = true;
    options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict;
    options.SerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
});
builder.Services.AddOpenApi("v1", options =>
{
    options.AddDocumentTransformer<ContractDocumentTransformer>();
    options.AddSchemaTransformer<GameActionSchemaTransformer>();
});
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddHealthChecks();
builder.AddPlayerAuthentication();
builder.AddWebSecurity();
// A fixed application name keeps cookies readable across deploys; keys live in the database when one is configured.
builder.Services.AddDataProtection().SetApplicationName(
    builder.Configuration["DataProtection:ApplicationName"] is { Length: > 0 } applicationName ? applicationName : "WordGame");
// Browser tests use one short-lived server and must not depend on a developer's OS key ring.
if (builder.Environment.IsDevelopment() && builder.Configuration.GetValue<bool>("Testing:EphemeralDataProtection"))
{
    builder.Services.RemoveAll<IDataProtectionProvider>();
    builder.Services.AddSingleton<IDataProtectionProvider, EphemeralDataProtectionProvider>();
}
builder.AddLobbyRateLimiting();
builder.Services.AddSingleton<GameEventService>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IGuestSessionStore, GuestSessionStore>();
builder.Services.AddSingleton<IMatchmakingQueueStore, InMemoryMatchmakingQueueStore>();
builder.Services.AddSingleton<IMatchmakingPolicy, FifoDuelPolicy>();
builder.Services.AddSingleton(_ => new MatchmakingRules(
    builder.Configuration.GetValue("Matchmaking:SearchLifetime", TimeSpan.FromMinutes(2)),
    builder.Configuration.GetValue("Matchmaking:TerminalRetention", TimeSpan.FromMinutes(10)),
    builder.Configuration.GetValue("Matchmaking:AcceptanceTimeout",
        builder.Configuration.GetValue("Matchmaking:ReservationLifetime", TimeSpan.FromSeconds(30)))));
builder.Services.AddSingleton<OnlineMatchLifecycle>();
builder.Services.AddSingleton<OnlineRematchService>();
builder.Services.AddSingleton<MatchmakingService>();
builder.Services.AddHostedService<MatchmakingWorker>();
builder.Services.AddSingleton(_ => new SessionRetention(
    builder.Configuration.GetValue("Sessions:DisconnectedGrace", TimeSpan.FromMinutes(2)),
    builder.Configuration.GetValue("Sessions:CompletedRetention", TimeSpan.FromMinutes(10)),
    builder.Configuration.GetValue("Sessions:AbandonedRetention", TimeSpan.FromMinutes(5)),
    builder.Configuration.GetValue("Sessions:OnlineDisconnectedGrace", TimeSpan.FromSeconds(30))));
var statisticsConnection = builder.Configuration.GetConnectionString("Statistics");
if (builder.Environment.IsProduction() && !string.IsNullOrEmpty(builder.Configuration["RENDER_EXTERNAL_URL"])
    && string.IsNullOrWhiteSpace(statisticsConnection))
{
    throw new InvalidOperationException("Production requires ConnectionStrings:Statistics for durable match history.");
}
if (!string.IsNullOrWhiteSpace(statisticsConnection))
{
    var connection = new NpgsqlConnectionStringBuilder(statisticsConnection)
    {
        SslMode = SslMode.VerifyFull
    };
    builder.Services.AddSingleton(NpgsqlDataSource.Create(connection.ConnectionString));
    builder.Services.AddSingleton<IConfigureOptions<KeyManagementOptions>>(services => new ConfigureOptions<KeyManagementOptions>(
        options => options.XmlRepository = new PostgresXmlRepository(services.GetRequiredService<NpgsqlDataSource>())));
    builder.Services.AddSingleton<IOnlineStatisticsStore, PostgresOnlineStatisticsStore>();
    builder.Services.AddSingleton<IPartyHistoryStore, PostgresPartyHistoryStore>();
    builder.Services.AddSingleton<IPlayerAccountStore, PostgresPlayerAccountStore>();
    builder.Services.AddSingleton<IAuthSessionRepository, PostgresAuthSessionRepository>();
    builder.Services.AddSingleton<IPlayerAvatarStore, PostgresPlayerAvatarStore>();
    builder.Services.AddSingleton<IFriendStore, PostgresFriendStore>();
}
else
{
    builder.Services.AddSingleton<IOnlineStatisticsStore>(_ => new JsonOnlineStatisticsStore(
        Path.GetFullPath(builder.Configuration["Statistics:Directory"] ?? "Data/OnlineHistory", builder.Environment.ContentRootPath)));
    builder.Services.AddSingleton<IPartyHistoryStore>(_ => new JsonOnlineStatisticsStore(
        Path.GetFullPath(builder.Configuration["Statistics:PartyDirectory"] ?? "Data/PartyHistory", builder.Environment.ContentRootPath)));
    builder.Services.AddSingleton<IPlayerAccountStore>(_ => new JsonPlayerAccountStore(
        Path.GetFullPath(builder.Configuration["Accounts:File"] ?? "Data/Accounts/accounts.json", builder.Environment.ContentRootPath)));
    builder.Services.AddSingleton<IAuthSessionRepository, InMemoryAuthSessionRepository>();
    builder.Services.AddSingleton<IPlayerAvatarStore, InMemoryPlayerAvatarStore>();
    builder.Services.AddSingleton<IFriendStore, InMemoryFriendStore>();
}
builder.Services.AddSingleton<IGameSessionStore, InMemoryGameSessionStore>();
builder.Services.AddSingleton<AccountDeletionService>();
builder.Services.AddSingleton<RecoveryGrantStore>();
builder.Services.AddSingleton<AccountAttemptLimiter>();
builder.Services.AddSingleton<PlayerLinkService>();
PwnedPasswordsCheck.Register(builder);
builder.Services.AddSingleton<PlayerAvatarService>();
builder.Services.AddSingleton<PresenceTracker>();
builder.Services.AddSingleton<FriendService>();
builder.Services.AddHostedService<PendingAccountDeletionWorker>();
builder.Services.AddSingleton(_ => new LobbyRules(builder.Configuration.GetValue("Sessions:LobbyLifetime", TimeSpan.FromMinutes(30)),
    // A lobby needs time to establish its first stream; game-session grace independently permits zero.
    builder.Configuration.GetValue("Sessions:LobbyDisconnectedGrace", TimeSpan.FromMinutes(2)),
    builder.Configuration.GetValue("Sessions:LobbyStartCountdown", TimeSpan.FromSeconds(3))));
builder.Services.AddSingleton<ILobbySessionStore, InMemoryLobbySessionStore>();
builder.Services.AddSingleton<LobbyService>();
builder.Services.AddSingleton<LobbyHostService>();
builder.Services.AddSingleton<LobbyPlayerService>();
builder.Services.AddSingleton<PartyLifecycleService>();
builder.Services.AddHostedService<PartyLifecycleWorker>();
builder.Services.AddSingleton(_ => new CategorySelectionRules(
    builder.Configuration.GetValue("Gameplay:CategorySelectionTimeoutEnabled", true)
        ? builder.Configuration.GetValue("Gameplay:CategorySelectionTimeout", TimeSpan.FromSeconds(45)) : null,
    builder.Configuration.GetSection("Gameplay:AllowedDifficulties").Get<CategoryDifficulty[]>(),
    Enum.GetValues<CategoryDifficulty>().ToDictionary(difficulty => difficulty,
        difficulty => builder.Configuration.GetValue($"Gameplay:DifficultyMultipliers:{difficulty}", ScoringRules.DefaultPointsPerWord(difficulty))),
    builder.Configuration.GetValue("Gameplay:CategorySelectionTimeoutBehavior", CategoryTimeoutBehavior.AutoSelect)));
builder.Services.AddSingleton<CategorySelectionService>();
builder.Services.AddSingleton<DailyChallengeService>();
builder.Services.AddSingleton(_ => new ChallengeRules(builder.Configuration.GetValue("Gameplay:ChallengeDuration", TimeSpan.FromSeconds(30))));
builder.Services.AddSingleton<ChallengeService>();
builder.Services.AddSingleton(_ => new ScoringRules(builder.Configuration.GetValue("Gameplay:Scoring:OutcomeBonus", 50)));
builder.Services.AddSingleton<GameEngine>();
builder.Services.AddHostedService<SessionCleanupWorker>();
builder.Services.AddHostedService<AuthSessionMaintenanceWorker>();
builder.Services.AddHostedService<GameplayTimeoutWorker>();
builder.Services.AddSingleton<IWordValidationService, WordValidationService>();
builder.Services.AddSingleton<ICategoryProvider>(_ => new JsonCategoryProvider(
    Path.GetFullPath(builder.Configuration["Categories:Directory"] ?? "Data/Categories",
        builder.Environment.ContentRootPath)));

var app = builder.Build();

// Validate the complete dataset before accepting traffic; later lookups perform no file I/O.
_ = app.Services.GetRequiredService<ICategoryProvider>();
if (app.Services.GetService<NpgsqlDataSource>() is { } database)
{
    // Schema changes run with the privileged migration connection; the runtime user only needs data access.
    var migrations = builder.Configuration.GetConnectionString("Migrations");
    if (!string.IsNullOrWhiteSpace(migrations))
    {
        await using var privileged = NpgsqlDataSource.Create(
            new NpgsqlConnectionStringBuilder(migrations) { SslMode = SslMode.VerifyFull }.ConnectionString);
        await SchemaMigrator.ApplyAsync(privileged);
    }
    else if (!app.Environment.IsProduction())
    {
        await SchemaMigrator.ApplyAsync(database);
    }
    var pending = await SchemaMigrator.PendingAsync(database);
    if (pending.Count > 0)
    {
        throw new InvalidOperationException(
            $"Database migrations {string.Join(", ", pending)} are pending. Configure ConnectionStrings:Migrations to apply them.");
    }
}

if (WebSecurity.ForwardedHeadersConfigured(app.Configuration))
{
    app.UseForwardedHeaders();
}
app.UseHttpsPublicOrigin();
app.UseSecurityHeaders();
app.UseExceptionHandler();
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseStatusCodePages(async context =>
{
    if (context.HttpContext.Request.Path.StartsWithSegments("/api"))
    {
        await ApiProblems.WriteAsync(context.HttpContext, ApiProblems.Create(context.HttpContext,
            context.HttpContext.Response.StatusCode,
            Microsoft.AspNetCore.WebUtilities.ReasonPhrases.GetReasonPhrase(context.HttpContext.Response.StatusCode)),
            context.HttpContext.RequestAborted);
    }
});

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
app.MapCategoryEndpoints();
app.MapDailyChallengeEndpoints();
app.MapGameSynchronizationEndpoints();
app.MapGameActionEndpoints();
app.MapAntiforgeryEndpoint();
app.MapGuestEndpoints();
app.MapAccountEndpoints();
app.MapPlayerAvatarEndpoints();
app.MapOnlineStatisticsEndpoints();
app.MapPlayerProfileEndpoints();
app.MapFriendEndpoints();
app.MapAccountSessionEndpoints();
app.MapOnlineRematchEndpoints();
app.MapMatchmakingEndpoints();
app.MapLobbyEndpoints();
app.MapLobbyHostEndpoints();
app.MapLobbyPlayerEndpoints();
app.MapSpectatorEndpoints();

app.UseConfiguredCors();
app.UseAuthBodyLimit();
app.UseAuthentication();
app.UseAntiforgeryValidation();
app.UseAuthorization();
// F066: coarse presence for friends; only signed-in account players are tracked.
app.Use(async (context, next) =>
{
    if (PlayerAuthentication.Session(context) is { Kind: PlayerSessionKind.Account } session)
    { context.RequestServices.GetRequiredService<PresenceTracker>().Touch(session.PlayerId); }
    await next();
});
app.UseRateLimiter();

app.MapHealthChecks("/health");
app.MapFallback("/api/{**path}", () => Results.NotFound())
    .WithMetadata(new HttpMethodMetadata(["GET", "HEAD"])).ExcludeFromDescription();
app.MapFallbackToFile("index.html");

app.Run();

// Exposes the entry point for WebApplicationFactory integration tests.
public partial class Program;
