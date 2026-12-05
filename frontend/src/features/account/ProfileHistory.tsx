import { Link } from 'react-router'
import type { MatchMode, PlayerMatch } from '../../services/api/players.ts'

const resultLabels = { win: 'Win', loss: 'Loss', draw: 'Draw' } as const
const modeLabels = { online: 'Online', party: 'Party' } as const

export function ProfileHistory({
  mode,
  matches,
  hasMore,
  loadingMore,
  loadMore,
}: {
  mode: MatchMode
  matches: PlayerMatch[]
  hasMore: boolean
  loadingMore: boolean
  loadMore: () => void
}) {
  return (
    <section
      className="wg-card account-history"
      aria-labelledby="account-history-title"
    >
      <div className="account-section-heading">
        <div>
          <p className="eyebrow">Your record</p>
          <h2 id="account-history-title">{modeLabels[mode]} match history</h2>
        </div>
        <span>{matches.length} shown</span>
      </div>
      {matches.length === 0 ? (
        <p>
          No completed {modeLabels[mode]} matches yet. Your next game will
          appear here.
        </p>
      ) : (
        <ol className="account-match-list">
          {matches.map((match) => (
            <li key={match.matchId} data-result={match.result}>
              <div>
                <strong className="account-result">
                  {resultLabels[match.result]}
                </strong>
                <span>{modeLabels[match.mode]}</span>
                <span>{new Date(match.finishedAt).toLocaleDateString()}</span>
              </div>
              <p className="account-opponents">
                {match.opponents.length > 0
                  ? `Against ${match.opponents.map((opponent) => opponent.displayName).join(', ')}`
                  : `${modeLabels[match.mode]} match`}
              </p>
              <p>
                Score: {match.score}
                {match.opponents.length === 1
                  ? ` – ${match.opponents[0]!.score}`
                  : ''}
              </p>
              {/* F063: round details are recorded for Online matches only. */}
              {match.mode === 'online' && (
                <Link
                  to={`/profile/matches/${encodeURIComponent(match.matchId)}`}
                  aria-label={`Match details, ${resultLabels[match.result]} on ${new Date(match.finishedAt).toLocaleDateString()}`}
                >
                  Match details
                </Link>
              )}
            </li>
          ))}
        </ol>
      )}
      {hasMore && (
        <button
          type="button"
          disabled={loadingMore}
          aria-busy={loadingMore}
          onClick={loadMore}
        >
          {loadingMore ? 'Loading…' : 'Load more matches'}
        </button>
      )}
    </section>
  )
}
