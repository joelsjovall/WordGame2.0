// @vitest-environment jsdom
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router'
import { expect, test, vi } from 'vitest'
import {
  accountsApi,
  type OnlineHistoryMatch,
} from '../services/api/accounts.ts'
import { ProfilePage } from './ProfilePage.tsx'

const firstMatch: OnlineHistoryMatch = {
  matchId: 'match-1',
  completedAt: '2026-12-01T10:00:00Z',
  reason: 'completed',
  players: [
    {
      playerId: 'player-1',
      displayName: 'Player One',
      score: 3,
      won: true,
      draw: false,
      successfulBluffChallenges: 1,
      failedBluffChallenges: 0,
    },
    {
      playerId: 'player-2',
      displayName: 'Player Two',
      score: 1,
      won: false,
      draw: false,
      successfulBluffChallenges: 0,
      failedBluffChallenges: 1,
    },
  ],
}

test('profile shows saved Online results, Unranked rank, and more history', async () => {
  const user = userEvent.setup()
  vi.spyOn(accountsApi, 'current').mockResolvedValue({
    playerId: 'player-1',
    username: 'player_1',
    createdAt: '2026-11-30T10:00:00Z',
    recoveryVerified: true,
    recoveryCodesExpireAt: '2026-12-30T10:00:00Z',
  })
  vi.spyOn(accountsApi, 'statistics').mockResolvedValue({
    matchesPlayed: 2,
    wins: 1,
    losses: 1,
    draws: 0,
    winPercentage: 50,
    successfulBluffChallenges: 1,
    failedBluffChallenges: 0,
  })
  const history = vi
    .spyOn(accountsApi, 'history')
    .mockResolvedValueOnce({ items: [firstMatch], nextOffset: 1 })
    .mockResolvedValueOnce({
      items: [
        {
          ...firstMatch,
          matchId: 'match-2',
          players: firstMatch.players.map((player) => ({
            ...player,
            won: !player.won,
          })),
        },
      ],
      nextOffset: null,
    })

  render(
    <MemoryRouter>
      <ProfilePage />
    </MemoryRouter>,
  )

  expect(await screen.findByRole('heading', { name: 'player_1' })).toBeVisible()
  expect(screen.getByText('Unranked')).toBeVisible()
  expect(screen.getByText('1 shown')).toBeVisible()
  expect(screen.getByText('Online')).toBeVisible()
  expect(screen.getByText('Against Player Two')).toBeVisible()
  expect(
    screen.getByText(
      'Party match history is not available yet. Only completed, saved Online matches appear here.',
    ),
  ).toBeVisible()
  await user.click(screen.getByRole('button', { name: 'Load more matches' }))

  expect(await screen.findByText('2 shown')).toBeVisible()
  expect(screen.queryByRole('button', { name: 'Load more matches' })).toBeNull()
  expect(history).toHaveBeenCalledWith(1)
})
