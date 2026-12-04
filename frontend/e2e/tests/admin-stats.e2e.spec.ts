import { test, expect, apiGet, apiPost } from '../fixtures/auth';

test.describe('Админка: дашборд статистики (TC-ADM-UI-04)', () => {
  test('TC-ADM-UI-04: обзор (activeToday и completedLessonsToday), уроки с null -> — и границы limit', async ({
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

    // Получаем первый доступный опубликованный курс и урок с упражнениями через API (без хардкода GUID)
    const courses = await apiGet<Array<{ id: string; lessonCount: number }>>(studentPage, '/content/courses');
    const publishedCourse = courses.find((c) => c.lessonCount > 0);
    expect(publishedCourse).toBeTruthy();

    const courseDetail = await apiGet<{
      modules: Array<{ lessons: Array<{ id: string }> }>;
    }>(studentPage, `/content/courses/${publishedCourse!.id}`);
    const targetLessonId = courseDetail.modules[0].lessons[0].id;

    // Студент начинает и завершает попытку урока -> растут и activeToday, и completedLessonsToday
    const attempt = await apiPost<{ attemptId: string }>(
      studentPage,
      `/content/lessons/${targetLessonId}/attempts`,
      {},
    );
    await apiPost(studentPage, `/content/attempts/${attempt.attemptId}/complete`, {});

    const after = await apiGet<{
      totalUsers: number;
      activeToday: number;
      completedLessonsToday: number;
    }>(adminPage, '/admin/stats/overview');

    expect(after.activeToday).toBeGreaterThanOrEqual(before.activeToday);
    expect(after.completedLessonsToday).toBeGreaterThanOrEqual(before.completedLessonsToday + 1);

    await adminPage.reload();
    await expect(adminPage.locator('h1')).toHaveText('Статистика', { timeout: 15000 });
    await expect(adminPage.getByText(String(after.activeToday)).first()).toBeVisible();
    await expect(adminPage.getByText(String(after.completedLessonsToday)).first()).toBeVisible();
  });

  test('TC-ADM-UI-04: /stats/lessons рендерит null как —, /stats/errors сортирует по incorrectCount и показывает weak и пустое состояние', async ({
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
      const url = route.request().url();
      if (url.includes('limit=1')) {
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

    const lessonRow = adminPage.locator('li, tr, article, div', { hasText: 'Урок без завершений' }).first();
    await expect(lessonRow).toBeVisible({ timeout: 15000 });
    await expect(lessonRow.getByText('Черновик')).toBeVisible();
    await expect(lessonRow.getByText('—')).toHaveCount(2);

    // Проверяем отображение и порядок тем (Глаголы идут выше Приветствий) и бейдж «Слабая тема» строго по weak
    await expect(adminPage.getByText('Глаголы')).toBeVisible({ timeout: 15000 });
    await expect(adminPage.getByText('Приветствия')).toBeVisible();
    await expect(adminPage.getByText('Слабая тема')).toHaveCount(1);

    const pageText = await adminPage.locator('main').innerText();
    expect(pageText.indexOf('Глаголы')).toBeLessThan(pageText.indexOf('Приветствия'));

    // Пустое состояние «Ошибок нет»
    await adminPage.locator('#errors-limit-input').fill('1');
    await adminPage.locator('#errors-limit-input').blur();
    await adminPage.locator('form').nth(1).getByRole('button', { name: 'Применить' }).click();
    await expect(adminPage.getByText('Ошибок нет')).toBeVisible();
  });
});