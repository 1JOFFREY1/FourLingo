import { test, expect, Page } from '@playwright/test';

test.use({ baseURL: 'http://localhost:5251' });

const confirmedUser = {
  email: '1249832@mtp.by',
  password: 'Password123!'
};


const sharedUniqueEmail = `qa_student_${Date.now()}@fourlingo.by`;

test.describe('FourLingo — Сквозные тесты авторизации (Этап 2)', () => {

  test('1. Регистрация нового пользователя', async ({ page }: { page: Page }) => {
    await page.goto('/register');
    await page.getByLabel(/Email/i).fill(sharedUniqueEmail);
    await page.getByLabel(/Имя/i).fill('Анна Тест');
    await page.getByLabel(/^Пароль/i).fill('Password123!');
    await page.getByLabel(/Повторите пароль/i).fill('Password123!');
    await page.getByRole('button', { name: /Зарегистрироваться/i }).click();

    await expect(page.locator('body')).toContainText(/письмо|подтверд/i);
  });

  test('2. Негативный тест: регистрация на занятый email (409 Conflict)', async ({ page }: { page: Page }) => {
    await page.goto('/register');
    await page.getByLabel(/Email/i).fill(sharedUniqueEmail);
    await page.getByLabel(/Имя/i).fill('Анна Дубликат');
    await page.getByLabel(/^Пароль/i).fill('Password123!');
    await page.getByLabel(/Повторите пароль/i).fill('Password123!');
    await page.getByRole('button', { name: /Зарегистрироваться/i }).click();

    await expect(page.locator('body')).toContainText(/занят|существует|уже/i);
  });

  test('3. Вход -> Проверка безопасности и Refresh при перезагрузке -> Выход', async ({ page }: { page: Page }) => {
    await page.goto('/login');
    await page.getByLabel(/Email/i).fill(confirmedUser.email);
    await page.getByLabel(/Пароль/i).fill(confirmedUser.password);
    await page.getByRole('button', { name: /Войти/i }).click();

   
    await page.waitForURL((url) => !url.pathname.includes('/login'));

   
    const localStorageToken = await page.evaluate(() => localStorage.getItem('accessToken'));
    expect(localStorageToken).toBeNull();

    
    const refreshPromise = page.waitForResponse((res: any) => res.url().includes('/api/v1/auth/refresh'));
    await page.reload();
    const refreshResponse = await refreshPromise;
    expect(refreshResponse.status()).toBe(200);

  
    await page.goto('/profile');
    await expect(page.getByRole('button', { name: /Выйти/i })).toBeVisible();
    await page.getByRole('button', { name: /Выйти/i }).click();

    
    await expect(page.getByRole('link', { name: /Войти/i }).first()).toBeVisible();
  });

  test('4. Проверка защищённого маршрута: Гость получает редирект на вход', async ({ page }: { page: Page }) => {
    await page.goto('/profile');
    await page.waitForURL(/\/login\?returnUrl=/);
    await expect(page.locator('h1')).toContainText('Вход');
  });

  test('5. Защита от перебора паролей (423 Locked / 429 Rate Limit)', async ({ page }: { page: Page }) => {
    await page.goto('/login');
    await page.getByLabel(/Email/i).fill(confirmedUser.email);
    await page.getByLabel(/Пароль/i).fill('WrongPassword1X!');

    let protectionTriggered = false;

    for (let i = 0; i < 6; i++) {
      const responsePromise = page.waitForResponse((res: any) => res.url().includes('/api/v1/auth/login'));
      await page.getByRole('button', { name: /Войти/i }).click();
      const res = await responsePromise;

      if (res.status() === 423 || res.status() === 429) {
        protectionTriggered = true;
        break;
      }
      await page.waitForTimeout(300);
    }

    expect(protectionTriggered).toBe(true);
    await expect(page.locator('body')).toContainText(/заблокирован|попыток|запросов|позже/i);
  });
});
