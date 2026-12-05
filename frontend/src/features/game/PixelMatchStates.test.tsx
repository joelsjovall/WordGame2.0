// @vitest-environment jsdom
import { render, screen } from '@testing-library/react'
import { expect, test, vi } from 'vitest'
import { ReconnectionBanner } from './ReconnectionBanner.tsx'
import { MatchOutcomeHero } from './MatchOutcomeHero.tsx'
import { GameControls } from './GameControls.tsx'
import { PlayerScoreboard } from './PlayerScoreboard.tsx'
import { defaultAvatar } from '../avatar/avatar.ts'
import { gameFixture as game } from '../../../tests/fixtures/game.ts'
import type { GameState } from '../../services/api/games.ts'

const dropped = (format: 'online' | 'party'): GameState => ({
  ...game,
  match: { ...game.match, format },
  players: game.players.map((player) =>
    player.id === 'bob'
      ? {
          ...player,
          isConnected: false,
          reconnectUntil: new Date(
            Date.parse(game.serverTime) + 24000,
          ).toISOString(),
        }
      : player,
  ),
})

test.each([
  ['online', 'they forfeit and you win'],
  ['party', 'their turns are skipped'],
] as const)(
  'the %s reconnection banner shows the grace countdown and what happens next',
  (format, consequence) => {
    render(<ReconnectionBanner state={dropped(format)} playerId="host" />)
    expect(screen.getByText(/Bob/).closest('p')).toHaveTextContent(
      'Bob lost connection. Waiting for them to reconnect: 24 seconds left.',
    )
    expect(screen.getByText(new RegExp(consequence))).toBeVisible()
  },
)

test('players do not see a banner about their own connection', () => {
  const { container } = render(
    <ReconnectionBanner state={dropped('online')} playerId="bob" />,
  )
  expect(container).toBeEmptyDOMElement()
})

test('watching players see the latest word as decorative letter tiles', () => {
  const state: GameState = {
    ...game,
    round: {
      ...game.round!,
      status: 'challenge',
      activePlayerId: 'host',
      challenge: {
        id: 'challenge',
        playerId: 'host',
        callerId: 'bob',
        requiredWordCount: 2,
        acceptedWordCount: 1,
        startedAt: game.serverTime,
        deadline: '2026-11-19T12:00:05Z',
        outcome: 'pending',
        submissions: [{ text: 'Oslo', status: 'accepted' }],
      },
    },
  }
  const { container } = render(
    <GameControls state={state} playerId="bob" busy={false} send={vi.fn()} />,
  )
  const tiles = container.querySelector('.game-live-tiles')!
  expect(tiles).toHaveAttribute('aria-hidden', 'true')
  expect(tiles.textContent).toBe('OSLO')
  expect(screen.queryByLabelText('Your word')).toBeNull()
})

test('the outcome headline crowns every top-ranked player', () => {
  const { container } = render(
    <MatchOutcomeHero
      headline="Draw!"
      standings={[
        { playerId: 'a', displayName: 'Ann', score: 4, rank: 1 },
        { playerId: 'b', displayName: 'Bo', score: 4, rank: 1 },
        { playerId: 'c', displayName: 'Cy', score: 1, rank: 3 },
      ]}
      players={[
        { id: 'a', avatar: { ...defaultAvatar, skin: '#7FB2FF' } },
        { id: 'b', avatar: defaultAvatar },
        { id: 'c', avatar: defaultAvatar },
      ]}
    />,
  )
  expect(screen.getByText('Draw!')).toBeVisible()
  const winners = container.querySelectorAll('.game-outcome-winner')
  expect(winners).toHaveLength(2)
  // Each crowned winner shows their own avatar from the player payload.
  expect(winners[0]!.querySelector('rect[fill="#7FB2FF"]')).not.toBeNull()
  expect(winners[1]!.querySelector('rect[fill="#7FB2FF"]')).toBeNull()
})

test('score cards show each player’s avatar from the game payload', () => {
  const { container } = render(
    <PlayerScoreboard
      state={{
        ...game,
        players: game.players.map((player) =>
          player.id === 'bob'
            ? { ...player, avatar: { ...defaultAvatar, shirt: '#2B2B2B' } }
            : player,
        ),
      }}
      playerId="host"
    />,
  )
  const cards = container.querySelectorAll('.game-scoreboard > li')
  expect(cards[1]!.querySelector('rect[fill="#2B2B2B"]')).not.toBeNull()
  expect(cards[0]!.querySelector('rect[fill="#2B2B2B"]')).toBeNull()
})
