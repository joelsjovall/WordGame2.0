import { apiClient } from './api/client.ts'
import type { components } from './api/generated.ts'
import { gameAudio } from './gameAudio.ts'
import { gameHaptics } from './gameHaptics.ts'

// F064. Sound and vibration keep their existing stores; this module adds the low-time warning and the
// match-found and friend-invite notifications and syncs them for registered players. Guests keep everything on the device.
export type Preferences = {
  soundEffects: boolean
  vibration: boolean
  lowTimeWarning: boolean
  matchFoundNotification: boolean
  inviteNotification: boolean
}
type ServerPreferences = components['schemas']['PreferencesResponse']
type Stored = Pick<
  Preferences,
  'lowTimeWarning' | 'matchFoundNotification' | 'inviteNotification'
> & {
  changedAt: string | null
}

export const defaultPreferences: Preferences = {
  soundEffects: false,
  vibration: false,
  lowTimeWarning: true,
  matchFoundNotification: false,
  inviteNotification: false,
}
const storageKey = 'wordgame.preferences.v1'
const path = '/api/v1/accounts/me/preferences'

type Dependencies = {
  storage: () => Pick<Storage, 'getItem' | 'setItem'>
  audio: Pick<typeof gameAudio, 'subscribe' | 'getSnapshot' | 'enable' | 'mute'>
  haptics: Pick<typeof gameHaptics, 'subscribe' | 'getSnapshot' | 'setEnabled'>
  load: () => Promise<{ preferences: ServerPreferences | null }>
  save: (
    value: Preferences,
  ) => Promise<{ preferences: ServerPreferences | null }>
  notificationsGranted: () => boolean
  now: () => Date
}

function read(storage: Dependencies['storage']): Stored {
  const fallback: Stored = {
    lowTimeWarning: defaultPreferences.lowTimeWarning,
    matchFoundNotification: defaultPreferences.matchFoundNotification,
    inviteNotification: defaultPreferences.inviteNotification,
    changedAt: null,
  }
  try {
    const value: unknown = JSON.parse(storage().getItem(storageKey) ?? 'null')
    if (!value || typeof value !== 'object') return fallback
    const record = value as Record<string, unknown>
    return {
      lowTimeWarning:
        typeof record.lowTimeWarning === 'boolean'
          ? record.lowTimeWarning
          : fallback.lowTimeWarning,
      matchFoundNotification:
        typeof record.matchFoundNotification === 'boolean'
          ? record.matchFoundNotification
          : fallback.matchFoundNotification,
      inviteNotification:
        typeof record.inviteNotification === 'boolean'
          ? record.inviteNotification
          : fallback.inviteNotification,
      changedAt:
        typeof record.changedAt === 'string' &&
        !Number.isNaN(Date.parse(record.changedAt))
          ? record.changedAt
          : null,
    }
  } catch {
    return fallback
  }
}

export function createPreferences(dependencies: Dependencies) {
  let stored = read(dependencies.storage)
  let account = false
  let snapshot: Preferences = compute()
  const listeners = new Set<() => void>()

  function compute(): Preferences {
    return {
      soundEffects: !dependencies.audio.getSnapshot().muted,
      vibration: dependencies.haptics.getSnapshot(),
      lowTimeWarning: stored.lowTimeWarning,
      matchFoundNotification: stored.matchFoundNotification,
      inviteNotification: stored.inviteNotification,
    }
  }
  function publish() {
    const next = compute()
    if (
      (Object.keys(next) as (keyof Preferences)[]).some(
        (key) => next[key] !== snapshot[key],
      )
    )
      snapshot = next
    listeners.forEach((listener) => listener())
  }
  function persist(change: Partial<Stored>) {
    stored = { ...stored, ...change }
    try {
      dependencies.storage().setItem(storageKey, JSON.stringify(stored))
    } catch {
      /* Storage is optional, including in private browsing. */
    }
  }
  dependencies.audio.subscribe(publish)
  dependencies.haptics.subscribe(publish)

  // Server values never turn on sound (browsers need a tap) or notifications (permission is per device).
  function apply(value: ServerPreferences) {
    if (!value.soundEffects) dependencies.audio.mute()
    dependencies.haptics.setEnabled(value.vibration)
    persist({
      lowTimeWarning: value.lowTimeWarning,
      matchFoundNotification:
        value.matchFoundNotification && dependencies.notificationsGranted(),
      inviteNotification:
        value.inviteNotification && dependencies.notificationsGranted(),
      changedAt: value.updatedAt,
    })
    publish()
  }

  return {
    subscribe(listener: () => void) {
      listeners.add(listener)
      return () => {
        listeners.delete(listener)
      }
    },
    getSnapshot: () => snapshot,
    // Call from the player's own action: turning sound on needs a user gesture.
    async set(change: Partial<Preferences>): Promise<void> {
      if (change.soundEffects === true) await dependencies.audio.enable()
      if (change.soundEffects === false) dependencies.audio.mute()
      if (change.vibration !== undefined)
        dependencies.haptics.setEnabled(change.vibration)
      persist({
        ...(change.lowTimeWarning === undefined
          ? {}
          : { lowTimeWarning: change.lowTimeWarning }),
        ...(change.matchFoundNotification === undefined
          ? {}
          : { matchFoundNotification: change.matchFoundNotification }),
        ...(change.inviteNotification === undefined
          ? {}
          : { inviteNotification: change.inviteNotification }),
        changedAt: dependencies.now().toISOString(),
      })
      publish()
      if (account) {
        const saved = await dependencies.save(snapshot)
        if (saved.preferences)
          persist({ changedAt: saved.preferences.updatedAt })
      }
    },
    // After sign-in (and on load while signed in): the newer side wins. An account without saved
    // preferences takes this device's values, so a guest who registers keeps their settings.
    async signedIn(): Promise<void> {
      account = true
      const { preferences } = await dependencies.load()
      if (!account) return
      const local = stored.changedAt ? Date.parse(stored.changedAt) : null
      if (
        !preferences ||
        (local !== null && local > Date.parse(preferences.updatedAt))
      ) {
        const saved = await dependencies.save(snapshot)
        if (saved.preferences)
          persist({ changedAt: saved.preferences.updatedAt })
        return
      }
      apply(preferences)
    },
    signedOut() {
      account = false
    },
  }
}

export const preferences = createPreferences({
  storage: () => window.localStorage,
  audio: gameAudio,
  haptics: gameHaptics,
  load: () =>
    apiClient.request(path, { credentials: 'include', cache: 'no-store' }),
  save: (value) =>
    apiClient.request(path, {
      method: 'PUT',
      credentials: 'include',
      body: value,
    }),
  notificationsGranted: () =>
    typeof Notification !== 'undefined' &&
    Notification.permission === 'granted',
  now: () => new Date(),
})

// Shown only when the player opted in, the browser granted permission and the tab is in the background.
export function notifyMatchFound() {
  if (
    !notificationsAllowed('matchFoundNotification') ||
    document.visibilityState === 'visible'
  )
    return
  try {
    new Notification('WordGame: match found', {
      body: 'Accept the match before the invitation expires.',
      tag: 'wordgame-match-found',
    })
  } catch {
    /* Some browsers only allow notifications from a service worker. */
  }
}

export function notificationsAllowed(
  key: 'matchFoundNotification' | 'inviteNotification',
) {
  return (
    preferences.getSnapshot()[key] &&
    typeof Notification !== 'undefined' &&
    Notification.permission === 'granted'
  )
}

// F064/F066: a friend's lobby invite, under the same rules as the match-found notification.
export function notifyFriendInvite(fromDisplayName: string) {
  if (
    !notificationsAllowed('inviteNotification') ||
    document.visibilityState === 'visible'
  )
    return
  try {
    new Notification('WordGame: lobby invite', {
      body: `${fromDisplayName} invited you to a Party lobby.`,
      tag: 'wordgame-friend-invite',
    })
  } catch {
    /* Some browsers only allow notifications from a service worker. */
  }
}
