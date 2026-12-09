import type { components } from './generated.ts'
import { apiClient } from './client.ts'

// F066: accounts only. Every other player is addressed by an id from the caller's own friends list.
export type FriendsView = components['schemas']['FriendsResponse']
export type Friend = FriendsView['friends'][number]
export type FriendInvite = components['schemas']['FriendInviteResponse']

const options = { credentials: 'include' as const, cache: 'no-store' as const }
const id = (value: string) => encodeURIComponent(value)

export const friendsApi = {
  list(signal?: AbortSignal): Promise<FriendsView> {
    return apiClient.request('/api/v1/friends', {
      ...options,
      ...(signal ? { signal } : {}),
    })
  },
  // "pending" is also the answer for names that do not exist.
  async send(displayName: string): Promise<'pending' | 'friends'> {
    const response: { status: 'pending' | 'friends' } = await apiClient.request(
      '/api/v1/friends/requests',
      {
        ...options,
        method: 'POST',
        body: { displayName },
      },
    )
    return response.status
  },
  accept(playerId: string): Promise<void> {
    return apiClient.request(
      `/api/v1/friends/requests/${id(playerId)}/accept`,
      {
        ...options,
        method: 'POST',
      },
    )
  },
  removeRequest(playerId: string): Promise<void> {
    return apiClient.request(`/api/v1/friends/requests/${id(playerId)}`, {
      ...options,
      method: 'DELETE',
    })
  },
  remove(playerId: string): Promise<void> {
    return apiClient.request(`/api/v1/friends/${id(playerId)}`, {
      ...options,
      method: 'DELETE',
    })
  },
  block(playerId: string): Promise<void> {
    return apiClient.request(`/api/v1/friends/blocks/${id(playerId)}`, {
      ...options,
      method: 'PUT',
    })
  },
  unblock(playerId: string): Promise<void> {
    return apiClient.request(`/api/v1/friends/blocks/${id(playerId)}`, {
      ...options,
      method: 'DELETE',
    })
  },
  invite(playerId: string, lobbyId: string): Promise<void> {
    return apiClient.request(`/api/v1/friends/${id(playerId)}/invites`, {
      ...options,
      method: 'POST',
      body: { lobbyId },
    })
  },
  async invites(signal?: AbortSignal): Promise<FriendInvite[]> {
    const response: { items: FriendInvite[] } = await apiClient.request(
      '/api/v1/friends/invites',
      { ...options, ...(signal ? { signal } : {}) },
    )
    return response.items
  },
  acceptInvite(
    inviteId: string,
  ): Promise<{ lobbyId: string; lobbyCode: string }> {
    return apiClient.request(`/api/v1/friends/invites/${id(inviteId)}/accept`, {
      ...options,
      method: 'POST',
    })
  },
  declineInvite(inviteId: string): Promise<void> {
    return apiClient.request(`/api/v1/friends/invites/${id(inviteId)}`, {
      ...options,
      method: 'DELETE',
    })
  },
}

export function presenceLabel(friend: Friend) {
  if (friend.presence === 'online') return 'Online'
  if (friend.presence === 'inMatch') return 'In a match'
  const seen = { today: 'today', thisWeek: 'this week', earlier: 'a while ago' }
  return friend.lastSeen && friend.lastSeen in seen
    ? `Offline · last seen ${seen[friend.lastSeen as keyof typeof seen]}`
    : 'Offline'
}
