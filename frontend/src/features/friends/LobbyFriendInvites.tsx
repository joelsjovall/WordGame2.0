import { useEffect, useState } from 'react'
import { Button } from '../../components/ui.tsx'
import { apiErrorMessage } from '../../services/api/client.ts'
import {
  friendsApi,
  presenceLabel,
  type Friend,
} from '../../services/api/friends.ts'
import { useAuthState } from '../../services/auth/auth.ts'
import './friends.css'

// F066: signed-in players can invite friends to a waiting Party lobby. Guests keep codes and links only.
export function LobbyFriendInvites({
  lobbyId,
  memberIds,
}: {
  lobbyId: string
  memberIds: string[]
}) {
  const signedIn = useAuthState() === 'authenticated'
  const [friends, setFriends] = useState<Friend[] | null>(null)
  const [invited, setInvited] = useState<Record<string, boolean>>({})
  const [status, setStatus] = useState('')
  const [busy, setBusy] = useState(false)

  useEffect(() => {
    if (!signedIn) return
    const controller = new AbortController()
    friendsApi
      .list(controller.signal)
      .then((view) => setFriends(view.friends))
      .catch(() => {
        if (!controller.signal.aborted) setFriends([])
      })
    return () => controller.abort()
  }, [signedIn])

  if (!signedIn || !friends || friends.length === 0) return null
  const available = friends.filter(
    (friend) => !memberIds.includes(friend.playerId),
  )
  if (available.length === 0) return null

  async function invite(friend: Friend) {
    setBusy(true)
    setStatus('')
    try {
      await friendsApi.invite(friend.playerId, lobbyId)
      setInvited((previous) => ({ ...previous, [friend.playerId]: true }))
      setStatus(`Invite sent to ${friend.displayName}.`)
    } catch (failure) {
      setStatus(apiErrorMessage(failure, 'The invite could not be sent.'))
    } finally {
      setBusy(false)
    }
  }

  return (
    <section
      className="lobby-card friends-panel"
      aria-labelledby="lobby-friends-heading"
    >
      <h2 id="lobby-friends-heading">Invite your friends</h2>
      <ul className="friends-list">
        {available.map((friend) => (
          <li key={friend.playerId} data-presence={friend.presence}>
            <span className="friends-name">
              {friend.displayName}
              <span className="friends-presence">{presenceLabel(friend)}</span>
            </span>
            <Button
              variant="pink"
              disabled={busy}
              aria-label={`Invite ${friend.displayName}`}
              onClick={() => void invite(friend)}
            >
              {invited[friend.playerId] ? 'Invite again' : 'Invite'}
            </Button>
          </li>
        ))}
      </ul>
      <p role="status" className="friends-status">
        {status}
      </p>
    </section>
  )
}
