// @vitest-environment jsdom
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, expect, test, vi } from 'vitest'
import { ApiError } from '../../services/api/client.ts'
import { accountsApi } from '../../services/api/accounts.ts'
import { authStore } from '../../services/auth/auth.ts'
import { GuestLinkPrompt } from './GuestLinkPrompt.tsx'

const linked = {
  state: 'authenticated' as const,
  player: {
    id: 'guest-player',
    displayName: 'Player One',
    avatar: {
      skin: '#F2B48C',
      hair: '#5B3A29',
      shirt: '#FF5D8F',
      hairStyle: 'short',
      hat: 'none',
    },
    level: 1,
  },
}

afterEach(() => vi.restoreAllMocks())

test('Case C links only after explicit confirmation', async () => {
  const user = userEvent.setup()
  const link = vi.spyOn(accountsApi, 'linkGuest').mockResolvedValue(linked)
  const done = vi.fn()
  render(
    <GuestLinkPrompt
      offer={{ outcome: 'offer', intentId: 'intent-1' }}
      onDone={done}
    />,
  )
  expect(
    screen.getByRole('heading', { name: 'Keep your guest progress?' }),
  ).toBeVisible()
  expect(screen.getByText(/cannot be added later/)).toBeVisible()
  expect(link).not.toHaveBeenCalled()
  await user.click(
    screen.getByRole('button', { name: 'Keep my guest progress' }),
  )
  expect(link).toHaveBeenCalledWith('intent-1')
  expect(done).toHaveBeenCalledOnce()
  expect(authStore.getPlayer()?.id).toBe('guest-player')
})

test('declining Case C explains that the guest progress stays behind', async () => {
  const user = userEvent.setup()
  const link = vi.spyOn(accountsApi, 'linkGuest')
  const done = vi.fn()
  render(
    <GuestLinkPrompt
      offer={{ outcome: 'offer', intentId: 'intent-1' }}
      onDone={done}
    />,
  )
  await user.click(screen.getByRole('button', { name: 'Not now' }))
  expect(
    screen.getByRole('heading', { name: 'Your guest games stay separate' }),
  ).toBeVisible()
  await user.click(screen.getByRole('button', { name: 'Continue' }))
  expect(done).toHaveBeenCalledOnce()
  expect(link).not.toHaveBeenCalled()
})

test('Case D explains that histories are never merged', () => {
  render(
    <GuestLinkPrompt
      offer={{ outcome: 'kept-separate', intentId: null }}
      onDone={() => undefined}
    />,
  )
  expect(screen.getByText(/two histories are never merged/)).toBeVisible()
  expect(
    screen.queryByRole('button', { name: /Keep my guest progress/ }),
  ).toBeNull()
})

test('an expired offer shows the server message and does not continue', async () => {
  const user = userEvent.setup()
  vi.spyOn(accountsApi, 'linkGuest').mockRejectedValue(
    new ApiError(404, { title: 'This link offer has expired.' }),
  )
  const done = vi.fn()
  render(
    <GuestLinkPrompt
      offer={{ outcome: 'offer', intentId: 'intent-1' }}
      onDone={done}
    />,
  )
  await user.click(
    screen.getByRole('button', { name: 'Keep my guest progress' }),
  )
  expect(await screen.findByRole('alert')).toHaveTextContent('expired')
  expect(done).not.toHaveBeenCalled()
})
