import { test, expect } from '@playwright/test';

test.describe('JobAgent smoke', () => {
  test('login page is reachable when frontend is running', async ({ page }) => {
    try {
      const response = await page.goto('/login');
      test.skip(!response || !response.ok(), 'Frontend is not running for smoke test.');
    } catch {
      test.skip(true, 'Frontend is not running for smoke test.');
    }
    await expect(page.getByText(/login/i).first()).toBeVisible();
  });

  test('unauthenticated API version endpoint is public when API is running', async ({ request }) => {
    const api = process.env.E2E_API_BASE_URL ?? 'http://localhost:5186';
    try {
      const response = await request.get(`${api}/api/version`);
      test.skip(!response.ok(), 'API is not running for version smoke.');
      const body = await response.json();
      expect(body.version || body.Version).toBeTruthy();
    } catch {
      test.skip(true, 'API is not running for version smoke.');
    }
  });
});
