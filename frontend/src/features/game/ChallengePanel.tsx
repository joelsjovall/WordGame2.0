import { useRef, useState } from 'react'
import { Button, Card, TextField } from '../../components/ui.tsx'
import { LetterTile, ProgressSlots, TimerBar } from '../../components/pixel.tsx'
import { ServerCountdown } from './ServerCountdown.tsx'
import type { GamePanelProps } from './gameTypes.ts'
import { useCompactEntry } from './useCompactEntry.ts'
import { useServerRemaining } from './useServerRemaining.ts'

function ChallengeTimerBar({
  deadline,
  serverTime,
  seconds,
}: {
  deadline: string
  serverTime: string
  seconds: number
}) {
  const remaining = useServerRemaining(deadline, serverTime) / 1000
  return (
    <TimerBar
      label="Challenge time"
      total={12}
      filled={Math.ceil((remaining / seconds) * 12)}
      low={remaining <= 10}
    />
  )
}

export function ChallengePanel({
  state,
  playerId,
  busy,
  send,
}: GamePanelProps) {
  const challenge = state.round!.challenge!
  const [word, setWord] = useState('')
  const entry = useRef<HTMLDivElement>(null)
  const input = useRef<HTMLInputElement>(null)
  const compact = useCompactEntry(entry)
  const canSubmit =
    challenge.playerId === playerId &&
    state.round?.activePlayerId === playerId &&
    challenge.outcome === 'pending'
  const name = (id: string) =>
    state.players.find((player) => player.id === id)?.displayName ??
    'Another player'
  const bidder = name(challenge.playerId)
  const latest = challenge.submissions.at(-1)
  const caller = name(challenge.callerId)
  const totalSeconds =
    state.match.challengeSeconds ??
    Math.max(
      1,
      (Date.parse(challenge.deadline) - Date.parse(challenge.startedAt)) / 1000,
    )
  return (
    <Card
      className="game-panel game-challenge"
      aria-labelledby="challenge-title"
    >
      <div className="game-called">
        <p className="eyebrow game-bluff-called">
          Bluff called · Time to prove it
        </p>
        <p className="game-called-text">
          {challenge.callerId === playerId ? 'You' : caller} called{' '}
          {challenge.playerId === playerId ? 'your' : `${bidder}’s`} bluff!
        </p>
        {canSubmit && challenge.submissions.length === 0 && (
          <Button variant="white" onClick={() => input.current?.focus()}>
            Prove it
          </Button>
        )}
      </div>
      <h2 id="challenge-title" className="game-panel-title">
        Word challenge
      </h2>
      <div ref={entry} className="game-challenge-entry" data-compact={compact}>
        <div className="game-challenge-summary">
          <div
            className="game-timer"
            role="timer"
            aria-label="Challenge time remaining"
          >
            Time remaining:{' '}
            <strong>
              <ServerCountdown
                key={challenge.id}
                deadline={challenge.deadline}
                serverTime={state.serverTime}
                showUrgency
                soundId={challenge.id}
              />
            </strong>{' '}
            seconds
          </div>
          <ChallengeTimerBar
            key={challenge.id}
            deadline={challenge.deadline}
            serverTime={state.serverTime}
            seconds={totalSeconds}
          />
          <p className="game-target">
            Name {challenge.requiredWordCount}: {state.round?.category?.name}
            <span className="game-target-count">
              {challenge.acceptedWordCount} of {challenge.requiredWordCount}{' '}
              words accepted
            </span>
          </p>
        </div>
        <ProgressSlots
          label="Accepted word progress"
          done={challenge.acceptedWordCount}
          total={challenge.requiredWordCount}
        />
        {challenge.outcome === 'succeeded' ? (
          <p className="wg-banner game-done" role="status">
            Done! {bidder} proved {challenge.requiredWordCount} words.
          </p>
        ) : canSubmit ? (
          <form
            className="game-word-form"
            onSubmit={(event) => {
              event.preventDefault()
              if (!busy && word.trim() && word.length <= 256) {
                send({ type: 'submitWord', word })
                setWord('')
              }
            }}
          >
            <TextField
              ref={input}
              label="Your word"
              id="challenge-word"
              required
              maxLength={256}
              autoComplete="off"
              autoCapitalize="none"
              autoCorrect="off"
              enterKeyHint="send"
              spellCheck={false}
              aria-describedby="challenge-word-help"
              value={word}
              onChange={(event) => setWord(event.target.value)}
            />
            <p id="challenge-word-help" className="sr-only">
              Submit one answer at a time. Each different accepted answer counts
              once.
            </p>
            <Button
              type="submit"
              variant="mint"
              busy={busy}
              disabled={busy || !word.trim()}
            >
              Send
            </Button>
          </form>
        ) : (
          <>
            <p role="status">{bidder} is naming words.</p>
            {latest && (
              // Visual only: the word list and the feedback status announce the same word.
              <div
                className="game-live-tiles"
                data-status={latest.status}
                aria-hidden="true"
              >
                {Array.from(latest.text.slice(0, 24)).map((letter, index) =>
                  letter.trim() ? (
                    <LetterTile
                      key={index}
                      letter={letter.toUpperCase()}
                      state={
                        latest.status === 'accepted' ? 'highlight' : 'default'
                      }
                    />
                  ) : (
                    <span key={index} className="game-tile-gap" />
                  ),
                )}
              </div>
            )}
          </>
        )}
      </div>
      <h3>Words on the table</h3>
      {challenge.submissions.length === 0 && (
        <p className="game-hint">No words submitted yet.</p>
      )}
      {/* Newest first; the reason is the server's verdict for each word. */}
      <ul className="game-words" aria-label="Submitted words">
        {challenge.submissions
          .map((submission, index) => (
            <li key={index} data-status={submission.status}>
              <span className="game-word">{submission.text}</span>
              <span className="game-word-reason">{submission.status}</span>
            </li>
          ))
          .reverse()}
      </ul>
      <p
        className="sr-only"
        role="status"
        aria-label="Word submission feedback"
        aria-atomic="true"
      >
        {challenge.submissions.length > 0 &&
          `Answer ${challenge.submissions.length}: ${challenge.submissions.at(-1)!.text}, ${challenge.submissions.at(-1)!.status}. ${challenge.acceptedWordCount} of ${challenge.requiredWordCount} accepted.`}
      </p>
    </Card>
  )
}
