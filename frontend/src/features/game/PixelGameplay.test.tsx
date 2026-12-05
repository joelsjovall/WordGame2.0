// @vitest-environment jsdom
import { render, renderHook, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, test, vi } from 'vitest'
import { GameControls } from './GameControls.tsx'
import { useBidLog } from './useBidLog.ts'
import { gameFixture as game } from '../../../tests/fixtures/game.ts'
import type { GameState } from '../../services/api/games.ts'

const challengeState: GameState = {
  ...game,
  round: {
    ...game.round!,
    status: 'challenge',
    activePlayerId: 'host',
    challenge: {
      id: 'challenge',
      playerId: 'host',
      callerId: 'bob',
      requiredWordCount: 3,
      acceptedWordCount: 1,
      startedAt: game.serverTime,
      deadline: '2026-11-19T12:00:05Z',
      outcome: 'pending',
      submissions: [
        { text: 'Stockholm', status: 'accepted' },
        { text: 'Nope', status: 'rejected' },
      ],
    },
  },
}

test('the bid stepper only offers valid bids and names the raise', async () => {
  const send = vi.fn()
  render(<GameControls state={game} playerId="bob" busy={false} send={send} />)
  const minimum = (game.round!.highestBid?.wordCount ?? 0) + 1
  const user = userEvent.setup()
  expect(screen.getByRole('button', { name: 'Lower bid' })).toBeDisabled()
  await user.click(screen.getByRole('button', { name: 'Raise bid' }))
  expect(screen.getByLabelText('Your bid')).toHaveValue(minimum + 1)
  expect(screen.getByRole('button', { name: 'Lower bid' })).toBeEnabled()
  const raise = screen.getByRole('button', {
    name: `${game.round!.highestBid ? 'Raise to' : 'Bid'} ${minimum + 1}`,
  })
  await user.click(raise)
  expect(send).toHaveBeenCalledWith({
    type: 'placeBid',
    wordCount: minimum + 1,
    risk: false,
  })
})

test('the challenge names who called whom and lists the newest word first', () => {
  render(
    <GameControls
      state={challengeState}
      playerId="host"
      busy={false}
      send={vi.fn()}
    />,
  )
  const caller = game.players.find((player) => player.id === 'bob')!
  expect(
    screen.getByText(`${caller.displayName} called your bluff!`),
  ).toBeVisible()
  // Prove it only prompts before the first word.
  expect(screen.queryByRole('button', { name: 'Prove it' })).toBeNull()
  const words = within(screen.getByLabelText('Submitted words')).getAllByRole(
    'listitem',
  )
  expect(words[0]).toHaveTextContent('Noperejected')
  expect(words[1]).toHaveTextContent('Stockholmaccepted')
  expect(
    screen.getByRole('progressbar', { name: 'Challenge time' }),
  ).toBeVisible()
  expect(screen.getByRole('button', { name: 'Send' })).toBeDisabled()
})

test('the bid log keeps each highest bid seen this round and resets next round', () => {
  const round = game.round!
  const withBid = (wordCount: number, playerId: string): GameState => ({
    ...game,
    round: { ...round, highestBid: { playerId, wordCount, risk: false } },
  })
  const { result, rerender } = renderHook(
    ({ state }: { state: GameState }) => useBidLog(state),
    { initialProps: { state: withBid(2, 'host') } },
  )
  rerender({ state: withBid(3, 'bob') })
  rerender({ state: withBid(3, 'bob') })
  expect(result.current.map((bid) => bid.wordCount)).toEqual([2, 3])
  rerender({
    state: { ...game, round: { ...round, id: 'next', highestBid: null } },
  })
  expect(result.current).toEqual([])
})
