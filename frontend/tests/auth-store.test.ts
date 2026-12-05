import assert from 'node:assert/strict'
import { test } from 'vitest'
import { ApiError } from '../src/services/api/client.ts'
import { createAuthStore } from '../src/services/auth/authStore.ts'

const avatar = {
  skin: '#F2B48C',
  hair: '#5B3A29',
  shirt: '#FF5D8F',
  hairStyle: 'short',
  hat: 'none',
}
const player = { id: 'player-1', displayName: 'Player One', avatar, level: 1 }

test('the auth store starts loading and mirrors the server state', async () => {
  const anonymous = createAuthStore(async () => ({
    state: 'anonymous',
    player: null,
  }))
  assert.equal(anonymous.getState(), 'loading')
  await anonymous.load()
  assert.equal(anonymous.getState(), 'guest')

  const guest = createAuthStore(async () => ({
    state: 'guest',
    player: { ...player, displayName: null },
  }))
  await guest.load()
  assert.equal(guest.getState(), 'guest')
  assert.equal(guest.getPlayer()?.id, 'player-1')

  const account = createAuthStore(async () => ({
    state: 'authenticated',
    player,
  }))
  const seen: string[] = []
  account.subscribe((state) => seen.push(state))
  await account.load()
  assert.equal(account.getPlayer()?.displayName, 'Player One')
  account.unauthorized()
  account.unauthorized()
  assert.deepEqual(seen, ['authenticated', 'expired'])
  assert.equal(account.getPlayer(), null)
})

test('sign-in and sign-out transitions do not need another request', () => {
  const store = createAuthStore(async () => {
    throw new Error('not called')
  })
  store.signedIn({ state: 'authenticated', player })
  assert.equal(store.getState(), 'authenticated')
  store.signedOut()
  assert.equal(store.getState(), 'guest')
  assert.equal(store.getPlayer(), null)
})

test('a 401 means guest and unexpected failures are not mistaken for a guest session', async () => {
  const unauthorized = createAuthStore(async () => {
    throw new ApiError(401)
  })
  await unauthorized.load()
  assert.equal(unauthorized.getState(), 'guest')

  const store = createAuthStore(async () => {
    throw new ApiError(500)
  })
  await assert.rejects(store.load())
  assert.equal(store.getState(), 'loading')
})
