import { expect, test } from '@playwright/test'

test('a guest can keep a profile across devices, recover access, and delete it', async ({
  page,
  browser,
}) => {
  test.setTimeout(90_000)
  const username = `Player${crypto.randomUUID().replaceAll('-', '').slice(0, 12)}`
  const password = 'Wordgame-test-password-27'
  const replacement = 'Wordgame-test-password-28'
  // The profile shows the public display name; the username stays private.
  const displayName = `Name ${username.slice(-8)}`

  await page.goto('/account/register')
  await page.getByLabel('Username').fill(username)
  await page.getByLabel('Display name').fill(displayName)
  await page.getByLabel('Password', { exact: true }).fill(password)
  await expect(
    page.getByRole('checkbox', { name: /Keep my guest progress/ }),
  ).toBeChecked()
  await page.getByRole('button', { name: 'Create account' }).click()
  await expect(
    page.getByRole('heading', { name: 'Save your recovery codes' }),
  ).toBeVisible()
  const codes = await page
    .getByRole('list', { name: 'Recovery codes' })
    .locator('li')
    .allTextContents()
  expect(codes.length).toBeGreaterThan(1)

  await page.getByLabel('One saved recovery code').fill(codes[0]!)
  await page.getByRole('button', { name: 'Verify recovery code' }).click()
  await page.getByRole('link', { name: 'Open your profile' }).click()
  await expect(page.getByRole('heading', { name: displayName })).toBeVisible()
  await expect(page.getByText('Unranked').first()).toBeVisible()
  // F065: a new player starts at level 1 with no XP; the level is separate from rank.
  await expect(page.getByText('Level 1', { exact: true })).toBeVisible()
  await expect(page.getByText('0 XP · 100 XP to level 2')).toBeVisible()
  await expect(
    page.getByText('Matches played').locator('..').getByText('0'),
  ).toBeVisible()

  await page.getByRole('link', { name: 'Account settings' }).click()
  await expect(
    page.getByText('Your recovery method is verified.'),
  ).toBeVisible()

  const otherDevice = await browser.newContext()
  try {
    const secondPage = await otherDevice.newPage()
    await secondPage.goto('/account/login')
    await secondPage.getByLabel('Username').fill(username)
    await secondPage.getByLabel('Password', { exact: true }).fill(password)
    await secondPage
      .getByRole('button', { name: 'Log in', exact: true })
      .click()
    await expect(
      secondPage.getByRole('heading', { name: displayName }),
    ).toBeVisible()

    await page.reload()
    await expect(page.getByText('This device', { exact: true })).toBeVisible()
    await expect(
      page.getByRole('button', { name: 'Sign out this device' }),
    ).toHaveCount(1)

    await page.goto('/account/recover')
    await page.getByLabel('Username').fill(username)
    await page.getByLabel('Recovery code').fill(codes[1]!)
    await page.getByLabel('New password').fill(replacement)
    await page.getByRole('button', { name: 'Recover account' }).click()
    await expect(page.getByText(/If the details were valid/)).toBeVisible()

    await secondPage.goto('/profile')
    await expect(
      secondPage.getByRole('heading', { name: 'Keep your game history' }),
    ).toBeVisible()

    await page.goto('/account/login')
    await page.getByLabel('Username').fill(username)
    await page.getByLabel('Password', { exact: true }).fill(replacement)
    await page.getByRole('button', { name: 'Log in', exact: true }).click()
    await expect(page.getByRole('heading', { name: displayName })).toBeVisible()

    await page.getByRole('link', { name: 'Account settings' }).click()
    await page.getByText('Delete account permanently').click()
    await page
      .getByLabel('Current password', { exact: true })
      .last()
      .fill(replacement)
    await page.getByLabel('Type DELETE to confirm').fill('DELETE')
    await page.getByRole('button', { name: 'Delete my account' }).click()
    await expect(page).toHaveURL('/')
    await page.goto('/profile')
    await expect(
      page.getByRole('heading', { name: 'Keep your game history' }),
    ).toBeVisible()
  } finally {
    await otherDevice.close()
  }
})
