namespace WordGame.Api.Authentication;

// security.md §9 security events, written to the "WordGame.SecurityEvents" log category (no table yet: audit V15).
// Never log passwords, credentials, usernames or IP addresses here; the player id is the only subject.
internal static partial class SecurityEvents
{
    private const string Category = "WordGame.SecurityEvents";

    internal static ILogger Log(HttpContext context) =>
        context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(Category);

    [LoggerMessage(EventId = 7101, EventName = "AccountRegistered", Level = LogLevel.Information,
        Message = "AccountRegistered for player {PlayerId}")]
    internal static partial void AccountRegistered(ILogger logger, Guid playerId);

    [LoggerMessage(EventId = 7102, EventName = "LoginSucceeded", Level = LogLevel.Information,
        Message = "LoginSucceeded for player {PlayerId} ({Method})")]
    internal static partial void LoginSucceeded(ILogger logger, Guid playerId, string method);

    // Unknown accounts are logged without any identifier, so failed attempts never leak typed usernames.
    [LoggerMessage(EventId = 7103, EventName = "LoginFailed", Level = LogLevel.Warning,
        Message = "LoginFailed for player {PlayerId} ({Reason})")]
    internal static partial void LoginFailed(ILogger logger, Guid? playerId, string reason);

    [LoggerMessage(EventId = 7104, EventName = "LockedOut", Level = LogLevel.Warning,
        Message = "LockedOut player {PlayerId} until {LockedUntil}")]
    internal static partial void LockedOut(ILogger logger, Guid playerId, DateTimeOffset lockedUntil);

    [LoggerMessage(EventId = 7105, EventName = "SessionRevoked", Level = LogLevel.Information,
        Message = "SessionRevoked for player {PlayerId} ({Scope})")]
    internal static partial void SessionRevoked(ILogger logger, Guid playerId, string scope);

    [LoggerMessage(EventId = 7106, EventName = "GuestLinked", Level = LogLevel.Information,
        Message = "GuestLinked: account {AccountId} now uses player {PlayerId} (case {Case})")]
    internal static partial void GuestLinked(ILogger logger, Guid accountId, Guid playerId, string @case);

    [LoggerMessage(EventId = 7107, EventName = "GuestLinkRejected", Level = LogLevel.Warning,
        Message = "GuestLinkRejected for account {AccountId} ({Reason})")]
    internal static partial void GuestLinkRejected(ILogger logger, Guid accountId, string reason);

    [LoggerMessage(EventId = 7108, EventName = "DisplayNameChanged", Level = LogLevel.Information,
        Message = "DisplayNameChanged for player {PlayerId}")]
    internal static partial void DisplayNameChanged(ILogger logger, Guid playerId);

    [LoggerMessage(EventId = 7109, EventName = "AccountDeleted", Level = LogLevel.Information,
        Message = "AccountDeleted for player {PlayerId}")]
    internal static partial void AccountDeleted(ILogger logger, Guid playerId);

    [LoggerMessage(EventId = 7110, EventName = "DataExported", Level = LogLevel.Information,
        Message = "DataExported for player {PlayerId}")]
    internal static partial void DataExported(ILogger logger, Guid playerId);
}
