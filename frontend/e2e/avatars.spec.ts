import { expect, test, type Locator } from '@playwright/test'

// Cells of a rendered pixel avatar, so two renderings can be compared exactly.
const cells = (avatar: Locator) =>
  avatar.evaluate((svg) =>
    Array.from(svg.querySelectorAll('rect')).map((rect) =>
      ['x', 'y', 'width', 'fill'].map((name) => rect.getAttribute(name)),
    ),
  )

test('a saved avatar is shown to other players in a new lobby', async ({
  page,
  browser,
}) => {
  await page.goto('/lobbies/new')
  await page.getByLabel('Your display name').fill('Alice')
  await page.getByRole('button', { name: 'Create lobby', exact: true }).click()
  const editor = page.getByRole('region', { name: 'Your avatar' })
  await editor.getByRole('button', { name: 'Skin: Blue' }).click()
  await editor.getByRole('tab', { name: 'Hair' }).click()
  await editor.getByRole('button', { name: 'Hair: Pink' }).click()
  await editor.getByRole('tab', { name: 'Style' }).click()
  await editor.getByRole('button', { name: 'Style: mohawk' }).click()
  await editor.getByRole('tab', { name: 'Hat' }).click()
  await editor.getByRole('button', { name: 'Hat: crown' }).click()
  await editor.getByRole('button', { name: 'Save avatar' }).click()
  await expect(editor.getByRole('status')).toHaveText('Avatar saved')
  const saved = await cells(editor.getByRole('img', { name: 'Avatar of you' }))
  expect(saved.map((cell) => cell[3])).toEqual(
    expect.arrayContaining(['#7FB2FF', '#FF5D8F', '#FFD23F']),
  )
  // Your own card updates as soon as the avatar is saved.
  const members = page.getByLabel('Lobby players')
  await expect
    .poll(() => cells(members.getByRole('listitem').first().locator('svg')))
    .toEqual(saved)

  await page.getByRole('button', { name: 'Leave lobby', exact: true }).click()
  await page.goto('/lobbies/new')
  await page.getByLabel('Your display name').fill('Alice')
  await page.getByRole('button', { name: 'Create lobby', exact: true }).click()
  const code = await page.getByLabel('Lobby code').inputValue()

  const context = await browser.newContext()
  const bob = await context.newPage()
  await bob.goto(`/join?code=${code}`)
  await bob.getByLabel('Your display name').fill('Bob')
  await bob.getByRole('button', { name: 'Join lobby' }).click()
  const alice = bob
    .getByLabel('Lobby players')
    .getByRole('listitem')
    .filter({ hasText: 'Alice' })
  await expect(alice).toBeVisible()
  expect(await cells(alice.locator('svg'))).toEqual(saved)
  await context.close()
})
