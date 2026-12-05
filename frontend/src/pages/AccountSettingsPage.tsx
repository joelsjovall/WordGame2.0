import { useEffect, useState } from 'react'
import { Link, useNavigate } from 'react-router'
import { AccountNameSettings } from '../features/account/AccountNameSettings.tsx'
import { AccountRecoverySettings } from '../features/account/AccountRecoverySettings.tsx'
import {
  ChangePasswordSettings,
  LogoutAllSettings,
} from '../features/account/AccountSessionSettings.tsx'
import { AccountDataSettings } from '../features/account/AccountDataSettings.tsx'
import { DisplayNameSettings } from '../features/account/DisplayNameSettings.tsx'
import { SessionList } from '../features/account/SessionList.tsx'
import { AvatarEditor } from '../features/avatar/AvatarEditor.tsx'
import { apiErrorMessage } from '../services/api/client.ts'
import { accountsApi, type AccountProfile } from '../services/api/accounts.ts'
import { authStore } from '../services/auth/auth.ts'
import '../features/account/account.css'

export function AccountSettingsPage() {
  const navigate = useNavigate()
  const [account, setAccount] = useState<AccountProfile | null>(null)
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')

  useEffect(() => {
    const controller = new AbortController()
    void accountsApi
      .current(controller.signal)
      .then(setAccount)
      .catch((failure) => {
        if (!controller.signal.aborted)
          setError(apiErrorMessage(failure, 'Unable to load account settings.'))
      })
      .finally(() => {
        if (!controller.signal.aborted) setLoading(false)
      })
    return () => controller.abort()
  }, [])

  async function logout() {
    try {
      await accountsApi.logout()
      authStore.signedOut()
      void navigate('/', { replace: true })
    } catch (failure) {
      setError(apiErrorMessage(failure, 'Unable to log out.'))
    }
  }

  return (
    <main className="page account-page account-settings">
      <Link className="account-back" to="/profile">
        ← Your profile
      </Link>
      <header className="account-heading">
        <p className="eyebrow">Your account</p>
        <h1>Account settings</h1>
        <p>
          Manage your names, password, recovery codes, sessions and private
          data.
        </p>
      </header>
      {loading && <p role="status">Loading account settings…</p>}
      {error && (
        <p className="account-error" role="alert">
          {error}
        </p>
      )}
      {!loading && !account && (
        <p>
          <Link to="/account/login">Log in</Link> to manage your account.
        </p>
      )}
      {account && (
        <>
          <section
            className="wg-card account-card"
            aria-labelledby="account-avatar-title"
          >
            <h2 id="account-avatar-title">Your character</h2>
            <p>Make a look that follows your account into future lobbies.</p>
            <AvatarEditor playerId={account.playerId} />
          </section>
          <section
            className="wg-card account-card"
            aria-labelledby="account-name-title"
          >
            <h2 id="account-name-title">Names</h2>
            <DisplayNameSettings
              displayName={account.displayName ?? ''}
              onUpdated={(displayName) => {
                setAccount({ ...account, displayName })
                void authStore.load().catch(() => undefined)
              }}
            />
            <p className="account-hint">
              Your username is private and only used to log in.
            </p>
            <AccountNameSettings account={account} onUpdated={setAccount} />
          </section>
          <section
            className="wg-card account-card"
            aria-labelledby="account-security-title"
          >
            <h2 id="account-security-title">Security and recovery</h2>
            <p>
              {account.recoveryCodesExpireAt
                ? 'These recovery codes expire. Each code can be used once.'
                : 'Saved recovery codes do not expire. Each code can be used once.'}
              {account.recoveryCodesExpireAt && (
                <>
                  {' '}
                  Your current codes expire on{' '}
                  <time dateTime={account.recoveryCodesExpireAt}>
                    {new Date(
                      account.recoveryCodesExpireAt,
                    ).toLocaleDateString()}
                  </time>
                  .
                </>
              )}{' '}
              {account.recoveryCodesExpireAt
                ? ' Replace them here before they expire.'
                : ' You can replace them here if needed.'}
              {account.recoveryVerified
                ? ' Your recovery method is verified.'
                : ' Your recovery method still needs verification.'}
            </p>
            <AccountRecoverySettings account={account} onUpdated={setAccount} />
            <ChangePasswordSettings />
            <SessionList />
            <button
              type="button"
              className="account-secondary"
              onClick={() => void logout()}
            >
              Log out
            </button>
            <LogoutAllSettings
              onDone={() => {
                authStore.signedOut()
                void navigate('/', { replace: true })
              }}
            />
          </section>
          <section
            className="wg-card account-card"
            aria-labelledby="account-privacy-title"
          >
            <h2 id="account-privacy-title">Privacy and your data</h2>
            <p>
              Your account details and full history are available only to you.
              Opponents can see shared match results in their own history. We
              store your username, display name, a password hash, recovery-code
              hashes, signed-in sessions, and completed Online and Party match
              records to keep your progress.
            </p>
            <p>
              Download your data or permanently delete this account below. Read
              the <Link to="/privacy">privacy policy</Link>.
            </p>
            <AccountDataSettings
              onDeleted={() => void navigate('/', { replace: true })}
            />
          </section>
        </>
      )}
    </main>
  )
}
