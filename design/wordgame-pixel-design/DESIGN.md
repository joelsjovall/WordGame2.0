# WordGame 2.0 – Pixel UI design handoff

This folder describes a new visual design for WordGame 2.0. **Restyle the existing app to match it.
Keep the existing game logic, networking, state and routing. Change only the presentation layer.**

- `DESIGN.md` (this file): tokens, components, and a description of every screen.
- `reference/*.dc.html`: the original design mockups, one file per screen. They use a templating
  runtime (`{{holes}}`, `<sc-for>`, `<sc-if>`, `<dc-import>`) and **will not run on their own**.
  Read them for exact markup, spacing, colors and copy, then rebuild in this project's own stack.
- `reference/avatar.js`: the pixel avatar renderer as plain, framework-free JavaScript.

All UI copy is in English. Mock data (Anna, Viktor, Pixelpelle, scores, timers) is placeholder;
wire everything to real game state.

---

## 1. Design tokens

### Colors
| Token | Hex | Use |
|---|---|---|
| `--bg` | `#1B1B3A` | Screen background |
| `--bg-grid` | `#212147` | 2px grid lines on the background, 24px cells |
| `--bg-deep` | `#14142B` | Inputs, nav bar, empty slots, page body |
| `--panel` | `#25254D` | Panels / cards |
| `--ink` | `#0D0D1F` | All borders, hard shadows, text on bright fills |
| `--text` | `#F4F1FF` | Primary text on dark |
| `--muted` | `#A9A6D6` | Secondary text, labels |
| `--yellow` | `#FFD23F` | Primary accent: headings, Party mode, highlights, active tab |
| `--pink` | `#FF5D8F` | Online mode, "call the bluff", danger-ish actions, logo shadow |
| `--mint` | `#3EE6C1` | Success, ready, accept, valid words, selected chips |
| `--purple` | `#8E7CFF` | Extra player color |
| `--error` | `#FF6B6B` | Invalid words |
| `--dashed` | `#4A4A85` | Dashed borders on empty / waiting slots |

Player avatar backgrounds rotate: mint, pink, purple, yellow.

### Typography (Google Fonts)
```
https://fonts.googleapis.com/css2?family=Press+Start+2P&family=Pixelify+Sans:wght@400;600;700&display=swap
```
- **Display / labels / buttons:** `'Press Start 2P', monospace`. It is always UPPERCASE. Sizes: 8–10px for
  small labels, 11–15px for buttons, 14–24px for headings, 28–48px for hero numbers and the logo.
- **Body:** `'Pixelify Sans', sans-serif`, 15–20px, weight 700 for names.

### Shape rules (this is the "pixel" look)
- **No border-radius anywhere.**
- Borders: `4px solid var(--ink)` (3px on small items such as chips, tiles and avatar frames).
- Hard offset shadow, no blur: `box-shadow: 4px 4px 0 var(--ink)`.
- Buttons add an inner bevel: `inset -4px -4px 0 rgba(0,0,0,.22)`.
- Press state: `transform: translate(4px,4px)` and the outer shadow removed.
- Icons are blocky SVG paths with `shape-rendering="crispEdges"`, never emoji.
- Background: `background-color: var(--bg); background-image: linear-gradient(var(--bg-grid) 2px, transparent 2px), linear-gradient(90deg, var(--bg-grid) 2px, transparent 2px); background-size: 24px 24px;`
- Animations are stepped (`steps(1)`), e.g. blinking dots while searching.

---

## 2. Components

```css
.h   { font-family: 'Press Start 2P', monospace; }
.btn { display:flex; align-items:center; justify-content:center; gap:10px;
       border:4px solid #0D0D1F;
       box-shadow: inset -4px -4px 0 rgba(0,0,0,.22), 4px 4px 0 #0D0D1F;
       font-family:'Press Start 2P',monospace; min-height:52px; cursor:pointer; }
.btn:active { transform:translate(4px,4px); box-shadow: inset -4px -4px 0 rgba(0,0,0,.22); }
.pnl { background:#25254D; border:4px solid #0D0D1F; box-shadow:4px 4px 0 #0D0D1F; }
.tile{ width:40px; height:40px; display:flex; align-items:center; justify-content:center;
       background:#F4F1FF; color:#0D0D1F; border:3px solid #0D0D1F;
       box-shadow: inset -3px -3px 0 #C9C4EE, 3px 3px 0 #0D0D1F;
       font-family:'Press Start 2P',monospace; font-size:16px; }
.chip{ border:3px solid #0D0D1F; font-family:'Pixelify Sans'; font-size:16px; padding:0 12px; min-height:44px; }
```

- **Button variants:** yellow, pink, mint or white fill with `--ink` text (primary actions). `--panel` fill
  with `--text` text (secondary: Cancel, Decline, Leave). Icon-only square buttons are 44–52px with an `aria-label`.
- **Panel:** the default container for cards, logs, settings and forms.
- **Letter tile:** a Scrabble-like tile. The highlighted variant has a yellow fill and the inner shadow `#D9A91A`.
  Empty or unknown tiles are `--bg-deep` with a dashed `--dashed` border and a "?" in them.
- **Chip / toggle:** off is `--bg-deep` with `--text`. On is `--mint` with `--ink`.
- **Segmented timer bar:** a row of equal blocks (10–15) with 3–4px gaps. Filled blocks are yellow, the last ones
  go pink when time is low, and empty blocks are `--bg-deep`.
- **Progress slots:** one block per required word. Valid words fill them mint.
- **Player card:** a panel holding an avatar in a colored 3px-bordered frame, the name (bold) and a status line
  in Press Start 8px (HOST yellow, READY mint, WAITING… muted). The current player's card gets a yellow border.
- **Status banner:** a yellow panel with ink text, used for things like "X lost connection – waiting to reconnect 0:24".
- **Hero number:** Press Start 48px with `text-shadow: 4px 4px 0 #FF5D8F`.
- **Logo:** "WORD / GAME" in Press Start 42px, yellow, `text-shadow: 4px 4px 0 #FF5D8F, 8px 8px 0 #0D0D1F`,
  plus a mint "2.0" badge rotated -4deg.

### Pixel avatar
The avatar is a 12×12 grid drawn from a character map. Parameters: `skin`, `hair`, `shirt` (colors),
`hairStyle` (`short` | `long` | `mohawk`) and `hat` (`none` | `cap` | `crown`). The cell size scales it
(3px → 36px, 9px → 108px, 12px → 144px). See `reference/avatar.js` for the exact implementation and the
palettes. Store these five values on the player profile and send them with lobby and match player data,
so other players see your avatar.

---

## 3. Screens (mobile 390×844 first, desktop also supported)

Every screen uses the grid background and 20px padding, with primary actions pinned to the bottom.

1. **Home** (`Main.dc.html`). Top bar: a profile pill (avatar, name, level) on the left and a settings
   button on the right. Center: the logo, the BLUFF tiles and the tagline "Bid. Bluff. Prove it."
   Two big mode buttons: PARTY MODE (yellow, "Private lobby · 2–4 friends") and ONLINE 1 v 1
   (pink, "Quick match vs a random player"). A "GOT A LOBBY CODE?" panel with a 4-character input and a
   JOIN button. Bottom nav: HOME / PROFILE / RULES.
2. **Party lobby** (`Lobby.dc.html`). A back button and the title. A yellow code panel with the code,
   a copy button and SHARE LINK (invitation link). A 2×2 grid of player cards (host has a crown and the
   HOST label; ready or waiting status) with dashed "+ Invite" empty slots. A SETTINGS panel (editable by
   the host only) with category chips (Animals, Food, Countries, Movies, Sports, Random, multi-select),
   time per challenge (30s / 45s / 60s) and rounds (3 / 5 / 7). Bottom: an I'M READY toggle (white,
   mint when ready) and START ▶ (pink, host only, enabled when everyone is ready).
3. **Online – searching** (`Sok.dc.html`). Nested dashed squares like a radar with your avatar in the middle,
   "FINDING OPPONENT" with blinking dots, an elapsed timer, the estimated wait, a TIP panel and CANCEL.
4. **Online – match found** (`MatchHittad.dc.html`). "MATCH FOUND!", two large avatars with VS between them,
   and per-player accept status. An accept-countdown bar, ACCEPT (mint) and DECLINE.
5. **Bidding round** (`Bud.dc.html`). Round counter, two to four score cards, a yellow CATEGORY card, the
   current highest bid as a hero number and who made it, and a bid log panel. Your turn: a turn-timer bar,
   a −/+ stepper around RAISE TO N, and CALL THE BLUFF! (pink). When you are called, a pink panel shows
   "ANNA CALLS YOUR BLUFF!" with PROVE IT ▶.
6. **Word challenge** (`Utmaning.dc.html`). "PROVE IT!" with the category, a big timer with a segmented bar,
   "Name N animals" with an N/N counter and progress slots, and a word list (newest first). Each word has a
   mint left border and ✓ when valid, or a red border, strikethrough and a reason ("not real", "already said")
   when not. The input and SEND are pinned to the bottom; on success they are replaced by DONE! CONTINUE ▶.
7. **Match over** (`Resultat.dc.html`). Pixel confetti squares, "MATCH OVER" / "YOU WON!", the winner's avatar
   with a crown, and a ranked scoreboard (1st place row is yellow). A REMATCH? panel with per-player agreement
   chips (rematch only if everyone agrees). REMATCH n/m, BACK TO QUEUE (online) and HOME.
8. **Desktop game view** (`Desktop.dc.html`). A header (logo, lobby code, round, LEAVE) and a
   reconnection/forfeit banner. A three-column flex-wrap layout: PLAYERS on the left (disconnected players
   are dimmed and grayscale), the main area in the center ("BLUFF CALLED!", the timer, and the challenged
   player's words appearing live as letter tiles with progress slots, so the other players can watch), and
   BID LOG plus QUICK REACTIONS on the right. It stacks into one column on narrow screens.
9. **Profile and avatar builder** (`Profil.dc.html`). A large avatar preview on a mint grid, a player name
   input and a stats panel (Wins, Matches, Highest bid). "BUILD YOUR AVATAR" with tabs SKIN / HAIR / STYLE /
   HAT / SHIRT. Color tabs show a 4×2 swatch grid (the selected swatch gets a white border); style and hat tabs
   show three option buttons. RANDOMIZE and SAVE.

### Flow
Home → Party lobby → Bidding ⇄ Word challenge → Match over → Rematch / Home
Home → Online searching → Match found → Bidding … → Match over → Rematch / Back to queue

## 4. Accessibility
Use real `<button>`, `<a>` and `<input>` + `<label>` elements. Touch targets must be at least 44px.
Icon-only buttons need an `aria-label`. Text contrast is at least 4.5:1, and the palette above already passes.

---

## 5. Account, profile and settings screens (added)

The game is web-first, so sign-up exists both as a mobile screen and as a desktop page.

10. **Sign up – mobile** (`SignUp.dc.html`). This is a two-step flow with a step indicator (1 ACCOUNT → 2 AVATAR).
    Step 1: a small logo, "CREATE YOUR ACCOUNT", a "guest matches move to this account" note, and fields for display name (with an inline "✓ Available" check),
    email and password (show/hide, a length meter towards 15 characters and a passphrase hint), a Terms checkbox and NEXT ▶. Below it come an
    "or" divider, PLAY AS GUEST (straight into online 1v1 as a guest) and "Already have an account? Log in".
    Step 2: "PICK YOUR LOOK", a large avatar preview, four quick-pick preset avatars,
    "You can change everything later in your profile", LET'S PLAY ▶ and BACK.
11. **Log in – mobile** (`LogIn.dc.html`). The logo with HI! tiles and "Welcome back.", then an email field,
    a password field, "Remember me" and "Forgot password?", and LOG IN ▶. Below it: an "or" divider,
    PLAY AS GUEST and "New here? Create an account".
12. **Sign up – desktop web** (`SignUpDesktop.dc.html`). A header with the logo and a log-in link. Two columns
    that wrap on narrow screens: on the left, the hero "BID. BLUFF. PROVE IT.", a pitch line, three numbered
    how-to-play tiles and a row of avatars; on the right, the account form panel (same fields as mobile) with
    CREATE ACCOUNT ▶ and PLAY AS GUEST. After the account is created, continue to the avatar step.
13. **My profile** (`MyProfile.dc.html`). Reached from the Home profile pill and the bottom-nav PROFILE.
    It has back and settings buttons. A header card shows the avatar, display name, "Member since", an UNRANKED (or real rank) chip and the verified badge. Below it are EDIT PROFILE & AVATAR (goes to
    the avatar builder) and a 4-up Online stats row (Played, Wins, Losses, Win rate). Tabs:
    - HISTORY: match rows with a colored left border (mint win / red loss), WIN or LOSS, opponents, mode ·
      category, score (or "Forfeit") and relative time. Each row opens Match details.
    - STATS: the F038 Online statistics (played, wins, losses, draws, win rate, bluff calls won and lost) and a Party section showing "Party history isn't saved yet" until F076.
14. **Match details** (`MatchDetail.dc.html`). A result banner (mint for a win, would be red for a loss) with
    mode, player count, duration, time and final score. The final scoreboard with mini avatars, then ROUND BY
    ROUND cards: round number and category, who bid what, who called, how many words were named, and the point
    result chip colored by the player who scored. The words named can be shown as small tiles, with invalid
    ones red and struck through. Bottom: PLAY AGAIN WITH THEM (creates a party lobby) and SHARE.
15. **Settings** (`Settings.dc.html`). Grouped panels with pixel toggle switches (a square knob, mint when on):
    SOUND (Sound effects, Music), GAMEPLAY (Vibration, Low-time warning), NOTIFICATIONS (Lobby invites,
    Match found). ACCOUNT: email, change password, language, and "Who can invite me" (Friends / Anyone).
    Then LOG OUT, a red "Delete account" text button, and the footer with Terms and Privacy links.

The avatar builder (`Profil.dc.html`) is now titled "EDIT PROFILE". Its back button and SAVE return to My profile.

### Rules for the account screens
The account system's architecture, security and privacy rules are in `docs/accounts/` (start with `docs/accounts/README.md`). Where this design and those documents disagree, **the documents win**. In particular:
- Login uses **email + password**. The display name is public and is never a login credential.
- Passwords are at least 15 characters, with no composition rules, a show/hide control and a passphrase hint.
- The profile shows F038 statistics and history and **Unranked** until F040 exists. There is no level or XP (F065) and no Friends tab (F066).
- Party history appears only once F076 stores it.
