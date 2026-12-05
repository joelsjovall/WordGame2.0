using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace WordGame.Api.Tests.Fixtures;

// Each factory owns a fresh host and its in-memory sessions; no shared production services.
public sealed class WordGameApiFactory : WebApplicationFactory<Program>
{
    private readonly string statisticsDirectory = Path.Combine(Path.GetTempPath(), "wordgame-tests", Guid.NewGuid().ToString("N"));
    private readonly string environment;

    public WordGameApiFactory(string environment = "Production")
    {
        this.environment = environment;
        // Production cookies are Secure; clients default to HTTPS like the real deployment.
        ClientOptions.BaseAddress = new Uri("https://localhost");
    }
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Statistics:Directory"] = statisticsDirectory,
            ["Statistics:PartyDirectory"] = Path.Combine(statisticsDirectory, "Party"),
            ["Accounts:File"] = Path.Combine(statisticsDirectory, "Accounts", "accounts.json"),
            ["LobbyRateLimits:AccountPermitsPerMinute"] = "1000",
            ["LobbyRateLimits:RecoveryPermitsPerMinute"] = "1000",
            ["RateLimits:auth-login-account:PermitLimit"] = "1000",
            ["RateLimits:auth-login-ip:PermitLimit"] = "1000",
            ["RateLimits:auth-register:PermitLimit"] = "1000",
            ["Passwords:BreachCheck:Enabled"] = "false",
            ["RateLimits:profile-write:PermitLimit"] = "1000",
            ["RateLimits:export:PermitLimit"] = "1000"
        }));
        builder.ConfigureServices(services =>
        {
            services.AddDataProtection().UseEphemeralDataProtectionProvider();
            services.AddTransient<IStartupFilter, TestAntiforgeryStartupFilter>();
        });
    }
}
