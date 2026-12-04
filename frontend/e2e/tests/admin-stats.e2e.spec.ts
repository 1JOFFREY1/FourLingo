import { test, expect, apiGet, apiPost } from '../fixtures/auth';

test.describe('Админка: дашборд статистики (TC-ADM-UI-04)', () => {
  test('TC-ADM-UI-04: обзор сверяется с API до и после прохождения урока, проверка границ limit', async ({
    adminPage,
    studentPage,
  }) => {
    const before = await apiGet<{
      totalUsers: number;
      activeToday: number;
      completedLessonsToday: number;
    }>(adminPage, '/admin/stats/overview');

    await adminPage.goto('/admin/stats');
    await expect(adminPage.locator('h1')).toHaveText('Статистика', { timeout: 15000 });
    await expect(adminPage.getByText(String(before.totalUsers)).first()).toBeVisible();

    // Проверка валидации границ limit=0 и limit=101 у полей
    await adminPage.locator('#lessons-limit-input').fill('0');
    await adminPage.locator('#lessons-limit-input').blur();
    await adminPage.locator('form').nth(0).getByRole('button', { name: 'Применить' }).click();
    await expect(adminPage.getByText('Укажите число от 1 до 100.').first()).toBeVisible();

    await adminPage.locator('#errors-limit-input').fill('101');
    await adminPage.locator('#errors-limit-input').blur();
    await adminPage.locator('form').nth(1).getByRole('button', { name: 'Применить' }).click();
    await expect(adminPage.getByText('Укажите число от 1 до 100.').last()).toBeVisible();

    // Студент начинает попытку демо-урока, отвечает на первое упражнение и завершает попытку
    const demoLessonId = 'a1000000-0000-4000-8000-000000000003';
    const demoExerciseId = 'a1000000-0000-4000-8000-000000000010';
    const demoOptionId = 'a1000000-0000-4000-8000-000000000020';
    const attempt = await apiPost<{ attemptId: string }>(
      studentPage,
      `/content/lessons/${demoLessonId}/attempts`,
      {},
    );

    await apiPost(studentPage, `/content/attempts/${attempt.attemptId}/answers`, {
      exerciseId: demoExerciseId,
      answer: { kind: 'choice', optionId: demoOptionId },
    });
    await apiPost(studentPage, `/content/attempts/${attempt.attemptId}/complete`, {});

    const after = await apiGet<{
      totalUsers: number;
      activeToday: number;
      completedLessonsToday: number;
    }>(adminPage, '/admin/stats/overview');

    expect(after.completedLessonsToday).toBeGreaterThanOrEqual(before.completedLessonsToday + 1);

    await adminPage.reload();
    await expect(adminPage.locator('h1')).toHaveText('Статистика', { timeout: 15000 });
    await expect(adminPage.getByText(String(after.completedLessonsToday)).first()).toBeVisible();
  });
});
