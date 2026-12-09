import { lazy, Suspense, useEffect, useRef } from 'react'
import { Route, Routes, useLocation } from 'react-router'
import { HomePage } from './pages/HomePage'
import { NotFoundPage } from './pages/NotFoundPage'
import { AudioSettings } from './components/AudioSettings.tsx'
import { FriendInviteNotice } from './features/friends/FriendInviteNotice.tsx'
import { LoadingStatus } from './components/ui.tsx'
import { authStore } from './services/auth/auth.ts'
import { preferences } from './services/preferences.ts'

const SettingsPage = lazy(async () => ({
  default: (await import('./pages/SettingsPage.tsx')).SettingsPage,
}))
const PrivacyPage = lazy(async () => ({
  default: (await import('./pages/PrivacyPage.tsx')).PrivacyPage,
}))
// Component demo for the design system; only built into development bundles.
const DesignSystemPage = import.meta.env.DEV
  ? lazy(async () => ({
      default: (await import('./pages/DesignSystemPage.tsx')).DesignSystemPage,
    }))
  : null
const JoinLobbyPage = lazy(async () => ({
  default: (await import('./pages/JoinLobbyPage.tsx')).JoinLobbyPage,
}))
const LobbyPage = lazy(async () => ({
  default: (await import('./pages/LobbyPage.tsx')).LobbyPage,
}))
const CreateLobbyPage = lazy(async () => ({
  default: (await import('./pages/CreateLobbyPage.tsx')).CreateLobbyPage,
}))
const PartyGamePage = lazy(async () => ({
  default: (await import('./pages/PartyGamePage.tsx')).PartyGamePage,
}))
const OnlineModePage = lazy(async () => ({
  default: (await import('./pages/OnlineModePage.tsx')).OnlineModePage,
}))
const OnlineGamePage = lazy(async () => ({
  default: (await import('./pages/OnlineGamePage.tsx')).OnlineGamePage,
}))
const SpectatorPage = lazy(async () => ({
  default: (await import('./pages/SpectatorPage.tsx')).SpectatorPage,
}))
const DailyChallengePage = lazy(async () => ({
  default: (await import('./pages/DailyChallengePage.tsx')).DailyChallengePage,
}))
const AccountAccessPage = lazy(async () => ({
  default: (await import('./pages/AccountAccessPage.tsx')).AccountAccessPage,
}))
const RecoverAccountPage = lazy(async () => ({
  default: (await import('./pages/RecoverAccountPage.tsx')).RecoverAccountPage,
}))
const MatchDetailPage = lazy(async () => ({
  default: (await import('./pages/MatchDetailPage.tsx')).MatchDetailPage,
}))
const ProfilePage = lazy(async () => ({
  default: (await import('./pages/ProfilePage.tsx')).ProfilePage,
}))
const AccountSettingsPage = lazy(async () => ({
  default: (await import('./pages/AccountSettingsPage.tsx'))
    .AccountSettingsPage,
}))

export default function App() {
  const { pathname } = useLocation()
  const content = useRef<HTMLDivElement>(null)
  const previousPath = useRef(pathname)
  // authentication.md §11: load the auth state once, on the first route that is not the request-free home page.
  // Failures leave the app usable as a guest.
  useEffect(() => {
    if (pathname !== '/' && authStore.getState() === 'loading')
      void authStore.load().catch(() => undefined)
  }, [pathname])
  // F064: registered players' preferences sync after sign-in; guests keep theirs on the device.
  useEffect(() => {
    const follow = (state: string) => {
      if (state === 'authenticated')
        void preferences.signedIn().catch(() => undefined)
      else preferences.signedOut()
    }
    follow(authStore.getState())
    return authStore.subscribe(follow)
  }, [])
  useEffect(() => {
    if (previousPath.current !== pathname) content.current?.focus()
    previousPath.current = pathname
  }, [pathname])
  return (
    <>
      <a className="skip-link" href="#main-content" tabIndex={0}>
        Skip to main content
      </a>
      <div id="main-content" ref={content} tabIndex={-1}>
        <Suspense
          fallback={
            <main className="page">
              <LoadingStatus>Loading page...</LoadingStatus>
            </main>
          }
        >
          <Routes>
            <Route path="/" element={<HomePage />} />
            <Route path="/online" element={<OnlineModePage />} />
            <Route path="/daily" element={<DailyChallengePage />} />
            <Route
              path="/account/register"
              element={<AccountAccessPage mode="register" />}
            />
            <Route
              path="/account/login"
              element={<AccountAccessPage mode="login" />}
            />
            <Route path="/account/recover" element={<RecoverAccountPage />} />
            <Route path="/profile" element={<ProfilePage />} />
            <Route
              path="/profile/matches/:matchId"
              element={<MatchDetailPage />}
            />
            <Route path="/privacy" element={<PrivacyPage />} />
            <Route path="/settings" element={<SettingsPage />} />
            {DesignSystemPage && (
              <Route path="/dev/design-system" element={<DesignSystemPage />} />
            )}
            <Route path="/account/settings" element={<AccountSettingsPage />} />
            <Route path="/online/games/:gameId" element={<OnlineGamePage />} />
            <Route path="/join" element={<JoinLobbyPage />} />
            <Route path="/lobbies/new" element={<CreateLobbyPage />} />
            <Route path="/lobbies/:lobbyId" element={<LobbyPage />} />
            <Route path="/lobbies/:lobbyId/game" element={<PartyGamePage />} />
            <Route
              path="/spectate/:lobbyId/:lobbyCode"
              element={<SpectatorPage />}
            />
            <Route
              path="/join/:lobbyId/:lobbyCode"
              element={<JoinLobbyPage />}
            />
            <Route path="*" element={<NotFoundPage />} />
          </Routes>
        </Suspense>
      </div>
      {pathname !== '/settings' && <AudioSettings />}
      <FriendInviteNotice />
    </>
  )
}
