import { useEffect, useState } from 'react'
import type { MatchmakingState } from '../../services/api/matchmaking.ts'
import { SearchTimer } from './SearchTimer.tsx'
import { Button } from '../../components/ui.tsx'
import { TimerBar } from '../../components/pixel.tsx'
import { PixelAvatar } from '../avatar/PixelAvatar.tsx'
import { PlayerAvatar } from '../avatar/PlayerAvatar.tsx'
import type { Avatar } from '../avatar/avatar.ts'

// The server's default acceptance window; a longer configured window still fills the bar from the start.
const defaultAcceptSeconds = 30

function AcceptCountdown({ expiresAt }: { expiresAt: string }) {
  const remaining = (now: number) =>
    Math.max(0, (Date.parse(expiresAt) - now) / 1000)
  const [total] = useState(() =>
    Math.max(defaultAcceptSeconds, remaining(Date.now())),
  )
  const [now, setNow] = useState(Date.now)
  useEffect(() => {
    const timer = setInterval(() => setNow(Date.now()), 1000)
    return () => clearInterval(timer)
  }, [])
  const left = remaining(now)
  return (
    <TimerBar
      label="Time left to accept"
      filled={Math.ceil((left / total) * 12)}
      total={12}
      low={left <= 10}
    />
  )
}

export function MatchFound({
  state,
  opponent,
  opponentAvatar,
  playerId,
  disabled,
  respond,
}: {
  state: MatchmakingState
  opponent: string
  opponentAvatar: Avatar | null
  playerId: string
  disabled: boolean
  respond: (action: 'accept' | 'decline') => void
}) {
  return (
    <>
      <h2 className="online-found-title">Match found!</h2>
      <ul className="online-versus" aria-label="Players">
        <li className="online-versus-player">
          <span className="online-versus-avatar" data-frame="mint">
            {playerId ? <PlayerAvatar playerId={playerId} /> : <PixelAvatar />}
          </span>
          <strong>You</strong>
          <span
            className="online-accept-status"
            data-accepted={state.hasAccepted}
          >
            {state.hasAccepted ? 'Accepted' : 'Deciding…'}
          </span>
        </li>
        <li className="online-versus-vs" aria-hidden="true">
          VS
        </li>
        <li className="online-versus-player">
          <span className="online-versus-avatar" data-frame="pink">
            <PixelAvatar avatar={opponentAvatar ?? undefined} />
          </span>
          <strong>{opponent || 'Getting your opponent’s name…'}</strong>
          {/* The server only reports this player's own acceptance; the match opens once both accept. */}
          <span className="online-accept-status">Deciding…</span>
        </li>
      </ul>
      {state.expiresAt && (
        <>
          <p className="online-clock">
            Time to accept:{' '}
            <SearchTimer timestamp={state.expiresAt} countdown />
          </p>
          <AcceptCountdown key={state.expiresAt} expiresAt={state.expiresAt} />
        </>
      )}
      <p role="status">
        {state.hasAccepted
          ? 'You accepted. Waiting for your opponent…'
          : 'Ready to put your words to the test?'}
      </p>
      <div className="online-actions">
        <Button
          variant="mint"
          className="online-primary"
          disabled={disabled || state.hasAccepted}
          onClick={() => respond('accept')}
        >
          {state.hasAccepted ? 'Accepted' : 'Accept match'}
        </Button>
        <Button
          variant="secondary"
          disabled={disabled}
          onClick={() => respond('decline')}
        >
          Decline match
        </Button>
      </div>
    </>
  )
}

export function SearchRadar({ playerId }: { playerId: string }) {
  return (
    <div className="online-radar" aria-hidden="true">
      <span />
      <span />
      <span />
      <span className="online-radar-avatar">
        {playerId ? <PlayerAvatar playerId={playerId} /> : <PixelAvatar />}
      </span>
    </div>
  )
}
