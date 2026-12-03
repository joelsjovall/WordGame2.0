import { useState, type FormEvent } from 'react'
import { Link } from 'react-router'
import { apiErrorMessage } from '../services/api/client.ts'
import { accountsApi } from '../services/api/accounts.ts'
import '../features/account/account.css'

export function RecoverAccountPage() {
  const [username, setUsername] = useState('')
  const [recoveryCode, setRecoveryCode] = useState('')
  const [newPassword, setNewPassword] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [complete, setComplete] = useState(false)

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (busy) return
    setBusy(true)
    setError('')
    try {
      await accountsApi.recover(
        username.trim(),
        recoveryCode.trim(),
        newPassword,
      )
      setRecoveryCode('')
      setNewPassword('')
      setComplete(true)
    } catch (failure) {
      setError(
        apiErrorMessage(
          failure,
          'Recovery failed. Check your code and try again.',
        ),
      )
    } finally {
      setBusy(false)
    }
  }

  return (
    <main className="page account-page">
      <Link className="account-back" to="/account/login">
        ← Back to login
      </Link>
      <div className="account-heading">
        <p className="eyebrow">Account access</p>
        <h1>Recover your account</h1>
        <p>
          Use one of the recovery codes you saved when creating your account.
          Each code works once.
        </p>
      </div>
      <section className="wg-card account-card" aria-label="Account recovery">
        {complete ? (
          <>
            <h2>Recovery request received</h2>
            <p>
              If the details were valid, your password was updated. Try signing
              in with the new password. Then replace and verify your recovery
              codes in Account settings.
            </p>
            <div className="account-actions">
              <Link
                className="wg-button"
                data-variant="primary"
                to="/account/login"
              >
                Log in
              </Link>
              <button
                type="button"
                className="account-secondary"
                onClick={() => setComplete(false)}
              >
                Try another code
              </button>
            </div>
          </>
        ) : (
          <>
            <h2>Set a new password</h2>
            {error && (
              <p className="account-error" role="alert">
                {error}
              </p>
            )}
            <form onSubmit={(event) => void submit(event)}>
              <label htmlFor="recovery-username">Username</label>
              <input
                id="recovery-username"
                autoComplete="username"
                required
                maxLength={24}
                value={username}
                disabled={busy}
                onChange={(event) => setUsername(event.target.value)}
              />
              <label htmlFor="recovery-code">Recovery code</label>
              <input
                id="recovery-code"
                autoComplete="off"
                required
                value={recoveryCode}
                disabled={busy}
                onChange={(event) => setRecoveryCode(event.target.value)}
              />
              <label htmlFor="recovery-password">New password</label>
              <input
                id="recovery-password"
                type="password"
                autoComplete="new-password"
                required
                minLength={12}
                maxLength={128}
                value={newPassword}
                disabled={busy}
                onChange={(event) => setNewPassword(event.target.value)}
              />
              <button type="submit" disabled={busy} aria-busy={busy}>
                {busy ? 'Please wait…' : 'Recover account'}
              </button>
            </form>
            <p className="account-note">
              If both your password and recovery codes are lost, this account
              cannot currently be recovered.
            </p>
          </>
        )}
      </section>
    </main>
  )
}
