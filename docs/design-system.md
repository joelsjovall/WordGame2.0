# WordGame visual system

Direction (F059): the pixel look from `design/wordgame-pixel-design/DESIGN.md` §1–2. Dark grid background, chunky ink borders, hard offset shadows, square corners and two pixel fonts. Prioritize readable game state over decoration. No CSS framework or icon package.

`frontend/src/styles/tokens.css` owns the palette and scales, `controls.css` the shared controls and states, and `pixel.css` the pixel-specific components. The semantic tokens (`--color-*`) map onto the raw palette (`--px-*`), so existing feature CSS picks up the pixel look without changes. Features use semantic tokens, never raw hex values, and there is only one (dark) theme.

| Role | Tokens / use |
| --- | --- |
| Palette | `--px-bg` `#1b1b3a`, `--px-bg-grid`, `--px-bg-deep`, `--px-panel`, `--px-ink` (borders and shadows), `--px-text`, `--px-muted`, `--px-yellow`, `--px-pink`, `--px-mint`, `--px-purple`, `--px-error`, `--px-dashed` |
| Primary | `--color-primary` yellow with `--color-on-primary` ink |
| Secondary | `--color-secondary` pink with `--color-on-secondary` ink |
| State feedback | `--color-success` mint, `--color-warning` yellow and `--color-error`, each with a dark `-soft` surface. Always include explanatory text |
| Surfaces / text | `--color-page` (bg), `--color-surface` (panel), `--color-subtle` (deep), `--color-ink` (light text), `--color-muted`, `--color-line` |
| Typography | `--font-display` Press Start 2P for headings, labels, buttons and numbers (uppercase, weight 400). `--font-body` Pixelify Sans for body text. Both are self-hosted through `@fontsource` (latin subset) because the CSP allows fonts only from `'self'`. Sizes: `--text-label`, `--text-button`, `--text-heading`, `--text-title`, `--text-hero` |
| Spacing | `--space-1` through `--space-7`: .25, .5, .75, 1, 1.5, 2, 3rem |
| Shape / depth | No border radius (all `--radius-*` are 0). `--border-pixel` 4px ink, `--border-pixel-small` 3px. `--shadow-card`, `--shadow-small`: hard offsets, no blur. `--bevel`: inset bevel on buttons. Motion uses stepped easing (`--ease-standard: steps(2, end)`) |

Purple text on a panel is 4.47:1, so purple is used only as a fill with ink text. Every other text pair is at least 4.5:1, and input boundaries and focus are at least 3:1.

**Components.** `src/components/ui.tsx` has:

- `Button`: variants primary (yellow), secondary (panel), pink, danger, mint and white. Press moves it 4px into its shadow. `busy` disables activation, keeps the accessible name, exposes `aria-busy` and adds a stepped spinner.
- `IconButton`: a 48px square that requires a `label`, which becomes its accessible name and tooltip.
- `Card` and `Badge`.
- `TextField`: its `error` text is linked with `aria-describedby` and sets `aria-invalid`.

`src/components/pixel.tsx` has:

- `Panel` and `HeroNumber`.
- `LetterTile`: default, highlight or empty. An empty tile shows "?" and is announced as an unknown letter.
- `Chip` (`aria-pressed`) inside `ChipGroup` (a fieldset with a legend).
- `TimerBar`: a segmented progressbar that turns pink when time is low.
- `ProgressSlots`: mint slots.
- `PlayerCard`: the frame colour rotates by seat; the status is shown as text and the current player gets "(you)".
- `StatusBanner`: role status, or alert for warnings.
- `Toggle`: a native checkbox with `role="switch"`.
- `LoadingState`, `EmptyState` and `ErrorState` (with a Retry button).
- `PixelIcon`: blocky 10×10 SVG icons for arrow, back, menu, home, profile, settings, rules and copy.

Badges, colours and icons supplement text; they never carry meaning alone. Placeholder text is not a label. In development builds, `/dev/design-system` shows every component; production bundles leave that route out.

Use native `dialog.showModal()` for modal focus containment/inert background and Escape behavior. Supply an accessible heading/name, an explicit close button, and restore focus to the invoker. Never replace native dialog with a visually positioned div. How to Play uses this pattern on the homepage and during gameplay.

Layouts start at 320px, remain single-column on phones, and may use two columns from 48rem (tablet). Use 64rem for additional desktop space only where needed. CSS custom properties cannot be used in media-query conditions, so keep these documented values literal. Test at 360, 768 and 1280px with long names, zoom/reflow and keyboard navigation. Headings use `overflow-wrap: anywhere` because the wide pixel display font would otherwise overflow at 320px with 200% text.

Use at least 44px interaction targets (shared controls default to 52px; icon buttons are 48px and chips 44px). Focus is a 3px yellow outline. Disabled controls look inactive, but that never replaces explaining why an action is unavailable. Honor `prefers-reduced-motion`: remove decorative animation and transitions, keep visible loading and status text, and never gate actions on animation completion.

Line icons (`.wg-icon`) use inline SVG with square caps and `currentColor`; `PixelIcon` provides blocky alternatives. Decorative icons use `aria-hidden`, and icon-only controls need a name. Pair important game actions with text.

Browser checks (`design-system.spec.ts`) cover:

- responsive layouts, contrast pairs, keyboard focus, native dialog dismissal, touch size and reduced motion;
- the component showcase: self-hosted fonts load, there is no overflow, every control is at least 44px with no border radius, and axe passes.

Component tests (`ui.test.tsx`, `pixel.test.tsx`) cover:

- busy-action guarding and linked error descriptions;
- tile labels, chip and toggle keyboard state;
- clamped progress values;
- player status text and announcements.

F060/F061 restyle the screens themselves on top of these tokens.

Gameplay feedback follows authoritative state: phase/round entry, bids, bluff calls, word results, changed scores, and final winners use short transform effects. Text stays fully opaque throughout entry animations to preserve contrast. The challenge countdown briefly emphasizes each of its final ten seconds; the warning color and underline remain without motion. Winner stars animate once for 440ms; other effects take 140–220ms. Existing loading and matchmaking indicators are reused. No action or server timer waits for an animation, and reduced motion removes all effects while preserving text/status feedback. Mobile browser checks include reduced motion and Chromium CPU throttling; physical-device smoothness remains part of release validation.

## Accessibility audit (F050)

Automated checks use `@axe-core/playwright` with WCAG 2 A/AA, 2.1 A/AA and 2.2 AA tags. Coverage includes homepage, join/create forms, How to Play, waiting lobby, matchmaking/search/match found, category selection, bidding, challenge and final Party results in desktop/mobile Chromium and iPhone-emulated WebKit. Existing contrast, reduced-motion, 200% text, compact keyboard viewport and touch-target checks remain in place. No axe rules are suppressed. Run `npm exec -- playwright test accessibility.spec.ts mobile-layout.spec.ts onboarding.spec.ts design-system.spec.ts party-lifecycle.spec.ts online-matchmaking.spec.ts` from `frontend`.

Audit fixes: a visible-on-focus skip link and route focus recovery; focus recovery when a server transition removes a gameplay control; persistent round/turn and matchmaking announcements; concise accepted/rejected/duplicate feedback instead of rereading the whole answer list; labelled word-entry help; polite ten/five-second and expiry announcements instead of speaking every tick. Result text, statuses and urgency underline remain understandable with sound muted and motion disabled. Dialogs retain their native keyboard behavior and do not pause the server.

**Manual validation status:** no human screen-reader or physical-device session has been performed for F050. Scripted keyboard/focus and accessibility-tree checks are automated evidence, not a listening test or a WCAG conformance certification. Before closing F050, record tester/date/browser/reader and pass/fail results for:

1. NVDA with Firefox or Narrator with Edge: skip to content, join/create a lobby, edit settings and ready using keyboard only.
2. Search, hear match found/opponent/acceptance status, and accept/decline without a mouse.
3. Select a category, bid/call bluff, hear turn changes, and submit accepted, invalid and duplicate answers without losing input focus.
4. Hear the remaining-time warnings and round/match outcome without repeated answer-history or every-second announcements.
5. Open/close How to Play using keyboard and Escape; verify background controls are unavailable and focus returns. Repeat with VoiceOver/Safari.
6. Check 200% text and real browser zoom, reduced motion, muted audio and touch interaction on a physical phone.

**Known timing barriers:** Party hosts can select 5–300-second challenges before starting; Online challenges default to 30 seconds. Live challenges cannot be paused or extended individually. Online acceptance and reconnection windows are also fixed, and round summaries advance after three seconds (totals remain visible). These can disadvantage slower input or assistive technology users. The [WCAG timing criterion](https://www.w3.org/WAI/WCAG22/Understanding/timing-adjustable) has real-time/essential exceptions, but their applicability has not been independently assessed here. Manual timing/announcement review remains open; do not claim full WCAG 2.2 AA compliance or close F050 on axe results alone. See [Playwright's testing guidance](https://playwright.dev/docs/accessibility-testing) on automated coverage limits.

## Optional game audio

The global footer supplies mute/unmute and volume controls. Sounds default to muted at 35% volume; preferences are saved under `wordgame.audio.v1` in local storage when available. Each tab/refresh requires an explicit Enable sounds click before creating/resuming Web Audio, even when an unmuted preference was saved. Unsupported or blocked audio leaves gameplay fully usable. Hidden tabs stop current sounds and drop new ones.

`src/services/gameAudio.ts` synthesizes original short sine/triangle cues for categories, bids, bluff calls, accepted/invalid/duplicate words, a one-time final-five-second warning, round completion, and winner-only victory. Source/licensing: these tones were authored for WordGame 2.0 in its source code; no third-party recordings, samples, or audio assets are distributed. No background music or audio dependency is included. All game information remains available visually.

Server-state transitions trigger one prioritized cue; reconnect snapshots do not replay missed events. Event IDs prevent duplicate cues, new cues replace active voices, volume/mute changes stop current playback, and effects never delay actions. Chromium tests exercise Web Audio; Windows WebKit lacks that API and verifies the fallback. Physical-device listening/volume comfort remains release validation.

## Mobile viewport and packaging

F052 visual QA covered homepage, private lobby, Online matchmaking, category/bid/challenge gameplay, and results across mobile portrait, landscape, tablet and desktop browser tests. The Online result heading now states shared victory for tied winners; the search state explains cancellation and acceptance. Automated browser checks cover layout, zoomed text, focus, responsive actions, reconnection, errors and reduced motion. A short usability session with players unfamiliar with WordGame has not been performed; record their observations and address any critical findings before declaring F052 ready for release testing.

The viewport permits zoom, opts into safe-area layout, and requests content resizing for interactive widgets where supported. Body padding consumes `safe-area-inset-*`; inputs use at least 16px text. Pages remain naturally scrollable without fixed-screen locks. Challenge entry observes [VisualViewport](https://developer.mozilla.org/en-US/docs/Web/API/VisualViewport) resize/focus events and, in a short visible viewport, brings the timer, progress, field, and submit action into a compact sticky group. Word entry disables autocorrect/capitalization and supplies a Send key hint; Enter uses the same form submission. Zoom/orientation changes do not reset game state. See [viewport metadata](https://developer.mozilla.org/en-US/docs/Web/HTML/Reference/Elements/meta/name/viewport) for browser-dependent widget behavior.

Chromium and iPhone-emulated WebKit automation exercise real gameplay; keyboard tests explicitly contract the viewport because automation does not open native OS keyboards. This is engine/emulation coverage, not physical iOS Safari/Android Chrome certification. Before release or app packaging, check native keyboard/IME behavior, real browser zoom, notch insets, rotation, background/resume SSE recovery, and cookie persistence on representative devices/WKWebView/Android WebView. No native wrapper or orientation lock is introduced here. Prefer HTTPS/HTTP2 for deployment because [HTTP/1.1 SSE connection limits](https://developer.mozilla.org/en-US/docs/Web/API/Server-sent_events/Using_server-sent_events) can stall multiple tabs; multi-player WebKit fixtures use separate browser processes to represent independent devices.
