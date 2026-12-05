import { useState, useSyncExternalStore, type FormEvent } from 'react'
import { Link, useNavigate } from 'react-router'
import { Button, IconButton, TextField } from '../components/ui.tsx'
import { LetterTile, PixelIcon } from '../components/pixel.tsx'
import { HowToPlay } from '../components/HowToPlay.tsx'
import { AvatarFace } from '../features/avatar/AvatarFace.tsx'
import type { Avatar } from '../features/avatar/avatar.ts'
import { authStore, useAuthState } from '../services/auth/auth.ts'
import './home.css'

// Lobby codes use the server's unambiguous alphabet (see JoinLobbyPage); the server still validates them.
const lobbyCodePattern = /^[A-HJ-NP-Z2-9]{6}$/

export function HomePage() {
  const authState = useAuthState()
  // The home page stays request-free: it shows the signed-in player only when another page already loaded it.
  const player = useSyncExternalStore(authStore.subscribe, authStore.getPlayer)
  const signedIn = authState === 'authenticated' && player !== null
  const navigate = useNavigate()
  const [code, setCode] = useState('')
  const [codeError, setCodeError] = useState('')
  const [showAccountPrompt, setShowAccountPrompt] = useState(() => {
    try {
      return sessionStorage.getItem('wordgame-account-prompt-dismissed') !== '1'
    } catch {
      return true
    }
  })

  function dismissAccountPrompt() {
    setShowAccountPrompt(false)
    try {
      sessionStorage.setItem('wordgame-account-prompt-dismissed', '1')
    } catch {
      // Private browsing may disable storage; the prompt still closes.
    }
  }

  function joinByCode(event: FormEvent) {
    event.preventDefault()
    const normalized = code.trim().toUpperCase()
    if (!lobbyCodePattern.test(normalized)) {
      setCodeError('Enter the 6-character code from your host.')
      return
    }
    setCodeError('')
    void navigate(`/join?code=${encodeURIComponent(normalized)}`)
  }

  function openSettings() {
    const settings = document.getElementById('game-settings')
    settings?.scrollIntoView({ block: 'nearest' })
    settings?.focus()
  }

  return (
    <main className="page home-page">
      <header className="home-bar">
        <Link to="/profile" className="wg-panel home-player">
          <span className="home-player-avatar">
            {signedIn ? (
              <AvatarFace avatar={player.avatar as Avatar} />
            ) : (
              <AvatarFace />
            )}
          </span>
          <span>
            <span className="home-player-name">
              {signedIn ? (player.displayName ?? 'Player') : 'Guest'}
            </span>
            <span className="home-player-detail">
              {signedIn ? 'Your profile' : 'Playing as a guest'}
            </span>
          </span>
        </Link>
        <nav className="home-nav" aria-label="Main">
          <Link to="/" aria-current="page">
            <PixelIcon name="home" />
            Home
          </Link>
          <Link to="/profile">
            <PixelIcon name="profile" />
            Profile
          </Link>
          <HowToPlay label="Rules" icon={<PixelIcon name="rules" />} />
        </nav>
        <IconButton label="Settings" onClick={openSettings}>
          <PixelIcon name="settings" />
        </IconButton>
      </header>

      <section className="home-hero" aria-labelledby="home-title">
        <h1 id="home-title" className="home-logo" aria-label="WordGame 2.0">
          <span>Word</span>
          <span>Game</span> <span className="home-logo-version">2.0</span>
        </h1>
        <div className="home-tiles" aria-hidden="true">
          {'BLUFF'.split('').map((letter, index) => (
            <LetterTile
              key={index}
              letter={letter}
              state={index === 2 ? 'highlight' : 'default'}
            />
          ))}
        </div>
        <p className="home-tagline">Bid. Bluff. Prove it.</p>
      </section>

      <section className="home-modes" aria-label="Choose your game mode">
        <ModeLink
          to="/lobbies/new"
          variant="primary"
          title="Party Mode"
          description="Private lobby · 2–4 friends"
        />
        <ModeLink
          to="/online"
          variant="pink"
          title="Online 1 v 1"
          description="Quick match vs a random player · no account needed"
        />
        <ModeLink
          to="/daily"
          variant="mint"
          title="Daily"
          description="Today's 60-second word challenge"
        />
      </section>

      <form className="wg-panel home-join" onSubmit={joinByCode} noValidate>
        <TextField
          id="home-lobby-code"
          label="Got a lobby code?"
          value={code}
          onChange={(event) => {
            setCode(event.target.value.toUpperCase())
            setCodeError('')
          }}
          placeholder="K7QX2M"
          autoCapitalize="characters"
          autoComplete="off"
          spellCheck={false}
          maxLength={6}
          error={codeError || undefined}
        />
        <Button type="submit" variant="mint">
          Join
        </Button>
      </form>

      {showAccountPrompt && !signedIn && (
        <section
          className="wg-panel home-account"
          aria-labelledby="home-account-title"
        >
          <h2 id="home-account-title">Keep your game history</h2>
          <p>
            Save your Online results, see your stats, and return on another
            device. An account is optional.
          </p>
          <div className="home-account-actions">
            <Link to="/account/register">Sign up</Link>
            <Link to="/account/login">Log in</Link>
            <button type="button" onClick={dismissAccountPrompt}>
              Dismiss
            </button>
          </div>
        </section>
      )}
      <footer className="home-footer">
        No downloads. No registration. Just one more round.{' '}
        <Link to="/privacy">Privacy</Link>
      </footer>
    </main>
  )
}

function ModeLink({
  to,
  variant,
  title,
  description,
}: {
  to: string
  variant: 'primary' | 'pink' | 'mint'
  title: string
  description: string
}) {
  return (
    <Link to={to} className="wg-button home-mode" data-variant={variant}>
      <span className="home-mode-text">
        <span>{title}</span>
        <span className="home-mode-description">{description}</span>
      </span>
      <PixelIcon name="arrow" />
    </Link>
  )
}
