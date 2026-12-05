import type { components } from './generated.ts'
import { apiClient } from './client.ts'
import type { OnlineStatistics } from './accounts.ts'

// GET /api/v1/players/me*: always the caller's own data, resolved from the session (no player id parameters).
export type PlayerProfile = {
  id: string
  kind: 'guest' | 'account'
  displayName: string | null
  avatar: components['schemas']['PlayerAvatar']
  memberSince: string | null
  rank: { status: 'unranked' }
  progression: components['schemas']['PlayerProgressionResponse']
}

export type MatchMode = 'online' | 'party'

export type PlayerMatch = {
  matchId: string
  mode: MatchMode
  finishedAt: string
  result: 'win' | 'loss' | 'draw'
  score: number
  reason: string
  opponents: { displayName: string; score: number }[]
}

export type PlayerMatchDetail =
  components['schemas']['PlayerMatchDetailResponse']

export type PlayerMatchesPage = {
  items: PlayerMatch[]
  nextCursor: string | null
}

const options = { credentials: 'include' as const, cache: 'no-store' as const }

export const playersApi = {
  me(signal?: AbortSignal): Promise<PlayerProfile> {
    return apiClient.request('/api/v1/players/me', {
      ...options,
      ...(signal ? { signal } : {}),
    })
  },
  updateDisplayName(displayName: string): Promise<PlayerProfile> {
    return apiClient.request('/api/v1/players/me', {
      ...options,
      method: 'PATCH',
      body: { displayName },
    })
  },
  statistics(
    signal?: AbortSignal,
    mode: MatchMode = 'online',
  ): Promise<OnlineStatistics> {
    return apiClient.request(`/api/v1/players/me/statistics?mode=${mode}`, {
      ...options,
      ...(signal ? { signal } : {}),
    })
  },
  // F063: one of the caller's own Online matches; 404 for any match they did not play.
  match(matchId: string, signal?: AbortSignal): Promise<PlayerMatchDetail> {
    return apiClient.request(
      `/api/v1/players/me/matches/${encodeURIComponent(matchId)}`,
      {
        ...options,
        ...(signal ? { signal } : {}),
      },
    )
  },
  matches(
    cursor: string | null,
    signal?: AbortSignal,
    mode: MatchMode = 'online',
  ): Promise<PlayerMatchesPage> {
    const query = cursor ? `&cursor=${encodeURIComponent(cursor)}` : ''
    return apiClient.request(
      `/api/v1/players/me/matches?mode=${mode}${query}`,
      {
        ...options,
        ...(signal ? { signal } : {}),
      },
    )
  },
}
