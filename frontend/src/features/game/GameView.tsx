import { Link } from 'react-router'
import { Button, LoadingStatus } from '../../components/ui.tsx'
import { HowToPlay } from '../../components/HowToPlay.tsx'
import { useGameState } from './useGameState.ts'
import { useGameActions } from './useGameActions.ts'
import { GameControls } from './GameControls.tsx'
import { GameConnectionStatus } from './GameConnectionStatus.tsx'
import { GameHeader } from './GameHeader.tsx'
import { PlayerScoreboard } from './PlayerScoreboard.tsx'
import { OnlineOutcome } from './OnlineOutcome.tsx'
import { OnlineContinue } from './OnlineContinue.tsx'
import './game.css'
import { useGameAudio } from './useGameAudio.ts'
import { useGameFocus } from './useGameFocus.ts'
import { useBidLog } from './useBidLog.ts'
import { BidLog } from './BidLog.tsx'
import { ReconnectionBanner } from './ReconnectionBanner.tsx'

export function GameView({
  id,
  playerId,
  lobbyCode,
}: {
  id: string
  playerId: string
  lobbyCode?: string
}) {
  const { state, connection, error: syncError } = useGameState(id)
  const focus = useGameFocus(state)
  useGameAudio(state, playerId, connection === 'connected')
  const hasLeft =
    state?.players.find((player) => player.id === playerId)?.hasLeft === true
  const canAct =
    state?.status === 'active' && connection === 'connected' && !hasLeft
  const { error, busy, send } = useGameActions(id, state?.version, canAct)
  const bids = useBidLog(state)
  return (
    <div className="game-shell" {...focus}>
      {state ? (
        <GameHeader
          state={state}
          lobbyCode={lobbyCode}
          actions={
            !hasLeft &&
            state.status === 'active' && (
              <Button
                variant="danger"
                disabled={busy || !canAct}
                aria-describedby={
                  state.match.format === 'online' ? 'forfeit-help' : undefined
                }
                onClick={() =>
                  void send({
                    type:
                      state.match.format === 'online'
                        ? 'forfeitMatch'
                        : 'leaveMatch',
                  })
                }
              >
                {state.match.format === 'online'
                  ? 'Forfeit Match'
                  : 'Leave match'}
              </Button>
            )
          }
        />
      ) : (
        <h1>Match started</h1>
      )}
      <HowToPlay />
      <div className="game-connection">
        <GameConnectionStatus connection={connection} />
      </div>
      {(error || syncError) && (
        <p className="game-error" role="alert">
          {error || syncError?.message}
        </p>
      )}
      {!state &&
        (connection === 'connecting' || connection === 'recovering') && (
          <LoadingStatus>Loading game...</LoadingStatus>
        )}
      {state && (
        <>
          <div className="game-layout">
            <div className="game-col-players">
              <PlayerScoreboard state={state} playerId={playerId} />
            </div>
            <div className="game-col-main">
              {state.status === 'active' && (
                <ReconnectionBanner state={state} playerId={playerId} />
              )}
              {state.status === 'abandoned' && (
                <section className="game-panel wg-card">
                  <h2>Match ended</h2>
                  <p>
                    {state.match.format === 'online'
                      ? 'The match ended without a winner.'
                      : 'The match ended before completion. Returning to the lobby results...'}
                  </p>
                </section>
              )}
              {state.status === 'completed' &&
                (state.match.format === 'online' ? (
                  <OnlineOutcome state={state} playerId={playerId} />
                ) : (
                  <p role="status">
                    The match is complete. Preparing final results...
                  </p>
                ))}
              {state.match.format === 'online' &&
                (state.status === 'completed' ||
                  state.status === 'abandoned') && (
                  <OnlineContinue state={state} playerId={playerId} />
                )}
              {hasLeft ? (
                <p>
                  You left this match. Reopening this page will not rejoin it.{' '}
                  <Link to="/">Back to homepage</Link>
                </p>
              ) : (
                <div
                  key={`${state.round?.id}/${state.round?.status}`}
                  className="game-stage"
                  data-phase={state.round?.status}
                >
                  <GameControls
                    key={`${state.round?.id ?? ''}/${state.round?.status ?? ''}/${state.round?.highestBid?.wordCount ?? ''}`}
                    state={state}
                    playerId={playerId}
                    busy={busy || !canAct}
                    send={(command) => void send(command)}
                  />
                </div>
              )}
            </div>
            {state.status === 'active' &&
              (state.round?.status === 'bidding' ||
                state.round?.status === 'challenge') &&
              !state.round.sealedOpeningPending && (
                <div className="game-col-log">
                  <BidLog state={state} bids={bids} />
                </div>
              )}
          </div>
          {!hasLeft &&
            state.status === 'active' &&
            state.match.format === 'online' && (
              <p className="game-exit-note" id="forfeit-help">
                Forfeiting ends this match and awards the win to your opponent.
              </p>
            )}
        </>
      )}
    </div>
  )
}
