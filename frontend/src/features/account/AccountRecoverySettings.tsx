import { useState } from 'react'
import { RecoveryCodes } from './RecoveryCodes.tsx'
import { apiErrorMessage } from '../../services/api/client.ts'
import {
  accountsApi,
  type AccountProfile,
} from '../../services/api/accounts.ts'

export function AccountRecoverySettings({
  account,
  onUpdated,
}: {
  account: AccountProfile
  onUpdated: (next: AccountProfile) => void
}) {
  const [password, setPassword] = useState('')
  const [code, setCode] = useState('')
  const [codes, setCodes] = useState<string[] | null>(null)
  const [expiresAt, setExpiresAt] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)
  const [message, setMessage] = useState('')
  const [messageIsError, setMessageIsError] = useState(false)
  async function rotate(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setBusy(true)
    setMessage('')
    setMessageIsError(false)
    try {
      const result = await accountsApi.rotateRecovery(password)
      setCodes(result.recoveryCodes)
      setExpiresAt(result.recoveryCodesExpireAt)
      onUpdated({
        ...account,
        recoveryVerified: false,
        recoveryCodesExpireAt: result.recoveryCodesExpireAt,
      })
      setPassword('')
      setMessage('New codes created. Old recovery codes no longer work.')
    } catch (failure) {
      setMessageIsError(true)
      setMessage(apiErrorMessage(failure, 'Unable to replace recovery codes.'))
    } finally {
      setBusy(false)
    }
  }
  async function verify(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault()
    setBusy(true)
    setMessage('')
    setMessageIsError(false)
    try {
      onUpdated(await accountsApi.verifyRecovery(code.trim()))
      setCodes(
        (previous) => previous?.filter((item) => item !== code.trim()) ?? null,
      )
      setCode('')
      setMessage('Recovery verified. The code used is now spent.')
    } catch (failure) {
      setMessageIsError(true)
      setMessage(
        apiErrorMessage(failure, 'Unable to verify that recovery code.'),
      )
    } finally {
      setBusy(false)
    }
  }
  return (
    <div className="account-settings-group">
      <form onSubmit={(event) => void rotate(event)}>
        <label htmlFor="rotate-password">
          Current password to replace recovery codes
        </label>
        <input
          id="rotate-password"
          type="password"
          autoComplete="current-password"
          value={password}
          required
          disabled={busy}
          onChange={(event) => setPassword(event.target.value)}
        />
        <button type="submit" disabled={busy}>
          Replace recovery codes
        </button>
      </form>
      {codes && <RecoveryCodes codes={codes} expiresAt={expiresAt} />}
      {!account.recoveryVerified && (
        <form onSubmit={(event) => void verify(event)}>
          <label htmlFor="settings-verify-code">
            Verify one saved recovery code
          </label>
          <input
            id="settings-verify-code"
            value={code}
            required
            autoComplete="off"
            disabled={busy}
            onChange={(event) => setCode(event.target.value)}
          />
          <button type="submit" disabled={busy}>
            Verify recovery code
          </button>
        </form>
      )}
      {message && <p role={messageIsError ? 'alert' : 'status'}>{message}</p>}
    </div>
  )
}
