import { useEffect } from 'react'
import { useServerRemaining } from './useServerRemaining.ts'
import { gameAudio } from '../../services/gameAudio.ts'
import { gameHaptics } from '../../services/gameHaptics.ts'
import { preferences } from '../../services/preferences.ts'

export function ServerCountdown({
  deadline,
  serverTime,
  showUrgency = false,
  soundId,
}: {
  deadline: string
  serverTime: string
  showUrgency?: boolean
  soundId?: string
}) {
  const remaining = useServerRemaining(deadline, serverTime)
  const seconds = Math.ceil(remaining / 1000)
  useEffect(() => {
    // The spoken countdown below always stays; the low-time preference only covers sound and vibration.
    if (!preferences.getSnapshot().lowTimeWarning) return
    if (soundId && seconds > 0 && seconds <= 5)
      gameAudio.play(`${soundId}/warning`, 'warning')
    if (soundId && seconds === 5) gameHaptics.play('warning')
  }, [seconds, soundId])
  return (
    <span
      className="game-countdown"
      data-urgent={showUrgency && seconds > 0 && seconds <= 10}
    >
      <span key={seconds}>{seconds}</span>
      {showUrgency && (
        <span
          className="sr-only"
          role="status"
          aria-live="polite"
          aria-atomic="true"
        >
          {seconds === 0
            ? 'Time is up.'
            : seconds <= 5
              ? '5 seconds or less remaining.'
              : seconds <= 10
                ? '10 seconds or less remaining.'
                : ''}
        </span>
      )}
    </span>
  )
}
