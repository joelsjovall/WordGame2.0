// Generated from backend OpenAPI. Do not edit by hand.
export interface paths {
  '/api/v1/games/{gameId}/actions': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get?: never
    put?: never
    post: operations['SubmitGameAction']
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/antiforgery': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get: operations['GetAntiforgeryToken']
    put?: never
    post?: never
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/guests': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get?: never
    put?: never
    post: operations['EnsureGuestIdentity']
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/guests/reset': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get?: never
    put?: never
    post: operations['ResetGuestSession']
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/auth/me': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get: operations['GetAuthState']
    put?: never
    post?: never
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/players/{playerId}/avatar': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get: operations['GetPlayerAvatar']
    put?: never
    post?: never
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/players/me/avatar': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get?: never
    put: operations['SetPlayerAvatar']
    post?: never
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/players/me/statistics': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get: operations['GetOnlinePlayerStatistics']
    put?: never
    post?: never
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/players/me/history': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get: operations['GetOnlinePlayerHistory']
    put?: never
    post?: never
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/lobbies': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get?: never
    put?: never
    post: operations['CreatePrivateLobby']
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/lobbies/join': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get?: never
    put?: never
    post: operations['JoinPrivateLobby']
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/lobbies/{lobbyId}/spectate/{code}': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get: operations['GetSpectatorState']
    put?: never
    post?: never
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/categories': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    /** List category metadata, optionally filtered by difficulty. */
    get: operations['ListCategories']
    put?: never
    post?: never
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/categories/{categoryId}': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    /** Get category metadata without accepted answers or aliases. */
    get: operations['GetCategory']
    put?: never
    post?: never
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/daily': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get: operations['GetDailyChallenge']
    put?: never
    post?: never
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/daily/start': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get?: never
    put?: never
    post: operations['StartDailyChallenge']
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/daily/words': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get?: never
    put?: never
    post: operations['SubmitDailyWord']
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/games/{gameId}/state': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get: operations['GetGameState']
    put?: never
    post?: never
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/games/{gameId}/events': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get: operations['WatchGameEvents']
    put?: never
    post?: never
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/accounts/register': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get?: never
    put?: never
    post: operations['RegisterPlayerAccount']
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/accounts/login': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get?: never
    put?: never
    post: operations['LoginPlayerAccount']
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/accounts/logout': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get?: never
    put?: never
    post: operations['LogoutPlayerAccount']
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/accounts/logout-all': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get?: never
    put?: never
    post: operations['LogoutAllPlayerAccountSessions']
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/accounts/reauthenticate': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get?: never
    put?: never
    post: operations['ReauthenticatePlayerAccount']
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/accounts/link-guest': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get?: never
    put?: never
    post: operations['LinkGuestToPlayerAccount']
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/accounts/recover': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get?: never
    put?: never
    post: operations['RecoverPlayerAccount']
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/accounts/recovery/start': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get?: never
    put?: never
    post: operations['BeginPlayerAccountRecovery']
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/accounts/recovery/verify': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get?: never
    put?: never
    post: operations['VerifyPlayerRecovery']
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/accounts/recovery/rotate': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get?: never
    put?: never
    post: operations['RotatePlayerRecoveryCodes']
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/accounts/password': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get?: never
    put?: never
    post: operations['ChangePlayerAccountPassword']
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/accounts/me': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get: operations['GetPlayerAccount']
    put?: never
    post?: never
    delete: operations['DeletePlayerAccount']
    options?: never
    head?: never
    patch: operations['UpdatePlayerAccount']
    trace?: never
  }
  '/api/v1/accounts/me/export': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get?: never
    put?: never
    post: operations['ExportPlayerAccount']
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/accounts/me/preferences': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get: operations['GetAccountPreferences']
    put: operations['SaveAccountPreferences']
    post?: never
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/players/me': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get: operations['GetMyPlayerProfile']
    put?: never
    post?: never
    delete?: never
    options?: never
    head?: never
    patch: operations['UpdateMyPlayerProfile']
    trace?: never
  }
  '/api/v1/players/me/matches': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get: operations['GetMyPlayerMatches']
    put?: never
    post?: never
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/players/me/matches/{matchId}': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get: operations['GetMyPlayerMatch']
    put?: never
    post?: never
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/friends': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get: operations['GetFriends']
    put?: never
    post?: never
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/friends/invites': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get: operations['GetFriendInvites']
    put?: never
    post?: never
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/friends/requests': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get?: never
    put?: never
    post: operations['SendFriendRequest']
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/friends/requests/{playerId}/accept': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get?: never
    put?: never
    post: operations['AcceptFriendRequest']
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/friends/requests/{playerId}': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get?: never
    put?: never
    post?: never
    delete: operations['RemoveFriendRequest']
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/friends/{playerId}': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get?: never
    put?: never
    post?: never
    delete: operations['RemoveFriend']
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/friends/blocks/{playerId}': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get?: never
    put: operations['BlockPlayer']
    post?: never
    delete: operations['UnblockPlayer']
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/friends/{playerId}/invites': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get?: never
    put?: never
    post: operations['InviteFriendToLobby']
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/friends/invites/{inviteId}/accept': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get?: never
    put?: never
    post: operations['AcceptFriendInvite']
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/friends/invites/{inviteId}': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get?: never
    put?: never
    post?: never
    delete: operations['DeclineFriendInvite']
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/accounts/me/sessions': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get: operations['ListMyAccountSessions']
    put?: never
    post?: never
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/accounts/me/sessions/{sessionId}': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get?: never
    put?: never
    post?: never
    delete: operations['RevokeMyAccountSession']
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/games/{gameId}/rematch': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get: operations['GetOnlineRematch']
    put?: never
    post: operations['RespondOnlineRematch']
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/matchmaking/searches': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get?: never
    put?: never
    post: operations['JoinMatchmaking']
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/matchmaking/status': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get: operations['GetMatchmakingStatus']
    put?: never
    post?: never
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/matchmaking/events': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get: operations['WatchMatchmaking']
    put?: never
    post?: never
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/matchmaking/searches/{searchId}': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get: operations['GetMatchmakingSearch']
    put?: never
    post?: never
    delete: operations['CancelMatchmaking']
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/matchmaking/searches/{searchId}/accept': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get?: never
    put?: never
    post: operations['AcceptOnlineMatch']
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/matchmaking/searches/{searchId}/decline': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get?: never
    put?: never
    post: operations['DeclineOnlineMatch']
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/lobbies/{lobbyId}': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get: operations['GetLobby']
    put?: never
    post?: never
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/lobbies/{lobbyId}/events': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get: operations['WatchLobby']
    put?: never
    post?: never
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/lobbies/{lobbyId}/settings': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get?: never
    put?: never
    post: operations['ConfigureLobby']
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/lobbies/{lobbyId}/start': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get?: never
    put?: never
    post: operations['StartLobby']
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/lobbies/{lobbyId}/rematch': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get?: never
    put?: never
    post: operations['PreparePartyRematch']
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/lobbies/{lobbyId}/ready': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get?: never
    put?: never
    post: operations['SetLobbyReady']
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/lobbies/{lobbyId}/leave': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get?: never
    put?: never
    post: operations['LeaveLobby']
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
  '/api/v1/lobbies/{lobbyId}/remove': {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    get?: never
    put?: never
    post: operations['RemoveLobbyPlayer']
    delete?: never
    options?: never
    head?: never
    patch?: never
    trace?: never
  }
}
export type webhooks = Record<string, never>
export interface components {
  schemas: {
    AcceptedFriendInviteResponse: {
      /** Format: uuid */
      lobbyId: string
      lobbyCode: string
    }
    AccountExportResponse: {
      /** Format: int32 */
      schemaVersion: number
      /** Format: date-time */
      exportedAt: string
      account: components['schemas']['AccountResponse']
      avatar: components['schemas']['PlayerAvatar']
      /** Format: date-time */
      displayNameChangedAt: null | string
      sessions: components['schemas']['AccountSessionResponse'][]
      onlineStatistics: components['schemas']['OnlineStatisticsResponse']
      partyStatistics: components['schemas']['OnlineStatisticsResponse']
      onlineMatches: components['schemas']['PlayerMatchResponse'][]
      partyMatches: components['schemas']['PlayerMatchResponse'][]
      preferences?: null | components['schemas']['PreferencesResponse']
      friends?: null | components['schemas']['FriendsExportResponse']
    }
    AccountPreferencesResponse: {
      preferences: null | components['schemas']['PreferencesResponse']
    }
    AccountResponse: {
      /** Format: uuid */
      playerId: string
      username: string
      /** Format: date-time */
      createdAt: string
      recoveryVerified: boolean
      /** Format: date-time */
      recoveryCodesExpireAt: null | string
      displayName?: null | string
    }
    AccountSessionResponse: {
      /** Format: uuid */
      id: string
      deviceLabel: null | string
      /** Format: date-time */
      createdAt: string
      /** Format: date-time */
      lastSeenAt: string
      current: boolean
    }
    AntiforgeryTokenResponse: {
      token: string
    }
    /** @enum {unknown} */
    ApiCategoryDifficulty: 'easy' | 'medium' | 'hard'
    /** @enum {unknown} */
    ApiChallengeOutcome: 'pending' | 'succeeded' | 'failed' | 'cancelled'
    /** @enum {unknown} */
    ApiEventKind: 'updated' | 'removed'
    /** @enum {unknown} */
    ApiLobbyStatus: 'waiting' | 'starting' | 'started' | 'closed' | 'completed'
    /** @enum {unknown} */
    ApiMatchEndReason: 'completed' | 'forfeit' | 'reconnectionExpired'
    /** @enum {unknown} */
    ApiMatchFormat: 'party' | 'online'
    /** @enum {unknown} */
    ApiMatchmakingStatus:
      | 'idle'
      | 'searching'
      | 'matched'
      | 'ready'
      | 'failed'
      | 'cancelled'
      | 'expired'
    ApiProblemDetails: {
      type?: null | string
      title?: null | string
      /** Format: int32 */
      status?: null | number
      detail?: null | string
      instance?: null | string
      traceId: string
      errors?: null | {
        [key: string]: string[]
      }
    }
    /** @enum {unknown} */
    ApiRematchAction: 'request' | 'accept' | 'decline'
    /** @enum {unknown} */
    ApiRematchStatus:
      'idle' | 'pending' | 'ready' | 'declined' | 'expired' | 'unavailable'
    /** @enum {unknown} */
    ApiRoundStatus:
      'categorySelection' | 'bidding' | 'challenge' | 'completed' | 'cancelled'
    /** @enum {unknown} */
    ApiSessionStatus:
      'waiting' | 'starting' | 'active' | 'completed' | 'abandoned'
    /** @enum {unknown} */
    ApiSubmissionStatus: 'accepted' | 'rejected' | 'duplicate'
    AuthPlayerResponse: {
      /** Format: uuid */
      id: string
      displayName: null | string
      avatar: components['schemas']['PlayerAvatar']
      /** Format: int32 */
      level: number
    }
    AuthStateResponse: {
      state: string
      player: null | components['schemas']['AuthPlayerResponse']
      link?: null | components['schemas']['GuestLinkResponse']
    }
    BeginRecoveryRequest: {
      username: string
      recoveryCode: string
    }
    BeginRecoveryResponse: {
      recoveryToken: string
    }
    BidResponse: {
      /** Format: uuid */
      playerId: string
      /** Format: int32 */
      wordCount: number
      /** @default false */
      risk: boolean
    }
    BlockedPlayerResponse: {
      /** Format: uuid */
      playerId: string
      displayName: string
    }
    BluffHighlightResponse: {
      categoryName: string
      /** Format: int32 */
      wordCount: number
      bidderName: string
      callerName: string
    }
    CategoryListResponse: {
      items: components['schemas']['CategoryResponse'][]
    }
    CategoryResponse: {
      id: string
      name: string
      difficulty: components['schemas']['ApiCategoryDifficulty']
    }
    ChallengeResponse: {
      /** Format: uuid */
      id: string
      /** Format: uuid */
      playerId: string
      /** Format: uuid */
      callerId: string
      /** Format: int32 */
      requiredWordCount: number
      /** Format: date-time */
      startedAt: string
      /** Format: date-time */
      deadline: string
      outcome: components['schemas']['ApiChallengeOutcome']
      /** Format: int32 */
      acceptedWordCount: number
      submissions: components['schemas']['SubmittedWordResponse'][]
    }
    ChangePasswordRequest: {
      currentPassword: string
      newPassword: string
    }
    CreateGuestRequest: Record<string, never>
    CreateLobbyRequest: {
      /** Format: uuid */
      requestId: string
      displayName: string
    }
    DailyChallengeResponse: {
      /** Format: date */
      day: string
      categoryId: string
      categoryName: string
      /** Format: int32 */
      target: number
      /** Format: date-time */
      serverTime: string
      /** Format: date-time */
      deadline: null | string
      /** Format: int32 */
      accepted: number
      finished: boolean
      words: components['schemas']['DailyWordResponse'][]
    }
    DailyWordRequest: {
      word: string
    }
    DailyWordResponse: {
      text: string
      status: components['schemas']['ApiSubmissionStatus']
    }
    DeleteAccountRequest: {
      password: string
      confirmation: string
    }
    ExportAccountRequest: {
      password?: null | string
    }
    FriendInviteResponse: {
      /** Format: uuid */
      id: string
      /** Format: uuid */
      fromPlayerId: string
      fromDisplayName: string
      fromAvatar: components['schemas']['PlayerAvatar']
      /** Format: date-time */
      expiresAt: string
    }
    FriendInvitesResponse: {
      items: components['schemas']['FriendInviteResponse'][]
    }
    FriendRequestResponse: {
      /** Format: uuid */
      playerId: string
      displayName: string
      avatar: components['schemas']['PlayerAvatar']
      /** Format: date-time */
      sentAt: string
    }
    FriendResponse: {
      /** Format: uuid */
      playerId: string
      displayName: string
      avatar: components['schemas']['PlayerAvatar']
      presence: string
      lastSeen: null | string
      /** Format: date-time */
      since: string
    }
    FriendsExportResponse: {
      friends: string[]
      incomingRequests: string[]
      outgoingRequests: string[]
      blocked: string[]
    }
    FriendsResponse: {
      friends: components['schemas']['FriendResponse'][]
      incoming: components['schemas']['FriendRequestResponse'][]
      outgoing: components['schemas']['FriendRequestResponse'][]
      blocked: components['schemas']['BlockedPlayerResponse'][]
    }
    GameActionRequest:
      | components['schemas']['GameActionRequestSelectCategoryAction']
      | components['schemas']['GameActionRequestPlaceBidAction']
      | components['schemas']['GameActionRequestSubmitSealedBidAction']
      | components['schemas']['GameActionRequestCallBluffAction']
      | components['schemas']['GameActionRequestSubmitWordAction']
      | components['schemas']['GameActionRequestLeaveMatchAction']
      | components['schemas']['GameActionRequestForfeitMatchAction']
    GameActionRequestCallBluffAction: {
      /** @enum {string} */
      type: 'callBluff'
      /** Format: uuid */
      actionId: string
      expectedVersion: string
    }
    GameActionRequestForfeitMatchAction: {
      /** @enum {string} */
      type: 'forfeitMatch'
      /** Format: uuid */
      actionId: string
      expectedVersion: string
    }
    GameActionRequestLeaveMatchAction: {
      /** @enum {string} */
      type: 'leaveMatch'
      /** Format: uuid */
      actionId: string
      expectedVersion: string
    }
    GameActionRequestPlaceBidAction: {
      /** @enum {string} */
      type: 'placeBid'
      /** Format: int32 */
      wordCount: number
      /** @default false */
      risk: boolean
      /** Format: uuid */
      actionId: string
      expectedVersion: string
    }
    GameActionRequestSelectCategoryAction: {
      /** @enum {string} */
      type: 'selectCategory'
      categoryId: string
      /** Format: uuid */
      actionId: string
      expectedVersion: string
    }
    GameActionRequestSubmitSealedBidAction: {
      /** @enum {string} */
      type: 'submitSealedBid'
      /** Format: int32 */
      wordCount: number
      /** @default false */
      risk: boolean
      /** Format: uuid */
      actionId: string
      expectedVersion: string
    }
    GameActionRequestSubmitWordAction: {
      /** @enum {string} */
      type: 'submitWord'
      word: string
      /** Format: uuid */
      actionId: string
      expectedVersion: string
    }
    GameActionResponse: {
      /** Format: uuid */
      actionId: string
      version: string
    }
    GameEventResponse: {
      /** Format: uuid */
      gameId: string
      version: string
      status: components['schemas']['ApiSessionStatus']
      kind: components['schemas']['ApiEventKind']
    }
    GamePlayerResponse: {
      /** Format: uuid */
      id: string
      displayName: string
      /** Format: int32 */
      score: number
      isConnected: boolean
      avatar: components['schemas']['PlayerAvatar']
      /** @default false */
      hasLeft: boolean
      /** Format: date-time */
      reconnectUntil?: null | string
    }
    GameRoundResponse: {
      /** Format: uuid */
      id: string
      /** Format: int32 */
      number: number
      status: components['schemas']['ApiRoundStatus']
      /** Format: uuid */
      activePlayerId: string
      category: null | components['schemas']['CategoryResponse']
      highestBid: null | components['schemas']['BidResponse']
      challenge: null | components['schemas']['ChallengeResponse']
      result?: null | components['schemas']['RoundResultResponse']
      /** Format: date-time */
      categorySelectionDeadline?: null | string
      /** @default false */
      sealedOpeningPending: boolean
      sealedBidSubmitterIds?: null | string[]
    }
    GameStateResponse: {
      /** Format: uuid */
      id: string
      status: components['schemas']['ApiSessionStatus']
      version: string
      /** Format: date-time */
      serverTime: string
      players: components['schemas']['GamePlayerResponse'][]
      round: null | components['schemas']['GameRoundResponse']
      match: components['schemas']['MatchSettingsResponse']
      result: null | components['schemas']['MatchResultResponse']
    }
    GuestIdentityResponse: {
      /** Format: uuid */
      playerId: string
    }
    GuestLinkResponse: {
      outcome: string
      intentId: null | string
    }
    JoinLobbyRequest: {
      lobbyCode: string
      displayName: string
      /** Format: uuid */
      lobbyId?: null | string
    }
    JoinMatchmakingRequest: {
      displayName: string
    }
    LeaveLobbyRequest: Record<string, never>
    LinkGuestRequest: {
      intentId: string
      confirm: boolean
    }
    LobbyPlayerResponse: {
      /** Format: uuid */
      id: string
      displayName: string
      isReady: boolean
      isConnected: boolean
      avatar: components['schemas']['PlayerAvatar']
    }
    LobbyResponse: {
      /** Format: uuid */
      id: string
      lobbyCode: string
      /** Format: uuid */
      hostPlayerId: string
      status: components['schemas']['ApiLobbyStatus']
      players: components['schemas']['LobbyPlayerResponse'][]
      /** Format: int32 */
      minimumPlayers: number
      /** Format: int32 */
      maximumPlayers: number
      /** Format: date-time */
      createdAt: string
      /** Format: date-time */
      expiresAt: string
      version: string
      settings: components['schemas']['LobbySettingsRequest']
      /** Format: uuid */
      gameId: null | string
      canStart: boolean
      /** Format: date-time */
      startsAt: null | string
      /** Format: date-time */
      serverTime: string
      lastResult: null | components['schemas']['MatchResultResponse']
      /**
       * Format: int32
       * @default 0
       */
      seriesMatchCount: number
      seriesStandings?: null | components['schemas']['SeriesStandingResponse'][]
    }
    LobbySettingsRequest: {
      /** Format: int32 */
      maximumPlayers: number
      /** Format: int32 */
      roundCount: null | number
      /** Format: int32 */
      challengeSeconds: number
      allowedDifficulties: components['schemas']['ApiCategoryDifficulty'][]
      allowedCategoryIds?: null | string[]
      /** @default false */
      sealedOpening: boolean
      /**
       * Format: int32
       * @default 1
       */
      seriesLength: number
    }
    LoginAccountRequest: {
      username: string
      password: string
      /** @default false */
      confirmDiscardGuestHistory: boolean
      /** @default false */
      rememberMe: boolean
    }
    LogoutAllRequest: {
      password?: null | string
    }
    MatchAcceptanceRequest: Record<string, never>
    MatchDetailPlayerResponse: {
      /** Format: int32 */
      seat: number
      displayName: string
      /** Format: int32 */
      score: number
      isYou: boolean
      won: boolean
      avatar: components['schemas']['PlayerAvatar']
    }
    MatchDetailPointsResponse: {
      /** Format: int32 */
      seat: number
      /** Format: int32 */
      points: number
    }
    MatchDetailRoundResponse: {
      /** Format: int32 */
      number: number
      categoryName: string
      /** Format: int32 */
      bidderSeat: null | number
      /** Format: int32 */
      bid: number
      risk: boolean
      /** Format: int32 */
      callerSeat: null | number
      outcome: components['schemas']['ApiChallengeOutcome']
      /** Format: int32 */
      acceptedWordCount: number
      words: components['schemas']['SubmittedWordResponse'][]
      points: components['schemas']['MatchDetailPointsResponse'][]
    }
    MatchmakingResponse: {
      /** Format: uuid */
      searchId: null | string
      status: components['schemas']['ApiMatchmakingStatus']
      /** Format: date-time */
      createdAt: null | string
      /** Format: date-time */
      expiresAt: null | string
      /** Format: uuid */
      matchId: null | string
      /** Format: uuid */
      gameId: null | string
      hasAccepted: boolean
    }
    MatchOpponentResponse: {
      displayName: string
      /** Format: int32 */
      score: number
    }
    MatchResultResponse: {
      /** Format: uuid */
      gameId: string
      format: components['schemas']['ApiMatchFormat']
      /** Format: int32 */
      completedRoundCount: number
      isTie: boolean
      winnerIds: string[]
      standings: components['schemas']['MatchStandingResponse'][]
      reason?: components['schemas']['ApiMatchEndReason']
      /** Format: uuid */
      forfeitedPlayerId?: null | string
      bestBluffCall?: null | components['schemas']['BluffHighlightResponse']
      rounds?: null | components['schemas']['RoundResultResponse'][]
    }
    MatchSettingsResponse: {
      format: components['schemas']['ApiMatchFormat']
      /** Format: int32 */
      roundCount: number
      /** Format: double */
      challengeSeconds?: null | number
      allowedDifficulties?:
        null | components['schemas']['ApiCategoryDifficulty'][]
      allowedCategoryIds?: null | string[]
      /** @default false */
      sealedOpening: boolean
    }
    MatchStandingResponse: {
      /** Format: uuid */
      playerId: string
      displayName: string
      /** Format: int32 */
      score: number
      /** Format: int32 */
      rank: number
    }
    OnlineHistoryMatchResponse: {
      /** Format: uuid */
      matchId: string
      /** Format: date-time */
      completedAt: string
      reason: components['schemas']['ApiMatchEndReason']
      players: components['schemas']['OnlineHistoryPlayerResponse'][]
    }
    OnlineHistoryPlayerResponse: {
      /** Format: uuid */
      playerId: string
      displayName: string
      /** Format: int32 */
      score: number
      won: boolean
      draw: boolean
      /** Format: int32 */
      successfulBluffChallenges: number
      /** Format: int32 */
      failedBluffChallenges: number
    }
    OnlineHistoryResponse: {
      items: components['schemas']['OnlineHistoryMatchResponse'][]
      /** Format: int32 */
      nextOffset: null | number
    }
    OnlineRematchRequest: {
      action: components['schemas']['ApiRematchAction']
    }
    OnlineRematchResponse: {
      /** Format: uuid */
      sourceGameId: string
      status: components['schemas']['ApiRematchStatus']
      acceptedPlayerIds: string[]
      /** Format: date-time */
      expiresAt: null | string
      /** Format: uuid */
      gameId: null | string
    }
    OnlineStatisticsResponse: {
      /** Format: int32 */
      matchesPlayed: number
      /** Format: int32 */
      wins: number
      /** Format: int32 */
      losses: number
      /** Format: int32 */
      draws: number
      /** Format: double */
      winPercentage: number
      /** Format: int32 */
      successfulBluffChallenges: number
      /** Format: int32 */
      failedBluffChallenges: number
    }
    PlayerAvatar: {
      skin: string
      hair: string
      shirt: string
      hairStyle: string
      hat: string
    }
    PlayerMatchDetailResponse: {
      /** Format: uuid */
      matchId: string
      mode: string
      result: string
      reason: components['schemas']['ApiMatchEndReason']
      /** Format: date-time */
      startedAt: null | string
      /** Format: date-time */
      finishedAt: string
      players: components['schemas']['MatchDetailPlayerResponse'][]
      rounds: null | components['schemas']['MatchDetailRoundResponse'][]
    }
    PlayerMatchesResponse: {
      items: components['schemas']['PlayerMatchResponse'][]
      nextCursor: null | string
    }
    PlayerMatchResponse: {
      /** Format: uuid */
      matchId: string
      mode: string
      /** Format: date-time */
      finishedAt: string
      result: string
      /** Format: int32 */
      score: number
      reason: components['schemas']['ApiMatchEndReason']
      opponents: components['schemas']['MatchOpponentResponse'][]
    }
    PlayerProfileResponse: {
      /** Format: uuid */
      id: string
      kind: string
      displayName: null | string
      avatar: components['schemas']['PlayerAvatar']
      /** Format: date-time */
      memberSince: null | string
      rank: components['schemas']['PlayerRankResponse']
      progression: components['schemas']['PlayerProgressionResponse']
    }
    PlayerProgressionResponse: {
      /** Format: int32 */
      level: number
      /** Format: int32 */
      xp: number
      /** Format: int32 */
      levelXp: number
      /** Format: int32 */
      nextLevelXp: null | number
    }
    PlayerRankResponse: {
      status: string
    }
    PreferencesResponse: {
      soundEffects: boolean
      vibration: boolean
      lowTimeWarning: boolean
      matchFoundNotification: boolean
      /** Format: date-time */
      updatedAt: string
      friendInvites: boolean
      inviteNotification: boolean
    }
    ReauthenticateRequest: {
      password: string
    }
    RecoverAccountRequest: {
      recoveryToken: string
      newPassword: string
    }
    RecoveryCodesResponse: {
      recoveryCodes: string[]
      /** Format: date-time */
      recoveryCodesExpireAt: null | string
    }
    RegisterAccountRequest: {
      username: string
      displayName: string
      password: string
      /** @default false */
      confirmLinkGuestHistory: boolean
    }
    RegisteredAccountResponse: {
      /** Format: uuid */
      playerId: string
      username: string
      /** Format: date-time */
      createdAt: string
      recoveryVerified: boolean
      recoveryCodes: string[]
      /** Format: date-time */
      recoveryCodesExpireAt: null | string
      displayName: string
    }
    RemoveLobbyPlayerRequest: {
      /** Format: uuid */
      playerId: string
    }
    RotateRecoveryRequest: {
      password: string
    }
    RoundPlayerScoreResponse: {
      /** Format: uuid */
      playerId: string
      /** Format: int32 */
      pointsAwarded: number
      /** Format: int32 */
      totalPoints: number
    }
    RoundResultResponse: {
      /** Format: uuid */
      roundId: string
      /** Format: int32 */
      roundNumber: number
      category: components['schemas']['CategoryResponse']
      /** Format: uuid */
      challengeId: string
      /** Format: uuid */
      bidderId: string
      /** Format: uuid */
      callerId: string
      /** Format: uuid */
      winnerId: string
      /** Format: int32 */
      requiredWordCount: number
      /** Format: int32 */
      acceptedWordCount: number
      outcome: components['schemas']['ApiChallengeOutcome']
      submissions: components['schemas']['SubmittedWordResponse'][]
      scores: components['schemas']['RoundPlayerScoreResponse'][]
      /** @default false */
      risk: boolean
      bids?: null | components['schemas']['BidResponse'][]
    }
    SendFriendInviteRequest: {
      /** Format: uuid */
      lobbyId: null | string
    }
    SendFriendRequestRequest: {
      displayName: null | string
    }
    SendFriendRequestResponse: {
      status: string
    }
    SeriesStandingResponse: {
      /** Format: uuid */
      playerId: string
      displayName: string
      /** Format: int32 */
      wins: number
      /** Format: int32 */
      totalScore: number
    }
    SetLobbyReadyRequest: {
      expectedVersion: string
      isReady: boolean
    }
    SpectatorStateResponse: {
      lobbyStatus: string
      game: null | components['schemas']['GameStateResponse']
    }
    StartLobbyRequest: {
      expectedVersion: string
    }
    SubmittedWordResponse: {
      text: string
      status: components['schemas']['ApiSubmissionStatus']
    }
    UpdateAccountRequest: {
      username: string
      currentPassword: string
    }
    UpdateLobbySettingsRequest: {
      expectedVersion: string
      settings: components['schemas']['LobbySettingsRequest']
    }
    UpdatePlayerProfileRequest: {
      displayName: string
    }
    UpdatePreferencesRequest: {
      soundEffects: null | boolean
      vibration: null | boolean
      lowTimeWarning: null | boolean
      matchFoundNotification: null | boolean
      friendInvites?: null | boolean
      inviteNotification?: null | boolean
    }
    VerifyRecoveryRequest: {
      code: string
    }
  }
  responses: never
  parameters: never
  requestBodies: never
  headers: never
  pathItems: never
}
export type $defs = Record<string, never>
export interface operations {
  SubmitGameAction: {
    parameters: {
      query?: never
      header?: never
      path: {
        gameId: string
      }
      cookie?: never
    }
    requestBody: {
      content: {
        'application/json': components['schemas']['GameActionRequest']
      }
    }
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['GameActionResponse']
        }
      }
      /** @description Bad Request */
      400: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Forbidden */
      403: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Not Found */
      404: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Conflict */
      409: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Too Many Requests */
      429: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  GetAntiforgeryToken: {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    requestBody?: never
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['AntiforgeryTokenResponse']
        }
      }
    }
  }
  EnsureGuestIdentity: {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    requestBody: {
      content: {
        'application/json': components['schemas']['CreateGuestRequest']
      }
    }
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['GuestIdentityResponse']
        }
      }
      /** @description Bad Request */
      400: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Forbidden */
      403: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Too Many Requests */
      429: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  ResetGuestSession: {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    requestBody: {
      content: {
        'application/json': components['schemas']['CreateGuestRequest']
      }
    }
    responses: {
      /** @description No Content */
      204: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Bad Request */
      400: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Forbidden */
      403: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Too Many Requests */
      429: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  GetAuthState: {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    requestBody?: never
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['AuthStateResponse']
        }
      }
      /** @description Too Many Requests */
      429: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  GetPlayerAvatar: {
    parameters: {
      query?: never
      header?: never
      path: {
        playerId: string
      }
      cookie?: never
    }
    requestBody?: never
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['PlayerAvatar']
        }
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  SetPlayerAvatar: {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    requestBody: {
      content: {
        'application/json': components['schemas']['PlayerAvatar']
      }
    }
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['PlayerAvatar']
        }
      }
      /** @description Bad Request */
      400: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Too Many Requests */
      429: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  GetOnlinePlayerStatistics: {
    parameters: {
      query?: {
        mode?: string
      }
      header?: never
      path?: never
      cookie?: never
    }
    requestBody?: never
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['OnlineStatisticsResponse']
        }
      }
      /** @description Bad Request */
      400: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  GetOnlinePlayerHistory: {
    parameters: {
      query?: {
        offset?: number
        limit?: number
      }
      header?: never
      path?: never
      cookie?: never
    }
    requestBody?: never
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['OnlineHistoryResponse']
        }
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  CreatePrivateLobby: {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    requestBody: {
      content: {
        'application/json': components['schemas']['CreateLobbyRequest']
      }
    }
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['LobbyResponse']
        }
      }
      /** @description Created */
      201: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['LobbyResponse']
        }
      }
      /** @description Bad Request */
      400: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Forbidden */
      403: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Conflict */
      409: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Too Many Requests */
      429: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  JoinPrivateLobby: {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    requestBody: {
      content: {
        'application/json': components['schemas']['JoinLobbyRequest']
      }
    }
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['LobbyResponse']
        }
      }
      /** @description Bad Request */
      400: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Forbidden */
      403: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Not Found */
      404: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Conflict */
      409: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Too Many Requests */
      429: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  GetSpectatorState: {
    parameters: {
      query?: never
      header?: never
      path: {
        lobbyId: string
        code: string
      }
      cookie?: never
    }
    requestBody?: never
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['SpectatorStateResponse']
        }
      }
      /** @description Not Found */
      404: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Too Many Requests */
      429: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  ListCategories: {
    parameters: {
      query?: {
        difficulty?: string
      }
      header?: never
      path?: never
      cookie?: never
    }
    requestBody?: never
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['CategoryListResponse']
        }
      }
      /** @description Bad Request */
      400: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/problem+json': components['schemas']['ApiProblemDetails']
        }
      }
      /** @description Internal Server Error */
      500: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/problem+json': components['schemas']['ApiProblemDetails']
        }
      }
    }
  }
  GetCategory: {
    parameters: {
      query?: never
      header?: never
      path: {
        categoryId: string
      }
      cookie?: never
    }
    requestBody?: never
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['CategoryResponse']
        }
      }
      /** @description Not Found */
      404: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/problem+json': components['schemas']['ApiProblemDetails']
        }
      }
      /** @description Internal Server Error */
      500: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/problem+json': components['schemas']['ApiProblemDetails']
        }
      }
    }
  }
  GetDailyChallenge: {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    requestBody?: never
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['DailyChallengeResponse']
        }
      }
    }
  }
  StartDailyChallenge: {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    requestBody?: never
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['DailyChallengeResponse']
        }
      }
    }
  }
  SubmitDailyWord: {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    requestBody: {
      content: {
        'application/json': components['schemas']['DailyWordRequest']
      }
    }
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['DailyChallengeResponse']
        }
      }
      /** @description Bad Request */
      400: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/problem+json': components['schemas']['ApiProblemDetails']
        }
      }
    }
  }
  GetGameState: {
    parameters: {
      query?: never
      header?: never
      path: {
        gameId: string
      }
      cookie?: never
    }
    requestBody?: never
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['GameStateResponse']
        }
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Not Found */
      404: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  WatchGameEvents: {
    parameters: {
      query?: never
      header?: never
      path: {
        gameId: string
      }
      cookie?: never
    }
    requestBody?: never
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'text/event-stream': components['schemas']['GameEventResponse']
        }
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Not Found */
      404: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  RegisterPlayerAccount: {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    requestBody: {
      content: {
        'application/json': components['schemas']['RegisterAccountRequest']
      }
    }
    responses: {
      /** @description Created */
      201: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['RegisteredAccountResponse']
        }
      }
      /** @description Bad Request */
      400: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Conflict */
      409: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Too Many Requests */
      429: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  LoginPlayerAccount: {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    requestBody: {
      content: {
        'application/json': components['schemas']['LoginAccountRequest']
      }
    }
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['AuthStateResponse']
        }
      }
      /** @description Bad Request */
      400: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Conflict */
      409: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Too Many Requests */
      429: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  LogoutPlayerAccount: {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    requestBody?: never
    responses: {
      /** @description No Content */
      204: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  LogoutAllPlayerAccountSessions: {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    requestBody: {
      content: {
        'application/json': components['schemas']['LogoutAllRequest']
      }
    }
    responses: {
      /** @description No Content */
      204: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  ReauthenticatePlayerAccount: {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    requestBody: {
      content: {
        'application/json': components['schemas']['ReauthenticateRequest']
      }
    }
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['AuthStateResponse']
        }
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Forbidden */
      403: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Too Many Requests */
      429: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  LinkGuestToPlayerAccount: {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    requestBody: {
      content: {
        'application/json': components['schemas']['LinkGuestRequest']
      }
    }
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['AuthStateResponse']
        }
      }
      /** @description Bad Request */
      400: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Forbidden */
      403: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Not Found */
      404: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Conflict */
      409: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Too Many Requests */
      429: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  RecoverPlayerAccount: {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    requestBody: {
      content: {
        'application/json': components['schemas']['RecoverAccountRequest']
      }
    }
    responses: {
      /** @description No Content */
      204: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Bad Request */
      400: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Too Many Requests */
      429: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  BeginPlayerAccountRecovery: {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    requestBody: {
      content: {
        'application/json': components['schemas']['BeginRecoveryRequest']
      }
    }
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['BeginRecoveryResponse']
        }
      }
      /** @description Too Many Requests */
      429: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  VerifyPlayerRecovery: {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    requestBody: {
      content: {
        'application/json': components['schemas']['VerifyRecoveryRequest']
      }
    }
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['AccountResponse']
        }
      }
      /** @description Bad Request */
      400: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  RotatePlayerRecoveryCodes: {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    requestBody: {
      content: {
        'application/json': components['schemas']['RotateRecoveryRequest']
      }
    }
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['RecoveryCodesResponse']
        }
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  ChangePlayerAccountPassword: {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    requestBody: {
      content: {
        'application/json': components['schemas']['ChangePasswordRequest']
      }
    }
    responses: {
      /** @description No Content */
      204: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Bad Request */
      400: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  GetPlayerAccount: {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    requestBody?: never
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['AccountResponse']
        }
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  DeletePlayerAccount: {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    requestBody: {
      content: {
        'application/json': components['schemas']['DeleteAccountRequest']
      }
    }
    responses: {
      /** @description No Content */
      204: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Bad Request */
      400: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Conflict */
      409: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  UpdatePlayerAccount: {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    requestBody: {
      content: {
        'application/json': components['schemas']['UpdateAccountRequest']
      }
    }
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['AccountResponse']
        }
      }
      /** @description Bad Request */
      400: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Conflict */
      409: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  ExportPlayerAccount: {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    requestBody: {
      content: {
        'application/json': components['schemas']['ExportAccountRequest']
      }
    }
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['AccountExportResponse']
        }
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Too Many Requests */
      429: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  GetAccountPreferences: {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    requestBody?: never
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['AccountPreferencesResponse']
        }
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  SaveAccountPreferences: {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    requestBody: {
      content: {
        'application/json': components['schemas']['UpdatePreferencesRequest']
      }
    }
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['AccountPreferencesResponse']
        }
      }
      /** @description Bad Request */
      400: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Conflict */
      409: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Too Many Requests */
      429: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  GetMyPlayerProfile: {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    requestBody?: never
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['PlayerProfileResponse']
        }
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Too Many Requests */
      429: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  UpdateMyPlayerProfile: {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    requestBody: {
      content: {
        'application/json': components['schemas']['UpdatePlayerProfileRequest']
      }
    }
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['PlayerProfileResponse']
        }
      }
      /** @description Bad Request */
      400: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Conflict */
      409: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Too Many Requests */
      429: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  GetMyPlayerMatches: {
    parameters: {
      query?: {
        mode?: string
        cursor?: string
        limit?: number
      }
      header?: never
      path?: never
      cookie?: never
    }
    requestBody?: never
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['PlayerMatchesResponse']
        }
      }
      /** @description Bad Request */
      400: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Too Many Requests */
      429: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  GetMyPlayerMatch: {
    parameters: {
      query?: never
      header?: never
      path: {
        matchId: string
      }
      cookie?: never
    }
    requestBody?: never
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['PlayerMatchDetailResponse']
        }
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Not Found */
      404: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Too Many Requests */
      429: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  GetFriends: {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    requestBody?: never
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['FriendsResponse']
        }
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Forbidden */
      403: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Too Many Requests */
      429: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  GetFriendInvites: {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    requestBody?: never
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['FriendInvitesResponse']
        }
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Forbidden */
      403: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Too Many Requests */
      429: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  SendFriendRequest: {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    requestBody: {
      content: {
        'application/json': components['schemas']['SendFriendRequestRequest']
      }
    }
    responses: {
      /** @description Accepted */
      202: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['SendFriendRequestResponse']
        }
      }
      /** @description Bad Request */
      400: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Forbidden */
      403: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Conflict */
      409: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Too Many Requests */
      429: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  AcceptFriendRequest: {
    parameters: {
      query?: never
      header?: never
      path: {
        playerId: string
      }
      cookie?: never
    }
    requestBody?: never
    responses: {
      /** @description No Content */
      204: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Forbidden */
      403: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Not Found */
      404: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Too Many Requests */
      429: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  RemoveFriendRequest: {
    parameters: {
      query?: never
      header?: never
      path: {
        playerId: string
      }
      cookie?: never
    }
    requestBody?: never
    responses: {
      /** @description No Content */
      204: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Forbidden */
      403: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Not Found */
      404: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Too Many Requests */
      429: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  RemoveFriend: {
    parameters: {
      query?: never
      header?: never
      path: {
        playerId: string
      }
      cookie?: never
    }
    requestBody?: never
    responses: {
      /** @description No Content */
      204: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Forbidden */
      403: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Not Found */
      404: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Too Many Requests */
      429: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  BlockPlayer: {
    parameters: {
      query?: never
      header?: never
      path: {
        playerId: string
      }
      cookie?: never
    }
    requestBody?: never
    responses: {
      /** @description No Content */
      204: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Forbidden */
      403: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Not Found */
      404: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Too Many Requests */
      429: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  UnblockPlayer: {
    parameters: {
      query?: never
      header?: never
      path: {
        playerId: string
      }
      cookie?: never
    }
    requestBody?: never
    responses: {
      /** @description No Content */
      204: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Forbidden */
      403: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Not Found */
      404: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Too Many Requests */
      429: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  InviteFriendToLobby: {
    parameters: {
      query?: never
      header?: never
      path: {
        playerId: string
      }
      cookie?: never
    }
    requestBody: {
      content: {
        'application/json': components['schemas']['SendFriendInviteRequest']
      }
    }
    responses: {
      /** @description No Content */
      204: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Bad Request */
      400: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Forbidden */
      403: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Not Found */
      404: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Conflict */
      409: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Too Many Requests */
      429: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  AcceptFriendInvite: {
    parameters: {
      query?: never
      header?: never
      path: {
        inviteId: string
      }
      cookie?: never
    }
    requestBody?: never
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['AcceptedFriendInviteResponse']
        }
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Forbidden */
      403: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Not Found */
      404: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Too Many Requests */
      429: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  DeclineFriendInvite: {
    parameters: {
      query?: never
      header?: never
      path: {
        inviteId: string
      }
      cookie?: never
    }
    requestBody?: never
    responses: {
      /** @description No Content */
      204: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Forbidden */
      403: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Not Found */
      404: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Too Many Requests */
      429: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  ListMyAccountSessions: {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    requestBody?: never
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['AccountSessionResponse'][]
        }
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Too Many Requests */
      429: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  RevokeMyAccountSession: {
    parameters: {
      query?: never
      header?: never
      path: {
        sessionId: string
      }
      cookie?: never
    }
    requestBody?: never
    responses: {
      /** @description No Content */
      204: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Bad Request */
      400: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Not Found */
      404: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Too Many Requests */
      429: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  GetOnlineRematch: {
    parameters: {
      query?: never
      header?: never
      path: {
        gameId: string
      }
      cookie?: never
    }
    requestBody?: never
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['OnlineRematchResponse']
        }
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Not Found */
      404: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Conflict */
      409: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Too Many Requests */
      429: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  RespondOnlineRematch: {
    parameters: {
      query?: never
      header?: never
      path: {
        gameId: string
      }
      cookie?: never
    }
    requestBody: {
      content: {
        'application/json': components['schemas']['OnlineRematchRequest']
      }
    }
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['OnlineRematchResponse']
        }
      }
      /** @description Bad Request */
      400: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Forbidden */
      403: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Not Found */
      404: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Conflict */
      409: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Too Many Requests */
      429: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  JoinMatchmaking: {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    requestBody: {
      content: {
        'application/json': components['schemas']['JoinMatchmakingRequest']
      }
    }
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['MatchmakingResponse']
        }
      }
      /** @description Bad Request */
      400: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Forbidden */
      403: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Conflict */
      409: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Too Many Requests */
      429: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  GetMatchmakingStatus: {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    requestBody?: never
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['MatchmakingResponse']
        }
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Too Many Requests */
      429: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  WatchMatchmaking: {
    parameters: {
      query?: never
      header?: never
      path?: never
      cookie?: never
    }
    requestBody?: never
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'text/event-stream': components['schemas']['MatchmakingResponse']
        }
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Too Many Requests */
      429: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  GetMatchmakingSearch: {
    parameters: {
      query?: never
      header?: never
      path: {
        searchId: string
      }
      cookie?: never
    }
    requestBody?: never
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['MatchmakingResponse']
        }
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Not Found */
      404: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Too Many Requests */
      429: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  CancelMatchmaking: {
    parameters: {
      query?: never
      header?: never
      path: {
        searchId: string
      }
      cookie?: never
    }
    requestBody?: never
    responses: {
      /** @description No Content */
      204: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Forbidden */
      403: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Not Found */
      404: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Conflict */
      409: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Too Many Requests */
      429: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  AcceptOnlineMatch: {
    parameters: {
      query?: never
      header?: never
      path: {
        searchId: string
      }
      cookie?: never
    }
    requestBody: {
      content: {
        'application/json': components['schemas']['MatchAcceptanceRequest']
      }
    }
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['MatchmakingResponse']
        }
      }
      /** @description Bad Request */
      400: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Forbidden */
      403: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Not Found */
      404: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Conflict */
      409: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Too Many Requests */
      429: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  DeclineOnlineMatch: {
    parameters: {
      query?: never
      header?: never
      path: {
        searchId: string
      }
      cookie?: never
    }
    requestBody: {
      content: {
        'application/json': components['schemas']['MatchAcceptanceRequest']
      }
    }
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['MatchmakingResponse']
        }
      }
      /** @description Bad Request */
      400: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Forbidden */
      403: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Not Found */
      404: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Conflict */
      409: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Too Many Requests */
      429: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  GetLobby: {
    parameters: {
      query?: never
      header?: never
      path: {
        lobbyId: string
      }
      cookie?: never
    }
    requestBody?: never
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['LobbyResponse']
        }
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Not Found */
      404: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  WatchLobby: {
    parameters: {
      query?: never
      header?: never
      path: {
        lobbyId: string
      }
      cookie?: never
    }
    requestBody?: never
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'text/event-stream': components['schemas']['LobbyResponse']
        }
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Not Found */
      404: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  ConfigureLobby: {
    parameters: {
      query?: never
      header?: never
      path: {
        lobbyId: string
      }
      cookie?: never
    }
    requestBody: {
      content: {
        'application/json': components['schemas']['UpdateLobbySettingsRequest']
      }
    }
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['LobbyResponse']
        }
      }
      /** @description Bad Request */
      400: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Forbidden */
      403: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Not Found */
      404: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Conflict */
      409: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  StartLobby: {
    parameters: {
      query?: never
      header?: never
      path: {
        lobbyId: string
      }
      cookie?: never
    }
    requestBody: {
      content: {
        'application/json': components['schemas']['StartLobbyRequest']
      }
    }
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['LobbyResponse']
        }
      }
      /** @description Bad Request */
      400: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Forbidden */
      403: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Not Found */
      404: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Conflict */
      409: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  PreparePartyRematch: {
    parameters: {
      query?: never
      header?: never
      path: {
        lobbyId: string
      }
      cookie?: never
    }
    requestBody: {
      content: {
        'application/json': components['schemas']['StartLobbyRequest']
      }
    }
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['LobbyResponse']
        }
      }
      /** @description Bad Request */
      400: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Forbidden */
      403: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Not Found */
      404: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Conflict */
      409: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  SetLobbyReady: {
    parameters: {
      query?: never
      header?: never
      path: {
        lobbyId: string
      }
      cookie?: never
    }
    requestBody: {
      content: {
        'application/json': components['schemas']['SetLobbyReadyRequest']
      }
    }
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['LobbyResponse']
        }
      }
      /** @description Bad Request */
      400: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Forbidden */
      403: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Not Found */
      404: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Conflict */
      409: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  LeaveLobby: {
    parameters: {
      query?: never
      header?: never
      path: {
        lobbyId: string
      }
      cookie?: never
    }
    requestBody: {
      content: {
        'application/json': components['schemas']['LeaveLobbyRequest']
      }
    }
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['LobbyResponse']
        }
      }
      /** @description Bad Request */
      400: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Forbidden */
      403: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Not Found */
      404: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Conflict */
      409: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
  RemoveLobbyPlayer: {
    parameters: {
      query?: never
      header?: never
      path: {
        lobbyId: string
      }
      cookie?: never
    }
    requestBody: {
      content: {
        'application/json': components['schemas']['RemoveLobbyPlayerRequest']
      }
    }
    responses: {
      /** @description OK */
      200: {
        headers: {
          [name: string]: unknown
        }
        content: {
          'application/json': components['schemas']['LobbyResponse']
        }
      }
      /** @description Bad Request */
      400: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Unauthorized */
      401: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Forbidden */
      403: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Not Found */
      404: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
      /** @description Conflict */
      409: {
        headers: {
          [name: string]: unknown
        }
        content?: never
      }
    }
  }
}
