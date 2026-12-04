import assert from 'node:assert/strict'
import { test } from 'vitest'
import { ApiError } from '../src/services/api/client.ts'
import { createAuthStore } from '../src/services/auth/authStore.ts'

test('the auth store starts loading and resolves to guest or authenticated', async () => {
  const guest = createAuthStore(async () => {
    throw new ApiError(401)
  })
  assert.equal(guest.getState(), 'loading')
  await guest.load()
  assert.equal(guest.getState(), 'guest')

  const account = createAuthStore(async () => ({ username: 'Player' }))
  const seen: string[] = []
  account.subscribe((state) => seen.push(state))
  await account.load()
  account.unauthorized()
  account.unauthorized()
  assert.deepEqual(seen, ['authenticated', 'expired'])
})

test('unexpected failures are not mistaken for a guest session', async () => {
  const store = createAuthStore(async () => {
    throw new ApiError(500)
  })
  await assert.rejects(store.load())
  assert.equal(store.getState(), 'loading')
})
