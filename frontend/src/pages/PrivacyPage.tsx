import { Link } from 'react-router'
import '../features/account/account.css'

// privacy.md §9. Keep this page consistent with docs/accounts/privacy.md; every statement must match the implementation.
const contact = import.meta.env?.VITE_PRIVACY_CONTACT?.trim() ?? ''

export function PrivacyPage() {
  return (
    <main className="page account-page privacy-page">
      <Link className="account-back" to="/">
        ← WordGame
      </Link>
      <header className="account-heading">
        <p className="eyebrow">Last updated 5 December 2026</p>
        <h1>Privacy policy</h1>
        <p>
          WordGame is developed in Sweden, so the EU General Data Protection
          Regulation (GDPR) applies. We collect as little as possible. You never
          need an account to play.
        </p>
      </header>

      <section
        className="wg-card account-card"
        aria-labelledby="privacy-collect"
      >
        <h2 id="privacy-collect">What we store and why</h2>
        <ul>
          <li>
            <strong>Guest play:</strong> a random player id and a sign-in
            cookie, so you can keep playing on this device. Only a hash of the
            cookie&apos;s secret is stored. We also store the avatar you choose
            and the name you type when you join a lobby.
          </li>
          <li>
            <strong>Match records:</strong> for completed Online and Party
            matches, the time, the result and each player&apos;s display name,
            score and bluff calls. They power your history and statistics. Party
            records are visible only to the players who took part. Lobby codes,
            invite links and chat are never stored.
          </li>
          <li>
            <strong>Optional account:</strong> a private username (used only to
            log in), a public display name, a password hash, hashes of your
            recovery codes, and your avatar. We never ask for an email address,
            real name, phone number, address or date of birth.
          </li>
          <li>
            <strong>Settings:</strong> your sound, vibration and notification
            choices. Guests keep them only in this browser; accounts also store
            them with the account so they follow you to other devices.
          </li>
          <li>
            <strong>Friends (accounts only):</strong> your friends, friend
            requests and blocked players, so you can invite each other to Party
            lobbies. Only you see your list. Friends can see whether you are
            online or in a match and roughly when you were last seen; this and
            lobby invites are kept in memory only and invites expire after 10
            minutes. Requests use public display names, never your login
            username.
          </li>
          <li>
            <strong>Sessions:</strong> for each signed-in device, a short device
            label (for example &ldquo;Firefox on Windows&rdquo;), when it signed
            in and when it was last active, so you can see and sign out your
            devices.
          </li>
          <li>
            <strong>Security and operations:</strong> security events (such as
            sign-ins and deletions, recorded by player id only) and server logs,
            which may include IP addresses. They are used to keep the service
            safe and working.
          </li>
        </ul>
        <p>
          The legal basis is the contract with you (providing the game and your
          account) and our legitimate interest in guest play, keeping other
          players&apos; match history intact, and security.
        </p>
      </section>

      <section className="wg-card account-card" aria-labelledby="privacy-keep">
        <h2 id="privacy-keep">How long we keep it</h2>
        <ul>
          <li>Account data: until you delete your account.</li>
          <li>
            Guest sign-in data: deleted when the guest session expires. Account
            sessions: deleted 30 days after they end.
          </li>
          <li>
            Match records: kept for everyone&apos;s history. When an account is
            deleted, its name is replaced with &ldquo;Deleted player&rdquo;
            everywhere.
          </li>
          <li>Server logs: kept for up to 30 days.</li>
        </ul>
      </section>

      <section className="wg-card account-card" aria-labelledby="privacy-share">
        <h2 id="privacy-share">Who processes it</h2>
        <ul>
          <li>Render: hosts the game (Frankfurt, Germany).</li>
          <li>Neon: hosts the database.</li>
          <li>
            Have I Been Pwned (Pwned Passwords): when you choose a password, we
            send only the first five characters of its SHA-1 hash to check
            whether it appears in known data breaches. Your password is never
            sent.
          </li>
        </ul>
        <p>We never sell your data and we use no advertising or analytics.</p>
      </section>

      <section
        className="wg-card account-card"
        aria-labelledby="privacy-cookies"
      >
        <h2 id="privacy-cookies">Cookies</h2>
        <p>
          Only strictly necessary cookies: one to keep you signed in (as a guest
          or with an account) and the ones that protect forms against cross-site
          requests. Game settings such as sound and vibration are stored only in
          your browser.
        </p>
      </section>

      <section
        className="wg-card account-card"
        aria-labelledby="privacy-rights"
      >
        <h2 id="privacy-rights">Your rights</h2>
        <ul>
          <li>
            <strong>Access and portability:</strong> download your data as JSON
            in <Link to="/account/settings">account settings</Link>.
          </li>
          <li>
            <strong>Correction:</strong> change your display name, username and
            avatar in account settings.
          </li>
          <li>
            <strong>Erasure:</strong> delete your account in account settings.
            This signs out every device immediately.
          </li>
          <li>
            <strong>Objection, restriction and other requests:</strong> contact
            us below. We answer within one month.
          </li>
          <li>
            <strong>Complaints:</strong> you can complain to the Swedish
            Authority for Privacy Protection (IMY), imy.se.
          </li>
        </ul>
      </section>

      <section
        className="wg-card account-card"
        aria-labelledby="privacy-contact"
      >
        <h2 id="privacy-contact">Contact</h2>
        <p>
          {contact
            ? `Privacy requests: ${contact}`
            : 'A contact address for privacy requests will be published here before launch.'}
        </p>
      </section>
    </main>
  )
}
