import type { components } from '../../services/api/generated.ts'

type Result = components['schemas']['MatchResultResponse']

export function MatchReplay({ result }: { result: Result }) {
  const rounds = result.rounds ?? []
  if (rounds.length === 0) return null

  const names = new Map(
    result.standings.map((player) => [player.playerId, player.displayName]),
  )
  return (
    <section className="match-replay" aria-labelledby="match-replay-title">
      <h3 id="match-replay-title">Match replay</h3>
      <ol>
        {rounds.map((round) => {
          const bidder = names.get(round.bidderId) ?? 'Player'
          const caller = names.get(round.callerId) ?? 'Player'
          const winner = names.get(round.winnerId) ?? 'Player'
          return (
            <li key={round.roundId}>
              <strong>
                Round {round.roundNumber}: {round.category.name}
              </strong>
              <p>
                {bidder} finished at {round.requiredWordCount} words
                {round.risk ? ' with risk' : ''}. {caller} called the bluff.{' '}
                {round.acceptedWordCount} words were accepted; {winner} won the
                round.
              </p>
              {round.bids && round.bids.length > 0 && (
                <ol aria-label={`Bids in round ${round.roundNumber}`}>
                  {round.bids.map((bid, index) => (
                    <li key={index}>
                      {names.get(bid.playerId) ?? 'Player'} bid {bid.wordCount}{' '}
                      words{bid.risk ? ' with risk' : ''}.
                    </li>
                  ))}
                </ol>
              )}
              <ul aria-label={`Scores after round ${round.roundNumber}`}>
                {round.scores.map((score) => (
                  <li key={score.playerId}>
                    {names.get(score.playerId) ?? 'Player'}: +
                    {score.pointsAwarded} ({score.totalPoints} total)
                  </li>
                ))}
              </ul>
            </li>
          )
        })}
      </ol>
    </section>
  )
}
