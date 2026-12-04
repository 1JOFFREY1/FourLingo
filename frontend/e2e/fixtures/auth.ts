import { test as base, Page, APIRequestContext, expect } from '@playwright/test';
import * as fs from 'fs';
import * as path from 'path';

export interface UserCredentials {
  email: string;
  password: string;
  displayName: string;
}

const API_BASE = process.env.API_BASE_URL || 'http://localhost:5182/api/v1';

export interface LoginResult {
  accessToken: string;
  tokenType: string;
  expiresIn: number;
  user: {
    id: string;
    email: string;
    displayName: string;
    roles: string[];
    emailConfirmed: boolean;
  };
}

export function generateUniqueUser(): UserCredentials {
  const unique = `${Date.now()}_${Math.random().toString(36).slice(2, 7)}`;
  return {
    email: `qa_student_${unique}@fourlingo.local`,
    password: 'Password123!',
    displayName: `Student_${unique}`,
  };
}

/**
 * Лог API с ссылками подтверждения email. По умолчанию webServer Playwright
 * пишет его в frontend/e2e/backend.log; локальный прогон против уже запущенного
 * API может передать свой путь через E2E_BACKEND_LOG.
 */
export function resolveBackendLogPath(): string {
  return process.env.E2E_BACKEND_LOG
    ? path.resolve(process.env.E2E_BACKEND_LOG)
    : path.resolve(__dirname, '../backend.log');
}

export function extractConfirmPathFromLog(userId?: string): string {
  const logPath = resolveBackendLogPath();
  if (!fs.existsSync(logPath)) {
    throw new Error(`Файл лога API не найден: ${logPath}`);
  }

  const lines = fs.readFileSync(logPath, 'utf-8').split(/\r?\n/);
  for (let i = lines.length - 1; i >= 0; i--) {
    const line = lines[i];
    if (userId && !line.includes(userId)) continue;
    const match = line.match(/http:\/\/localhost:\d+(\/confirm-email\?[^\s"'<>]+)/);
    if (match) {
      const [, confirmPath] = match;
      return confirmPath;
    }
  }

  throw new Error('Ссылка подтверждения email не найдена в backend.log');
}

export async function waitForConfirmPath(userId?: string, timeoutMs = 5000): Promise<string> {
  const deadline = Date.now() + timeoutMs;
  while (Date.now() < deadline) {
    try {
      return extractConfirmPathFromLog(userId);
    } catch {
      await new Promise((r) => setTimeout(r, 100));
    }
  }
  throw new Error(`Ссылка подтверждения${userId ? ` для ${userId}` : ''} не появилась в логе за ${timeoutMs} мс`);
}

export async function createConfirmedStudent(request: APIRequestContext): Promise<UserCredentials> {
  const user = generateUniqueUser();

  const regRes = await request.post(`${API_BASE}/auth/register`, {
    data: { email: user.email, password: user.password, displayName: user.displayName },
  });
  if (!regRes.ok()) {
    throw new Error(`Ошибка регистрации: ${regRes.status()} ${await regRes.text()}`);
  }

  const { userId } = (await regRes.json()) as { userId: string };
  const confirmPath = await waitForConfirmPath(userId);
  const token = new URL(`http://localhost:5251${confirmPath}`).searchParams.get('token');

  const confirmRes = await request.post(`${API_BASE}/auth/confirm-email`, {
    data: { userId, token },
  });
  if (!confirmRes.ok()) {
    throw new Error(`Ошибка подтверждения email: ${confirmRes.status()}`);
  }

  return user;
}

/** Вход через API с явным контекстом: токен нужен спекам для сверки UI и API. */
export async function loginWithRequest(
  request: APIRequestContext,
  email: string,
  password: string,
): Promise<LoginResult> {
  const res = await request.post(`${API_BASE}/auth/login`, {
    data: { email, password },
  });
  if (!res.ok()) {
    throw new Error(`Ошибка входа через API для ${email}: ${res.status()}`);
  }

  return (await res.json()) as LoginResult;
}

export async function loginViaApi(page: Page, email: string, password: string): Promise<LoginResult> {
  return loginWithRequest(page.request, email, password);
}

type AuthFixtures = {
  guestPage: Page;
  studentUser: UserCredentials;
  studentPage: Page;
};

export const test = base.extend<AuthFixtures>({
  guestPage: async ({ browser }, use) => {
    const context = await browser.newContext();
    const page = await context.newPage();
    await use(page);
    await context.close();
  },
  studentUser: async ({ request }, use) => {
    const user = await createConfirmedStudent(request);
    await use(user);
  },
  studentPage: async ({ page, studentUser }, use) => {
    await loginViaApi(page, studentUser.email, studentUser.password);
    await page.goto('/courses');
    await expect(page.locator('h1')).toContainText('Курсы', { timeout: 15000 });
    await use(page);
  },
});

export { expect } from '@playwright/test';
