import { useEffect, useState } from 'react'
import { PixelAvatar } from './PixelAvatar.tsx'
import { avatarApi, type Avatar } from './avatar.ts'

export function PlayerAvatar({
  playerId,
  name,
  size,
}: {
  playerId: string
  name?: string
  size?: number
}) {
  const [avatar, setAvatar] = useState<Avatar>()
  useEffect(() => {
    let active = true
    const refresh = () => {
      void avatarApi
        .get(playerId)
        .then((value) => {
          if (active) setAvatar(value)
        })
        .catch(() => {})
    }
    refresh()
    const timer = window.setInterval(refresh, 10000)
    window.addEventListener('wordgame:avatar-updated', refresh)
    return () => {
      active = false
      window.clearInterval(timer)
      window.removeEventListener('wordgame:avatar-updated', refresh)
    }
  }, [playerId])
  return (
    <PixelAvatar
      avatar={avatar}
      name={name}
      {...(size === undefined ? {} : { size })}
    />
  )
}
