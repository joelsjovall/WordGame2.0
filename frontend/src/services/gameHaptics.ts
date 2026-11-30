type HapticCue = 'bid' | 'bluff' | 'round' | 'victory' | 'warning'

const key = 'wordgame.haptics.v1'
let enabled = false
try {
  enabled = localStorage.getItem(key) === 'true'
} catch {
  /* Optional storage. */
}
const listeners = new Set<() => void>()

export const gameHaptics = {
  subscribe(listener: () => void) {
    listeners.add(listener)
    return () => {
      listeners.delete(listener)
    }
  },
  getSnapshot: () => enabled,
  setEnabled(value: boolean) {
    enabled = value
    try {
      localStorage.setItem(key, String(value))
    } catch {
      /* Optional storage. */
    }
    listeners.forEach((listener) => listener())
  },
  play(cue: HapticCue) {
    if (
      !enabled ||
      document.visibilityState !== 'visible' ||
      !navigator.vibrate
    )
      return
    const patterns: Record<HapticCue, number | number[]> = {
      bid: 20,
      bluff: [35, 40, 35],
      round: 45,
      victory: [40, 50, 40, 50, 70],
      warning: 20,
    }
    navigator.vibrate(patterns[cue])
  },
}
