import { useState, useSyncExternalStore } from 'react'
import { Link } from 'react-router'
import { PixelIcon, Toggle } from '../components/pixel.tsx'
import { apiErrorMessage } from '../services/api/client.ts'
import { useAuthState } from '../services/auth/auth.ts'
import { gameAudio } from '../services/gameAudio.ts'
import { preferences, type Preferences } from '../services/preferences.ts'
import './settings.css'

const vibrationSupported = () =>
  typeof navigator !== 'undefined' && 'vibrate' in navigator
const notificationsSupported = () => typeof Notification !== 'undefined'

// F064 (reference Settings.dc.html). Account actions live on the F077 account settings page; this only links there.
export function SettingsPage() {
  const values = useSyncExternalStore(
    preferences.subscribe,
    preferences.getSnapshot,
  )
  const audio = useSyncExternalStore(gameAudio.subscribe, gameAudio.getSnapshot)
  const auth = useAuthState()
  const signedIn = auth === 'authenticated'
  const [message, setMessage] = useState('')
  const [error, setError] = useState('')

  async function change(update: Partial<Preferences>) {
    setError('')
    setMessage('')
    try {
      await preferences.set(update)
      setMessage(signedIn ? 'Saved to your account.' : 'Saved on this device.')
    } catch (failure) {
      setError(
        apiErrorMessage(
          failure,
          'Saved on this device, but your account could not be updated.',
        ),
      )
    }
  }

  // Permission is asked only here, after the player turns the notification on.
  async function changeNotification(on: boolean) {
    if (!on) return change({ matchFoundNotification: false })
    const permission = await Notification.requestPermission()
    if (permission === 'granted')
      return change({ matchFoundNotification: true })
    setMessage('')
    setError(
      'Notifications are blocked for this site. Allow them in your browser settings to use this.',
    )
  }

  const soundOn = values.soundEffects && audio.ready
  return (
    <main className="page settings-page">
      <header className="settings-header">
        <Link
          to="/"
          className="wg-button wg-icon-button"
          data-variant="secondary"
          aria-label="Back to home"
          title="Back to home"
        >
          <PixelIcon name="back" />
        </Link>
        <h1>Settings</h1>
      </header>

      <section className="settings-group" aria-labelledby="settings-sound">
        <h2 id="settings-sound">Sound</h2>
        <div className="wg-panel settings-panel">
          <Toggle
            label="Sound effects"
            checked={soundOn}
            onChange={(on) => void change({ soundEffects: on })}
          />
          <label className="settings-range" htmlFor="settings-volume">
            Volume: {Math.round(audio.volume * 100)}%
            <input
              id="settings-volume"
              type="range"
              min="0"
              max="100"
              step="5"
              value={Math.round(audio.volume * 100)}
              onChange={(event) =>
                gameAudio.setVolume(Number(event.target.value) / 100)
              }
            />
          </label>
          {audio.blocked && (
            <p className="settings-note">
              Audio is unavailable or blocked. You can still play without sound.
            </p>
          )}
        </div>
      </section>

      <section className="settings-group" aria-labelledby="settings-gameplay">
        <h2 id="settings-gameplay">Gameplay</h2>
        <div className="wg-panel settings-panel">
          <Toggle
            label="Vibration"
            checked={values.vibration}
            disabled={!vibrationSupported()}
            onChange={(on) => void change({ vibration: on })}
          />
          {!vibrationSupported() && (
            <p className="settings-note">
              This device or browser cannot vibrate.
            </p>
          )}
          <Toggle
            label="Low-time warning"
            checked={values.lowTimeWarning}
            onChange={(on) => void change({ lowTimeWarning: on })}
          />
          <p className="settings-note">
            A sound and vibration in the last 5 seconds of a word challenge.
            Screen reader countdown announcements always stay on.
          </p>
        </div>
      </section>

      <section
        className="settings-group"
        aria-labelledby="settings-notifications"
      >
        <h2 id="settings-notifications">Notifications</h2>
        <div className="wg-panel settings-panel">
          <Toggle
            label="Match found"
            checked={values.matchFoundNotification}
            disabled={!notificationsSupported()}
            onChange={(on) => void changeNotification(on)}
          />
          <p className="settings-note">
            {notificationsSupported()
              ? 'A browser notification when an Online match is found while WordGame is in the background.'
              : 'This browser does not support notifications.'}
          </p>
        </div>
      </section>

      <p className="settings-feedback" role="status">
        {message}
      </p>
      {error && <p role="alert">{error}</p>}

      <section className="settings-group" aria-labelledby="settings-account">
        <h2 id="settings-account">Account</h2>
        <div className="wg-panel settings-panel">
          {signedIn ? (
            <ul className="settings-links">
              <li>
                <Link to="/account/settings">Names and avatar</Link>
              </li>
              <li>
                <Link to="/account/settings#account-security-title">
                  Password, recovery and sessions
                </Link>
              </li>
              <li>
                <Link to="/account/settings#account-privacy-title">
                  Data export and account deletion
                </Link>
              </li>
            </ul>
          ) : (
            <>
              <p className="settings-note">
                Playing as a guest: settings are saved on this device. Create an
                account to keep them on every device.
              </p>
              <ul className="settings-links">
                <li>
                  <Link to="/account/register">Create account</Link>
                </li>
                <li>
                  <Link to="/account/login">Log in</Link>
                </li>
              </ul>
            </>
          )}
        </div>
      </section>

      <footer className="settings-footer">
        WordGame 2.0 · <Link to="/privacy">Privacy</Link>
      </footer>
    </main>
  )
}
