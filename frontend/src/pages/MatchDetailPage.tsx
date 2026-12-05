import { useEffect, useState } from 'react'
import { Link, useParams } from 'react-router'
import { ErrorState, LoadingState } from '../components/pixel.tsx'
import { Card } from '../components/ui.tsx'
import { PixelAvatar } from '../features/avatar/PixelAvatar.tsx'
import { ApiError, apiErrorMessage } from '../services/api/client.ts'
import { playersApi, type PlayerMatchDetail } from '../services/api/players.ts'
import '../features/account/account.css'

type Round = NonNullable<PlayerMatchDetail['rounds']>[number]
type Player = PlayerMatchDetail['players'][number]

const resultLabels: Record<string, string> = {
  win: 'Win',
  loss: 'Loss',
  draw: 'Draw',
}
const statusLabels = {
  accepted: 'accepted',
  rejected: 'not accepted',
  duplicate: 'duplicate',
} as const

function name(players: Player[], seat: number | null | undefined) {
  const player = seat == null ? undefined : players[seat]
  if (!player) return 'A player'
  return player.isYou ? 'You' : player.displayName
}

function duration(match: PlayerMatchDetail) {
  if (!match.startedAt) return null
  const minutes = Math.round(
    (Date.parse(match.finishedAt) - Date.parse(match.startedAt)) / 60000,
  )
  return minutes < 1 ? 'under 1 min' : `${minutes} min`
}

// Only recorded facts: older matches have no rounds, so they show the summary and say so.
function RoundCard({ round, players }: { round: Round; players: Player[] }) {
  const bidder = name(players, round.bidderSeat)
  const caller = name(players, round.callerSeat)
  const scored = round.points.filter((points) => points.points > 0)
  return (
    <li className="wg-panel match-round">
      <div className="match-round-heading">
        <h3>
          Round {round.number} · {round.categoryName}
        </h3>
        {scored.map((points) => (
          <span key={points.seat} className="match-round-points">
            +{points.points} {name(players, points.seat)}
          </span>
        ))}
      </div>
      <p>
        {bidder} bid {round.bid}
        {round.risk ? ' (risk)' : ''}. {caller} called the bluff. {bidder} named{' '}
        {round.acceptedWordCount}/{round.bid}
        {round.outcome === 'succeeded' ? ' and proved it.' : '.'}
      </p>
      {round.words.length > 0 ? (
        <ol
          className="match-words"
          aria-label={`Words in round ${round.number}`}
        >
          {round.words.map((word, index) => (
            <li key={index} data-status={word.status}>
              {word.status === 'accepted' ? word.text : <s>{word.text}</s>}
              <span className="sr-only">, {statusLabels[word.status]}</span>
            </li>
          ))}
        </ol>
      ) : (
        <p>No words were named.</p>
      )}
    </li>
  )
}

export function MatchDetailPage() {
  const { matchId = '' } = useParams()
  const [match, setMatch] = useState<PlayerMatchDetail | null>(null)
  const [error, setError] = useState('')
  const [missing, setMissing] = useState(false)
  const [attempt, setAttempt] = useState(0)

  useEffect(() => {
    const controller = new AbortController()
    void playersApi
      .match(matchId, controller.signal)
      .then((value) => {
        setMatch(value)
        setError('')
        setMissing(false)
      })
      .catch((failure: unknown) => {
        if (controller.signal.aborted) return
        if (failure instanceof ApiError && failure.status === 404)
          setMissing(true)
        else setError(apiErrorMessage(failure, 'Unable to load this match.'))
      })
    return () => controller.abort()
  }, [matchId, attempt])

  const back = (
    <Link to="/profile" className="match-back">
      Back to profile
    </Link>
  )

  if (missing)
    return (
      <main className="page account-page match-detail">
        {back}
        <Card>
          <h1>Match not found</h1>
          <p>This match is not in your history.</p>
        </Card>
      </main>
    )
  if (error)
    return (
      <main className="page account-page match-detail">
        {back}
        <h1>Match details</h1>
        <ErrorState
          title={error}
          onRetry={() => {
            setError('')
            setAttempt((value) => value + 1)
          }}
        />
      </main>
    )
  if (!match)
    return (
      <main className="page account-page match-detail">
        {back}
        <h1>Match details</h1>
        <LoadingState>Loading match</LoadingState>
      </main>
    )

  const length = duration(match)
  const ranked = [...match.players].sort((a, b) => b.score - a.score)
  const opponent = match.players.find((player) => !player.isYou)
  return (
    <main className="page account-page match-detail">
      {back}
      <h1>Match details</h1>
      <section
        className="match-banner"
        data-result={match.result}
        aria-label="Match result"
      >
        <p className="match-result">
          {resultLabels[match.result] ?? match.result}
        </p>
        <p>
          Online · {match.players.length} players
          {length ? ` · ${length}` : ''} ·{' '}
          <time dateTime={match.finishedAt}>
            {new Date(match.finishedAt).toLocaleString()}
          </time>
        </p>
        {match.reason === 'forfeit' && (
          <p className="match-reason">
            Ended by forfeit
            {match.result === 'win' && opponent
              ? `: ${opponent.displayName} left the match.`
              : match.result === 'loss'
                ? ': you left the match.'
                : '.'}
          </p>
        )}
        {match.reason === 'reconnectionExpired' && (
          <p className="match-reason">
            Ended after a disconnection
            {match.result === 'win' && opponent
              ? `: ${opponent.displayName} did not reconnect in time.`
              : match.result === 'loss'
                ? ': you did not reconnect in time.'
                : '.'}
          </p>
        )}
      </section>
      <section aria-labelledby="match-scores-title">
        <h2 id="match-scores-title">Final scores</h2>
        <ol className="match-scoreboard">
          {ranked.map((player) => (
            <li key={player.seat} data-you={player.isYou}>
              <PixelAvatar avatar={player.avatar} size={40} />
              <span>
                {player.isYou
                  ? `You (${player.displayName})`
                  : player.displayName}
              </span>
              <strong>{player.score} points</strong>
            </li>
          ))}
        </ol>
      </section>
      <section aria-labelledby="match-rounds-title">
        <h2 id="match-rounds-title">Round by round</h2>
        {match.rounds === null ? (
          <p>
            Round details were not recorded for this match. Only the final
            result is available.
          </p>
        ) : match.rounds.length === 0 ? (
          <p>No round was completed in this match.</p>
        ) : (
          <ol className="match-rounds">
            {match.rounds.map((round) => (
              <RoundCard
                key={round.number}
                round={round}
                players={match.players}
              />
            ))}
          </ol>
        )}
      </section>
    </main>
  )
}
