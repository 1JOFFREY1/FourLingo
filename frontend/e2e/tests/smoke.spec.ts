import { test, expect } from '../fixtures/auth';

test.describe('E2E Infrastructure Smoke Check (#44)', () => {
  test('Гость перенаправляется на вход, а студент входит через API-фикстуру и видит каталог', async ({ guestPage, studentPage }) => {
    await guestPage.goto('/courses');
    await expect(guestPage.locator('h1')).toContainText('Вход', { timeout: 15000 });

    await expect(studentPage.locator('h1')).toContainText('Курсы', { timeout: 15000 });
  });
});
