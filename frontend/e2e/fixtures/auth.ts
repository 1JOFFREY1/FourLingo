import { test as base, Page, APIRequestContext, expect } from '@playwright/test';
import { execFileSync } from 'child_process';
import * as fs from 'fs';
import * as path from 'path';

export interface UserCredentials {
  email: string;
  password: string;
  displayName: string;
  userId?: string;
}

export const API_BASE = process.env.API_BASE_URL || 'http://localhost:5182/api/v1';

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

const pageTokens = new WeakMap<Page, string>();

export function generateUniqueUser(prefix = 'qa_student'): UserCredentials {
  const unique = `${Date.now()}_${Math.random().toString(36).slice(2, 7)}`;
  return {
    email: `${prefix}_${unique}@fourlingo.local`,
    password: 'Password123!',
    displayName: `User_${unique}`,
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

export async function createConfirmedStudent(
  request: APIRequestContext,
  prefix = 'qa_student',
): Promise<UserCredentials> {
  const user = generateUniqueUser(prefix);

  const regRes = await request.post(`${API_BASE}/auth/register`, {
    data: { email: user.email, password: user.password, displayName: user.displayName },
  });
  if (!regRes.ok()) {
    throw new Error(`Ошибка регистрации: ${regRes.status()} ${await regRes.text()}`);
  }

  const { userId } = (await regRes.json()) as { userId: string };
  user.userId = userId;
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

export function resolveBackendDbPath(): string {
  const candidates = [
    process.env.BACKEND_DB_PATH,
    path.resolve(__dirname, '../../../backend/src/FourLingo.Api/fourlingo.db'),
    path.resolve(__dirname, '../../../fourlingo.db'),
  ].filter((p): p is string => Boolean(p));

  for (const candidate of candidates) {
    if (fs.existsSync(candidate)) {
      return candidate;
    }
  }

  throw new Error(`Файл SQLite БД не найден. Проверены пути: ${candidates.join(', ')}`);
}

export function setUserRoleInDb(email: string, roleName: 'Admin' | 'Student'): void {
  const dbPath = resolveBackendDbPath();
  const script = [
    "const { DatabaseSync } = require('node:sqlite');",
    'const [dbPath, email, roleName] = process.argv.slice(1);',
    'const db = new DatabaseSync(dbPath);',
    'db.exec("PRAGMA busy_timeout = 5000;");',
    'const role = db.prepare("SELECT Id FROM AspNetRoles WHERE Name = ?").get(roleName);',
    'const user = db.prepare("SELECT Id FROM AspNetUsers WHERE NormalizedEmail = ?").get(email.toUpperCase());',
    'if (!role || !user) { throw new Error(`User or role not found: ${email} -> ${roleName}`); }',
    'const res = db.prepare("UPDATE AspNetUserRoles SET RoleId = ? WHERE UserId = ?").run(role.Id, user.Id);',
    'if (res.changes === 0) { db.prepare("INSERT INTO AspNetUserRoles (UserId, RoleId) VALUES (?, ?)").run(user.Id, role.Id); }',
    'db.close();',
  ].join(' ');

  execFileSync(process.execPath, ['-e', script, dbPath, email, roleName], { stdio: 'pipe' });
}

export async function createConfirmedAdmin(request: APIRequestContext): Promise<UserCredentials> {
  const admin = await createConfirmedStudent(request, 'qa_admin');
  setUserRoleInDb(admin.email, 'Admin');
  return admin;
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
  const result = await loginWithRequest(page.request, email, password);
  if (result.accessToken) {
    pageTokens.set(page, result.accessToken);
  }
  return result;
}

function authHeaders(page: Page): Record<string, string> {
  const token = pageTokens.get(page);
  return {
    'X-Requested-With': 'XMLHttpRequest',
    ...(token ? { Authorization: `Bearer ${token}` } : {}),
  };
}

export async function apiGet<T>(page: Page, pathAndQuery: string): Promise<T> {
  const res = await page.request.get(`${API_BASE}${pathAndQuery}`, {
    headers: authHeaders(page),
  });
  if (!res.ok()) {
    throw new Error(`GET ${pathAndQuery} failed: ${res.status()} ${await res.text()}`);
  }
  return (await res.json()) as T;
}

export async function apiPost<T>(page: Page, pathAndQuery: string, data?: unknown): Promise<T> {
  const res = await page.request.post(`${API_BASE}${pathAndQuery}`, {
    data,
    headers: authHeaders(page),
  });
  if (!res.ok()) {
    throw new Error(`POST ${pathAndQuery} failed: ${res.status()} ${await res.text()}`);
  }
  const text = await res.text();
  return (text ? JSON.parse(text) : undefined) as T;
}

export async function apiPatch<T>(page: Page, pathAndQuery: string, data?: unknown): Promise<T> {
  const res = await page.request.patch(`${API_BASE}${pathAndQuery}`, {
    data,
    headers: authHeaders(page),
  });
  if (!res.ok()) {
    throw new Error(`PATCH ${pathAndQuery} failed: ${res.status()} ${await res.text()}`);
  }
  const text = await res.text();
  return (text ? JSON.parse(text) : undefined) as T;
}

export async function apiDelete(page: Page, pathAndQuery: string): Promise<void> {
  await page.request.delete(`${API_BASE}${pathAndQuery}`, {
    headers: authHeaders(page),
  });
}

type AuthFixtures = {
  guestPage: Page;
  studentUser: UserCredentials;
  studentPage: Page;
  adminUser: UserCredentials;
  adminPage: Page;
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
  adminUser: async ({ request }, use) => {
    const admin = await createConfirmedAdmin(request);
    await use(admin);
  },
  adminPage: async ({ browser, adminUser }, use) => {
    const context = await browser.newContext();
    const page = await context.newPage();
    await loginViaApi(page, adminUser.email, adminUser.password);
    await page.goto('/admin/courses');
    await expect(page.locator('h1')).toContainText('Курсы', { timeout: 15000 });
    await use(page);
    await context.close();
  },
});

export { expect } from '@playwright/test';
