import { expect, test, type Page } from '@playwright/test'
import { checkAccessibility } from './support/accessibility.ts'

const password = 'Wordgame-test-password-27'

async function register(page: Page, displayName: string) {
  const username = `Friend${crypto.randomUUID().replaceAll('-', '').slice(0, 12)}`
  await page.goto('/account/register')
  await page.getByLabel('Username').fill(username)
  await page.getByLabel('Display name').fill(displayName)
  await page.getByLabel('Password', { exact: true }).fill(password)
  // Wait for the API answer so a failure reports the server's reason instead of a missing heading.
  const registered = page.waitForResponse(
    (response) =>
      response.url().endsWith('/api/v1/accounts/register') &&
      response.request().method() === 'POST',
    { timeout: 15_000 },
  )
  await page.getByRole('button', { name: 'Create account' }).click()
  const response = await registered.catch(async () => {
    const alert = await page.getByRole('alert').allTextContents()
    throw new Error(
      `No registration request was sent for ${displayName}. Alerts: ${alert.join(' | ') || 'none'}`,
    )
  })
  expect(response.status(), await response.text()).toBe(201)
  await expect(
    page.getByRole('heading', { name: 'Save your recovery codes' }),
  ).toBeVisible({ timeout: 15_000 })
}

async function openFriends(page: Page) {
  await page.goto('/profile')
  await page.getByRole('button', { name: 'Friends' }).click()
  await expect(
    page.getByRole('heading', { name: 'Friends', exact: true }),
  ).toBeVisible()
}

// F066: add friend → accept → invite to a lobby → join through the normal join screen.
test('friends add each other, invite to a Party lobby and join it', async ({
  page,
  browser,
}) => {
  test.setTimeout(120_000)
  const suffix = crypto.randomUUID().slice(0, 6)
  const aliceName = `Alice ${suffix}`
  const bobName = `Bob ${suffix}`
  const bobContext = await browser.newContext()
  const bob = await bobContext.newPage()
  try {
    await register(page, aliceName)
    await register(bob, bobName)

    await openFriends(page)
    await checkAccessibility(page)
    await page.getByLabel('Add a friend by display name').fill(bobName)
    await page.getByRole('button', { name: 'Send request' }).click()
    await expect(
      page.getByRole('status').filter({ hasText: 'Request sent' }),
    ).toBeVisible()
    await expect(
      page.getByRole('heading', { name: 'Sent requests' }),
    ).toBeVisible()

    await openFriends(bob)
    await bob.getByRole('button', { name: `Accept ${aliceName}` }).click()
    await expect(
      bob.getByText(`You and ${aliceName} are now friends.`),
    ).toBeVisible()
    await expect(bob.getByText('Online')).toBeVisible()

    await openFriends(page)
    await page
      .getByRole('button', { name: `Invite ${bobName} to a new lobby` })
      .click()
    await expect(
      page.getByRole('heading', { name: 'Private lobby' }),
    ).toBeVisible()

    // The invite is checked when a page opens and then every few seconds.
    await bob.goto('/profile')
    await expect(
      bob.getByText(`${aliceName} invited you to a Party lobby.`),
    ).toBeVisible()
    await bob
      .getByRole('complementary')
      .getByRole('button', { name: 'Join lobby' })
      .click()
    await expect(bob.getByLabel('Lobby code')).toHaveAttribute('readonly')
    await bob.getByLabel('Your display name').fill('Bob')
    await bob.getByRole('button', { name: 'Join lobby' }).click()
    await expect(
      bob.getByRole('heading', { name: 'Private lobby' }),
    ).toBeVisible()
    await expect(page.getByText('2 of 4 players')).toBeVisible()
  } finally {
    await bobContext.close()
  }
})
