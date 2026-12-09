import { useEffect, useState, type FormEvent } from 'react'
import { useNavigate } from 'react-router'
import { Button, TextField } from '../../components/ui.tsx'
import { PixelAvatar } from '../avatar/PixelAvatar.tsx'
import { apiErrorMessage } from '../../services/api/client.ts'
import {
  friendsApi,
  presenceLabel,
  type FriendsView,
} from '../../services/api/friends.ts'
import { lobbiesApi } from '../../services/api/lobbies.ts'
import './friends.css'

// F066: the profile's Friends tab (accounts only). All state comes from the server after each change.
export function FriendsPanel({ displayName }: { displayName: string }) {
  const navigate = useNavigate()
  const [view, setView] = useState<FriendsView | null>(null)
  const [name, setName] = useState('')
  const [status, setStatus] = useState('')
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)

  async function reload() {
    setView(await friendsApi.list())
  }

  useEffect(() => {
    const controller = new AbortController()
    friendsApi
      .list(controller.signal)
      .then(setView)
      .catch((failure: unknown) => {
        if (!controller.signal.aborted)
          setError(apiErrorMessage(failure, 'Unable to load your friends.'))
      })
    return () => controller.abort()
  }, [])

  async function act(action: () => Promise<string | void>, done: string) {
    setBusy(true)
    setError('')
    setStatus('')
    try {
      setStatus((await action()) ?? done)
      await reload()
    } catch (failure) {
      setError(apiErrorMessage(failure, 'That did not work. Try again.'))
    } finally {
      setBusy(false)
    }
  }

  async function add(event: FormEvent) {
    event.preventDefault()
    const target = name.trim()
    if (!target) return
    await act(async () => {
      const result = await friendsApi.send(target)
      setName('')
      if (result === 'friends') return `You and ${target} are friends.`
    }, `Request sent. If ${target} is a player, they will see it.`)
  }

  // INVITE opens a new Party lobby and invites the friend to it; more friends can be invited from the lobby.
  async function invite(playerId: string, friendName: string) {
    await act(async () => {
      const lobby = await lobbiesApi.create({
        requestId: crypto.randomUUID(),
        displayName,
      })
      await friendsApi.invite(playerId, lobby.id)
      void navigate(`/lobbies/${lobby.id}`)
    }, `Invited ${friendName}.`)
  }

  return (
    <section
      className="friends-panel"
      aria-labelledby="friends-title"
      aria-busy={busy}
    >
      <h2 id="friends-title">Friends</h2>
      <form className="friends-add" onSubmit={(event) => void add(event)}>
        <TextField
          label="Add a friend by display name"
          value={name}
          maxLength={32}
          autoComplete="off"
          onChange={(event) => setName(event.target.value)}
        />
        <Button type="submit" disabled={busy || !name.trim()}>
          Send request
        </Button>
      </form>
      <p role="status" className="friends-status">
        {status}
      </p>
      {error && (
        <p className="account-error" role="alert">
          {error}
        </p>
      )}
      {!view ? (
        !error && <p>Loading friends…</p>
      ) : (
        <>
          {view.incoming.length > 0 && (
            <section aria-labelledby="friends-incoming-title">
              <h3 id="friends-incoming-title">Friend requests</h3>
              <ul className="friends-list">
                {view.incoming.map((request) => (
                  <li key={request.playerId}>
                    <PixelAvatar avatar={request.avatar} size={40} />
                    <span className="friends-name">{request.displayName}</span>
                    <span className="friends-actions">
                      <Button
                        variant="mint"
                        disabled={busy}
                        aria-label={`Accept ${request.displayName}`}
                        onClick={() =>
                          void act(
                            () => friendsApi.accept(request.playerId),
                            `You and ${request.displayName} are now friends.`,
                          )
                        }
                      >
                        Accept
                      </Button>
                      <Button
                        variant="secondary"
                        disabled={busy}
                        aria-label={`Decline ${request.displayName}`}
                        onClick={() =>
                          void act(
                            () => friendsApi.removeRequest(request.playerId),
                            'Request declined.',
                          )
                        }
                      >
                        Decline
                      </Button>
                      <Button
                        variant="secondary"
                        disabled={busy}
                        aria-label={`Block ${request.displayName}`}
                        onClick={() =>
                          void act(
                            () => friendsApi.block(request.playerId),
                            `${request.displayName} is blocked.`,
                          )
                        }
                      >
                        Block
                      </Button>
                    </span>
                  </li>
                ))}
              </ul>
            </section>
          )}
          <section aria-labelledby="friends-list-title">
            <h3 id="friends-list-title">
              Your friends ({view.friends.length})
            </h3>
            {view.friends.length === 0 ? (
              <p>No friends yet. Add someone you have played with.</p>
            ) : (
              <ul className="friends-list">
                {view.friends.map((friend) => (
                  <li key={friend.playerId} data-presence={friend.presence}>
                    <PixelAvatar avatar={friend.avatar} size={40} />
                    <span className="friends-name">
                      {friend.displayName}
                      <span className="friends-presence">
                        {presenceLabel(friend)}
                      </span>
                    </span>
                    <span className="friends-actions">
                      <Button
                        variant="pink"
                        disabled={busy}
                        aria-label={`Invite ${friend.displayName} to a new lobby`}
                        onClick={() =>
                          void invite(friend.playerId, friend.displayName)
                        }
                      >
                        Invite
                      </Button>
                      <Button
                        variant="secondary"
                        disabled={busy}
                        aria-label={`Remove ${friend.displayName}`}
                        onClick={() =>
                          void act(
                            () => friendsApi.remove(friend.playerId),
                            `${friend.displayName} was removed.`,
                          )
                        }
                      >
                        Remove
                      </Button>
                      <Button
                        variant="secondary"
                        disabled={busy}
                        aria-label={`Block ${friend.displayName}`}
                        onClick={() =>
                          void act(
                            () => friendsApi.block(friend.playerId),
                            `${friend.displayName} is blocked.`,
                          )
                        }
                      >
                        Block
                      </Button>
                    </span>
                  </li>
                ))}
              </ul>
            )}
          </section>
          {view.outgoing.length > 0 && (
            <section aria-labelledby="friends-outgoing-title">
              <h3 id="friends-outgoing-title">Sent requests</h3>
              <ul className="friends-list">
                {view.outgoing.map((request) => (
                  <li key={request.playerId}>
                    <PixelAvatar avatar={request.avatar} size={40} />
                    <span className="friends-name">{request.displayName}</span>
                    <span className="friends-actions">
                      <Button
                        variant="secondary"
                        disabled={busy}
                        aria-label={`Cancel request to ${request.displayName}`}
                        onClick={() =>
                          void act(
                            () => friendsApi.removeRequest(request.playerId),
                            'Request cancelled.',
                          )
                        }
                      >
                        Cancel
                      </Button>
                    </span>
                  </li>
                ))}
              </ul>
            </section>
          )}
          {view.blocked.length > 0 && (
            <section aria-labelledby="friends-blocked-title">
              <h3 id="friends-blocked-title">Blocked players</h3>
              <ul className="friends-list">
                {view.blocked.map((player) => (
                  <li key={player.playerId}>
                    <span className="friends-name">{player.displayName}</span>
                    <span className="friends-actions">
                      <Button
                        variant="secondary"
                        disabled={busy}
                        aria-label={`Unblock ${player.displayName}`}
                        onClick={() =>
                          void act(
                            () => friendsApi.unblock(player.playerId),
                            `${player.displayName} is unblocked.`,
                          )
                        }
                      >
                        Unblock
                      </Button>
                    </span>
                  </li>
                ))}
              </ul>
            </section>
          )}
          <p className="account-note">
            Friends are private: only you see this list. Blocked players
            can&apos;t send you requests or invites.
          </p>
        </>
      )}
    </section>
  )
}
