import { expect, test } from '@playwright/test'

for (const width of [360, 768, 1280]) {
  test(`homepage explains modes and supports keyboard navigation at ${width}px`, async ({
    page,
  }, testInfo) => {
    await page.setViewportSize({ width, height: 900 })
    const homeRequests: string[] = []
    page.on('request', (request) => {
      if (
        new URL(request.url()).pathname.startsWith('/api/') ||
        request.resourceType() === 'image' ||
        // The self-hosted pixel fonts (F059) are the only same-origin assets allowed.
        (request.resourceType() === 'font' &&
          new URL(request.url()).origin !== new URL(page.url()).origin)
      )
        homeRequests.push(request.url())
    })
    await page.goto('/')
    await expect(
      page.getByRole('heading', { name: 'WordGame 2.0', exact: true }),
    ).toBeVisible()
    await expect(page.getByText('Bid. Bluff. Prove it.')).toBeVisible()
    await expect(page.getByText('Private lobby · 2–4 friends')).toBeVisible()
    expect(homeRequests).toEqual([])
    expect(
      await page.evaluate(
        () => document.documentElement.scrollWidth <= innerWidth,
      ),
    ).toBe(true)
    for (const name of [/^Party Mode/, /^Online 1 v 1/, /^Daily/]) {
      const link = page.getByRole('link', { name })
      expect((await link.boundingBox())!.height).toBeGreaterThanOrEqual(44)
    }
    await page.screenshot({
      path: testInfo.outputPath(`homepage-${width}.png`),
      fullPage: true,
    })
    const instructions = page.getByRole('button', { name: 'Rules' })
    await instructions.focus()
    await page.keyboard.press('Enter')
    const rules = page.getByRole('dialog', { name: 'How to Play' })
    await expect(rules).toBeVisible()
    expect(homeRequests).toEqual([])
    await page.keyboard.press('Escape')
    await expect(rules).not.toBeVisible()
    const friends = page.getByRole('link', {
      name: /^Party Mode/,
    })
    await friends.focus()
    await expect(friends).toHaveCSS('outline-style', 'solid')
    await page.keyboard.press('Enter')
    await expect(page).toHaveURL(/\/lobbies\/new$/)
    await expect(
      page.getByRole('heading', { name: 'Create a private lobby' }),
    ).toBeVisible()
    await page.goto('/')
    await page.getByRole('link', { name: /^Online 1 v 1/ }).click()
    await expect(page).toHaveURL(/\/online$/)
    await expect(page.getByLabel('Your display name')).toBeVisible()
  })
}

test('homepage remains usable with reduced motion and an unavailable backend', async ({
  page,
}) => {
  await page.emulateMedia({ reducedMotion: 'reduce' })
  await page.route(/\/api\/v1\//, (route) => route.abort())
  await page.goto('/')
  await expect(page.locator('.home-hero')).toHaveCSS('animation-name', 'none')
  await page.getByRole('button', { name: 'Rules' }).click()
  await expect(page.getByRole('dialog', { name: 'How to Play' })).toBeVisible()
  await page.getByRole('button', { name: 'Close instructions' }).click()
  await expect(page.getByRole('link', { name: /^Party Mode/ })).toBeEnabled()
  await expect(page.getByRole('link', { name: /^Online 1 v 1/ })).toBeEnabled()
  // Inline validation runs without a request; a valid code opens the join form prefilled.
  const code = page.getByLabel('Got a lobby code?')
  await code.fill('abc')
  await page.getByRole('button', { name: 'Join', exact: true }).click()
  await expect(code).toHaveAccessibleDescription(
    'Enter the 6-character code from your host.',
  )
  await expect(code).toHaveAttribute('aria-invalid', 'true')
  await code.fill('k7qx2m')
  await page.getByRole('button', { name: 'Join', exact: true }).click()
  await expect(page).toHaveURL(/\/join\?code=K7QX2M$/)
  await expect(page.getByLabel('Lobby code')).toHaveValue('K7QX2M')
})
