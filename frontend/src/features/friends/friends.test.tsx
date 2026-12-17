// @vitest-environment jsdom
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes } from 'react-router'
import { afterEach, expect, test, vi } from 'vitest'
import { FriendsPanel } from './FriendsPanel.tsx'
import { FriendInviteNotice } from './FriendInviteNotice.tsx'
import { LobbyFriendInvites } from './LobbyFriendInvites.tsx'
import {
  friendsApi,
  presenceLabel,
  type Friend,
  type FriendsView,
} from '../../services/api/friends.ts'
import * as auth from '../../services/auth/auth.ts'
import * as preferenceStore from '../../services/preferences.ts'

const avatar = {
  skin: '#F2B48C',
  hair: '#5B3A29',
  shirt: '#FF5D8F',
  hairStyle: 'short',
  hat: 'none',
}
const friend: Friend = {
  playerId: 'bob',
  displayName: 'Bob Pixel',
  avatar,
  presence: 'online',
  lastSeen: null,
  since: '2026-12-01T10:00:00Z',
}
const view: FriendsView = {
  friends: [friend],
  incoming: [
    {
      playerId: 'carol',
      displayName: 'Carol',
      avatar,
      sentAt: '2026-12-09T09:00:00Z',
    },
  ],
  outgoing: [],
  blocked: [{ playerId: 'dave', displayName: 'Dave' }],
}

afterEach(() => {
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

test('presence is shown coarsely', () => {
  expect(presenceLabel(friend)).toBe('Online')
  expect(presenceLabel({ ...friend, presence: 'inMatch' })).toBe('In a match')
  expect(
    presenceLabel({ ...friend, presence: 'offline', lastSeen: 'thisWeek' }),
  ).toBe('Offline · last seen this week')
  expect(presenceLabel({ ...friend, presence: 'offline' })).toBe('Offline')
})

test('the Friends tab lists friends, requests and blocks and sends requests by display name', async () => {
  const user = userEvent.setup()
  vi.spyOn(friendsApi, 'list').mockResolvedValue(view)
  const send = vi.spyOn(friendsApi, 'send').mockResolvedValue('pending')
  const accept = vi.spyOn(friendsApi, 'accept').mockResolvedValue()
  const unblock = vi.spyOn(friendsApi, 'unblock').mockResolvedValue()
  render(
    <MemoryRouter>
      <FriendsPanel displayName="Alice" />
    </MemoryRouter>,
  )

  expect(await screen.findByText('Bob Pixel')).toBeVisible()
  expect(screen.getByText('Online')).toBeVisible()
  expect(
    screen.getByRole('button', { name: 'Invite Bob Pixel to a new lobby' }),
  ).toBeVisible()

  await user.type(
    screen.getByLabelText('Add a friend by display name'),
    'Erin Pixel',
  )
  await user.click(screen.getByRole('button', { name: 'Send request' }))
  expect(send).toHaveBeenCalledWith('Erin Pixel')
  expect(
    await screen.findByText(
      'Request sent. If Erin Pixel is a player, they will see it.',
    ),
  ).toBeVisible()

  await user.click(screen.getByRole('button', { name: 'Accept Carol' }))
  expect(accept).toHaveBeenCalledWith('carol')
  await user.click(screen.getByRole('button', { name: 'Unblock Dave' }))
  expect(unblock).toHaveBeenCalledWith('dave')
})

test('an incoming invite opens the normal join screen when accepted', async () => {
  const user = userEvent.setup()
  vi.spyOn(auth, 'useAuthState').mockReturnValue('authenticated')
  vi.spyOn(friendsApi, 'invites').mockResolvedValue([
    {
      id: 'invite-1',
      fromPlayerId: 'bob',
      fromDisplayName: 'Bob Pixel',
      fromAvatar: avatar,
      expiresAt: '2026-12-09T10:10:00Z',
    },
  ])
  vi.spyOn(friendsApi, 'acceptInvite').mockResolvedValue({
    lobbyId: 'lobby-1',
    lobbyCode: 'ABC234',
  })
  render(
    <MemoryRouter>
      <FriendInviteNotice />
      <Routes>
        <Route path="/" element={<p>Home</p>} />
        <Route path="/join/:lobbyId/:code" element={<p>Join screen</p>} />
      </Routes>
    </MemoryRouter>,
  )
  expect(
    await screen.findByText(/invited you to a Party lobby/),
  ).toHaveTextContent('Bob Pixel invited you to a Party lobby.')
  await user.click(screen.getByRole('button', { name: 'Join lobby' }))
  expect(await screen.findByText('Join screen')).toBeVisible()
  expect(screen.queryByText(/invited you/)).toBeNull()
})

test('guests never poll for friend invites or see the lobby friend list', () => {
  vi.spyOn(auth, 'useAuthState').mockReturnValue('guest')
  const invites = vi.spyOn(friendsApi, 'invites')
  const list = vi.spyOn(friendsApi, 'list')
  render(
    <MemoryRouter>
      <FriendInviteNotice />
      <LobbyFriendInvites lobbyId="lobby-1" memberIds={[]} />
    </MemoryRouter>,
  )
  expect(invites).not.toHaveBeenCalled()
  expect(list).not.toHaveBeenCalled()
  expect(
    screen.queryByRole('heading', { name: 'Invite your friends' }),
  ).toBeNull()
})

test('signed-in players invite friends who are not in the lobby yet', async () => {
  const user = userEvent.setup()
  vi.spyOn(auth, 'useAuthState').mockReturnValue('authenticated')
  vi.spyOn(friendsApi, 'list').mockResolvedValue({
    ...view,
    friends: [
      friend,
      { ...friend, playerId: 'me-too', displayName: 'In Lobby' },
    ],
  })
  const invite = vi.spyOn(friendsApi, 'invite').mockResolvedValue()
  render(<LobbyFriendInvites lobbyId="lobby-1" memberIds={['me-too']} />)
  await user.click(
    await screen.findByRole('button', { name: 'Invite Bob Pixel' }),
  )
  expect(invite).toHaveBeenCalledWith('bob', 'lobby-1')
  expect(await screen.findByText('Invite sent to Bob Pixel.')).toBeVisible()
  expect(screen.queryByText('In Lobby')).toBeNull()
})

test('a hidden tab checks for invites only when the player asked to be notified, once per invite', async () => {
  vi.spyOn(auth, 'useAuthState').mockReturnValue('authenticated')
  vi.spyOn(document, 'visibilityState', 'get').mockReturnValue('hidden')
  const invites = vi.spyOn(friendsApi, 'invites').mockResolvedValue([
    {
      id: 'invite-1',
      fromPlayerId: 'bob',
      fromDisplayName: 'Bob Pixel',
      fromAvatar: avatar,
      expiresAt: '2026-12-09T10:10:00Z',
    },
  ])
  const shown = vi.fn()
  vi.stubGlobal(
    'Notification',
    Object.assign(
      function (title: string, options: NotificationOptions) {
        shown(title, options.body)
      },
      { permission: 'granted' },
    ),
  )
  // The notification is off by default, so a hidden tab does not check.
  const first = render(
    <MemoryRouter>
      <FriendInviteNotice />
    </MemoryRouter>,
  )
  expect(invites).not.toHaveBeenCalled()
  first.unmount()

  vi.spyOn(preferenceStore.preferences, 'getSnapshot').mockReturnValue({
    ...preferenceStore.defaultPreferences,
    inviteNotification: true,
  })
  render(
    <MemoryRouter>
      <FriendInviteNotice />
    </MemoryRouter>,
  )
  expect(await screen.findByText(/invited you to a Party lobby/)).toBeVisible()
  expect(shown).toHaveBeenCalledExactlyOnceWith(
    'WordGame: lobby invite',
    'Bob Pixel invited you to a Party lobby.',
  )
})
