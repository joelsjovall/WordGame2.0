import { useState } from 'react'
import { apiErrorMessage } from '../../services/api/client.ts'
import { accountsApi } from '../../services/api/accounts.ts'
import { authStore } from '../../services/auth/auth.ts'
import type { GuestLinkOffer } from '../../services/auth/authStore.ts'

// player-identity.md §4: Case C asks before linking; Case D explains why nothing was merged. Case B never shows this.
export function GuestLinkPrompt({
  offer,
  onDone,
}: {
  offer: GuestLinkOffer
  onDone: () => void
}) {
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [declined, setDeclined] = useState(false)

  async function keep() {
    if (busy || !offer.intentId) return
    setBusy(true)
    setError('')
    try {
      authStore.signedIn(await accountsApi.linkGuest(offer.intentId))
      onDone()
    } catch (failure) {
      setError(apiErrorMessage(failure, 'Unable to keep your guest progress.'))
    } finally {
      setBusy(false)
    }
  }

  if (offer.outcome === 'kept-separate' || declined)
    return (
      <section
        className="wg-card account-card"
        aria-labelledby="guest-link-title"
      >
        <h2 id="guest-link-title">Your guest games stay separate</h2>
        <p>
          {declined
            ? 'Your account keeps its own history.'
            : 'This account already has its own match history, and two histories are never merged.'}{' '}
          The games you played as a guest on this device stay with that guest
          identity, which this browser no longer uses, so they cannot be added
          to your account later.
        </p>
        <button type="button" onClick={onDone}>
          Continue
        </button>
      </section>
    )

  return (
    <section
      className="wg-card account-card"
      aria-labelledby="guest-link-title"
    >
      <h2 id="guest-link-title">Keep your guest progress?</h2>
      <p>
        You played Online matches as a guest on this device, and your account
        has none yet. Keep them, and your account will use this guest player:
        its matches and stats become your account&apos;s history. Your other
        devices will need to log in again.
      </p>
      <p>
        If you skip this, the guest progress cannot be added later. This offer
        expires after 10 minutes.
      </p>
      {error && (
        <p className="account-error" role="alert">
          {error}
        </p>
      )}
      <div className="account-actions">
        <button
          type="button"
          data-variant="primary"
          disabled={busy}
          aria-busy={busy}
          onClick={() => void keep()}
        >
          Keep my guest progress
        </button>
        <button type="button" disabled={busy} onClick={() => setDeclined(true)}>
          Not now
        </button>
      </div>
    </section>
  )
}
