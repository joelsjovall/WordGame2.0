import { useEffect } from 'react'
import { Link, useNavigate } from 'react-router'
import { useMatchmaking } from '../features/matchmaking/useMatchmaking.ts'
import { MatchmakingPanel } from '../features/matchmaking/MatchmakingPanel.tsx'
import { PixelIcon } from '../components/pixel.tsx'
import '../features/matchmaking/matchmaking.css'

export function OnlineModePage() {
  const matchmaking = useMatchmaking()
  const navigate = useNavigate()
  const { state } = matchmaking
  useEffect(() => {
    if (state?.status === 'ready' && state.gameId)
      void navigate(`/online/games/${encodeURIComponent(state.gameId)}`, {
        replace: true,
      })
  }, [state?.status, state?.gameId, navigate])
  return (
    <main className="page online-page">
      <Link className="wg-button online-back" data-variant="secondary" to="/">
        <PixelIcon name="back" />
        WordGame
      </Link>
      <header className="online-heading">
        <p className="eyebrow">Online Mode · 1 vs 1</p>
        <h1>Online 1 v 1</h1>
        <p>Meet a new opponent. Bid boldly. Call their bluff.</p>
      </header>
      <p
        className="sr-only"
        role="status"
        aria-label="Matchmaking status"
        aria-atomic="true"
      >
        {state?.status === 'matched'
          ? `Match found with ${matchmaking.opponent || 'another player'}. Accept or decline before the invitation expires.`
          : state?.status === 'searching'
            ? 'Searching for an opponent. You can cancel the search.'
            : state?.status === 'ready'
              ? 'Both players accepted. Opening your match.'
              : !state && matchmaking.connection !== 'stopped'
                ? 'Connecting to Online Mode.'
                : ''}
      </p>
      {(matchmaking.error || matchmaking.actionError) && (
        <p className="online-error" role="alert">
          {matchmaking.error || matchmaking.actionError}
        </p>
      )}
      <div className="online-layout">
        <MatchmakingPanel matchmaking={matchmaking} />
        <aside className="online-guide" aria-label="How Online Mode works">
          <ol>
            <li>Find a rival. No account needed.</li>
            <li>Both players accept the match.</li>
            <li>Bid. Bluff. Prove it.</li>
          </ol>
          <Link to="/lobbies/new">
            Want to play with friends? Create a private lobby
          </Link>
        </aside>
      </div>
    </main>
  )
}
