import { APIRequestContext } from '@playwright/test';
import { expect, loginWithRequest, test } from '../fixtures/auth';

const API_BASE = process.env.API_BASE_URL || 'http://localhost:5182/api/v1';

interface UserProfile {
  id: string;
  email: string;
  displayName: string;
  roles: string[];
  timeZone: string | null;
  level: number;
  emailConfirmed: boolean;
  createdAt: string;
}

interface DailyGoalInfo {
  targetXp: number;
  todayXp: number;
  goalMet: boolean;
}

interface ProgressSummary {
  totalXp: number;
  level: number;
  nextLevelXp: number;
  levelProgressPercent: number;
  streak: { current: number; best: number; freezeCount: number };
  dailyGoal: DailyGoalInfo;
  lessonsCompletedCount: number;
  overallAccuracyPercent: number;
}

async function apiGet<T>(
  request: APIRequestContext,
  path: string,
  accessToken: string,
): Promise<T> {
  const res = await request.get(`${API_BASE}${path}`, {
    headers: { Authorization: `Bearer ${accessToken}` },
  });
  expect(res.status(), `GET ${path}`).toBe(200);
  return (await res.json()) as T;
}

test.describe('FourLingo — E2E профиля и дневной цели (Задача #133)', () => {
  test('1. /profile показывает имя, email, часовой пояс, уровень и блок дневной цели', async ({
    studentPage,
    studentUser,
    request,
  }) => {
    const { accessToken } = await loginWithRequest(request, studentUser.email, studentUser.password);
    const profile = await apiGet<UserProfile>(request, '/users/me', accessToken);
    const summary = await apiGet<ProgressSummary>(request, '/progress/summary', accessToken);

    expect(profile.email).toBe(studentUser.email);
    expect(profile.displayName).toBe(studentUser.displayName);
    expect(profile.emailConfirmed).toBe(true);
    expect(profile.level).toBe(1);
    expect(profile.timeZone).toBeNull(); // новый пользователь: пояс не задан, UI показывает UTC

    await studentPage.goto('/profile');
    await expect(studentPage.locator('h1')).toContainText('Профиль');

    // Личные данные и настройки.
    await expect(studentPage.getByText(profile.email, { exact: true })).toBeVisible();
    await expect(studentPage.getByLabel('Имя')).toHaveValue(profile.displayName);
    await expect(studentPage.getByLabel('Часовой пояс')).toHaveValue('UTC');
    await expect(studentPage.getByLabel('Уровень английского')).toHaveValue('1');
    await expect(studentPage.getByText('Подтверждён', { exact: true })).toBeVisible();
    await expect(studentPage.getByRole('heading', { name: 'Аккаунт', exact: true })).toBeVisible();

    // Блок дневной цели / статистики.
    await expect(studentPage.getByRole('heading', { name: 'Ваш прогресс', exact: true })).toBeVisible();
    await expect(studentPage.getByRole('heading', { name: 'Дневная цель', exact: true })).toBeVisible();
    await expect(studentPage.getByLabel('Дневная цель')).toHaveValue(
      String(summary.dailyGoal.targetXp),
    );
    await expect(studentPage.getByText('Прогресс пока пуст')).toBeVisible();

    // Ошибок загрузки нет.
    await expect(studentPage.getByText('Не удалось загрузить профиль')).toHaveCount(0);
    await expect(studentPage.getByText('Не удалось загрузить прогресс')).toHaveCount(0);
  });

  test('2. Смена дневной цели уходит в PUT /progress/daily-goal, а не в PATCH /users/me; F5 не ломает страницу', async ({
    studentPage,
    studentUser,
    request,
  }) => {
    const { accessToken } = await loginWithRequest(request, studentUser.email, studentUser.password);
    const summaryBefore = await apiGet<ProgressSummary>(request, '/progress/summary', accessToken);

    await studentPage.goto('/profile');
    await expect(studentPage.getByRole('heading', { name: 'Дневная цель', exact: true })).toBeVisible();

    const patchRequests: string[] = [];
    studentPage.on('request', (req) => {
      if (req.method() === 'PATCH' && req.url().includes('/api/v1/users/me')) {
        patchRequests.push(req.url());
      }
    });

    const newTarget = summaryBefore.dailyGoal.targetXp === 100 ? 150 : 100;
    const putPromise = studentPage.waitForResponse(
      (res) =>
        res.url().includes('/api/v1/progress/daily-goal') && res.request().method() === 'PUT',
    );
    await studentPage.getByLabel('Дневная цель').selectOption(String(newTarget));
    await studentPage.getByRole('button', { name: 'Сохранить цель' }).click();

    const putRes = await putPromise;
    expect(putRes.status()).toBe(200);
    const putBody = (await putRes.json()) as DailyGoalInfo;
    expect(putBody.targetXp).toBe(newTarget);
    expect(putBody.todayXp).toBe(summaryBefore.dailyGoal.todayXp);
    expect(patchRequests).toEqual([]);

    await expect(studentPage.getByText('Дневная цель обновлена')).toBeVisible();

    // Контракт §9.8: PUT принимает новое значение, но текущий локальный день
    // продолжает считаться по действующей цели — клиент её не пересчитывает.
    const summaryAfterPut = await apiGet<ProgressSummary>(request, '/progress/summary', accessToken);
    expect(summaryAfterPut.dailyGoal.targetXp).toBe(summaryBefore.dailyGoal.targetXp);
    expect(summaryAfterPut.dailyGoal.todayXp).toBe(summaryBefore.dailyGoal.todayXp);

    const summaryReloadPromise = studentPage.waitForResponse(
      (res) =>
        res.url().includes('/api/v1/progress/summary') && res.request().method() === 'GET',
    );
    await studentPage.reload();
    const summaryReloadRes = await summaryReloadPromise;
    expect(summaryReloadRes.status()).toBe(200);

    await expect(studentPage.getByRole('heading', { name: 'Профиль', exact: true })).toBeVisible();
    await expect(studentPage.getByLabel('Имя')).toHaveValue(studentUser.displayName);
    await expect(studentPage.getByLabel('Дневная цель')).toHaveValue(
      String(summaryBefore.dailyGoal.targetXp),
    );
    await expect(studentPage.getByText('Не удалось загрузить профиль')).toHaveCount(0);
    await expect(studentPage.getByText('Не удалось загрузить прогресс')).toHaveCount(0);
  });

  test('3. Ошибка daily_goal_invalid показывается у поля, страница не падает и восстанавливается', async ({
    studentPage,
  }) => {
    await studentPage.goto('/profile');
    await expect(studentPage.getByRole('heading', { name: 'Дневная цель', exact: true })).toBeVisible();

    // Подменяем только тело запроса: UI отправляет допустимое значение, а API
    // получает 9 и отвечает 400 daily_goal_invalid по контракту §10.
    const goalRoute = '**/api/v1/progress/daily-goal';
    await studentPage.route(goalRoute, async (route) => {
      if (route.request().method() !== 'PUT') {
        await route.continue();
        return;
      }

      const body = route.request().postDataJSON() as { targetXp: number };
      await route.continue({ postData: JSON.stringify({ ...body, targetXp: 9 }) });
    });

    const badPromise = studentPage.waitForResponse(
      (res) =>
        res.url().includes('/api/v1/progress/daily-goal') && res.request().method() === 'PUT',
    );
    await studentPage.getByLabel('Дневная цель').selectOption('100');
    await studentPage.getByRole('button', { name: 'Сохранить цель' }).click();

    const badRes = await badPromise;
    expect(badRes.status()).toBe(400);
    const problem = (await badRes.json()) as { code?: string; detail?: string };
    expect(problem.code).toBe('daily_goal_invalid');

    // Ошибка привязана к полю, страница остаётся на месте.
    await expect(studentPage.locator('#daily-goal')).toHaveAttribute('aria-invalid', 'true');
    const fieldError = studentPage.getByRole('alert');
    await expect(fieldError).toBeVisible();
    await expect(fieldError).toContainText(/10.*500/);
    await expect(studentPage.getByRole('heading', { name: 'Профиль', exact: true })).toBeVisible();
    await expect(studentPage.getByText('Не удалось загрузить профиль')).toHaveCount(0);

    // Восстановление: после снятия подмены сохранение проходит штатно.
    await studentPage.unroute(goalRoute);
    const goodPromise = studentPage.waitForResponse(
      (res) =>
        res.url().includes('/api/v1/progress/daily-goal') && res.request().method() === 'PUT',
    );
    await studentPage.getByLabel('Дневная цель').selectOption('150');
    await studentPage.getByRole('button', { name: 'Сохранить цель' }).click();

    const goodRes = await goodPromise;
    expect(goodRes.status()).toBe(200);
    await expect(studentPage.getByText('Дневная цель обновлена')).toBeVisible();
  });
});
