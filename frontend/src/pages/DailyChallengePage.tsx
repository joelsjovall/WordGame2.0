import { useEffect, useState } from 'react'
import { Link } from 'react-router'
import { Button, Card, TextField } from '../components/ui.tsx'
import { apiErrorMessage } from '../services/api/client.ts'
import { dailyApi, type DailyChallenge } from '../services/api/daily.ts'

export function DailyChallengePage() {
  const [challenge, setChallenge] = useState<DailyChallenge | null>(null)
  const [word, setWord] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [shareMessage, setShareMessage] = useState('')
  const [now, setNow] = useState(0)
  const [offset, setOffset] = useState(0)
  function apply(next: DailyChallenge) {
    setOffset(Date.parse(next.serverTime) - Date.now())
    setNow(Date.now())
    setChallenge(next)
  }
  useEffect(() => {
    void dailyApi
      .get()
      .then((next) => {
        setOffset(Date.parse(next.serverTime) - Date.now())
        setNow(Date.now())
        setChallenge(next)
      })
      .catch((failure) => setError(apiErrorMessage(failure)))
    const timer = window.setInterval(() => setNow(Date.now()), 1000)
    return () => window.clearInterval(timer)
  }, [])
  const seconds =
    challenge?.deadline && now
      ? Math.max(
          0,
          Math.ceil((Date.parse(challenge.deadline) - now - offset) / 1000),
        )
      : 60
  const finished =
    challenge?.finished || (challenge?.deadline && now > 0 && seconds === 0)
  async function act(action: () => Promise<DailyChallenge>) {
    setBusy(true)
    setError('')
    try {
      apply(await action())
    } catch (failure) {
      setError(apiErrorMessage(failure))
    } finally {
      setBusy(false)
    }
  }
  async function share() {
    if (!challenge) return
    const text = `WordGame daily challenge ${challenge.day}: ${challenge.accepted}/${challenge.target} in ${challenge.categoryName}.`
    try {
      if (navigator.share)
        await navigator.share({ title: 'WordGame daily challenge', text })
      else if (navigator.clipboard?.writeText)
        await navigator.clipboard.writeText(text)
      else {
        setShareMessage(text)
        return
      }
      setShareMessage('Result shared or copied.')
    } catch (failure) {
      if (failure instanceof DOMException && failure.name === 'AbortError')
        return
      setShareMessage(text)
    }
  }
  return (
    <main className="page daily-page">
      <Link to="/">← WordGame</Link>
      <h1>Daily challenge</h1>
      <p>
        Everyone gets the same category and goal today. Name five accepted
        answers in 60 seconds.
      </p>
      {error && <p role="alert">{error}</p>}
      {challenge && (
        <Card>
          <p>UTC date: {challenge.day}</p>
          <h2>{challenge.categoryName}</h2>
          <p role="status">
            {challenge.accepted} of {challenge.target} accepted
            {challenge.deadline && !finished
              ? ` · ${seconds} seconds left`
              : ''}
          </p>
          {!challenge.deadline && (
            <Button disabled={busy} onClick={() => void act(dailyApi.start)}>
              Start challenge
            </Button>
          )}
          {challenge.deadline && !finished && (
            <form
              onSubmit={(event) => {
                event.preventDefault()
                const submitted = word.trim()
                if (!submitted || busy) return
                void act(() => dailyApi.submit(submitted))
                setWord('')
              }}
            >
              <TextField
                id="daily-word"
                label="Your answer"
                value={word}
                maxLength={80}
                required
                onChange={(event) => setWord(event.target.value)}
              />
              <Button type="submit" disabled={busy || !word.trim()}>
                Submit word
              </Button>
            </form>
          )}
          {finished && (
            <div>
              <p>
                {challenge.accepted >= challenge.target
                  ? 'Goal reached!'
                  : 'Time is up.'}{' '}
                Come back tomorrow for a new challenge.
              </p>
              <Button variant="secondary" onClick={() => void share()}>
                Share result
              </Button>
              {shareMessage && <p role="status">{shareMessage}</p>}
            </div>
          )}
          {challenge.words.length > 0 && (
            <ul aria-label="Your answers">
              {challenge.words.map((entry, index) => (
                <li key={index}>
                  {entry.text}: {entry.status}
                </li>
              ))}
            </ul>
          )}
        </Card>
      )}
    </main>
  )
}
