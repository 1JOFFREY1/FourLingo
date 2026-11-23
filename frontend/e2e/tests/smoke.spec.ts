import { test, expect } from '../fixtures/auth';

test.describe('E2E Infrastructure Smoke Check (#44)', () => {
  test('Гость перенаправляется на вход, а студент входит через API-фикстуру и видит каталог', async ({ guestPage, studentPage }) => {
    // 1. Проверка гостевой фикстуры: защищённый маршрут уводит на страницу входа
    await guestPage.goto('/courses');
    await expect(guestPage.locator('h1')).toContainText('Вход', { timeout: 15000 });

    // 2. Проверка фикстуры студента (вход через API): открыт каталог с seed-курсом
    await expect(studentPage.locator('h1')).toContainText('Курсы', { timeout: 15000 });
    await expect(studentPage.getByText('Английский A1')).toBeVisible();
  });
});
