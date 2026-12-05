import options from '../../../../shared/avatar-options.json'
import { apiClient } from '../../services/api/client.ts'
import type { components } from '../../services/api/generated.ts'

// The same allow-list the server validates against (shared/avatar-options.json).
export const avatarOptions = options
export type Avatar = components['schemas']['PlayerAvatar']

export const defaultAvatar: Avatar = {
  skin: '#F2B48C',
  hair: '#5B3A29',
  shirt: '#FF5D8F',
  hairStyle: 'short',
  hat: 'none',
}

function pick(values: readonly string[], random: () => number): string {
  return values[Math.floor(random() * values.length)] ?? values[0] ?? ''
}

export function randomAvatar(random: () => number = Math.random): Avatar {
  return {
    skin: pick(options.skin, random),
    hair: pick(options.hair, random),
    shirt: pick(options.shirt, random),
    hairStyle: pick(options.hairStyle, random),
    hat: pick(options.hat, random),
  }
}

// 12×12 pixel grid (design reference avatar.js); '.' is transparent.
export function avatarRows(avatar: Avatar): string[] {
  const rows = [
    '............',
    '............',
    '...HHHHHH...',
    '..HHHHHHHH..',
    '..HSSSSSSH..',
    '..SSESSESS..',
    '..SSSSSSSS..',
    '..SSSMMSSS..',
    '...SSSSSS...',
    '....TTTT....',
    '..TTTTTTTT..',
    '.TTTTTTTTTT.',
  ]
  if (avatar.hairStyle === 'long') {
    rows.splice(
      4,
      5,
      '.HHSSSSSSHH.',
      '.HSSESSESSH.',
      '.HSSSSSSSSH.',
      '.HSSSMMSSSH.',
      '.HHSSSSSSHH.',
    )
  }
  if (avatar.hairStyle === 'mohawk') {
    rows.splice(0, 2, '.....HH.....', '....HHHH....')
  }
  if (avatar.hat === 'cap') {
    rows.splice(1, 3, '...CCCCCC...', '..CCCCCCCC..', '..CCCCCCCCCC')
  }
  if (avatar.hat === 'crown') {
    rows.splice(0, 3, '..K..KK..K..', '..KKKKKKKK..', '..KKKKKKKK..')
  }
  return rows
}

export function avatarColor(avatar: Avatar, cell: string): string | null {
  switch (cell) {
    case 'H':
      return avatar.hair
    case 'S':
      return avatar.skin
    case 'T':
      return avatar.shirt
    case 'E':
      return '#0D0D1F'
    case 'M':
      return '#C2385B'
    case 'C':
      return '#3EE6C1'
    case 'K':
      return '#FFD23F'
    default:
      return null
  }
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
