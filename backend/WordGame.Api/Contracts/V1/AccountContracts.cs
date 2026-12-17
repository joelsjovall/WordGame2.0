namespace WordGame.Api.Contracts.V1;

public sealed record RegisterAccountRequest(string Username, string DisplayName, string Password, bool ConfirmLinkGuestHistory = false);
public sealed record LoginAccountRequest(string Username, string Password, bool ConfirmDiscardGuestHistory = false,
    bool RememberMe = false);
public sealed record ReauthenticateRequest(string Password);
public sealed record BeginRecoveryRequest(string Username, string RecoveryCode);
public sealed record BeginRecoveryResponse(string RecoveryToken);
public sealed record RecoverAccountRequest(string RecoveryToken, string NewPassword);
public sealed record VerifyRecoveryRequest(string Code);
public sealed record RotateRecoveryRequest(string Password);
public sealed record UpdateAccountRequest(string Username, string CurrentPassword);
// Password may be omitted within 10 minutes of a sign-in or re-authentication (RecentAuth).
public sealed record LogoutAllRequest(string? Password = null);
public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);
public sealed record DeleteAccountRequest(string Password, string Confirmation);
public sealed record AccountSessionResponse(Guid Id, string? DeviceLabel, DateTimeOffset CreatedAt, DateTimeOffset LastSeenAt,
    bool Current);
public sealed record AccountResponse(Guid PlayerId, string Username, DateTimeOffset CreatedAt,
    bool RecoveryVerified, DateTimeOffset? RecoveryCodesExpireAt, string? DisplayName = null);
public sealed record RegisteredAccountResponse(Guid PlayerId, string Username, DateTimeOffset CreatedAt,
    bool RecoveryVerified, IReadOnlyList<string> RecoveryCodes, DateTimeOffset? RecoveryCodesExpireAt, string DisplayName);
// authentication.md §11. State is "anonymous", "guest" or "authenticated". Only public player data is included;
// there is no emailVerified because no email is collected (D10/D12).
public sealed record AuthStateResponse(string State, AuthPlayerResponse? Player, GuestLinkResponse? Link = null);
// After a login from a guest session (player-identity.md §4): "offer" (Case C, confirm with IntentId) or
// "kept-separate" (Case D, the guest history stays with the guest identity). Case B returns no Link.
public sealed record GuestLinkResponse(string Outcome, string? IntentId);
public sealed record LinkGuestRequest(string IntentId, bool Confirm);
public sealed record AuthPlayerResponse(Guid Id, string? DisplayName, WordGame.Application.Accounts.PlayerAvatar Avatar, int Level);
public sealed record RecoveryCodesResponse(IReadOnlyList<string> RecoveryCodes, DateTimeOffset? RecoveryCodesExpireAt);
// privacy.md §5: the caller's own data only. Opponents appear by display name; no hashes, credentials or other ids.
public sealed record ExportAccountRequest(string? Password = null);
public sealed record AccountExportResponse(int SchemaVersion, DateTimeOffset ExportedAt, AccountResponse Account,
    WordGame.Application.Accounts.PlayerAvatar Avatar, DateTimeOffset? DisplayNameChangedAt,
    IReadOnlyList<AccountSessionResponse> Sessions, OnlineStatisticsResponse OnlineStatistics,
    OnlineStatisticsResponse PartyStatistics, IReadOnlyList<PlayerMatchResponse> OnlineMatches,
    IReadOnlyList<PlayerMatchResponse> PartyMatches, PreferencesResponse? Preferences = null, FriendsExportResponse? Friends = null);
// F064: every field is required; a missing value is rejected instead of silently becoming false.
// F066: FriendInvites and InviteNotification are optional for older clients; when omitted the stored value is kept.
public sealed record UpdatePreferencesRequest(bool? SoundEffects, bool? Vibration, bool? LowTimeWarning, bool? MatchFoundNotification,
    bool? FriendInvites = null, bool? InviteNotification = null);
public sealed record PreferencesResponse(bool SoundEffects, bool Vibration, bool LowTimeWarning, bool MatchFoundNotification,
    DateTimeOffset UpdatedAt, bool FriendInvites, bool InviteNotification);
// Preferences is null until the player saves them for the first time.
public sealed record AccountPreferencesResponse(PreferencesResponse? Preferences);
