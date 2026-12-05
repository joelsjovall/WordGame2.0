import { useEffect, useState } from 'react'
import { Link } from 'react-router'
import { ProfileHistory } from '../features/account/ProfileHistory.tsx'
import { PlayerAvatar } from '../features/avatar/PlayerAvatar.tsx'
import { accountsApi, type OnlineStatistics } from '../services/api/accounts.ts'
import { ApiError, apiErrorMessage } from '../services/api/client.ts'
import {
  playersApi,
  type PlayerMatch,
  type PlayerProfile,
} from '../services/api/players.ts'
import { authStore } from '../services/auth/auth.ts'
import '../features/account/account.css'

const promptKey = 'wordgame-profile-account-prompt-dismissed'

function promptDismissed() {
  try {
    return sessionStorage.getItem(promptKey) === '1'
  } catch {
    return false
  }
}

// player-identity.md §6: the caller's own profile for guests and accounts. Every number comes from the backend.
export function ProfilePage() {
  const [profile, setProfile] = useState<PlayerProfile | null>(null)
  const [recoveryVerified, setRecoveryVerified] = useState<boolean | null>(null)
  const [statistics, setStatistics] = useState<OnlineStatistics | null>(null)
  const [matches, setMatches] = useState<PlayerMatch[]>([])
  const [nextCursor, setNextCursor] = useState<string | null>(null)
  const [anonymous, setAnonymous] = useState(false)
  const [loading, setLoading] = useState(true)
  const [loadingMore, setLoadingMore] = useState(false)
  const [error, setError] = useState('')
  const [attempt, setAttempt] = useState(0)
  const [showPrompt, setShowPrompt] = useState(() => !promptDismissed())

  useEffect(() => {
    const controller = new AbortController()
    async function load() {
      setLoading(true)
      setError('')
      try {
        const me = await playersApi.me(controller.signal)
        const [stats, page, account] = await Promise.all([
          playersApi.statistics(controller.signal),
          playersApi.matches(null, controller.signal),
          me.kind === 'account'
            ? accountsApi.current(controller.signal)
            : Promise.resolve(null),
        ])
        if (controller.signal.aborted) return
        setProfile(me)
        setStatistics(stats)
        setMatches(page.items)
        setNextCursor(page.nextCursor)
        setRecoveryVerified(account?.recoveryVerified ?? null)
        setAnonymous(false)
      } catch (failure) {
        if (controller.signal.aborted) return
        if (failure instanceof ApiError && failure.status === 401) {
          authStore.unauthorized()
          setAnonymous(true)
        } else
          setError(apiErrorMessage(failure, 'Unable to load your profile.'))
      } finally {
        if (!controller.signal.aborted) setLoading(false)
      }
    }
    void load()
    return () => controller.abort()
  }, [attempt])

  async function loadMore() {
    if (nextCursor === null || loadingMore) return
    setLoadingMore(true)
    setError('')
    try {
      const page = await playersApi.matches(nextCursor)
      setMatches((previous) => [...previous, ...page.items])
      setNextCursor(page.nextCursor)
    } catch (failure) {
      setError(apiErrorMessage(failure, 'Unable to load more matches.'))
    } finally {
      setLoadingMore(false)
    }
  }

  function dismissPrompt() {
    setShowPrompt(false)
    try {
      sessionStorage.setItem(promptKey, '1')
    } catch {
      // Storage may be unavailable; the prompt still closes.
    }
  }

  const guest = profile?.kind === 'guest'

  return (
    <main className="page account-page account-profile">
      <Link className="account-back" to="/">
        ← WordGame
      </Link>
      {loading ? (
        <p role="status">Loading your profile…</p>
      ) : anonymous ? (
        <section className="wg-card account-card">
          <p className="eyebrow">Your progress</p>
          <h1>Keep your game history</h1>
          <p>
            Play a match to start your record, or create an optional account to
            keep it on another device. You can always play as a guest.
          </p>
          <div className="account-actions">
            <Link
              className="wg-button"
              data-variant="primary"
              to="/account/register"
            >
              Create account
            </Link>
            <Link
              className="wg-button"
              data-variant="secondary"
              to="/account/login"
            >
              Log in
            </Link>
          </div>
        </section>
      ) : error && !profile ? (
        <section className="wg-card account-card">
          <h1>Your profile</h1>
          <p role="alert">{error}</p>
          <button
            type="button"
            onClick={() => setAttempt((value) => value + 1)}
          >
            Retry
          </button>
        </section>
      ) : profile && statistics ? (
        <>
          <header className="account-heading account-profile-heading account-hero">
            <div>
              <p className="eyebrow">
                {guest ? 'Guest profile' : 'Player profile'}
              </p>
              <PlayerAvatar playerId={profile.id} />
              <h1 className="account-display-name">
                {profile.displayName ?? 'Guest player'}
              </h1>
              <p>
                {profile.memberSince
                  ? `Member since ${new Date(profile.memberSince).toLocaleDateString()}`
                  : 'Playing as a guest on this device.'}
              </p>
              <div className="account-badges">
                <span className="wg-badge">Unranked</span>
                {recoveryVerified !== null && (
                  <span
                    className="wg-badge"
                    data-tone={recoveryVerified ? 'success' : 'warning'}
                  >
                    Recovery{' '}
                    {recoveryVerified ? 'verified' : 'needs verification'}
                  </span>
                )}
              </div>
            </div>
            {!guest && (
              <Link
                className="wg-button"
                data-variant="secondary"
                to="/account/settings"
              >
                Account settings
              </Link>
            )}
          </header>
          {guest && showPrompt && (
            <section
              className="wg-card account-card account-prompt"
              aria-labelledby="profile-prompt-title"
            >
              <h2 id="profile-prompt-title">Keep this record</h2>
              <p>
                Guest progress lives on this device. Create an optional account
                to keep these matches and stats everywhere.
              </p>
              <div className="account-actions">
                <Link
                  className="wg-button"
                  data-variant="primary"
                  to="/account/register?returnUrl=%2Fprofile"
                >
                  Create account
                </Link>
                <button type="button" onClick={dismissPrompt}>
                  Not now
                </button>
              </div>
            </section>
          )}
          {error && (
            <p className="account-error" role="alert">
              {error}
            </p>
          )}
          <section aria-labelledby="profile-stats-title">
            <h2 id="profile-stats-title">Online statistics</h2>
            <dl className="account-stat-grid">
              <div>
                <dt>Matches played</dt>
                <dd>{statistics.matchesPlayed}</dd>
              </div>
              <div>
                <dt>Wins</dt>
                <dd>{statistics.wins}</dd>
              </div>
              <div>
                <dt>Losses</dt>
                <dd>{statistics.losses}</dd>
              </div>
              <div>
                <dt>Draws</dt>
                <dd>{statistics.draws}</dd>
              </div>
              <div>
                <dt>Win rate</dt>
                <dd>{statistics.winPercentage}%</dd>
              </div>
              <div>
                <dt>Successful bluff calls</dt>
                <dd>{statistics.successfulBluffChallenges}</dd>
              </div>
              <div>
                <dt>Failed bluff calls</dt>
                <dd>{statistics.failedBluffChallenges}</dd>
              </div>
              <div>
                <dt>Competitive rank</dt>
                <dd>Unranked</dd>
              </div>
            </dl>
          </section>
          <ProfileHistory
            matches={matches}
            hasMore={nextCursor !== null}
            loadingMore={loadingMore}
            loadMore={() => void loadMore()}
          />
          <section
            className="wg-card account-card"
            aria-labelledby="profile-party-title"
          >
            <h2 id="profile-party-title">Party history</h2>
            <p>
              Party history isn&apos;t saved yet. Only completed Online matches
              appear in your record.
            </p>
          </section>
        </>
      ) : null}
    </main>
  )
}
