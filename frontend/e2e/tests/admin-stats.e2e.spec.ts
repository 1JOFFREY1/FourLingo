import { test, expect, apiGet, apiPost } from '../fixtures/auth';

test.describe('Админка: дашборд статистики (TC-ADM-UI-04)', () => {
  test('TC-ADM-UI-04: обзор (active* и completedLessons* за сегодня/7/30 дней) и границы limit=0/101 для уроков и ошибок', async ({
    adminPage,
    studentPage,
  }) => {
    const before = await apiGet<{
      totalUsers: number;
      activeToday: number;
      activeLast7Days: number;
      activeLast30Days: number;
      completedLessonsToday: number;
      completedLessonsLast7Days: number;
      completedLessonsLast30Days: number;
    }>(adminPage, '/admin/stats/overview');

    await adminPage.goto('/admin/stats');
    await expect(adminPage.locator('h1')).toHaveText('Статистика', { timeout: 15000 });
    await expect(adminPage.getByText(String(before.totalUsers)).first()).toBeVisible();
    const overviewSection = adminPage.locator('section[aria-labelledby="stats-overview-heading"]');
    const activeCard = overviewSection.locator('article, section, div').filter({ hasText: 'Активные' }).first();
    const completedCard = overviewSection.locator('article, section, div').filter({ hasText: 'Прохождения' }).first();

    await expect(
      activeCard.getByText(`Сегодня · 7 дн: ${before.activeLast7Days} · 30 дн: ${before.activeLast30Days}`),
    ).toBeVisible();
    await expect(
      completedCard.getByText(
        `Сегодня · 7 дн: ${before.completedLessonsLast7Days} · 30 дн: ${before.completedLessonsLast30Days}`,
      ),
    ).toBeVisible();

    // Проверка границ limit=0 и limit=101 для уроков (#lessons-limit-input)
    await adminPage.locator('#lessons-limit-input').fill('0');
    await adminPage.locator('#lessons-limit-input').blur();
    await adminPage.locator('form').nth(0).getByRole('button', { name: 'Применить' }).click();
    await expect(adminPage.getByText('Укажите число от 1 до 100.').first()).toBeVisible();

    await adminPage.locator('#lessons-limit-input').fill('101');
    await adminPage.locator('#lessons-limit-input').blur();
    await adminPage.locator('form').nth(0).getByRole('button', { name: 'Применить' }).click();
    await expect(adminPage.getByText('Укажите число от 1 до 100.').first()).toBeVisible();

    // Проверка границ limit=0 и limit=101 для ошибок (#errors-limit-input)
    await adminPage.locator('#errors-limit-input').fill('0');
    await adminPage.locator('#errors-limit-input').blur();
    await adminPage.locator('form').nth(1).getByRole('button', { name: 'Применить' }).click();
    await expect(adminPage.getByText('Укажите число от 1 до 100.').last()).toBeVisible();

    await adminPage.locator('#errors-limit-input').fill('101');
    await adminPage.locator('#errors-limit-input').blur();
    await adminPage.locator('form').nth(1).getByRole('button', { name: 'Применить' }).click();
    await expect(adminPage.getByText('Укажите число от 1 до 100.').last()).toBeVisible();

    // Получаем первый доступный опубликованный курс и урок через API (без хардкода GUID)
    const courses = await apiGet<Array<{ id: string; lessonCount: number }>>(studentPage, '/content/courses');
    const publishedCourse = courses.find((c) => c.lessonCount > 0);
    expect(publishedCourse).toBeTruthy();

    const courseDetail = await apiGet<{
      modules: Array<{ lessons: Array<{ id: string }> }>;
    }>(studentPage, `/content/courses/${publishedCourse!.id}`);
    const targetLessonId = courseDetail.modules[0].lessons[0].id;

    // Студент начинает и завершает попытку урока -> растут active* и completedLessons*
    const attempt = await apiPost<{ attemptId: string }>(
      studentPage,
      `/content/lessons/${targetLessonId}/attempts`,
      {},
    );
    await apiPost(studentPage, `/content/attempts/${attempt.attemptId}/complete`, {});

    const after = await apiGet<{
      totalUsers: number;
      activeToday: number;
      activeLast7Days: number;
      activeLast30Days: number;
      completedLessonsToday: number;
      completedLessonsLast7Days: number;
      completedLessonsLast30Days: number;
    }>(adminPage, '/admin/stats/overview');

    expect(after.activeToday).toBeGreaterThanOrEqual(before.activeToday);
    expect(after.activeLast7Days).toBeGreaterThanOrEqual(before.activeLast7Days);
    expect(after.activeLast30Days).toBeGreaterThanOrEqual(before.activeLast30Days);
    expect(after.completedLessonsToday).toBeGreaterThanOrEqual(before.completedLessonsToday + 1);
    expect(after.completedLessonsLast7Days).toBeGreaterThanOrEqual(before.completedLessonsLast7Days + 1);
    expect(after.completedLessonsLast30Days).toBeGreaterThanOrEqual(before.completedLessonsLast30Days + 1);

    await adminPage.reload();
    await expect(adminPage.locator('h1')).toHaveText('Статистика', { timeout: 15000 });
    await expect(adminPage.getByText(String(after.activeToday)).first()).toBeVisible();
    await expect(adminPage.getByText(String(after.completedLessonsToday)).first()).toBeVisible();
    await expect(
      activeCard.getByText(`Сегодня · 7 дн: ${after.activeLast7Days} · 30 дн: ${after.activeLast30Days}`),
    ).toBeVisible();
    await expect(
      completedCard.getByText(
        `Сегодня · 7 дн: ${after.completedLessonsLast7Days} · 30 дн: ${after.completedLessonsLast30Days}`,
      ),
    ).toBeVisible();
  });

  test('TC-ADM-UI-04: /stats/lessons рендерит null как —, /stats/errors сохраняет серверный порядок по контракту, показывает weak и пустое состояние', async ({
    adminPage,
  }) => {
    const nullLessonId = '11111111-1111-4111-8111-111111111111';
    await adminPage.route('**/api/v1/admin/stats/lessons*', async (route) => {
      await route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify({
          items: [
            {
              lessonId: nullLessonId,
              courseId: '22222222-2222-4222-8222-222222222222',
              moduleId: '33333333-3333-4333-8333-333333333333',
              title: 'Урок без завершений',
              courseTitle: 'Черновой курс',
              moduleTitle: 'Модуль 1',
              courseIsPublished: false,
              startedCount: 2,
              completedCount: 0,
              passedCount: 0,
              averageScore: null,
              lastCompletedAtUtc: null,
            },
          ],
        }),
      });
    });

    await adminPage.route('**/api/v1/admin/stats/errors*', async (route) => {
      const limitParam = new URL(route.request().url()).searchParams.get('limit');
      if (limitParam === '1') {
        await route.fulfill({
          status: 200,
          contentType: 'application/json',
          body: JSON.stringify({ items: [] }),
        });
        return;
      }

      await route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify({
          items: [
            {
              tagCode: 'verbs',
              tagName: 'Глаголы',
              answeredCount: 20,
              correctCount: 8,
              incorrectCount: 12,
              accuracyPercent: 40,
              weak: true,
            },
            {
              tagCode: 'greetings',
              tagName: 'Приветствия',
              answeredCount: 2,
              correctCount: 0,
              incorrectCount: 2,
              accuracyPercent: 0,
              weak: false,
            },
          ],
        }),
      });
    });

    await adminPage.goto('/admin/stats');

    const lessonCard = adminPage.locator('li', { hasText: 'Урок без завершений' });
    await expect(lessonCard).toBeVisible({ timeout: 15000 });
    await expect(lessonCard.getByText('Черновик', { exact: true })).toBeVisible();
    await expect(lessonCard.getByText('—')).toHaveCount(2);

    // Проверяем сохранение серверного порядка (incorrectCount убыв.) по контракту и бейдж «Слабая тема» строго по weak
    const errorItems = adminPage.locator('ul[aria-label="Статистика ошибок по темам"] > li');
    await expect(errorItems).toHaveCount(2, { timeout: 15000 });
    await expect(errorItems.nth(0)).toContainText('Глаголы');
    await expect(errorItems.nth(0).getByText('Слабая тема', { exact: true })).toBeVisible();
    await expect(errorItems.nth(1)).toContainText('Приветствия');
    await expect(errorItems.nth(1).getByText('Слабая тема')).toHaveCount(0);

    // Пустое состояние «Ошибок нет»
    await adminPage.locator('#errors-limit-input').fill('1');
    await adminPage.locator('#errors-limit-input').blur();
    await adminPage.locator('form').nth(1).getByRole('button', { name: 'Применить' }).click();
    await expect(adminPage.getByText('Ошибок нет')).toBeVisible();
  });
});
