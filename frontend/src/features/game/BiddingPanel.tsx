import { useState } from 'react'
import { Button, Card, IconButton } from '../../components/ui.tsx'
import { HeroNumber } from '../../components/pixel.tsx'
import type { GamePanelProps } from './gameTypes.ts'

const maximumBid = 2147483647

export function BiddingPanel({ state, playerId, busy, send }: GamePanelProps) {
  const round = state.round!
  const minimum = (round.highestBid?.wordCount ?? 0) + 1
  const [bid, setBid] = useState(String(minimum))
  const [risk, setRisk] = useState(false)
  const value = Number(bid)
  const valid =
    Number.isInteger(value) && value >= minimum && value <= maximumBid
  const shown = valid ? value : minimum
  const turn = round.activePlayerId === playerId
  const activeName =
    state.players.find((player) => player.id === round.activePlayerId)
      ?.displayName ?? 'Another player'
  const bidderName = state.players.find(
    (player) => player.id === round.highestBid?.playerId,
  )?.displayName
  const canCall = round.highestBid && round.highestBid.playerId !== playerId
  return (
    <Card className="game-panel game-bidding" aria-labelledby="bidding-title">
      <h2 id="bidding-title" className="game-panel-title">
        Bidding
      </h2>
      <div className="wg-panel game-category-card">
        <p className="game-card-label">Category</p>
        <p className="game-category-name">{round.category?.name}</p>
        {round.category?.difficulty && (
          <p className="game-category-difficulty">
            {round.category.difficulty}
          </p>
        )}
      </div>
      <div
        className="game-bid"
        data-risk={round.highestBid?.risk === true}
        key={round.highestBid?.wordCount}
        aria-live="polite"
      >
        <HeroNumber>{round.highestBid?.wordCount ?? '—'}</HeroNumber>
        <div>
          <p>
            {round.highestBid
              ? `Highest bid: ${round.highestBid.wordCount} words`
              : 'No bid yet.'}
          </p>
          {bidderName && <p>Bid by {bidderName}</p>}
          {round.highestBid?.risk && <p>Risk bid: double bonus at stake</p>}
        </div>
      </div>
      {turn ? (
        <>
          <form
            className="game-bid-form"
            onSubmit={(event) => {
              event.preventDefault()
              if (!busy && valid)
                send({ type: 'placeBid', wordCount: value, risk })
            }}
          >
            <label htmlFor="word-bid">Your bid</label>
            {/* The stepper only offers valid bids; the server still validates every bid. */}
            <div className="game-stepper-input">
              <IconButton
                label="Lower bid"
                disabled={busy || !valid || value <= minimum}
                onClick={() => setBid(String(value - 1))}
              >
                -
              </IconButton>
              <input
                id="word-bid"
                type="number"
                inputMode="numeric"
                min={minimum}
                max={maximumBid}
                required
                value={bid}
                disabled={busy}
                aria-describedby="bid-help"
                onChange={(event) => setBid(event.target.value)}
              />
              <IconButton
                label="Raise bid"
                disabled={busy || (valid && value >= maximumBid)}
                onClick={() => setBid(String(valid ? value + 1 : minimum))}
              >
                +
              </IconButton>
            </div>
            <p id="bid-help" className="game-hint">
              Bid at least {minimum} {minimum === 1 ? 'word' : 'words'}.
              {canCall && ' Or challenge the highest bid.'}
            </p>
            <label className="game-risk-bid">
              <input
                type="checkbox"
                checked={risk}
                disabled={busy}
                onChange={(event) => setRisk(event.target.checked)}
              />
              Risk bid: the winner of the challenge earns double bonus points.
            </label>
            <Button type="submit" busy={busy} disabled={busy || !valid}>
              {round.highestBid ? `Raise to ${shown}` : `Bid ${shown}`}
            </Button>
          </form>
          {canCall && (
            <div className="game-bluff">
              <p>Think they are bluffing? Make them prove it.</p>
              <Button
                variant="pink"
                disabled={busy}
                onClick={() => send({ type: 'callBluff' })}
              >
                Call the bluff!
              </Button>
            </div>
          )}
        </>
      ) : (
        <p role="status">{activeName} is bidding. Watch the stakes rise.</p>
      )}
    </Card>
  )
}
