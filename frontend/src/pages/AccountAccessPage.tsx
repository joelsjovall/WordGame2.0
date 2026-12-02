import { useState, type FormEvent } from 'react'
import { Link, useNavigate } from 'react-router'
import { RecoveryCodes } from '../features/account/RecoveryCodes.tsx'
import { ApiError, apiErrorMessage } from '../services/api/client.ts'
import {
  accountsApi,
  type AccountRegistration,
} from '../services/api/accounts.ts'
import { guestsApi } from '../services/api/guests.ts'
import '../features/account/account.css'

export function AccountAccessPage({ mode }: { mode: 'register' | 'login' }) {
  const navigate = useNavigate()
  const [username, setUsername] = useState('')
  const [password, setPassword] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [created, setCreated] = useState<AccountRegistration | null>(null)
  const [verificationCode, setVerificationCode] = useState('')
  const [confirmGuestLink, setConfirmGuestLink] = useState(false)
  const [guestHistoryConflict, setGuestHistoryConflict] = useState(false)
  const [confirmGuestHistory, setConfirmGuestHistory] = useState(false)
  const register = mode === 'register'

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (busy || (register && !confirmGuestLink)) return
    setBusy(true)
    setError('')
    try {
      if (register) {
        await guestsApi.ensure()
        const account = await accountsApi.register(
          username.trim(),
          password,
          confirmGuestLink,
        )
        setCreated(account)
        setPassword('')
      } else {
        await accountsApi.login(username.trim(), password, confirmGuestHistory)
        void navigate('/profile', { replace: true })
      }
    } catch (failure) {
      if (!register && failure instanceof ApiError && failure.status === 409)
        setGuestHistoryConflict(true)
      setError(
        apiErrorMessage(failure, 'Unable to access your account. Try again.'),
      )
    } finally {
      setBusy(false)
    }
  }

  async function verifyCode(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (busy || !created) return
    setBusy(true)
    setError('')
    try {
      await accountsApi.verifyRecovery(verificationCode.trim())
      setCreated({
        ...created,
        recoveryVerified: true,
        recoveryCodes: created.recoveryCodes.filter(
          (code) =>
            code.toLowerCase() !== verificationCode.trim().toLowerCase(),
        ),
      })
      setVerificationCode('')
    } catch (failure) {
      setError(apiErrorMessage(failure, 'Unable to verify that recovery code.'))
    } finally {
      setBusy(false)
    }
  }

  return (
    <main className="page account-page">
      <Link className="account-back" to="/">
        ← WordGame
      </Link>
      <div className="account-heading">
        <p className="eyebrow">Your game, your progress</p>
        <h1>
          {created
            ? 'Account created'
            : register
              ? 'Create your account'
              : 'Log in'}
        </h1>
        <p>
          Keep your Online match history and statistics across devices. An
          account is optional; you can always play as a guest.
        </p>
      </div>
      {created ? (
        <div className="wg-card account-card">
          <p>
            Welcome, {created.username}. Your current guest history is linked to
            this account.
          </p>
          <RecoveryCodes
            codes={created.recoveryCodes}
            expiresAt={created.recoveryCodesExpireAt}
          />
          {created.recoveryVerified ? (
            <>
              <p role="status">
                Recovery is verified. The code used for verification has been
                spent; remove it from any saved copy.
              </p>
              <Link className="wg-button" data-variant="primary" to="/profile">
                Open your profile
              </Link>
            </>
          ) : (
            <section aria-labelledby="verify-recovery-title">
              <h2 id="verify-recovery-title">Verify account recovery</h2>
              <p>
                Save your codes, then enter one here to confirm you have them.
                That code will be spent; keep the others safe.
              </p>
              {error && (
                <p className="account-error" role="alert">
                  {error}
                </p>
              )}
              <form onSubmit={(event) => void verifyCode(event)}>
                <label htmlFor="verify-code">One saved recovery code</label>
                <input
                  id="verify-code"
                  value={verificationCode}
                  autoComplete="off"
                  required
                  disabled={busy}
                  onChange={(event) => setVerificationCode(event.target.value)}
                />
                <button type="submit" disabled={busy} aria-busy={busy}>
                  Verify recovery code
                </button>
              </form>
            </section>
          )}
        </div>
      ) : (
        <div className="account-layout">
          <section
            className="wg-card account-card"
            aria-label={register ? 'Registration' : 'Login'}
          >
            <h2>{register ? 'Sign up' : 'Welcome back'}</h2>
            {error && (
              <p className="account-error" role="alert">
                {error}
              </p>
            )}
            <form onSubmit={(event) => void submit(event)}>
              <label htmlFor="account-username">Username</label>
              <input
                id="account-username"
                autoComplete="username"
                required
                minLength={3}
                maxLength={24}
                pattern="[A-Za-z0-9_]{3,24}"
                title="Use 3 to 24 letters, numbers, or underscores."
                value={username}
                disabled={busy}
                onChange={(event) => setUsername(event.target.value)}
              />
              <label htmlFor="account-password">Password</label>
              <input
                id="account-password"
                type="password"
                autoComplete={register ? 'new-password' : 'current-password'}
                required
                minLength={12}
                maxLength={128}
                value={password}
                disabled={busy}
                onChange={(event) => setPassword(event.target.value)}
              />
              {register ? (
                <>
                  <p className="account-note">
                    This account will keep your current guest identity and any
                    completed Online matches saved for it. Save the recovery
                    codes shown next.
                  </p>
                  <label className="account-confirmation">
                    <input
                      type="checkbox"
                      checked={confirmGuestLink}
                      required
                      disabled={busy}
                      onChange={(event) =>
                        setConfirmGuestLink(event.target.checked)
                      }
                    />
                    I want to link this guest identity and its saved Online
                    history to my new account.
                  </label>
                </>
              ) : (
                <>
                  <p className="account-note">
                    Logging in switches to your account. Any history from this
                    device&apos;s separate guest session is not merged
                    automatically.
                  </p>
                  {guestHistoryConflict && (
                    <div className="account-warning">
                      <p>
                        Logging in will end this guest session. If it has Online
                        matches, you may permanently lose access to that
                        unlinked history. An active game or matchmaking search
                        may be interrupted. You can{' '}
                        <Link to="/account/register">
                          create an account for this guest
                        </Link>{' '}
                        first.
                      </p>
                      <label className="account-confirmation">
                        <input
                          type="checkbox"
                          checked={confirmGuestHistory}
                          onChange={(event) =>
                            setConfirmGuestHistory(event.target.checked)
                          }
                        />
                        I understand this guest session will end, active play
                        may be interrupted, and unlinked history may be lost.
                      </label>
                    </div>
                  )}
                </>
              )}
              <button
                type="submit"
                disabled={
                  busy ||
                  (register && !confirmGuestLink) ||
                  (guestHistoryConflict && !confirmGuestHistory)
                }
                aria-busy={busy}
              >
                {busy ? 'Please wait…' : register ? 'Create account' : 'Log in'}
              </button>
            </form>
            <p>
              {register ? 'Already have an account?' : 'New here?'}{' '}
              <Link to={register ? '/account/login' : '/account/register'}>
                {register ? 'Log in' : 'Create an account'}
              </Link>
            </p>
            {!register && (
              <Link to="/account/recover">Use a recovery code</Link>
            )}
          </section>
          <aside className="account-aside">
            <h2>Play your way</h2>
            <p>
              Save your record, review past matches, and return on a new device.
            </p>
            <p>
              Prefer to stay a guest? <Link to="/">Go back to the game</Link>.
            </p>
          </aside>
        </div>
      )}
    </main>
  )
}
