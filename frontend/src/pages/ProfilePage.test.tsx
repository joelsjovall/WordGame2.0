// @vitest-environment jsdom
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router'
import { afterEach, beforeEach, expect, test, vi } from 'vitest'
import { accountsApi } from '../services/api/accounts.ts'
import { ApiError } from '../services/api/client.ts'
import { playersApi, type PlayerMatch } from '../services/api/players.ts'
import { ProfilePage } from './ProfilePage.tsx'

const avatar = {
  skin: '#F2B48C',
  hair: '#5B3A29',
  shirt: '#FF5D8F',
  hairStyle: 'short',
  hat: 'none',
}
const progression = { level: 3, xp: 260, levelXp: 225, nextLevelXp: 375 }
const statistics = {
  matchesPlayed: 2,
  wins: 1,
  losses: 1,
  draws: 0,
  winPercentage: 50,
  successfulBluffChallenges: 1,
  failedBluffChallenges: 0,
}
const firstMatch: PlayerMatch = {
  matchId: 'match-1',
  mode: 'online',
  finishedAt: '2026-12-01T10:00:00Z',
  result: 'win',
  score: 3,
  reason: 'completed',
  opponents: [{ displayName: 'Player Two', score: 1 }],
}

beforeEach(() => sessionStorage.clear())
afterEach(() => vi.restoreAllMocks())

function renderPage() {
  render(
    <MemoryRouter>
      <ProfilePage />
    </MemoryRouter>,
  )
}

test('an account sees its display name, Unranked, real statistics and paged history', async () => {
  const user = userEvent.setup()
  vi.spyOn(playersApi, 'me').mockResolvedValue({
    id: 'player-1',
    kind: 'account',
    displayName: 'Player One',
    avatar,
    memberSince: '2026-11-30T10:00:00Z',
    rank: { status: 'unranked' },
    progression,
  })
  vi.spyOn(accountsApi, 'current').mockResolvedValue({
    playerId: 'player-1',
    username: 'private_login',
    createdAt: '2026-11-30T10:00:00Z',
    recoveryVerified: true,
    recoveryCodesExpireAt: null,
  })
  vi.spyOn(playersApi, 'statistics').mockResolvedValue(statistics)
  const matches = vi
    .spyOn(playersApi, 'matches')
    .mockResolvedValueOnce({ items: [firstMatch], nextCursor: 'cursor-1' })
    .mockResolvedValueOnce({
      items: [{ ...firstMatch, matchId: 'match-2', result: 'loss' }],
      nextCursor: null,
    })
  renderPage()

  expect(
    await screen.findByRole('heading', { name: 'Player One' }),
  ).toBeVisible()
  expect(screen.queryByText('private_login')).toBeNull()
  expect(screen.getByText(/Member since/)).toBeVisible()
  expect(screen.getAllByText('Unranked').length).toBeGreaterThan(0)
  // F065: the level and XP come from the server response.
  expect(screen.getByText('Level 3')).toBeVisible()
  expect(screen.getByText('260 XP · 115 XP to level 4')).toBeVisible()
  expect(
    screen.getByRole('progressbar', { name: 'Progress to level 4' }),
  ).toHaveAttribute('aria-valuetext', '35 of 150 XP')
  expect(screen.getByText('Recovery verified')).toBeVisible()
  expect(screen.getByText('Against Player Two')).toBeVisible()
  expect(screen.queryByRole('heading', { name: 'Keep this record' })).toBeNull()

  await user.click(screen.getByRole('button', { name: 'Load more matches' }))
  expect(await screen.findByText('2 shown')).toBeVisible()
  expect(screen.getByText('Loss')).toBeVisible()
  expect(screen.queryByRole('button', { name: 'Load more matches' })).toBeNull()
  expect(matches).toHaveBeenLastCalledWith('cursor-1', undefined, 'online')
})

test('the Party tab shows separate Party statistics and history', async () => {
  const user = userEvent.setup()
  vi.spyOn(playersApi, 'me').mockResolvedValue({
    id: 'player-1',
    kind: 'guest',
    displayName: null,
    avatar,
    memberSince: null,
    rank: { status: 'unranked' },
    progression,
  })
  const stats = vi
    .spyOn(playersApi, 'statistics')
    .mockResolvedValueOnce(statistics)
    .mockResolvedValueOnce({ ...statistics, matchesPlayed: 7 })
  const matches = vi
    .spyOn(playersApi, 'matches')
    .mockResolvedValueOnce({ items: [firstMatch], nextCursor: null })
    .mockResolvedValueOnce({
      items: [
        {
          ...firstMatch,
          matchId: 'party-1',
          mode: 'party',
          opponents: [
            { displayName: 'Ann', score: 2 },
            { displayName: 'Ben', score: 0 },
          ],
        },
      ],
      nextCursor: null,
    })
  renderPage()

  expect(
    await screen.findByRole('heading', { name: 'Online statistics' }),
  ).toBeVisible()
  // F063: Online matches open a detail view; Party matches have no recorded rounds.
  expect(
    screen.getByRole('link', { name: /^Match details, Win on / }),
  ).toHaveAttribute('href', '/profile/matches/match-1')
  await user.click(screen.getByRole('button', { name: 'Party' }))

  expect(
    await screen.findByRole('heading', { name: 'Party statistics' }),
  ).toBeVisible()
  expect(screen.getByRole('button', { name: 'Party' })).toHaveAttribute(
    'aria-pressed',
    'true',
  )
  expect(screen.getByText('7')).toBeVisible()
  expect(screen.getByText('Against Ann, Ben')).toBeVisible()
  expect(
    screen.getByRole('heading', { name: 'Party match history' }),
  ).toBeVisible()
  expect(stats).toHaveBeenLastCalledWith(undefined, 'party')
  expect(matches).toHaveBeenLastCalledWith(null, undefined, 'party')
  expect(screen.queryByRole('link', { name: /^Match details/ })).toBeNull()
})

test('a guest sees its own record, an empty history and a dismissible account prompt', async () => {
  const user = userEvent.setup()
  vi.spyOn(playersApi, 'me').mockResolvedValue({
    id: 'guest-1',
    kind: 'guest',
    displayName: null,
    avatar,
    memberSince: null,
    rank: { status: 'unranked' },
    progression,
  })
  const current = vi.spyOn(accountsApi, 'current')
  vi.spyOn(playersApi, 'statistics').mockResolvedValue({
    ...statistics,
    matchesPlayed: 0,
    wins: 0,
    losses: 0,
    winPercentage: 0,
  })
  vi.spyOn(playersApi, 'matches').mockResolvedValue({
    items: [],
    nextCursor: null,
  })
  renderPage()

  expect(
    await screen.findByRole('heading', { name: 'Guest player' }),
  ).toBeVisible()
  expect(screen.getByText(/No completed Online matches yet/)).toBeVisible()
  expect(current).not.toHaveBeenCalled()
  await user.click(screen.getByRole('button', { name: 'Not now' }))
  expect(screen.queryByRole('heading', { name: 'Keep this record' })).toBeNull()
  expect(
    sessionStorage.getItem('wordgame-profile-account-prompt-dismissed'),
  ).toBe('1')
})

test('without a session the page invites the player to play or sign in', async () => {
  vi.spyOn(playersApi, 'me').mockRejectedValue(new ApiError(401))
  renderPage()
  expect(
    await screen.findByRole('heading', { name: 'Keep your game history' }),
  ).toBeVisible()
  expect(screen.getByRole('link', { name: 'Log in' })).toBeVisible()
})

test('a failed load can be retried', async () => {
  const user = userEvent.setup()
  const me = vi
    .spyOn(playersApi, 'me')
    .mockRejectedValueOnce(new ApiError(500, { title: 'Server unavailable' }))
    .mockResolvedValue({
      id: 'guest-1',
      kind: 'guest',
      displayName: null,
      avatar,
      memberSince: null,
      rank: { status: 'unranked' },
      progression,
    })
  vi.spyOn(playersApi, 'statistics').mockResolvedValue(statistics)
  vi.spyOn(playersApi, 'matches').mockResolvedValue({
    items: [firstMatch],
    nextCursor: null,
  })
  renderPage()
  expect(await screen.findByRole('alert')).toBeVisible()
  await user.click(screen.getByRole('button', { name: 'Retry' }))
  expect(
    await screen.findByRole('heading', { name: 'Guest player' }),
  ).toBeVisible()
  expect(me).toHaveBeenCalledTimes(2)
})
