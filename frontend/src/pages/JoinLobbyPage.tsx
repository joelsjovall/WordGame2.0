import { Link, useParams, useSearchParams } from 'react-router'
import { JoinLobbyForm } from '../features/lobby/JoinLobbyForm.tsx'

export function JoinLobbyPage() {
  const { lobbyId, lobbyCode } = useParams()
  // The home page passes a code it has format-checked; the join request still validates it.
  const [search] = useSearchParams()
  if (
    lobbyId &&
    lobbyCode &&
    (!/^[\da-f]{8}-[\da-f]{4}-[\da-f]{4}-[\da-f]{4}-[\da-f]{12}$/i.test(
      lobbyId,
    ) ||
      lobbyId === '00000000-0000-0000-0000-000000000000' ||
      !/^[A-HJ-NP-Z2-9]{6}$/i.test(lobbyCode))
  ) {
    return (
      <main className="page">
        <h1>Invalid invitation</h1>
        <p>
          Ask the host for a new invitation, or{' '}
          <Link to="/join">enter a lobby code</Link>.
        </p>
      </main>
    )
  }
  return (
    <main className="page">
      <JoinLobbyForm
        key={`${lobbyId ?? ''}/${lobbyCode ?? ''}`}
        invitation={lobbyId && lobbyCode ? { lobbyId, lobbyCode } : null}
        initialCode={search.get('code') ?? ''}
      />
    </main>
  )
}
