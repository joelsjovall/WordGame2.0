import type { Lobby } from '../../services/api/lobbies.ts'
import { PixelAvatar } from '../avatar/PixelAvatar.tsx'
import { PlayerAvatar } from '../avatar/PlayerAvatar.tsx'
import { Button } from '../../components/ui.tsx'

const frameColors = ['mint', 'pink', 'purple', 'yellow']

// Player cards (DESIGN.md §2): status is always written out, never shown by color alone.
export function LobbyMembers({
  lobby,
  playerId,
  busy,
  remove,
}: {
  lobby: Lobby
  playerId: string
  busy: boolean
  remove: (target: string) => void
}) {
  const host = playerId === lobby.hostPlayerId && lobby.status === 'waiting'
  const openSeats =
    lobby.status === 'waiting'
      ? Math.max(0, lobby.maximumPlayers - lobby.players.length)
      : 0
  return (
    <>
      <ul
        className="lobby-players party-player-list"
        aria-label="Lobby players"
      >
        {lobby.players.map((player, seat) => {
          const isHost = player.id === lobby.hostPlayerId
          const status = !player.isConnected
            ? 'reconnecting'
            : player.isReady
              ? 'ready'
              : 'waiting'
          return (
            <li
              key={player.id}
              className="wg-panel party-player"
              data-current={player.id === playerId}
              data-connected={player.isConnected}
            >
              <span
                className="party-player-frame"
                data-frame={frameColors[seat % frameColors.length]}
              >
                {/* Your own avatar updates as soon as you save it; others arrive with the next lobby update. */}
                {player.id === playerId ? (
                  <PlayerAvatar playerId={player.id} initial={player.avatar} />
                ) : (
                  <PixelAvatar avatar={player.avatar} />
                )}
              </span>
              <div className="party-player-info">
                <span className="party-player-name">
                  {player.displayName}
                  {player.id === playerId && (
                    <span className="sr-only"> (you)</span>
                  )}
                </span>
                <span className="party-player-status" data-status={status}>
                  {isHost && <span className="party-host-badge">Host · </span>}
                  {status === 'reconnecting'
                    ? 'Reconnecting…'
                    : status === 'ready'
                      ? 'Ready'
                      : 'Waiting…'}
                </span>
              </div>
              {host && player.id !== playerId && (
                <Button
                  variant="secondary"
                  className="party-remove"
                  disabled={busy}
                  onClick={() => remove(player.id)}
                  aria-label={`Remove ${player.displayName}`}
                >
                  Remove
                </Button>
              )}
            </li>
          )
        })}
        {Array.from({ length: openSeats }, (_, index) => (
          // Decorative: the player count already tells assistive technology how many seats are free.
          <li
            key={`open-${index}`}
            className="party-open-seat"
            aria-hidden="true"
          >
            + Invite
          </li>
        ))}
      </ul>
      {lobby.players.length === 0 && (
        <p className="party-empty">
          No players are here yet. Share the code to invite friends.
        </p>
      )}
    </>
  )
}
