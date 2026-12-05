using WordGame.Application.Accounts;

namespace WordGame.Api.Contracts.V1;

// F066: friends are private to the owner. Presence is coarse: "online", "inMatch" or "offline";
// LastSeen is "today", "thisWeek", "earlier" or null (unknown), and only set when offline.
public sealed record FriendResponse(Guid PlayerId, string DisplayName, PlayerAvatar Avatar, string Presence, string? LastSeen,
    DateTimeOffset Since);
public sealed record FriendRequestResponse(Guid PlayerId, string DisplayName, PlayerAvatar Avatar, DateTimeOffset SentAt);
public sealed record BlockedPlayerResponse(Guid PlayerId, string DisplayName);
public sealed record FriendsResponse(IReadOnlyList<FriendResponse> Friends, IReadOnlyList<FriendRequestResponse> Incoming,
    IReadOnlyList<FriendRequestResponse> Outgoing, IReadOnlyList<BlockedPlayerResponse> Blocked);

// Requests are sent by the exact public display name, never by the private login username.
public sealed record SendFriendRequestRequest(string? DisplayName);
// "pending" is also returned when no such player exists, so the response does not reveal registered names.
public sealed record SendFriendRequestResponse(string Status);

public sealed record SendFriendInviteRequest(Guid? LobbyId);
public sealed record FriendInviteResponse(Guid Id, Guid FromPlayerId, string FromDisplayName, PlayerAvatar FromAvatar,
    DateTimeOffset ExpiresAt);
public sealed record FriendInvitesResponse(IReadOnlyList<FriendInviteResponse> Items);
// Accepting returns the ordinary invitation link data; joining still goes through the normal lobby join checks.
public sealed record AcceptedFriendInviteResponse(Guid LobbyId, string LobbyCode);

// Personal data export (F077).
public sealed record FriendsExportResponse(IReadOnlyList<string> Friends, IReadOnlyList<string> IncomingRequests,
    IReadOnlyList<string> OutgoingRequests, IReadOnlyList<string> Blocked);
