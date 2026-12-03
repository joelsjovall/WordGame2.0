namespace WordGame.Api.Contracts.V1;

public sealed record RegisterAccountRequest(string Username, string Password, bool ConfirmLinkGuestHistory = false);
public sealed record LoginAccountRequest(string Username, string Password, bool ConfirmDiscardGuestHistory = false);
public sealed record BeginRecoveryRequest(string Username, string RecoveryCode);
public sealed record BeginRecoveryResponse(string RecoveryToken);
public sealed record RecoverAccountRequest(string RecoveryToken, string NewPassword);
public sealed record VerifyRecoveryRequest(string Code);
public sealed record RotateRecoveryRequest(string Password);
public sealed record UpdateAccountRequest(string Username, string CurrentPassword);
public sealed record LogoutAllRequest(string Password);
public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);
public sealed record DeleteAccountRequest(string Password, string Confirmation);
public sealed record AccountResponse(Guid PlayerId, string Username, DateTimeOffset CreatedAt,
    bool RecoveryVerified, DateTimeOffset? RecoveryCodesExpireAt);
public sealed record RegisteredAccountResponse(Guid PlayerId, string Username, DateTimeOffset CreatedAt,
    bool RecoveryVerified, IReadOnlyList<string> RecoveryCodes, DateTimeOffset? RecoveryCodesExpireAt);
public sealed record RecoveryCodesResponse(IReadOnlyList<string> RecoveryCodes, DateTimeOffset? RecoveryCodesExpireAt);
public sealed record AccountExportResponse(AccountResponse Account, OnlineStatisticsResponse Statistics,
    OnlineHistoryResponse History);
