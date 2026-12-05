import { Link } from 'react-router'
import { useOnlineContinue } from './useOnlineContinue.ts'
import type { GameState } from '../../services/api/games.ts'
import { Button } from '../../components/ui.tsx'

export function OnlineContinue({
  state,
  playerId,
}: {
  state: GameState
  playerId: string
}) {
  const { rematch, error, busy, act, retry } = useOnlineContinue(
    state,
    playerId,
  )
  const accepted = rematch?.acceptedPlayerIds.includes(playerId)
  const agreeing = rematch?.status === 'pending' || rematch?.status === 'ready'
  return (
    <section className="online-card game-rematch" aria-label="Continue playing">
      <h2>Rematch?</h2>
      {agreeing && rematch && (
        // A rematch starts only when every player agrees; the server decides when that happens.
        <ul className="game-rematch-players" aria-label="Rematch agreement">
          {state.players.map((player) => {
            const agreed = rematch.acceptedPlayerIds.includes(player.id)
            return (
              <li key={player.id} data-agreed={agreed}>
                {player.id === playerId ? 'You' : player.displayName}:{' '}
                {agreed ? 'Agreed' : 'Waiting…'}
              </li>
            )
          })}
        </ul>
      )}
      {error && (
        <p role="alert">
          {error}{' '}
          <Button variant="secondary" disabled={busy} onClick={retry}>
            Retry
          </Button>
        </p>
      )}
      {rematch?.status === 'idle' && (
        <Button
          variant="pink"
          disabled={busy}
          onClick={() => void act('request')}
        >
          Request Rematch
        </Button>
      )}
      {rematch?.status === 'pending' && (
        <>
          <p role="status">
            {accepted
              ? 'Waiting for your opponent to agree…'
              : 'Your opponent requested a rematch.'}{' '}
            Requests expire after 30 seconds.
          </p>
          {!accepted && (
            <Button
              variant="pink"
              disabled={busy}
              onClick={() => void act('accept')}
            >
              Accept Rematch
            </Button>
          )}
          <Button
            variant="secondary"
            disabled={busy}
            onClick={() => void act('decline')}
          >
            Decline Rematch
          </Button>
        </>
      )}
      {rematch?.status === 'declined' && (
        <p role="status">The rematch was declined.</p>
      )}
      {rematch?.status === 'expired' && (
        <p role="status">The rematch request expired.</p>
      )}
      {rematch?.status === 'unavailable' && (
        <p role="status">
          Your opponent is no longer available for this rematch.
        </p>
      )}
      {rematch?.status === 'ready' && (
        <p role="status">Starting your rematch…</p>
      )}
      <div className="game-rematch-actions">
        <Button
          variant="mint"
          disabled={busy || rematch?.status === 'ready'}
          onClick={() => void act('find')}
        >
          Back to queue
        </Button>
        <Link to="/" className="wg-button" data-variant="secondary">
          Home
        </Link>
      </div>
    </section>
  )
}
