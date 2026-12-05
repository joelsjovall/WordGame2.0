import { useNavigate } from 'react-router'
import { useEffect, useRef } from 'react'
import { gameAudio } from '../../services/gameAudio.ts'
import { lobbiesApi, type Lobby } from '../../services/api/lobbies.ts'
import { useLobbyActions } from '../lobby/useLobbyActions.ts'
import { MatchStandings } from './MatchStandings.tsx'
import { ShareMatchResult } from './ShareMatchResult.tsx'
import { BluffHighlight } from './BluffHighlight.tsx'
import { MatchReplay } from './MatchReplay.tsx'
import { MatchOutcomeHero } from './MatchOutcomeHero.tsx'
import { Button, Card } from '../../components/ui.tsx'
import './game.css'

export function PartyResults({
  lobby,
  playerId,
  accept,
}: {
  lobby: Lobby
  playerId: string
  accept: (next: Lobby) => void
}) {
  const navigate = useNavigate()
  const { act, error, busy } = useLobbyActions(lobby.id, accept)
  const result = lobby.lastResult
  const seriesStandings = [...(lobby.seriesStandings ?? [])].sort(
    (a, b) => b.wins - a.wins || b.totalScore - a.totalScore,
  )
  const seriesLeaders = seriesStandings.filter(
    (standing) =>
      standing.wins === seriesStandings[0]?.wins &&
      standing.totalScore === seriesStandings[0]?.totalScore,
  )
  const heading = useRef<HTMLHeadingElement>(null)
  useEffect(() => {
    if (document.activeElement === document.body) heading.current?.focus()
  }, [])
  useEffect(() => {
    if (result?.winnerIds.includes(playerId))
      gameAudio.play(`${result.gameId}/victory`, 'victory')
  }, [result, playerId])
  return (
    <Card className="game-results">
      <h1 ref={heading} tabIndex={-1}>
        Match results
      </h1>
      {lobby.lastResult ? (
        <>
          <MatchOutcomeHero
            headline={
              lobby.lastResult.isTie
                ? 'Draw!'
                : lobby.lastResult.winnerIds.includes(playerId)
                  ? 'You won!'
                  : 'Match over'
            }
            standings={lobby.lastResult.standings}
            players={lobby.players}
          />
          <h2 aria-live="polite" aria-atomic="true">
            {lobby.lastResult.isTie ? 'Shared victory' : 'Winner'}:{' '}
            {lobby.lastResult.standings
              .filter((standing) => standing.rank === 1)
              .map((standing) => standing.displayName)
              .join(', ')}
          </h2>
          <MatchStandings standings={lobby.lastResult.standings} />
          <BluffHighlight highlight={lobby.lastResult.bestBluffCall} />
          <MatchReplay result={lobby.lastResult} />
          {(lobby.settings.seriesLength ?? 1) > 1 && (
            <section aria-labelledby="tournament-title">
              <h3 id="tournament-title">
                Tournament · {lobby.seriesMatchCount} of{' '}
                {lobby.settings.seriesLength} matches
              </h3>
              <ol>
                {seriesStandings.map((standing) => (
                  <li key={standing.playerId}>
                    {standing.displayName}: {standing.wins} wins,{' '}
                    {standing.totalScore} total points
                  </li>
                ))}
              </ol>
              {lobby.seriesMatchCount >= lobby.settings.seriesLength && (
                <p role="status">
                  Tournament complete.{' '}
                  {seriesLeaders.length > 1 ? 'Shared winners' : 'Winner'}:{' '}
                  {seriesLeaders.map((leader) => leader.displayName).join(', ')}
                  .
                </p>
              )}
            </section>
          )}
          <ShareMatchResult
            standings={lobby.lastResult.standings}
            highlight={lobby.lastResult.bestBluffCall}
          />
        </>
      ) : (
        <p>This match ended without a final score.</p>
      )}
      {error && <p role="alert">{error}</p>}
      <div className="lobby-actions">
        {playerId === lobby.hostPlayerId && (
          <Button
            variant="pink"
            disabled={busy}
            onClick={() =>
              void act(() => lobbiesApi.rematch(lobby.id, lobby.version))
            }
          >
            {(lobby.settings.seriesLength ?? 1) === 1
              ? 'Play Again'
              : lobby.seriesMatchCount >= lobby.settings.seriesLength
                ? 'New Tournament'
                : 'Next Match'}
          </Button>
        )}
        <Button
          variant="secondary"
          disabled={busy}
          onClick={() =>
            void act(
              () => lobbiesApi.leave(lobby.id),
              () => {
                void navigate('/')
              },
            )
          }
        >
          Leave lobby
        </Button>
      </div>
      <p>
        Play Again keeps this lobby and its settings. Everyone must ready up
        again. Players who decline can leave.
      </p>
      {playerId !== lobby.hostPlayerId && (
        <p>Waiting for the host to choose Play Again.</p>
      )}
    </Card>
  )
}
