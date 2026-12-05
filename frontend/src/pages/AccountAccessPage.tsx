import { useState, type FormEvent } from 'react'
import { Link, useNavigate, useSearchParams } from 'react-router'
import { GuestLinkPrompt } from '../features/account/GuestLinkPrompt.tsx'
import { PasswordField } from '../features/account/PasswordField.tsx'
import { RecoveryCodes } from '../features/account/RecoveryCodes.tsx'
import { AvatarEditor } from '../features/avatar/AvatarEditor.tsx'
import { ApiError, apiErrorMessage } from '../services/api/client.ts'
import {
  accountsApi,
  type AccountRegistration,
} from '../services/api/accounts.ts'
import { guestsApi } from '../services/api/guests.ts'
import { authStore } from '../services/auth/auth.ts'
import type { GuestLinkOffer } from '../services/auth/authStore.ts'
import { safeReturnUrl } from '../services/auth/returnUrl.ts'
import '../features/account/account.css'

export function AccountAccessPage({ mode }: { mode: 'register' | 'login' }) {
  const navigate = useNavigate()
  const [searchParams] = useSearchParams()
  const returnUrl = safeReturnUrl(searchParams.get('returnUrl'))
  const [username, setUsername] = useState('')
  const [displayName, setDisplayName] = useState('')
  const [password, setPassword] = useState('')
  const [rememberMe, setRememberMe] = useState(false)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [created, setCreated] = useState<AccountRegistration | null>(null)
  const [linkOffer, setLinkOffer] = useState<GuestLinkOffer | null>(null)
  const [verificationCode, setVerificationCode] = useState('')
  const [confirmGuestLink, setConfirmGuestLink] = useState(true)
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
        const account = await accountsApi.register({
          username: username.trim(),
          displayName: displayName.trim(),
          password,
          confirmLinkGuestHistory: confirmGuestLink,
        })
        setCreated(account)
        setPassword('')
        void authStore.load().catch(() => undefined)
      } else {
        const state = await accountsApi.login({
          username: username.trim(),
          password,
          rememberMe,
          confirmDiscardGuestHistory: confirmGuestHistory,
        })
        authStore.signedIn(state)
        setPassword('')
        if (state.link) setLinkOffer(state.link)
        else void navigate(returnUrl, { replace: true })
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
          {linkOffer
            ? "You're logged in"
            : created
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
      {linkOffer ? (
        <GuestLinkPrompt
          offer={linkOffer}
          onDone={() => void navigate(returnUrl, { replace: true })}
        />
      ) : created ? (
        <div className="wg-card account-card">
          <p>
            Welcome, {created.displayName}. Your guest matches and stats now
            belong to this account. Other players see your display name; your
            username stays private and is only used to log in.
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
              <section aria-labelledby="pick-look-title">
                <h2 id="pick-look-title">Pick your look</h2>
                <p>You can change everything later in your profile.</p>
                <AvatarEditor playerId={created.playerId} compact presets />
              </section>
              <Link className="wg-button" data-variant="primary" to={returnUrl}>
                {returnUrl === '/profile' ? 'Open your profile' : "Let's play"}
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
                aria-describedby={
                  register ? 'account-username-hint' : undefined
                }
                value={username}
                disabled={busy}
                onChange={(event) => setUsername(event.target.value)}
              />
              {register && (
                <>
                  <p id="account-username-hint" className="account-hint">
                    Private: only used to log in. 3–24 letters, numbers or
                    underscores.
                  </p>
                  <label htmlFor="account-display-name">Display name</label>
                  <input
                    id="account-display-name"
                    autoComplete="nickname"
                    required
                    minLength={3}
                    maxLength={20}
                    aria-describedby="account-display-name-hint"
                    value={displayName}
                    disabled={busy}
                    onChange={(event) => setDisplayName(event.target.value)}
                  />
                  <p id="account-display-name-hint" className="account-hint">
                    Public: shown to other players. 3–20 characters.
                  </p>
                </>
              )}
              <PasswordField
                id="account-password"
                value={password}
                onChange={setPassword}
                autoComplete={register ? 'new-password' : 'current-password'}
                disabled={busy}
                showRule={register}
              />
              {register ? (
                <>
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
                    Keep my guest progress: your guest matches and stats move to
                    this account.
                  </label>
                  <p className="account-note">
                    We store your username, display name, a hashed password and
                    your game history – no email address. Save the recovery
                    codes shown next; they are the only way back in if you
                    forget your password. You can export or delete your data in
                    account settings. Read the{' '}
                    <Link to="/privacy">privacy policy</Link>.
                  </p>
                </>
              ) : (
                <>
                  <label className="account-confirmation">
                    <input
                      type="checkbox"
                      checked={rememberMe}
                      disabled={busy}
                      onChange={(event) => setRememberMe(event.target.checked)}
                    />
                    Remember me on this device
                  </label>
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
              <Link
                to={
                  (register ? '/account/login' : '/account/register') +
                  (returnUrl === '/profile'
                    ? ''
                    : `?returnUrl=${encodeURIComponent(returnUrl)}`)
                }
              >
                {register ? 'Log in' : 'Create an account'}
              </Link>
            </p>
            {!register && (
              <Link to="/account/recover">
                Forgot password? Use a recovery code
              </Link>
            )}
            <p>
              <Link to="/">Play as guest</Link> – an account is never needed to
              play.
            </p>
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
