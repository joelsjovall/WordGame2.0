// @vitest-environment jsdom
import { render, screen } from '@testing-library/react'
import { expect, test } from 'vitest'
import { MatchReplay } from './MatchReplay.tsx'
import type { components } from '../../services/api/generated.ts'

type Result = components['schemas']['MatchResultResponse']

test('shows round chronology, bluff outcome, and score changes', () => {
  const result: Result = {
    gameId: 'game',
    format: 'party',
    completedRoundCount: 1,
    isTie: false,
    winnerIds: ['caller'],
    standings: [
      { playerId: 'bidder', displayName: 'Ada', score: 0, rank: 2 },
      { playerId: 'caller', displayName: 'Bo', score: 10, rank: 1 },
    ],
    rounds: [
      {
        roundId: 'round',
        roundNumber: 1,
        category: { id: 'months', name: 'Months', difficulty: 'easy' },
        challengeId: 'challenge',
        bidderId: 'bidder',
        callerId: 'caller',
        winnerId: 'caller',
        requiredWordCount: 3,
        acceptedWordCount: 2,
        outcome: 'failed',
        risk: true,
        submissions: [],
        bids: [{ playerId: 'bidder', wordCount: 3, risk: true }],
        scores: [{ playerId: 'caller', pointsAwarded: 10, totalPoints: 10 }],
      },
    ],
  }
  render(<MatchReplay result={result} />)
  expect(screen.getByText('Round 1: Months')).toBeVisible()
  expect(screen.getByText(/Ada bid 3 words with risk/)).toBeVisible()
  expect(screen.getByText(/Bo called the bluff/)).toBeVisible()
  expect(screen.getByText('Bo: +10 (10 total)')).toBeVisible()
})
