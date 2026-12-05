import type { GameState } from '../../services/api/games.ts'
import type { Avatar } from '../avatar/avatar.ts'
import { PixelAvatar } from '../avatar/PixelAvatar.tsx'

type Standing = NonNullable<GameState['result']>['standings'][number]

// Decorative pixel confetti and the winner's frame with a crown; the headline carries the meaning.
export function MatchOutcomeHero({
  headline,
  standings,
  players,
}: {
  headline: string
  standings: Standing[]
  /** Current player data, which carries the avatars; standings only carry names. */
  players: readonly { id: string; avatar: Avatar }[]
}) {
  const winners = standings.filter((standing) => standing.rank === 1)
  return (
    <div className="game-outcome-hero">
      <div className="game-confetti" aria-hidden="true">
        {Array.from({ length: 12 }, (_, index) => (
          <span key={index} />
        ))}
      </div>
      <p className="game-outcome-headline">{headline}</p>
      <div className="game-outcome-winners" aria-hidden="true">
        {winners.map((winner) => (
          <span key={winner.playerId} className="game-outcome-winner">
            <span className="game-crown">♛</span>
            <span className="game-avatar">
              <PixelAvatar
                avatar={
                  players.find((player) => player.id === winner.playerId)
                    ?.avatar
                }
                size={48}
              />
            </span>
          </span>
        ))}
      </div>
    </div>
  )
}
