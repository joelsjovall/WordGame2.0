import { useEffect, useState } from 'react'
import { Link } from 'react-router'
import { ProfileHistory } from '../features/account/ProfileHistory.tsx'
import { PlayerAvatar } from '../features/avatar/PlayerAvatar.tsx'
import { ApiError, apiErrorMessage } from '../services/api/client.ts'
import { authStore } from '../services/auth/auth.ts'
import {
  accountsApi,
  type AccountProfile,
  type OnlineHistoryMatch,
  type OnlineStatistics,
} from '../services/api/accounts.ts'
import '../features/account/account.css'

export function ProfilePage() {
  const [profile, setProfile] = useState<AccountProfile | null>(null)
  const [statistics, setStatistics] = useState<OnlineStatistics | null>(null)
  const [matches, setMatches] = useState<OnlineHistoryMatch[]>([])
  const [nextOffset, setNextOffset] = useState<number | null>(null)
  const [guest, setGuest] = useState(false)
  const [loading, setLoading] = useState(true)
  const [loadingMore, setLoadingMore] = useState(false)
  const [error, setError] = useState('')
  const [attempt, setAttempt] = useState(0)

  useEffect(() => {
    const controller = new AbortController()
    async function load() {
      setLoading(true)
      setError('')
      try {
        const account = await accountsApi.current(controller.signal)
        const [stats, history] = await Promise.all([
          accountsApi.statistics(controller.signal),
          accountsApi.history(0, controller.signal),
        ])
        if (controller.signal.aborted) return
        setProfile(account)
        setStatistics(stats)
        setMatches(history.items)
        setNextOffset(history.nextOffset)
        setGuest(false)
      } catch (failure) {
        if (controller.signal.aborted) return
        if (
          failure instanceof ApiError &&
          [401, 404].includes(failure.status)
        ) {
          if (failure.status === 401) authStore.unauthorized()
          setGuest(true)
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
    if (nextOffset === null || loadingMore) return
    setLoadingMore(true)
    setError('')
    try {
      const page = await accountsApi.history(nextOffset)
      setMatches((previous) => [...previous, ...page.items])
      setNextOffset(page.nextOffset)
    } catch (failure) {
      setError(apiErrorMessage(failure, 'Unable to load more matches.'))
    } finally {
      setLoadingMore(false)
    }
  }

  return (
    <main className="page account-page account-profile">
      <Link className="account-back" to="/">
        ← WordGame
      </Link>
      {loading ? (
        <p role="status">Loading your profile…</p>
      ) : guest ? (
        <section className="wg-card account-card">
          <p className="eyebrow">Your progress</p>
          <h1>Keep your game history</h1>
          <p>
            Create an optional account to keep your Online record and see it
            again on another device. You can continue playing as a guest.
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
              <p className="eyebrow">Player profile</p>
              <PlayerAvatar playerId={profile.playerId} />
              <h1>{profile.username}</h1>
              <p>Your private record of Online matches.</p>
              <span
                className="wg-badge"
                data-tone={profile.recoveryVerified ? 'success' : 'warning'}
              >
                Recovery{' '}
                {profile.recoveryVerified ? 'verified' : 'needs verification'}
              </span>
            </div>
            <Link
              className="wg-button"
              data-variant="secondary"
              to="/account/settings"
            >
              Account settings
            </Link>
          </header>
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
            playerId={profile.playerId}
            nextOffset={nextOffset}
            loadingMore={loadingMore}
            loadMore={() => void loadMore()}
          />
        </>
      ) : null}
    </main>
  )
}
