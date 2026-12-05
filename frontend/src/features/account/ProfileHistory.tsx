import type { PlayerMatch } from '../../services/api/players.ts'

const resultLabels = { win: 'Win', loss: 'Loss', draw: 'Draw' } as const

export function ProfileHistory({
  matches,
  hasMore,
  loadingMore,
  loadMore,
}: {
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
          <h2 id="account-history-title">Online match history</h2>
        </div>
        <span>{matches.length} shown</span>
      </div>
      {matches.length === 0 ? (
        <p>No completed Online matches yet. Your next game will appear here.</p>
      ) : (
        <ol className="account-match-list">
          {matches.map((match) => (
            <li key={match.matchId} data-result={match.result}>
              <div>
                <strong className="account-result">
                  {resultLabels[match.result]}
                </strong>
                <span>Online</span>
                <span>{new Date(match.finishedAt).toLocaleDateString()}</span>
              </div>
              <p className="account-opponents">
                {match.opponents.length > 0
                  ? `Against ${match.opponents.map((opponent) => opponent.displayName).join(', ')}`
                  : 'Online match'}
              </p>
              <p>
                Score: {match.score}
                {match.opponents.length === 1
                  ? ` – ${match.opponents[0]!.score}`
                  : ''}
              </p>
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
