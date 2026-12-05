import { useState } from 'react'
import { apiErrorMessage } from '../../services/api/client.ts'
import { playersApi } from '../../services/api/players.ts'

// player-identity.md §2: the public name. The server enforces the naming policy, uniqueness and the 30-day cooldown.
export function DisplayNameSettings({
  displayName,
  onUpdated,
}: {
  displayName: string
  onUpdated: (displayName: string) => void
}) {
  const [value, setValue] = useState(displayName)
  const [busy, setBusy] = useState(false)
  const [message, setMessage] = useState('')
  const [messageIsError, setMessageIsError] = useState(false)
  async function save(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setBusy(true)
    setMessage('')
    setMessageIsError(false)
    try {
      const profile = await playersApi.updateDisplayName(value.trim())
      onUpdated(profile.displayName ?? value.trim())
      setMessage('Display name updated.')
    } catch (failure) {
      setMessageIsError(true)
      setMessage(
        apiErrorMessage(failure, 'Unable to update your display name.'),
      )
    } finally {
      setBusy(false)
    }
  }
  return (
    <form onSubmit={(event) => void save(event)}>
      <label htmlFor="settings-display-name">Display name</label>
      <p className="account-hint" id="settings-display-name-hint">
        Shown to other players. You can change it once every 30 days (freely
        during your first day).
      </p>
      <input
        id="settings-display-name"
        aria-describedby="settings-display-name-hint"
        value={value}
        required
        minLength={3}
        maxLength={20}
        autoComplete="nickname"
        disabled={busy}
        onChange={(event) => setValue(event.target.value)}
      />
      <button type="submit" disabled={busy}>
        Save display name
      </button>
      {message && <p role={messageIsError ? 'alert' : 'status'}>{message}</p>}
    </form>
  )
}
