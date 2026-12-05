import { expect, test } from '@playwright/test'
import { checkAccessibility } from './support/accessibility.ts'

test('settings open from home, persist after reload and never ask for notifications unprompted', async ({
  page,
}) => {
  await page.addInitScript(() => {
    const requests: string[] = []
    Object.defineProperty(window, '__notificationRequests', { value: requests })
    Notification.requestPermission = async () => {
      requests.push('asked')
      return 'denied'
    }
  })
  await page.goto('/')
  await page.getByRole('link', { name: 'Settings' }).click()
  await expect(page.getByRole('heading', { name: 'Settings' })).toBeVisible()
  await checkAccessibility(page)

  const warning = page.getByRole('switch', { name: 'Low-time warning' })
  await expect(warning).toBeChecked()
  await warning.click()
  await expect(warning).not.toBeChecked()
  await expect(
    page.getByRole('status').filter({ hasText: 'Saved' }),
  ).toHaveText('Saved on this device.')

  await page.reload()
  await expect(
    page.getByRole('switch', { name: 'Low-time warning' }),
  ).not.toBeChecked()
  expect(
    await page.evaluate(
      () =>
        (window as unknown as { __notificationRequests: string[] })
          .__notificationRequests.length,
    ),
  ).toBe(0)

  // Permission is requested only by the player's own switch, and a refusal keeps it off.
  await page.getByRole('switch', { name: 'Match found' }).click()
  await expect(page.getByRole('alert')).toContainText(
    'Notifications are blocked',
  )
  await expect(
    page.getByRole('switch', { name: 'Match found' }),
  ).not.toBeChecked()
  expect(
    await page.evaluate(
      () =>
        (window as unknown as { __notificationRequests: string[] })
          .__notificationRequests.length,
    ),
  ).toBe(1)
  await expect(page.getByRole('link', { name: 'Create account' })).toBeVisible()
})
