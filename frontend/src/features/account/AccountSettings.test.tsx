// @vitest-environment jsdom
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, expect, test, vi } from 'vitest'
import { accountsApi } from '../../services/api/accounts.ts'
import { ApiError } from '../../services/api/client.ts'
import { playersApi } from '../../services/api/players.ts'
import { DisplayNameSettings } from './DisplayNameSettings.tsx'
import { SessionList } from './SessionList.tsx'

afterEach(() => vi.restoreAllMocks())

const profile = {
  id: 'player-1',
  kind: 'account' as const,
  avatar: {
    skin: '#F2B48C',
    hair: '#5B3A29',
    shirt: '#FF5D8F',
    hairStyle: 'short',
    hat: 'none',
  },
  memberSince: '2026-11-30T10:00:00Z',
  rank: { status: 'unranked' as const },
  progression: { level: 1, xp: 0, levelXp: 0, nextLevelXp: 100 },
}

test('the display name is saved through the server and cooldown errors are shown', async () => {
  const user = userEvent.setup()
  const onUpdated = vi.fn()
  const update = vi
    .spyOn(playersApi, 'updateDisplayName')
    .mockResolvedValueOnce({ ...profile, displayName: 'Countess' })
    .mockRejectedValueOnce(
      new ApiError(409, {
        title: 'You can change your display name again after 2027-01-04.',
      }),
    )
  render(<DisplayNameSettings displayName="Ada" onUpdated={onUpdated} />)

  const input = screen.getByLabelText('Display name')
  await user.clear(input)
  await user.type(input, ' Countess ')
  await user.click(screen.getByRole('button', { name: 'Save display name' }))
  expect(await screen.findByRole('status')).toHaveTextContent(
    'Display name updated.',
  )
  expect(update).toHaveBeenCalledWith('Countess')
  expect(onUpdated).toHaveBeenCalledWith('Countess')

  await user.click(screen.getByRole('button', { name: 'Save display name' }))
  expect(await screen.findByRole('alert')).toHaveTextContent('2027-01-04')
})

test('other devices can be signed out but the current one cannot', async () => {
  const user = userEvent.setup()
  vi.spyOn(accountsApi, 'sessions').mockResolvedValue([
    {
      id: 'current',
      deviceLabel: 'Firefox on Windows',
      createdAt: '2026-12-01T10:00:00Z',
      lastSeenAt: '2026-12-05T10:00:00Z',
      current: true,
    },
    {
      id: 'phone',
      deviceLabel: 'Safari on iOS',
      createdAt: '2026-12-02T10:00:00Z',
      lastSeenAt: '2026-12-04T10:00:00Z',
      current: false,
    },
  ])
  const revoke = vi.spyOn(accountsApi, 'revokeSession').mockResolvedValue()
  render(<SessionList />)

  expect(await screen.findByText('Safari on iOS')).toBeVisible()
  expect(screen.getByText('This device')).toBeVisible()
  const buttons = screen.getAllByRole('button', {
    name: 'Sign out this device',
  })
  expect(buttons).toHaveLength(1)
  await user.click(buttons[0]!)
  expect(revoke).toHaveBeenCalledWith('phone')
  expect(screen.queryByText('Safari on iOS')).toBeNull()
  expect(screen.getByText('Firefox on Windows')).toBeVisible()
})
