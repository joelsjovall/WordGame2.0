import { useEffect, useState } from 'react'
import { PixelAvatar } from './PixelAvatar.tsx'
import { avatarApi, type Avatar } from './avatar.ts'

// The current player's own avatar: starts from payload data when available and reloads after the editor saves.
// Other players' avatars come with lobby, game and profile payloads, so nothing here polls.
export function PlayerAvatar({
  playerId,
  initial,
  name,
  size,
}: {
  playerId: string
  initial?: Avatar | undefined
  name?: string
  size?: number
}) {
  const [loaded, setLoaded] = useState<Avatar>()
  useEffect(() => {
    let active = true
    const refresh = () => {
      void avatarApi
        .get(playerId)
        .then((value) => {
          if (active) setLoaded(value)
        })
        .catch(() => {})
    }
    if (!initial) refresh()
    window.addEventListener('wordgame:avatar-updated', refresh)
    return () => {
      active = false
      window.removeEventListener('wordgame:avatar-updated', refresh)
    }
  }, [playerId, initial])
  return (
    <PixelAvatar
      avatar={loaded ?? initial}
      name={name}
      {...(size === undefined ? {} : { size })}
    />
  )
}
