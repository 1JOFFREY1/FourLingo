import type { Page, Response } from '@playwright/test';
import { test, expect } from '../fixtures/auth';

const PLACEMENT_PATH = '/api/v1/placement-test';

interface PlacementResult {
  level: number;
  levelCode: string;
  previousLevel: number;
  levelRaised: boolean;
  correctCount: number;
  questionCount: number;
  startModuleId: string | null;
  perLevel: { level: number; correctCount: number; passed: boolean }[];
}

function isPlacementSubmit(response: Response): boolean {
  if (!response.url().includes(PLACEMENT_PATH) || response.request().method() !== 'POST') {
    return false;
  }

  try {
    const body = response.request().postDataJSON() as { answers?: unknown } | null;
    return Array.isArray(body?.answers);
  } catch {
    return false;
  }
}

async function openQuestions(page: Page): Promise<void> {
  await page.goto('/placement');
  await expect(page.getByRole('button', { name: 'Начать тест' })).toBeVisible();
  await page.getByRole('button', { name: 'Начать тест' }).click();
  await expect(page.getByText('Вопрос 1 из 15')).toBeVisible();
}

async function answerFirstOptionAndNext(page: Page): Promise<void> {
  await page.getByRole('radio').first().click();
  await expect(page.getByRole('radio').first()).toHaveAttribute('aria-checked', 'true');
  await page.getByRole('button', { name: 'Далее' }).click();
}

async function skipQuestions(page: Page, count: number): Promise<void> {
  for (let index = 0; index < count; index++) {
    await page.getByRole('button', { name: 'Пропустить вопрос' }).click();
  }
}

test.describe('FourLingo — E2E входного теста (#131)', () => {
  test.describe.configure({ timeout: 90_000 });

  test('1. Один ответ + пропуски: уровень A1 и ссылка на стартовый модуль с рабочим якорем', async ({ studentPage }) => {
    const submitResponse = studentPage.waitForResponse(isPlacementSubmit);

    await openQuestions(studentPage);
    // Единственного отвеченного вопроса недостаточно для порога «2 из 3»,
    // поэтому итоговый уровень гарантированно остаётся A1 без чтения ключей.
    await answerFirstOptionAndNext(studentPage);
    await skipQuestions(studentPage, 14);

    const response = await submitResponse;
    expect(response.status()).toBe(200);
    const result = (await response.json()) as PlacementResult;

    expect(result.level).toBe(1);
    expect(result.levelCode).toBe('A1');
    expect(result.questionCount).toBe(15);
    expect(result.startModuleId).toBeTruthy();

    await expect(studentPage.getByRole('heading', { name: 'Результат входного теста' })).toBeVisible();
    await expect(studentPage.getByText(`Ваш уровень — ${result.levelCode}`)).toBeVisible();
    await expect(studentPage.getByText(`Верно ${result.correctCount} из ${result.questionCount}`)).toBeVisible();
    for (const level of ['A1', 'A2', 'B1', 'B2', 'C1']) {
      await expect(studentPage.getByText(level, { exact: true })).toBeVisible();
    }

    await expect(studentPage.getByRole('button', { name: 'К стартовому модулю' })).toBeVisible();
    await expect(studentPage.getByText('Стартового модуля пока нет')).toHaveCount(0);

    await studentPage.getByRole('button', { name: 'К стартовому модулю' }).click();
    await expect(studentPage).toHaveURL(
      new RegExp(`/courses/[0-9a-f-]+#module-${result.startModuleId}$`),
    );

    const url = new URL(studentPage.url());
    expect(url.pathname).toMatch(/^\/courses\/[0-9a-f-]+$/);
    expect(url.hash).toBe(`#module-${result.startModuleId}`);
    await expect(studentPage.locator(`#module-${result.startModuleId}`)).toBeVisible();
  });

  test('2. Частичные ответы уходят одним POST, UI совпадает с API, «Пройти ещё раз» сбрасывает попытку', async ({ studentPage }) => {
    const answeredRequests: { answers?: { questionId: string; optionId: string }[] }[] = [];
    studentPage.on('request', (request) => {
      if (request.method() !== 'POST' || !request.url().includes(PLACEMENT_PATH)) {
        return;
      }

      const body = request.postDataJSON() as { answers?: { questionId: string; optionId: string }[] } | null;
      if (body && Array.isArray(body.answers)) {
        answeredRequests.push(body);
      }
    });

    const submitResponse = studentPage.waitForResponse(isPlacementSubmit);

    await openQuestions(studentPage);
    await answerFirstOptionAndNext(studentPage); // Q1
    await answerFirstOptionAndNext(studentPage); // Q2
    await answerFirstOptionAndNext(studentPage); // Q3

    // «Назад» сохраняет выбранный ответ.
    await studentPage.getByRole('button', { name: 'Назад' }).click();
    await expect(studentPage.getByText('Вопрос 3 из 15')).toBeVisible();
    await expect(studentPage.getByRole('radio').first()).toHaveAttribute('aria-checked', 'true');
    await studentPage.getByRole('button', { name: 'Далее' }).click();
    await expect(studentPage.getByText('Вопрос 4 из 15')).toBeVisible();

    // Остальные 12 вопросов пропущены; последний пропуск отправляет тест.
    await skipQuestions(studentPage, 12);

    const response = await submitResponse;
    expect(response.status()).toBe(200);
    const result = (await response.json()) as PlacementResult;

    expect(answeredRequests).toHaveLength(1);
    expect(answeredRequests[0].answers).toHaveLength(3);
    expect(new Set(answeredRequests[0].answers!.map((answer) => answer.questionId)).size).toBe(3);
    expect(result.questionCount).toBe(15);

    await expect(studentPage.getByRole('heading', { name: 'Результат входного теста' })).toBeVisible();
    await expect(studentPage.getByText(`Ваш уровень — ${result.levelCode}`)).toBeVisible();
    await expect(studentPage.getByText(`Верно ${result.correctCount} из ${result.questionCount}`)).toBeVisible();
    await expect(studentPage.getByText(result.levelRaised ? 'Уровень повышен' : 'Уровень без изменений')).toBeVisible();

    await studentPage.getByRole('button', { name: 'Пройти ещё раз' }).click();
    await expect(studentPage.getByText('Вопрос 1 из 15')).toBeVisible();
    await expect(studentPage.getByRole('heading', { name: 'Результат входного теста' })).toHaveCount(0);
    await expect(studentPage.getByRole('radio').first()).toHaveAttribute('aria-checked', 'false');
  });

  test('3. Ответ сервера без стартового модуля показывает переход в каталог', async ({ studentPage }) => {
    await openQuestions(studentPage);
    await answerFirstOptionAndNext(studentPage);

    // Реальный API не может вернуть null для A1 при сидированном контенте,
    // поэтому подменяем только это поле в настоящем ответе сервера.
    await studentPage.route(`**${PLACEMENT_PATH}`, async (route) => {
      if (route.request().method() !== 'POST') {
        await route.continue();
        return;
      }

      try {
        const body = route.request().postDataJSON() as { answers?: unknown } | null;
        if (!body || !Array.isArray(body.answers)) {
          await route.continue();
          return;
        }
      } catch {
        await route.continue();
        return;
      }

      const response = await route.fetch();
      const json = (await response.json()) as PlacementResult;
      json.startModuleId = null;
      await route.fulfill({ response, json });
    });

    const submitResponse = studentPage.waitForResponse(isPlacementSubmit);
    await skipQuestions(studentPage, 14);
    const response = await submitResponse;
    expect(response.status()).toBe(200);

    await expect(studentPage.getByText('Стартового модуля пока нет')).toBeVisible();
    await expect(studentPage.getByRole('button', { name: 'К стартовому модулю' })).toHaveCount(0);

    await studentPage.getByRole('button', { name: 'К каталогу' }).click();
    await expect(studentPage).toHaveURL(/\/courses$/);
    await expect(studentPage.getByRole('heading', { name: 'Курсы' })).toBeVisible();
  });
});
