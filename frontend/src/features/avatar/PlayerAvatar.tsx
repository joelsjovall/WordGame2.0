import { useEffect, useState } from 'react'
import { AvatarFace } from './AvatarFace.tsx'
import { avatarApi, defaultAvatar, type Avatar } from './avatar.ts'

export function PlayerAvatar({ playerId }: { playerId: string }) {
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
  return <AvatarFace avatar={avatar ?? defaultAvatar} />
}
