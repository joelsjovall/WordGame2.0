import { expect, test, vi } from 'vitest'
import {
  createPreferences,
  defaultPreferences,
} from '../src/services/preferences.ts'

function setup(options: { saved?: string; granted?: boolean } = {}) {
  const store = new Map<string, string>()
  if (options.saved) store.set('wordgame.preferences.v1', options.saved)
  const audioListeners = new Set<() => void>()
  let audioState = { muted: true, volume: 0.35, ready: false, blocked: false }
  let haptics = false
  const audio = {
    subscribe: (listener: () => void) => {
      audioListeners.add(listener)
      return () => audioListeners.delete(listener)
    },
    getSnapshot: () => audioState,
    enable: vi.fn(async () => {
      audioState = { ...audioState, muted: false, ready: true }
      audioListeners.forEach((listener) => listener())
    }),
    mute: vi.fn(() => {
      audioState = { ...audioState, muted: true }
      audioListeners.forEach((listener) => listener())
    }),
  }
  const hapticsStore = {
    subscribe: () => () => undefined,
    getSnapshot: () => haptics,
    setEnabled: vi.fn((value: boolean) => {
      haptics = value
    }),
  }
  const load = vi.fn()
  const save = vi.fn(async (value: typeof defaultPreferences) => ({
    preferences: {
      ...value,
      updatedAt: '2026-12-05T12:00:00Z',
      friendInvites: true,
      inviteNotification: value.inviteNotification,
    },
  }))
  let now = new Date('2026-12-05T10:00:00Z')
  const preferences = createPreferences({
    storage: () => ({
      getItem: (key) => store.get(key) ?? null,
      setItem: (key, value) => void store.set(key, value),
    }),
    audio,
    haptics: hapticsStore,
    load,
    save,
    notificationsGranted: () => options.granted ?? false,
    now: () => now,
  })
  return {
    preferences,
    audio,
    hapticsStore,
    load,
    save,
    store,
    tick: (time: string) => {
      now = new Date(time)
    },
  }
}

test('defaults keep sound, vibration and notifications off and the low-time warning on', () => {
  expect(setup().preferences.getSnapshot()).toEqual(defaultPreferences)
  expect(defaultPreferences).toEqual({
    soundEffects: false,
    vibration: false,
    lowTimeWarning: true,
    matchFoundNotification: false,
    inviteNotification: false,
  })
})

test('invalid stored values fall back to defaults', () => {
  const { preferences } = setup({
    saved:
      '{"lowTimeWarning":"no","matchFoundNotification":1,"inviteNotification":"on","changedAt":"soon"}',
  })
  expect(preferences.getSnapshot()).toEqual(defaultPreferences)
  expect(setup({ saved: 'not json' }).preferences.getSnapshot()).toEqual(
    defaultPreferences,
  )
})

test('guests keep changes on the device and never call the server', async () => {
  const { preferences, save, store, audio } = setup()
  await preferences.set({ soundEffects: true, lowTimeWarning: false })
  expect(audio.enable).toHaveBeenCalledOnce()
  expect(preferences.getSnapshot()).toMatchObject({
    soundEffects: true,
    lowTimeWarning: false,
  })
  expect(JSON.parse(store.get('wordgame.preferences.v1')!)).toMatchObject({
    lowTimeWarning: false,
    changedAt: '2026-12-05T10:00:00.000Z',
  })
  expect(save).not.toHaveBeenCalled()
})

test('a new account takes the guest values on sign-in', async () => {
  const { preferences, load, save } = setup()
  await preferences.set({ vibration: true, lowTimeWarning: false })
  load.mockResolvedValue({ preferences: null })
  await preferences.signedIn()
  expect(save).toHaveBeenCalledWith({
    soundEffects: false,
    vibration: true,
    lowTimeWarning: false,
    matchFoundNotification: false,
    inviteNotification: false,
  })
})

test('newer local changes win; newer account values are applied', async () => {
  const local = setup()
  local.tick('2026-12-05T11:00:00Z')
  await local.preferences.set({ lowTimeWarning: false })
  local.load.mockResolvedValue({
    preferences: {
      ...defaultPreferences,
      updatedAt: '2026-12-05T09:00:00Z',
      friendInvites: true,
      inviteNotification: false,
    },
  })
  await local.preferences.signedIn()
  expect(local.save).toHaveBeenCalledOnce()
  expect(local.preferences.getSnapshot().lowTimeWarning).toBe(false)

  const remote = setup()
  await remote.preferences.set({ lowTimeWarning: false })
  remote.load.mockResolvedValue({
    preferences: {
      soundEffects: true,
      vibration: true,
      lowTimeWarning: true,
      matchFoundNotification: true,
      updatedAt: '2026-12-05T11:00:00Z',
      friendInvites: true,
      inviteNotification: true,
    },
  })
  await remote.preferences.signedIn()
  expect(remote.save).not.toHaveBeenCalled()
  // Sound needs a tap and notifications need this device's permission, so neither is switched on remotely.
  expect(remote.audio.enable).not.toHaveBeenCalled()
  expect(remote.preferences.getSnapshot()).toEqual({
    soundEffects: false,
    vibration: true,
    lowTimeWarning: true,
    matchFoundNotification: false,
    inviteNotification: false,
  })
})

test('signed-in changes are saved to the account until sign-out', async () => {
  const { preferences, load, save } = setup({ granted: true })
  load.mockResolvedValue({
    preferences: {
      ...defaultPreferences,
      updatedAt: '2026-12-05T11:00:00Z',
      friendInvites: true,
      inviteNotification: false,
    },
  })
  await preferences.signedIn()
  await preferences.set({ matchFoundNotification: true })
  expect(save).toHaveBeenLastCalledWith(
    expect.objectContaining({ matchFoundNotification: true }),
  )
  preferences.signedOut()
  await preferences.set({ lowTimeWarning: false })
  expect(save).toHaveBeenCalledOnce()
})

test('the invite notification syncs from the account only where this device granted permission', async () => {
  for (const granted of [true, false]) {
    const { preferences, load } = setup({ granted })
    load.mockResolvedValue({
      preferences: {
        ...defaultPreferences,
        inviteNotification: true,
        updatedAt: '2026-12-05T11:00:00Z',
        friendInvites: true,
      },
    })
    await preferences.signedIn()
    expect(preferences.getSnapshot().inviteNotification).toBe(granted)
  }
})
