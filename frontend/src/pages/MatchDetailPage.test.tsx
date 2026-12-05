// @vitest-environment jsdom
import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes } from 'react-router'
import { afterEach, expect, test, vi } from 'vitest'
import { ApiError } from '../services/api/client.ts'
import { playersApi, type PlayerMatchDetail } from '../services/api/players.ts'
import { defaultAvatar } from '../features/avatar/avatar.ts'
import { MatchDetailPage } from './MatchDetailPage.tsx'

afterEach(() => vi.restoreAllMocks())

const detail: PlayerMatchDetail = {
  matchId: 'match-1',
  mode: 'online',
  result: 'win',
  reason: 'completed',
  startedAt: '2026-12-01T10:00:00Z',
  finishedAt: '2026-12-01T10:14:00Z',
  players: [
    {
      seat: 0,
      displayName: 'Alice',
      score: 10,
      isYou: true,
      won: true,
      avatar: defaultAvatar,
    },
    {
      seat: 1,
      displayName: 'Anna',
      score: 4,
      isYou: false,
      won: false,
      avatar: defaultAvatar,
    },
  ],
  rounds: [
    {
      number: 1,
      categoryName: 'Animals',
      bidderSeat: 1,
      bid: 3,
      risk: false,
      callerSeat: 0,
      outcome: 'failed',
      acceptedWordCount: 1,
      words: [
        { text: 'Otter', status: 'accepted' },
        { text: 'Dragon', status: 'rejected' },
        { text: 'otter', status: 'duplicate' },
      ],
      points: [
        { seat: 0, points: 10 },
        { seat: 1, points: 0 },
      ],
    },
  ],
}

function show() {
  return render(
    <MemoryRouter initialEntries={['/profile/matches/match-1']}>
      <Routes>
        <Route path="/profile" element={<p>Profile page</p>} />
        <Route path="/profile/matches/:matchId" element={<MatchDetailPage />} />
      </Routes>
    </MemoryRouter>,
  )
}

test('shows the result, final scores and each recorded round', async () => {
  const get = vi.spyOn(playersApi, 'match').mockResolvedValue(detail)
  show()
  expect(screen.getByRole('status')).toHaveTextContent('Loading match')
  const banner = await screen.findByRole('region', { name: 'Match result' })
  expect(get).toHaveBeenCalledWith('match-1', expect.any(AbortSignal))
  expect(banner).toHaveTextContent('Win')
  expect(banner).toHaveTextContent('Online · 2 players · 14 min')
  expect(screen.getByText('You (Alice)')).toBeVisible()
  const round = screen.getByRole('heading', { name: 'Round 1 · Animals' })
    .parentElement!.parentElement!
  expect(round).toHaveTextContent(
    'Anna bid 3. You called the bluff. Anna named 1/3.',
  )
  expect(round).toHaveTextContent('+10 You')
  const words = within(round).getByRole('list', { name: 'Words in round 1' })
  expect(
    within(words)
      .getAllByRole('listitem')
      .map((item) => item.textContent),
  ).toEqual(['Otter, accepted', 'Dragon, not accepted', 'otter, duplicate'])
  expect(within(words).getByText('Dragon').tagName).toBe('S')
  await userEvent
    .setup()
    .click(screen.getByRole('link', { name: 'Back to profile' }))
  expect(await screen.findByText('Profile page')).toBeVisible()
})

test('older matches show a summary instead of invented rounds', async () => {
  vi.spyOn(playersApi, 'match').mockResolvedValue({
    ...detail,
    startedAt: null,
    rounds: null,
    reason: 'forfeit',
  })
  show()
  expect(
    await screen.findByText(/Round details were not recorded for this match/),
  ).toBeVisible()
  expect(screen.queryByRole('heading', { name: /^Round 1/ })).toBeNull()
  const banner = screen.getByRole('region', { name: 'Match result' })
  expect(banner).not.toHaveTextContent('min')
  expect(banner).toHaveTextContent('Ended by forfeit: Anna left the match.')
})

test('deleted opponents keep their anonymized label', async () => {
  vi.spyOn(playersApi, 'match').mockResolvedValue({
    ...detail,
    players: [
      detail.players[0]!,
      { ...detail.players[1]!, displayName: 'Deleted player' },
    ],
  })
  show()
  expect(
    await screen.findByText(/Deleted player bid 3\. You called the bluff\./),
  ).toBeVisible()
})

test('a match outside your history is not found and errors can be retried', async () => {
  const get = vi
    .spyOn(playersApi, 'match')
    .mockRejectedValueOnce(new ApiError(500, { title: 'Server unavailable.' }))
    .mockResolvedValueOnce(detail)
  const view = show()
  expect(await screen.findByRole('alert')).toHaveTextContent(
    'Server unavailable.',
  )
  await userEvent.setup().click(screen.getByRole('button', { name: 'Retry' }))
  expect(
    await screen.findByRole('region', { name: 'Match result' }),
  ).toBeVisible()
  expect(get).toHaveBeenCalledTimes(2)
  view.unmount()

  get.mockRejectedValueOnce(new ApiError(404, { title: 'Match not found.' }))
  show()
  expect(
    await screen.findByRole('heading', { name: 'Match not found' }),
  ).toBeVisible()
})
