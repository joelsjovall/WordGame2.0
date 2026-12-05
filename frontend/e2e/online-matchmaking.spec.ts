import { expect, test, type Page, type BrowserContext } from '@playwright/test'
import { apiWrite } from './support/api.ts'
import { backendUrl, frontendUrl } from './support/environment.ts'
import { checkAccessibility } from './support/accessibility.ts'

async function join(page: Page, name: string) {
  await page.getByLabel('Your display name').fill(name)
  await expect(
    page.getByRole('button', { name: 'Play Online', exact: true }),
  ).toBeEnabled()
  await page.getByRole('button', { name: 'Play Online', exact: true }).click()
}
async function current(page: Page) {
  const response = await page.request.get(
    `${backendUrl}/api/v1/matchmaking/status`,
  )
  expect(response.ok()).toBe(true)
  return (await response.json()) as {
    searchId: string
    gameId: string | null
    status: string
  }
}
async function noOverflow(page: Page) {
  expect(
    await page.evaluate(
      () => document.documentElement.scrollWidth <= innerWidth,
    ),
  ).toBe(true)
  for (const button of await page.getByRole('button').all()) {
    if (await button.isVisible())
      expect((await button.boundingBox())!.height).toBeGreaterThanOrEqual(44)
  }
}

async function clearPendingSearch(context: BrowserContext) {
  try {
    await context.setOffline(false)
    const response = await context.request.get(
      `${backendUrl}/api/v1/matchmaking/status`,
    )
    if (!response.ok()) return
    const state = (await response.json()) as {
      status: string
      searchId: string | null
    }
    const path = `${backendUrl}/api/v1/matchmaking/searches/${state.searchId}`
    if (state.status === 'searching')
      await apiWrite(context.request, 'delete', path)
    if (state.status === 'matched')
      await apiWrite(context.request, 'post', `${path}/decline`, {})
  } catch {
    /* Do not mask an original browser assertion failure during cleanup. */
  }
}

test('Online players cancel, restore, decline, and enter the same game on desktop and mobile', async ({
  browser,
}, testInfo) => {
  test.setTimeout(120000)
  for (const width of [1280, 390]) {
    const options = {
      baseURL: frontendUrl,
      viewport: { width, height: 844 },
      isMobile: width < 768,
      hasTouch: width < 768,
    }
    const first = await browser.newContext(options)
    const rivalBrowser =
      browser.browserType().name() === 'webkit'
        ? await browser.browserType().launch()
        : null
    const second = await (rivalBrowser ?? browser).newContext(options)
    try {
      const alice = await first.newPage()
      const bob = await second.newPage()
      await alice.goto('/')
      await alice.getByRole('link', { name: /^Online 1 v 1/ }).click()
      await expect(
        alice.getByRole('heading', { name: 'Find your match', exact: true }),
      ).toBeVisible()
      await noOverflow(alice)
      await alice.screenshot({
        path: testInfo.outputPath(`online-idle-${width}.png`),
        fullPage: true,
      })
      await join(alice, 'Alice')
      await expect(
        alice.getByRole('heading', { name: 'Finding your next rival' }),
      ).toBeVisible()
      await expect(alice.getByText(/Search time:/)).toBeVisible()
      if (width === 390) await checkAccessibility(alice)
      await alice.getByRole('button', { name: 'Cancel Search' }).click()
      await expect(alice.getByText(/Matchmaking cancelled/)).toBeVisible()
      await join(alice, 'Alice')
      const before = await current(alice)
      await alice.reload()
      await expect(
        alice.getByRole('heading', { name: 'Finding your next rival' }),
      ).toBeVisible()
      expect((await current(alice)).searchId).toBe(before.searchId)
      await first.setOffline(true)
      await expect(alice.getByRole('alert')).toContainText(
        /offline|interrupted/i,
      )
      await expect(
        alice.getByRole('button', { name: 'Cancel Search' }),
      ).toBeDisabled()
      await first.setOffline(false)
      await expect(
        alice.getByRole('button', { name: 'Cancel Search' }),
      ).toBeEnabled({ timeout: 15000 })
      expect((await current(alice)).searchId).toBe(before.searchId)
      await bob.goto('/online')
      await join(bob, 'Bob')
      await expect(
        alice.getByRole('heading', { name: 'Match found!' }),
      ).toBeVisible()
      await expect(
        bob.getByRole('heading', { name: 'Match found!' }),
      ).toBeVisible()
      await expect(alice.getByText('Bob', { exact: true })).toBeVisible()
      await expect(bob.getByText('Alice', { exact: true })).toBeVisible()
      await bob.getByRole('button', { name: 'Decline match' }).click()
      await expect(alice.getByText(/Matchmaking cancelled/)).toBeVisible()
      await expect(bob.getByText(/Matchmaking cancelled/)).toBeVisible()
      await join(alice, 'Alice')
      await join(bob, 'Bob')
      await expect(
        alice.getByRole('heading', { name: 'Match found!' }),
      ).toBeVisible()
      await expect(alice.getByText('Bob', { exact: true })).toBeVisible()
      await noOverflow(alice)
      if (width === 390) await checkAccessibility(alice)
      await alice.screenshot({
        path: testInfo.outputPath(`online-found-${width}.png`),
        fullPage: true,
      })
      await alice.getByRole('button', { name: 'Accept match' }).click()
      await expect(
        alice.getByRole('button', { name: 'Accepted' }),
      ).toBeDisabled()
      await expect(alice).toHaveURL(/\/online$/)
      await bob.getByRole('button', { name: 'Accept match' }).click()
      await expect(alice).toHaveURL(/\/online\/games\/[a-f0-9-]+$/)
      await expect(bob).toHaveURL(alice.url())
      await expect(
        alice.getByRole('heading', { name: 'Match started', exact: true }),
      ).toBeVisible()
      await expect(
        bob.getByRole('heading', { name: 'Match started', exact: true }),
      ).toBeVisible()
      const room = await current(alice)
      expect(room.status).toBe('ready')
      expect(alice.url()).toContain(room.gameId)
      const gameResponse = await alice.request.get(
        `${backendUrl}/api/v1/games/${room.gameId}/state`,
      )
      const game = (await gameResponse.json()) as {
        match: { format: string; roundCount: number }
      }
      expect(game.match).toMatchObject({ format: 'online', roundCount: 6 })
      await alice.reload()
      await expect(alice.getByLabel('Match scores')).toContainText(
        'Alice: 0 points',
      )
      await alice
        .getByRole('button', { name: /European Capitals.*easy/i })
        .click()
      await alice.getByLabel('Your bid').fill('1')
      if (width === 390) await checkAccessibility(alice)
      const matchUrl = alice.url()
      await alice
        .getByRole('button', { name: 'How to Play', exact: true })
        .click()
      await expect(
        alice.getByRole('dialog', { name: 'How to Play' }),
      ).toContainText('six rounds')
      await alice.getByRole('button', { name: 'Close instructions' }).click()
      await expect(alice).toHaveURL(matchUrl)
      await expect(alice.getByLabel('Your bid')).toHaveValue('1')
      await alice
        .locator('.game-shell')
        .screenshot({ path: testInfo.outputPath(`bidding-${width}.png`) })
      await alice.getByRole('button', { name: /^(Bid|Raise to) \d+$/ }).click()
      await expect(
        bob.getByRole('button', { name: 'Call the bluff!' }),
      ).toBeEnabled()
      await bob.getByRole('button', { name: 'Call the bluff!' }).click()
      await expect(
        alice.getByRole('timer', { name: 'Challenge time remaining' }),
      ).toContainText('seconds')
      await expect(
        alice.getByRole('progressbar', { name: 'Accepted word progress' }),
      ).toHaveAttribute('aria-valuenow', '0')
      await alice.getByLabel('Your word').fill('Not a capital')
      await alice.getByRole('button', { name: 'Send', exact: true }).click()
      await expect(alice.getByLabel('Submitted words')).toContainText(
        'rejected',
      )
      await alice
        .locator('.game-shell')
        .screenshot({ path: testInfo.outputPath(`challenge-${width}.png`) })
      await alice.getByLabel('Your word').fill('Stockholm')
      await alice.getByRole('button', { name: 'Send', exact: true }).click()
      await expect(
        alice.getByRole('heading', { name: 'Round complete', exact: true }),
      ).toBeVisible()
      const scoredResponse = await alice.request.get(
        `${backendUrl}/api/v1/games/${room.gameId}/state`,
      )
      const scored = (await scoredResponse.json()) as {
        round: { id: string }
        players: { id: string; score: number }[]
      }
      expect(scored.players[0]!.score).toBeGreaterThan(0)
      await first.setOffline(true)
      await expect(bob.getByLabel('Match scores')).toContainText('Reconnecting')
      await expect(bob.getByText(/Alice lost connection/)).toBeVisible()
      await expect(
        bob.getByText(/they forfeit and you win the match/),
      ).toBeVisible()
      await first.setOffline(false)
      await expect(
        alice.getByText('Connected to match.', { exact: true }),
      ).toBeVisible({ timeout: 15000 })
      await expect(bob.getByText(/Alice lost connection/)).toHaveCount(0)
      const restoredResponse = await alice.request.get(
        `${backendUrl}/api/v1/games/${room.gameId}/state`,
      )
      const restored = (await restoredResponse.json()) as typeof scored
      expect(restored.round.id).toBe(scored.round.id)
      expect(restored.players.map((player) => player.score)).toEqual(
        scored.players.map((player) => player.score),
      )
      await alice
        .getByRole('button', { name: 'Forfeit Match', exact: true })
        .click()
      await expect(
        bob.getByRole('heading', { name: 'You won', exact: true }),
      ).toBeVisible()
      await expect(
        alice.getByRole('heading', { name: 'Match over', exact: true }),
      ).toBeVisible()
      await expect(
        bob.getByText('Alice forfeited the match.', { exact: true }),
      ).toBeVisible()
      await alice.reload()
      await expect(
        alice.getByRole('heading', { name: 'Match over', exact: true }),
      ).toBeVisible()
      await expect(
        alice.getByRole('button', { name: 'Forfeit Match', exact: true }),
      ).toHaveCount(0)
      await noOverflow(alice)
      await alice
        .getByRole('button', { name: 'Request Rematch', exact: true })
        .click()
      await expect(
        bob.getByText('Your opponent requested a rematch.', { exact: false }),
      ).toBeVisible()
      await bob
        .getByRole('button', { name: 'Accept Rematch', exact: true })
        .click()
      await expect(alice).not.toHaveURL(new RegExp(`${room.gameId}$`))
      await expect(alice).toHaveURL(/\/online\/games\//)
      await expect(bob).toHaveURL(alice.url())
      await expect(
        alice.getByRole('button', { name: 'Forfeit Match', exact: true }),
      ).toBeEnabled()
      const freshId = alice.url().split('/').at(-1)!
      const freshResponse = await alice.request.get(
        `${backendUrl}/api/v1/games/${freshId}/state`,
      )
      const fresh = (await freshResponse.json()) as {
        players: { score: number }[]
        round: { number: number }
      }
      expect(fresh.players.every((player) => player.score === 0)).toBe(true)
      expect(fresh.round.number).toBe(1)
      for (let round = 1; round <= 6; round++) {
        const bidder = round % 2 === 1 ? alice : bob
        const caller = round % 2 === 1 ? bob : alice
        await bidder
          .getByRole('button', { name: /European Capitals.*easy/i })
          .click()
        await bidder.getByLabel('Your bid').fill('1')
        await bidder
          .getByRole('button', { name: /^(Bid|Raise to) \d+$/ })
          .click()
        await caller.getByRole('button', { name: 'Call the bluff!' }).click()
        await bidder.getByLabel('Your word').fill('Stockholm')
        await bidder.getByRole('button', { name: 'Send', exact: true }).click()
        if (round < 6) {
          await expect(
            bidder.getByRole('heading', {
              name: 'Round complete',
              exact: true,
            }),
          ).toBeVisible()
        }
      }
      await expect(
        alice.getByRole('heading', { name: 'Shared victory', exact: true }),
      ).toBeVisible()
      await expect(
        bob.getByRole('heading', { name: 'Shared victory', exact: true }),
      ).toBeVisible()
      for (const player of [alice, bob]) {
        const statisticsResponse = await player.request.get(
          `${backendUrl}/api/v1/players/me/statistics`,
        )
        expect(statisticsResponse.ok()).toBe(true)
        const statistics = (await statisticsResponse.json()) as {
          matchesPlayed: number
          draws: number
          failedBluffChallenges: number
        }
        expect(statistics.matchesPlayed).toBe(2)
        expect(statistics.draws).toBe(1)
        expect(statistics.failedBluffChallenges).toBeGreaterThanOrEqual(3)
        const historyResponse = await player.request.get(
          `${backendUrl}/api/v1/players/me/history`,
        )
        const history = (await historyResponse.json()) as {
          items: { matchId: string; reason: string }[]
        }
        expect(history.items).toHaveLength(2)
        expect(history.items).toContainEqual(
          expect.objectContaining({ matchId: freshId, reason: 'completed' }),
        )
      }
      await bob
        .getByRole('button', { name: 'Request Rematch', exact: true })
        .click()
      await alice
        .getByRole('button', { name: 'Decline Rematch', exact: true })
        .click()
      await expect(
        bob.getByText('The rematch was declined.', { exact: true }),
      ).toBeVisible()
      await bob
        .getByRole('button', { name: 'Back to queue', exact: true })
        .click()
      await expect(bob).toHaveURL(/\/online$/)
      await expect(
        bob.getByRole('heading', {
          name: 'Finding your next rival',
          exact: true,
        }),
      ).toBeVisible()
      await bob
        .getByRole('button', { name: 'Cancel Search', exact: true })
        .click()
      // F075: the played matches appear on the guest's own profile, which shows Unranked and no fabricated rank.
      await bob.goto('/profile')
      await expect(
        bob.getByRole('heading', { name: 'Guest player', exact: true }),
      ).toBeVisible()
      await expect(bob.getByText('2 shown', { exact: true })).toBeVisible()
      await expect(bob.getByText('Against Alice').first()).toBeVisible()
      await expect(bob.getByText('Unranked').first()).toBeVisible()
      // F063: history → match detail → back. History is newest first, so the forfeited match is last.
      await bob
        .getByRole('link', { name: /^Match details, Win on / })
        .last()
        .click()
      await expect(bob).toHaveURL(/\/profile\/matches\/[0-9a-f-]+$/)
      await expect(
        bob.getByRole('region', { name: 'Match result' }),
      ).toContainText('Ended by forfeit: Alice left the match.')
      await expect(
        bob.getByRole('heading', { name: /^Round 1 · / }),
      ).toBeVisible()
      await expect(
        bob.getByText(
          /^Alice bid 1\. You called the bluff\. Alice named 1\/1 and proved it\.$/,
        ),
      ).toBeVisible()
      const words = bob.getByRole('list', { name: 'Words in round 1' })
      await expect(words.locator('s')).toHaveText('Not a capital')
      await expect(words).toContainText('Stockholm')
      await checkAccessibility(bob)
      await bob.getByRole('link', { name: 'Back to profile' }).click()
      await expect(bob).toHaveURL(/\/profile$/)
    } finally {
      await clearPendingSearch(first)
      await clearPendingSearch(second)
      await first.close()
      await second.close()
      await rivalBrowser?.close()
    }
  }
})
