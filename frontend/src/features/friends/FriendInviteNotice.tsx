import { useEffect, useRef, useState } from 'react'
import { useNavigate } from 'react-router'
import { Button } from '../../components/ui.tsx'
import { PixelAvatar } from '../avatar/PixelAvatar.tsx'
import { apiErrorMessage } from '../../services/api/client.ts'
import { friendsApi, type FriendInvite } from '../../services/api/friends.ts'
import { useAuthState } from '../../services/auth/auth.ts'
import {
  notificationsAllowed,
  notifyFriendInvite,
} from '../../services/preferences.ts'
import './friends.css'

export const inviteCheckInterval = 15_000

// F066: in-app notice for lobby invites from friends (signed-in players only). Accepting only opens the normal
// join screen for that lobby; the player still joins with the usual checks.
export function FriendInviteNotice() {
  const signedIn = useAuthState() === 'authenticated'
  const navigate = useNavigate()
  const [invite, setInvite] = useState<FriendInvite | null>(null)
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const notified = useRef(new Set<string>())

  useEffect(() => {
    if (!signedIn) return
    const controller = new AbortController()
    const check = () => {
      // A hidden tab checks only for a player who asked to be notified.
      if (
        document.visibilityState === 'hidden' &&
        !notificationsAllowed('inviteNotification')
      )
        return
      friendsApi
        .invites(controller.signal)
        .then((items) => {
          setInvite(items[0] ?? null)
          for (const item of items) {
            if (notified.current.has(item.id)) continue
            notified.current.add(item.id)
            notifyFriendInvite(item.fromDisplayName)
          }
        })
        .catch(() => undefined)
    }
    check()
    const timer = window.setInterval(check, inviteCheckInterval)
    return () => {
      controller.abort()
      window.clearInterval(timer)
    }
  }, [signedIn])

  if (!invite || !signedIn) return null

  async function respond(accept: boolean) {
    if (!invite) return
    setBusy(true)
    setError('')
    try {
      if (accept) {
        const target = await friendsApi.acceptInvite(invite.id)
        setInvite(null)
        void navigate(
          `/join/${encodeURIComponent(target.lobbyId)}/${encodeURIComponent(target.lobbyCode)}`,
        )
      } else {
        await friendsApi.declineInvite(invite.id)
        setInvite(null)
      }
    } catch (failure) {
      // The notice stays with the reason until the next check no longer lists the invite.
      setError(apiErrorMessage(failure, 'This invite is no longer available.'))
    } finally {
      setBusy(false)
    }
  }

  return (
    <aside
      className="friend-invite-toast"
      aria-labelledby="friend-invite-title"
      aria-live="polite"
    >
      <PixelAvatar avatar={invite.fromAvatar} size={40} />
      <p id="friend-invite-title">
        <strong>{invite.fromDisplayName}</strong> invited you to a Party lobby.
      </p>
      {error && <p role="alert">{error}</p>}
      <div className="friends-actions">
        <Button
          variant="mint"
          disabled={busy}
          onClick={() => void respond(true)}
        >
          Join lobby
        </Button>
        <Button
          variant="secondary"
          disabled={busy}
          onClick={() => void respond(false)}
        >
          Decline
        </Button>
      </div>
    </aside>
  )
}
