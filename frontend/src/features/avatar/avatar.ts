import { apiClient } from '../../services/api/client.ts'

export type Avatar = {
  color: 'mint' | 'peach' | 'lavender' | 'sky' | 'sunny' | 'rose'
  eyes: 'round' | 'happy' | 'sleepy' | 'wink'
  hair: 'short' | 'wave' | 'spiky' | 'bun' | 'none'
  mouth: 'smile' | 'grin' | 'open' | 'calm'
}

export const defaultAvatar: Avatar = {
  color: 'mint',
  eyes: 'round',
  hair: 'short',
  mouth: 'smile',
}

export const avatarApi = {
  get(playerId: string): Promise<Avatar> {
    return apiClient.request(
      `/api/v1/players/${encodeURIComponent(playerId)}/avatar`,
      {
        credentials: 'include',
      },
    )
  },
  save(avatar: Avatar): Promise<Avatar> {
    return apiClient.request('/api/v1/players/me/avatar', {
      method: 'PUT',
      credentials: 'include',
      body: avatar,
    })
  },
}
