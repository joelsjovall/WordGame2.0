import { useState } from 'react'
import { lobbyInvitationUrl, type InvitationLobby } from './invitations.ts'
import { Button } from '../../components/ui.tsx'
import { PixelIcon } from '../../components/pixel.tsx'

export function InvitationPanel({ lobby }: { lobby: InvitationLobby }) {
  const url = lobbyInvitationUrl(lobby)
  const spectatorUrl = `${window.location.origin}/spectate/${encodeURIComponent(lobby.id)}/${encodeURIComponent(lobby.lobbyCode)}`
  const [status, setStatus] = useState('')
  const [sharing, setSharing] = useState(false)

  async function copy() {
    try {
      await navigator.clipboard.writeText(url)
      setStatus('Invitation link copied.')
    } catch {
      setStatus('Copy failed. Select and copy the link above.')
    }
  }
  async function copyCode() {
    try {
      await navigator.clipboard.writeText(lobby.lobbyCode)
      setStatus('Lobby code copied.')
    } catch {
      setStatus('Copy failed. Select and copy the code above.')
    }
  }
  async function copySpectatorLink() {
    try {
      await navigator.clipboard.writeText(spectatorUrl)
      setStatus('Spectator link copied.')
    } catch {
      setStatus('Copy failed. Select and copy the spectator link below.')
    }
  }
  async function share() {
    setSharing(true)
    try {
      await navigator.share({ title: 'Join my WordGame lobby', url })
      setStatus('Invitation shared.')
    } catch (error) {
      setStatus(
        typeof error === 'object' &&
          error !== null &&
          'name' in error &&
          error.name === 'AbortError'
          ? 'Sharing cancelled.'
          : 'Sharing failed. You can copy the link instead.',
      )
    } finally {
      setSharing(false)
    }
  }
  return (
    <section
      className="lobby-card party-invite"
      aria-labelledby="invite-heading"
    >
      <h2 id="invite-heading">Invite friends</h2>
      <label htmlFor="invitation-code">Lobby code</label>
      <div className="party-code-row">
        <input
          id="invitation-code"
          className="party-code"
          value={lobby.lobbyCode}
          readOnly
          onFocus={(event) => event.currentTarget.select()}
        />
        <Button variant="white" onClick={() => void copyCode()}>
          <PixelIcon name="copy" />
          Copy code
        </Button>
      </div>
      <label htmlFor="invitation-link">Invitation link</label>
      <input
        id="invitation-link"
        value={url}
        readOnly
        onFocus={(event) => event.currentTarget.select()}
      />
      <div className="lobby-actions">
        <Button variant="pink" onClick={() => void copy()}>
          Copy invitation link
        </Button>
        {typeof navigator.share === 'function' && (
          <Button
            variant="pink"
            disabled={sharing}
            onClick={() => void share()}
          >
            Share invitation
          </Button>
        )}
      </div>
      <label htmlFor="spectator-link">Spectator link</label>
      <input
        id="spectator-link"
        value={spectatorUrl}
        readOnly
        onFocus={(event) => event.currentTarget.select()}
      />
      <p>
        Share this link with friends who want to watch without taking a player
        slot.
      </p>
      <Button variant="secondary" onClick={() => void copySpectatorLink()}>
        Copy spectator link
      </Button>
      <p role="status">{status}</p>
    </section>
  )
}
