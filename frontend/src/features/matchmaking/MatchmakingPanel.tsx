import { useEffect, useState } from 'react'
import type { useMatchmaking } from './useMatchmaking.ts'
import { SearchTimer } from './SearchTimer.tsx'
import { MatchFound, SearchRadar } from './MatchFound.tsx'
import { TextField, Button } from '../../components/ui.tsx'
import { Panel } from '../../components/pixel.tsx'
import { notifyMatchFound } from '../../services/preferences.ts'

type Outcome = 'opponent-declined' | 'accept-expired' | null

export function MatchmakingPanel({
  matchmaking,
}: {
  matchmaking: ReturnType<typeof useMatchmaking>
}) {
  const [name, setName] = useState('')
  const {
    state,
    connection,
    busy,
    opponent,
    opponentAvatar,
    playerId,
    join,
    cancel,
    respond,
  } = matchmaking
  const disabled = busy || connection !== 'connected'
  // Explain how a pending match ended: the server reports only the new status.
  const [declined, setDeclined] = useState(false)
  const [previous, setPrevious] = useState(state?.status)
  const [outcome, setOutcome] = useState<Outcome>(null)
  if (state?.status !== previous) {
    setPrevious(state?.status)
    setOutcome(
      previous !== 'matched'
        ? null
        : state?.status === 'cancelled' && !declined
          ? 'opponent-declined'
          : state?.status === 'expired'
            ? 'accept-expired'
            : null,
    )
    if (state?.status !== 'matched') setDeclined(false)
  }
  useEffect(() => {
    if (state?.status === 'matched') notifyMatchFound()
  }, [state?.status, state?.matchId])
  if (!state)
    return (
      <section className="online-card" aria-busy={connection !== 'stopped'}>
        <h2>Getting you ready</h2>
        <p role="status" aria-label="Matchmaking feedback">
          {connection === 'stopped'
            ? 'Return home to start a new guest session.'
            : 'Connecting to Online Mode…'}
        </p>
      </section>
    )
  return (
    <section
      className="online-card"
      aria-label="Online matchmaking"
      aria-busy={busy}
    >
      {state.status === 'matched' ? (
        <MatchFound
          state={state}
          opponent={opponent}
          opponentAvatar={opponentAvatar}
          disabled={disabled}
          playerId={playerId}
          respond={(action) => {
            if (action === 'decline') setDeclined(true)
            void respond(action)
          }}
        />
      ) : state.status === 'searching' ? (
        <>
          <SearchRadar playerId={playerId} />
          <h2>
            Finding your next rival
            <span className="wg-dots" aria-hidden="true">
              <span>.</span>
              <span>.</span>
              <span>.</span>
            </span>
          </h2>
          {state.createdAt && (
            <p className="online-clock">
              Search time: <SearchTimer timestamp={state.createdAt} />
            </p>
          )}
          <Panel className="online-tip">
            <p className="online-tag">Tip</p>
            <p>
              Both players must accept before the match starts. You can cancel
              while you wait.
            </p>
          </Panel>
          <Button
            variant="secondary"
            disabled={disabled}
            onClick={() => {
              void cancel()
            }}
          >
            Cancel Search
          </Button>
        </>
      ) : state.status === 'ready' ? (
        <>
          <h2>Let’s play</h2>
          <p role="status" aria-label="Matchmaking feedback">
            Opening your match…
          </p>
        </>
      ) : (
        <>
          <p className="online-tag">No account. Just words.</p>
          <h2>Find your match</h2>
          {state.status === 'expired' && (
            <p role="status" aria-label="Matchmaking feedback">
              {outcome === 'accept-expired'
                ? 'The match invitation expired before both players accepted. You can search again.'
                : 'Your search or match invitation expired. You can search again.'}
            </p>
          )}
          {state.status === 'cancelled' && (
            <p role="status" aria-label="Matchmaking feedback">
              {outcome === 'opponent-declined'
                ? 'Matchmaking cancelled: your opponent declined the match. Search again to get back in the queue.'
                : 'Matchmaking cancelled. Play again whenever you’re ready.'}
            </p>
          )}
          {state.status === 'failed' && (
            <p role="status" aria-label="Matchmaking feedback">
              We couldn’t create that match. Please search again.
            </p>
          )}
          <form
            onSubmit={(event) => {
              event.preventDefault()
              void join(name.trim())
            }}
          >
            <TextField
              label="Your display name"
              id="online-name"
              autoComplete="nickname"
              value={name}
              onChange={(event) => setName(event.target.value)}
              maxLength={32}
              required
              disabled={busy}
            />
            <Button
              type="submit"
              variant="pink"
              busy={busy}
              className="online-primary"
              disabled={disabled || !name.trim()}
            >
              {busy ? 'Joining…' : 'Play Online'}
            </Button>
          </form>
          <p className="online-note">
            One opponent. Six rounds. Make every word count.
          </p>
        </>
      )}
    </section>
  )
}
