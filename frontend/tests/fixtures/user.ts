import { APIRequestContext, Page } from '@playwright/test';
import * as fs from 'fs';
import * as path from 'path';

export interface TestUser {
  email: string;
  password: string;
  displayName: string;
}

const API_BASE = 'http://localhost:5182/api/v1';

export function generateUniqueUser(): TestUser {
  const unique = `${Date.now()}_${Math.random().toString(36).slice(2, 7)}`;
  return {
    email: `qa_${unique}@fourlingo.local`,
    password: 'Password123!',
    displayName: `QA_${unique}`,
  };
}

/**
 * Читает frontend/backend.log (куда webServer пишет вывод LogEmailSender)
 * и извлекает относительную ссылку /confirm-email?userId=...&token=...
 */
export function extractConfirmPathFromLog(userId?: string): string {
  const logPath = path.resolve(__dirname, '../../backend.log');
  if (!fs.existsSync(logPath)) {
    throw new Error('Файл frontend/backend.log не найден. Запускайте тесты через playwright.config.ts');
  }

  const content = fs.readFileSync(logPath, 'utf-8');
  const lines = content.split(/\r?\n/);

  for (let i = lines.length - 1; i >= 0; i--) {
    const line = lines[i];
    if (userId && !line.includes(userId)) {
      continue;
    }
    const match = line.match(/http:\/\/localhost:\d+(\/confirm-email\?[^\s"'<>]+)/);
    if (match && match[1]) {
      return match[1];
    }
  }

  throw new Error(`Ссылка подтверждения email${userId ? ` для userId=${userId}` : ''} не найдена в backend.log`);
}

/**
 * Создаёт и подтверждает уникального пользователя через API,
 * чтобы каждый тест работал изолированно на чистой БД.
 */
export async function createConfirmedUser(request: APIRequestContext, page: Page): Promise<TestUser> {
  const user = generateUniqueUser();

  const registerRes = await request.post(`${API_BASE}/auth/register`, {
    data: {
      email: user.email,
      password: user.password,
      displayName: user.displayName,
    },
  });

  if (!registerRes.ok()) {
    throw new Error(`Не удалось зарегистрировать тестового пользователя: ${registerRes.status()} ${await registerRes.text()}`);
  }

  const body = (await registerRes.json()) as { userId: string };
  await page.waitForTimeout(500);

  const confirmPath = extractConfirmPathFromLog(body.userId);
  const url = new URL(`http://localhost:5251${confirmPath}`);
  const token = url.searchParams.get('token');

  const confirmRes = await request.post(`${API_BASE}/auth/confirm-email`, {
    data: {
      userId: body.userId,
      token,
    },
  });

  if (!confirmRes.ok()) {
    throw new Error(`Не удалось подтвердить email фикстуры: ${confirmRes.status()} ${await confirmRes.text()}`);
  }

  return user;
}
