import type { OnlineHistoryMatch } from '../../services/api/accounts.ts'

export function ProfileHistory({
  matches,
  playerId,
  nextOffset,
  loadingMore,
  loadMore,
}: {
  matches: OnlineHistoryMatch[]
  playerId: string
  nextOffset: number | null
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
          {matches.map((match) => {
            const self = match.players.find(
              (player) => player.playerId === playerId,
            )
            const opponents = match.players.filter(
              (player) => player.playerId !== playerId,
            )
            const result = !self
              ? 'Result unavailable'
              : self.draw
                ? 'Draw'
                : self.won
                  ? 'Win'
                  : 'Loss'
            return (
              <li key={match.matchId} data-result={result.toLowerCase()}>
                <div>
                  <strong className="account-result">{result}</strong>
                  <span>Online</span>
                  <span>
                    {new Date(match.completedAt).toLocaleDateString()}
                  </span>
                </div>
                <p>
                  {opponents.length > 0
                    ? `Against ${opponents.map((player) => player.displayName).join(', ')}`
                    : 'Online match'}
                </p>
                <p>
                  Score: {self?.score ?? '—'}
                  {opponents.length === 1 ? ` – ${opponents[0]!.score}` : ''}
                </p>
              </li>
            )
          })}
        </ol>
      )}
      {nextOffset !== null && (
        <button
          type="button"
          disabled={loadingMore}
          aria-busy={loadingMore}
          onClick={loadMore}
        >
          {loadingMore ? 'Loading…' : 'Load more matches'}
        </button>
      )}
      <p className="account-note">
        Party match history is not available yet. Only completed, saved Online
        matches appear here.
      </p>
    </section>
  )
}
