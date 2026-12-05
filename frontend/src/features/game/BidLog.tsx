import type { GameState } from '../../services/api/games.ts'
import type { LoggedBid } from './useBidLog.ts'

export function BidLog({
  state,
  bids,
}: {
  state: GameState
  bids: LoggedBid[]
}) {
  const name = (id: string) =>
    state.players.find((player) => player.id === id)?.displayName ?? 'A player'
  return (
    <section className="wg-panel game-bid-log" aria-labelledby="bid-log-title">
      <h2 id="bid-log-title">Bid log</h2>
      {bids.length === 0 ? (
        <p className="game-hint">No bids yet this round.</p>
      ) : (
        <ol reversed>
          {bids
            .map((bid, index) => (
              <li key={index}>
                <span>{name(bid.playerId)}</span>
                <strong>
                  {bid.wordCount}
                  {bid.risk && ' · risk'}
                </strong>
              </li>
            ))
            .reverse()}
        </ol>
      )}
    </section>
  )
}
