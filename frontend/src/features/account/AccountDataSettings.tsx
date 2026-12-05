import { useState } from 'react'
import { Link } from 'react-router'
import { apiErrorMessage } from '../../services/api/client.ts'
import { accountsApi } from '../../services/api/accounts.ts'

export function AccountDataSettings({ onDeleted }: { onDeleted: () => void }) {
  const [password, setPassword] = useState('')
  const [exportPassword, setExportPassword] = useState('')
  const [confirmation, setConfirmation] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  async function exportData(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setBusy(true)
    setError('')
    try {
      const data = await accountsApi.exportData(exportPassword)
      setExportPassword('')
      const url = URL.createObjectURL(
        new Blob([JSON.stringify(data, null, 2)], { type: 'application/json' }),
      )
      const link = document.createElement('a')
      link.href = url
      link.download = 'wordgame-account-data.json'
      link.click()
      URL.revokeObjectURL(url)
    } catch (failure) {
      setError(apiErrorMessage(failure, 'Unable to export your data.'))
    } finally {
      setBusy(false)
    }
  }
  async function remove(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (confirmation !== 'DELETE') return
    setBusy(true)
    setError('')
    try {
      await accountsApi.delete(password)
      onDeleted()
    } catch (failure) {
      setError(apiErrorMessage(failure, 'Unable to delete your account.'))
    } finally {
      setBusy(false)
    }
  }
  return (
    <div className="account-settings-group">
      <details>
        <summary>Download my data</summary>
        <p>
          A JSON file with your account, sessions, statistics and Online and
          Party matches. Opponents appear by display name only. See the{' '}
          <Link to="/privacy">privacy policy</Link>.
        </p>
        <form onSubmit={(event) => void exportData(event)}>
          <label htmlFor="export-password">Current password</label>
          <input
            id="export-password"
            type="password"
            autoComplete="current-password"
            required
            value={exportPassword}
            disabled={busy}
            onChange={(event) => setExportPassword(event.target.value)}
          />
          <button type="submit" className="account-secondary" disabled={busy}>
            Download my data
          </button>
        </form>
      </details>
      <details className="account-delete">
        <summary>Delete account permanently</summary>
        <p>
          This removes account access and personal profile data. Your identity
          is anonymized in opponents&apos; retained match results. This action
          cannot be undone.
        </p>
        <form onSubmit={(event) => void remove(event)}>
          <label htmlFor="delete-password">Current password</label>
          <input
            id="delete-password"
            type="password"
            autoComplete="current-password"
            required
            value={password}
            disabled={busy}
            onChange={(event) => setPassword(event.target.value)}
          />
          <label htmlFor="delete-confirmation">Type DELETE to confirm</label>
          <input
            id="delete-confirmation"
            autoComplete="off"
            required
            value={confirmation}
            disabled={busy}
            onChange={(event) => setConfirmation(event.target.value)}
          />
          <button
            type="submit"
            data-variant="danger"
            disabled={busy || confirmation !== 'DELETE'}
          >
            Delete my account
          </button>
        </form>
      </details>
      {error && <p role="alert">{error}</p>}
    </div>
  )
}
