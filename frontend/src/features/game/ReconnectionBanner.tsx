import type { GameState } from '../../services/api/games.ts'
import { ServerCountdown } from './ServerCountdown.tsx'

// Explains the server's grace period for players who dropped out; the server applies the outcome.
export function ReconnectionBanner({
  state,
  playerId,
}: {
  state: GameState
  playerId: string
}) {
  const missing = state.players.filter(
    (player) =>
      player.id !== playerId &&
      !player.isConnected &&
      !player.hasLeft &&
      player.reconnectUntil,
  )
  if (missing.length === 0) return null
  return (
    <div className="wg-banner game-reconnect" data-tone="warning">
      {missing.map((player) => (
        <p key={player.id}>
          <strong>{player.displayName}</strong> lost connection. Waiting for
          them to reconnect:{' '}
          <ServerCountdown
            key={player.reconnectUntil}
            deadline={player.reconnectUntil!}
            serverTime={state.serverTime}
          />{' '}
          seconds left.
        </p>
      ))}
      <p>
        {state.match.format === 'online'
          ? 'If they do not return in time, they forfeit and you win the match.'
          : 'If they do not return in time, their turns are skipped. The match ends if too few players remain.'}
      </p>
    </div>
  )
}
