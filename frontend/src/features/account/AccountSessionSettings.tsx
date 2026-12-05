import { useState } from 'react'
import { apiErrorMessage } from '../../services/api/client.ts'
import { accountsApi } from '../../services/api/accounts.ts'

export function ChangePasswordSettings() {
  const [currentPassword, setCurrentPassword] = useState('')
  const [newPassword, setNewPassword] = useState('')
  const [busy, setBusy] = useState(false)
  const [message, setMessage] = useState('')
  const [messageIsError, setMessageIsError] = useState(false)
  async function submit(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setBusy(true)
    setMessage('')
    setMessageIsError(false)
    try {
      await accountsApi.changePassword(currentPassword, newPassword)
      setCurrentPassword('')
      setNewPassword('')
      setMessage('Password updated. Other sessions have been signed out.')
    } catch (failure) {
      setMessageIsError(true)
      setMessage(apiErrorMessage(failure, 'Unable to change your password.'))
    } finally {
      setBusy(false)
    }
  }
  return (
    <details>
      <summary>Change password</summary>
      <form onSubmit={(event) => void submit(event)}>
        <label htmlFor="change-current-password">Current password</label>
        <input
          id="change-current-password"
          type="password"
          autoComplete="current-password"
          required
          value={currentPassword}
          disabled={busy}
          onChange={(event) => setCurrentPassword(event.target.value)}
        />
        <label htmlFor="change-new-password">New password</label>
        <input
          id="change-new-password"
          type="password"
          autoComplete="new-password"
          required
          minLength={15}
          maxLength={128}
          value={newPassword}
          disabled={busy}
          onChange={(event) => setNewPassword(event.target.value)}
        />
        <button type="submit" disabled={busy}>
          Update password
        </button>
        {message && <p role={messageIsError ? 'alert' : 'status'}>{message}</p>}
      </form>
    </details>
  )
}

export function LogoutAllSettings({ onDone }: { onDone: () => void }) {
  const [password, setPassword] = useState('')
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  async function submit(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setBusy(true)
    setError('')
    try {
      await accountsApi.logoutAll(password)
      onDone()
    } catch (failure) {
      setError(apiErrorMessage(failure, 'Unable to log out of all devices.'))
    } finally {
      setBusy(false)
    }
  }
  return (
    <details>
      <summary>Log out of all devices</summary>
      <form onSubmit={(event) => void submit(event)}>
        <label htmlFor="logout-all-password">Current password</label>
        <input
          id="logout-all-password"
          type="password"
          autoComplete="current-password"
          required
          value={password}
          disabled={busy}
          onChange={(event) => setPassword(event.target.value)}
        />
        <button type="submit" disabled={busy}>
          Log out everywhere
        </button>
        {error && <p role="alert">{error}</p>}
      </form>
    </details>
  )
}
