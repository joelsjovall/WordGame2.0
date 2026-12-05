// @vitest-environment jsdom
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, test, vi } from 'vitest'
import { LobbyMembers } from './LobbyMembers.tsx'
import { lobbyFixture as lobby } from '../../../tests/fixtures/lobby.ts'
import { avatarApi, defaultAvatar } from '../avatar/avatar.ts'

test('members show authoritative names, host, presence and readiness; only host gets removal controls', async () => {
  const remove = vi.fn()
  const user = userEvent.setup()
  const view = render(
    <LobbyMembers
      lobby={{
        ...lobby,
        players: lobby.players.map((player) => ({
          ...player,
          isReady: player.id === 'host',
          isConnected: player.id === 'host',
        })),
      }}
      playerId="host"
      busy={false}
      remove={remove}
    />,
  )
  const [hostCard, bobCard, ...openSeats] = screen.getAllByRole('listitem', {
    hidden: true,
  })
  expect(hostCard).toHaveTextContent('Host (you)Host · Ready')
  expect(bobCard).toHaveTextContent('BobReconnecting…')
  // Open seats are decorative; the player count announces free seats.
  expect(screen.getAllByRole('listitem')).toHaveLength(2)
  expect(openSeats.length).toBe(lobby.maximumPlayers - 2)
  for (const seat of openSeats) expect(seat).toHaveTextContent('+ Invite')
  expect(
    screen.queryByRole('button', { name: 'Remove Host' }),
  ).not.toBeInTheDocument()
  await user.click(screen.getByRole('button', { name: 'Remove Bob' }))
  expect(remove).toHaveBeenCalledWith('bob')
  view.rerender(
    <LobbyMembers lobby={lobby} playerId="bob" busy={false} remove={remove} />,
  )
  expect(
    screen.queryByRole('button', { name: /Remove/ }),
  ).not.toBeInTheDocument()
})
test('removal is disabled while pending and hidden after match startup', () => {
  const view = render(
    <LobbyMembers lobby={lobby} playerId="host" busy={true} remove={vi.fn()} />,
  )
  expect(screen.getByRole('button', { name: 'Remove Bob' })).toBeDisabled()
  view.rerender(
    <LobbyMembers
      lobby={{ ...lobby, status: 'starting' }}
      playerId="host"
      busy={false}
      remove={vi.fn()}
    />,
  )
  expect(
    screen.queryByRole('button', { name: /Remove/ }),
  ).not.toBeInTheDocument()
})

test('other members use the avatar from the lobby payload without extra requests', () => {
  const get = vi.spyOn(avatarApi, 'get')
  const { container } = render(
    <LobbyMembers
      lobby={{
        ...lobby,
        players: lobby.players.map((player) =>
          player.id === 'bob'
            ? { ...player, avatar: { ...defaultAvatar, hat: 'crown' } }
            : player,
        ),
      }}
      playerId="host"
      busy={false}
      remove={vi.fn()}
    />,
  )
  const cards = container.querySelectorAll('.party-player')
  // The crown is drawn in yellow; only Bob wears it.
  expect(cards[1]!.querySelector('rect[fill="#FFD23F"]')).not.toBeNull()
  expect(cards[0]!.querySelector('rect[fill="#FFD23F"]')).toBeNull()
  expect(get).not.toHaveBeenCalled()
})
