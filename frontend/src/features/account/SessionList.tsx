import { useEffect, useState } from 'react'
import { apiErrorMessage } from '../../services/api/client.ts'
import {
  accountsApi,
  type AccountSession,
} from '../../services/api/accounts.ts'

// authentication.md §10: the account's active sessions. Ending one signs that device out immediately.
export function SessionList() {
  const [sessions, setSessions] = useState<AccountSession[] | null>(null)
  const [busyId, setBusyId] = useState<string | null>(null)
  const [error, setError] = useState('')

  useEffect(() => {
    const controller = new AbortController()
    accountsApi
      .sessions(controller.signal)
      .then(setSessions)
      .catch((failure) => {
        if (!controller.signal.aborted)
          setError(apiErrorMessage(failure, 'Unable to load your sessions.'))
      })
    return () => controller.abort()
  }, [])

  async function revoke(id: string) {
    setBusyId(id)
    setError('')
    try {
      await accountsApi.revokeSession(id)
      setSessions(
        (previous) => previous?.filter((session) => session.id !== id) ?? null,
      )
    } catch (failure) {
      setError(apiErrorMessage(failure, 'Unable to end that session.'))
    } finally {
      setBusyId(null)
    }
  }

  return (
    <div>
      <h3 id="account-sessions-title">Signed-in devices</h3>
      {error && <p role="alert">{error}</p>}
      {sessions === null ? (
        !error && <p role="status">Loading sessions…</p>
      ) : (
        <ul className="account-session-list">
          {sessions.map((session) => (
            <li key={session.id}>
              <div>
                <strong>{session.deviceLabel ?? 'Unknown device'}</strong>
                {session.current && (
                  <span className="wg-badge">This device</span>
                )}
              </div>
              <p>
                Signed in {new Date(session.createdAt).toLocaleDateString()} ·
                Last active {new Date(session.lastSeenAt).toLocaleString()}
              </p>
              {!session.current && (
                <button
                  type="button"
                  disabled={busyId !== null}
                  aria-busy={busyId === session.id}
                  onClick={() => void revoke(session.id)}
                >
                  Sign out this device
                </button>
              )}
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}
