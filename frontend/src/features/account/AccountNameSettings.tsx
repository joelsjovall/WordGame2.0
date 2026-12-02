import { useState } from 'react'
import { apiErrorMessage } from '../../services/api/client.ts'
import {
  accountsApi,
  type AccountProfile,
} from '../../services/api/accounts.ts'

export function AccountNameSettings({
  account,
  onUpdated,
}: {
  account: AccountProfile
  onUpdated: (next: AccountProfile) => void
}) {
  const [username, setUsername] = useState(account.username)
  const [password, setPassword] = useState('')
  const [busy, setBusy] = useState(false)
  const [message, setMessage] = useState('')
  const [messageIsError, setMessageIsError] = useState(false)
  async function save(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setBusy(true)
    setMessage('')
    setMessageIsError(false)
    try {
      onUpdated(await accountsApi.rename(username.trim(), password))
      setPassword('')
      setMessage('Player name updated.')
    } catch (failure) {
      setMessageIsError(true)
      setMessage(apiErrorMessage(failure, 'Unable to update your player name.'))
    } finally {
      setBusy(false)
    }
  }
  return (
    <form onSubmit={(event) => void save(event)}>
      <label htmlFor="settings-username">Username</label>
      <input
        id="settings-username"
        value={username}
        required
        minLength={3}
        maxLength={24}
        pattern="[A-Za-z0-9_]{3,24}"
        disabled={busy}
        onChange={(event) => setUsername(event.target.value)}
      />
      <label htmlFor="settings-current-password">Current password</label>
      <input
        id="settings-current-password"
        type="password"
        autoComplete="current-password"
        value={password}
        required
        disabled={busy}
        onChange={(event) => setPassword(event.target.value)}
      />
      <button type="submit" disabled={busy}>
        Save name
      </button>
      {message && <p role={messageIsError ? 'alert' : 'status'}>{message}</p>}
    </form>
  )
}
