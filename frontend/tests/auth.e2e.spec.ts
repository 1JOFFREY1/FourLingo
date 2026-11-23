import { test, expect } from '@playwright/test';
import {
  generateUniqueUser,
  extractConfirmPathFromLog,
  createConfirmedUser,
} from './fixtures/user';

test.describe('FourLingo — Сквозные тесты авторизации (Задача #21)', () => {

  test('1. Полный позитивный цикл: регистрация -> подтверждение -> вход -> refresh -> выход', async ({ page }) => {
    const user = generateUniqueUser();

    // 1. Регистрация через UI
    await page.goto('/register');
    await page.getByLabel(/Email/i).fill(user.email);
    await page.getByLabel(/Имя/i).fill(user.displayName);
    await page.getByLabel(/^Пароль/i).fill(user.password);
    await page.getByLabel(/Повторите пароль/i).fill(user.password);
    await page.getByRole('button', { name: /Зарегистрироваться/i }).click();
    await expect(page.locator('body')).toContainText(/письмо|подтверд/i);

    // 2. Подтверждение email по ссылке из лога LogEmailSender
    await page.waitForTimeout(600);
    const confirmPath = extractConfirmPathFromLog();
    await page.goto(confirmPath);
    await expect(page.locator('body')).toContainText(/подтвержд|успешно|войти/i);

    // 3. Вход в систему
    await page.goto('/login');
    await page.getByLabel(/Email/i).fill(user.email);
    await page.getByLabel(/Пароль/i).fill(user.password);
    await page.getByRole('button', { name: /Войти/i }).click();
    await page.waitForURL((url) => !url.pathname.includes('/login'));

    // Проверка безопасности: accessToken не сохраняется в localStorage
    const localStorageToken = await page.evaluate(() => localStorage.getItem('accessToken'));
    expect(localStorageToken).toBeNull();

    // 4. Refresh сессии при перезагрузке страницы
    const refreshPromise = page.waitForResponse((res) => res.url().includes('/api/v1/auth/refresh'));
    await page.reload();
    const refreshResponse = await refreshPromise;
    expect(refreshResponse.status()).toBe(200);

    // 5. Выход из системы
    await page.goto('/profile');
    await expect(page.getByRole('button', { name: /Выйти/i })).toBeVisible();
    await page.getByRole('button', { name: /Выйти/i }).click();
    await expect(page.getByRole('link', { name: /Войти/i }).first()).toBeVisible();
  });

  test('2. Регистрация на уже занятый email возвращает ошибку (409)', async ({ page, request }) => {
    const existingUser = await createConfirmedUser(request, page);

    await page.goto('/register');
    await page.getByLabel(/Email/i).fill(existingUser.email);
    await page.getByLabel(/Имя/i).fill('Дубликат');
    await page.getByLabel(/^Пароль/i).fill('Password123!');
    await page.getByLabel(/Повторите пароль/i).fill('Password123!');
    await page.getByRole('button', { name: /Зарегистрироваться/i }).click();

    await expect(page.locator('body')).toContainText(/занят|существует|уже/i);
  });

  test('3. Гость получает редирект на /login при переходе на защищённый маршрут /profile', async ({ page }) => {
    await page.goto('/profile');
    await page.waitForURL(/\/login\?returnUrl=/);
    await expect(page.locator('h1')).toContainText('Вход');
  });

  test('4. Rate Limit (429 Too Many Requests) и заголовок Retry-After при превышении лимита входа', async ({ request }) => {
    const user = generateUniqueUser();
    let rateLimitResponse = null;

    // В playwright.config.ts для E2E задан LoginPermitLimit=20, поэтому 21-й запрос гарантированно вернёт 429
    for (let i = 0; i < 21; i++) {
      const res = await request.post('http://localhost:5182/api/v1/auth/login', {
        data: { email: user.email, password: 'WrongPassword1X!' },
      });
      if (res.status() === 429) {
        rateLimitResponse = res;
        break;
      }
    }

    expect(rateLimitResponse).not.toBeNull();
    expect(rateLimitResponse?.headers()['retry-after']).toBeTruthy();
  });

  test('5. Блокировка аккаунта (423 Locked) после 5 неудачных попыток входа', async ({ page, request }) => {
    const user = await createConfirmedUser(request, page);

    await page.goto('/login');
    await page.getByLabel(/Email/i).fill(user.email);
    await page.getByLabel(/Пароль/i).fill('WrongPassword1X!');

    // 5 неудачных попыток входа -> Identity блокирует учётную запись (423)
    for (let i = 0; i < 5; i++) {
      const responsePromise = page.waitForResponse((res) => res.url().includes('/api/v1/auth/login'));
      await page.getByRole('button', { name: /Войти/i }).click();
      await responsePromise;
    }

    // 6-я попытка даже с ВЕРНЫМ паролем возвращает 423 Locked
    await page.getByLabel(/Пароль/i).fill(user.password);
    const lockedPromise = page.waitForResponse((res) => res.url().includes('/api/v1/auth/login'));
    await page.getByRole('button', { name: /Войти/i }).click();
    const lockedRes = await lockedPromise;

    expect(lockedRes.status()).toBe(423);
    await expect(page.locator('body')).toContainText(/заблокирован|попыток/i);
  });
});
