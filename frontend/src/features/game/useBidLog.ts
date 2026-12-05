import { useState } from 'react'
import type { GameState } from '../../services/api/games.ts'

export type LoggedBid = { playerId: string; wordCount: number; risk: boolean }

// Records each authoritative highest bid this client has seen in the current round. The server keeps
// no bid history, so a reloaded page starts its log at the current highest bid.
export function useBidLog(state: GameState | null | undefined) {
  const [log, setLog] = useState<{ roundId: string; bids: LoggedBid[] }>({
    roundId: '',
    bids: [],
  })
  const round = state?.round
  const bid = round?.highestBid
  if (round) {
    const last = log.roundId === round.id ? log.bids.at(-1) : undefined
    const changed =
      log.roundId !== round.id ||
      (bid &&
        (last?.playerId !== bid.playerId || last.wordCount !== bid.wordCount))
    if (changed)
      setLog({
        roundId: round.id,
        bids: [
          ...(log.roundId === round.id ? log.bids : []),
          ...(bid
            ? [
                {
                  playerId: bid.playerId,
                  wordCount: bid.wordCount,
                  risk: bid.risk === true,
                },
              ]
            : []),
        ],
      })
  }
  return log.roundId === round?.id ? log.bids : []
}
