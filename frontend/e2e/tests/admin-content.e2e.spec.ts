import { test, expect, apiGet, apiPost, apiDelete, loginViaApi } from '../fixtures/auth';

test.describe('Админка: CRUD курса, модуля, урока, 5 типов упражнений и публикация (TC-ADM-UI-02)', () => {
  test.setTimeout(120000);

  test('TC-ADM-UI-02: полный цикл создания, 409 order_conflict и content_in_use, якорь модуля, публикация и снятие в черновик', async ({
    adminPage,
    adminUser,
    studentPage,
  }) => {
    const suffix = `${Date.now()}_${Math.random().toString(36).slice(2, 6)}`;
    const courseTitle = `E2E Course ${suffix}`;
    const moduleTitle = `E2E Module ${suffix}`;
    const lessonTitle = `E2E Lesson ${suffix}`;
    const cleanCourseTitle = `E2E Clean Course ${suffix}`;
    let createdCourseId: string | undefined;
    let cleanCourseId: string | undefined;

    try {
      // Получаем реальный тег из /admin/tags для выбора по конкретному селектору #tag-{code}
      const tags = await apiGet<Array<{ code: string; name: string }>>(adminPage, '/admin/tags');
      expect(tags.length).toBeGreaterThan(0);
      const selectedTag = tags[0];

      await adminPage.goto('/admin/courses');
      await expect(adminPage.locator('h1')).toHaveText('Курсы', { timeout: 15000 });

      // 1. Создаём курс через UI
      await adminPage.getByRole('button', { name: 'Новый курс' }).click();
      await adminPage.locator('#course-title').fill(courseTitle);
      await adminPage.locator('#course-description').fill('Автотест курса этапа 6');
      await adminPage.locator('#course-level').selectOption('1');
      await adminPage.getByRole('button', { name: 'Создать курс' }).click();

      const courseCard = adminPage.locator('li', { hasText: courseTitle });
      await expect(courseCard).toBeVisible({ timeout: 15000 });
      await courseCard.getByRole('link', { name: 'Модули' }).click();

      await expect(adminPage.locator('h1')).toHaveText(courseTitle, { timeout: 15000 });
      createdCourseId = adminPage.url().split('/').pop();
      expect(createdCourseId).toBeTruthy();

      // 2. Создаём первый модуль (order = 1)
      await adminPage.getByRole('button', { name: 'Новый модуль' }).click();
      await adminPage.locator('#module-title').fill(moduleTitle);
      await adminPage.locator('#module-order').fill('1');
      await adminPage.getByRole('button', { name: 'Создать модуль' }).click();
      await expect(adminPage.getByText(moduleTitle)).toBeVisible({ timeout: 15000 });

      // Проверяем 409 order_conflict: текст ошибки про порядок внутри диалога
      await adminPage.getByRole('button', { name: 'Новый модуль' }).click();
      await adminPage.locator('#module-title').fill(`Conflict ${suffix}`);
      await adminPage.locator('#module-order').fill('1');
      await adminPage.getByRole('button', { name: 'Создать модуль' }).click();
      const conflictDialog = adminPage.getByRole('dialog');
      await expect(conflictDialog).toBeVisible();
      await expect(conflictDialog.locator('[role="alert"]')).toContainText(/порядк|повторяется|занят/i, {
        timeout: 10000,
      });
      await conflictDialog.getByRole('button', { name: 'Закрыть' }).click();

      // 3. Создаём урок в модуле
      await adminPage.getByRole('button', { name: 'Новый урок' }).click();
      await adminPage.locator('#lesson-title').fill(lessonTitle);
      await adminPage.locator('#lesson-order').fill('1');
      await adminPage.locator('#lesson-theory').fill('Теория для E2E-проверки');
      await adminPage.getByRole('button', { name: 'Создать урок' }).click();
      await expect(adminPage.getByText(lessonTitle)).toBeVisible({ timeout: 15000 });

      // Раскрываем список упражнений урока
      await adminPage.getByRole('button', { name: /Упражнения/i }).first().click();

      // 4. Добавляем упражнения всех 5 типов

      // 4.1 Choice (2 варианта, 1 правильный) + конкретный тег #tag-{code}
      await adminPage.getByRole('button', { name: 'Новое упражнение' }).click();
      await adminPage.locator('#exercise-type').selectOption('choice');
      await adminPage.locator('#exercise-order').fill('1');
      await adminPage.locator('#exercise-prompt').fill(`Choice prompt ${suffix}`);
      await adminPage.locator('#option-0-text').fill('Hello');
      await adminPage.locator('#option-1-text').fill('Goodbye');
      await adminPage.locator('#option-0-correct').check();
      await adminPage.locator(`#tag-${selectedTag.code}`).check();
      await adminPage.getByRole('button', { name: 'Создать упражнение' }).click();
      await expect(adminPage.getByText(`Choice prompt ${suffix}`)).toBeVisible({ timeout: 15000 });

      // 4.2 Translation (по одному ответу на строку)
      await adminPage.getByRole('button', { name: 'Новое упражнение' }).click();
      await adminPage.locator('#exercise-type').selectOption('translation');
      await adminPage.locator('#exercise-order').fill('2');
      await adminPage.locator('#exercise-prompt').fill(`Translation prompt ${suffix}`);
      await adminPage.locator('#exercise-answers').fill('hello\nhi');
      await adminPage.getByRole('button', { name: 'Создать упражнение' }).click();
      await expect(adminPage.getByText(`Translation prompt ${suffix}`)).toBeVisible({ timeout: 15000 });

      // 4.3 Matching (пары)
      await adminPage.getByRole('button', { name: 'Новое упражнение' }).click();
      await adminPage.locator('#exercise-type').selectOption('matching');
      await adminPage.locator('#exercise-order').fill('3');
      await adminPage.locator('#exercise-prompt').fill(`Matching prompt ${suffix}`);
      await adminPage.locator('#matching-0-key').fill('cat');
      await adminPage.locator('#matching-0-value').fill('кот');
      await adminPage.locator('#matching-1-key').fill('dog');
      await adminPage.locator('#matching-1-value').fill('собака');
      await adminPage.getByRole('button', { name: 'Создать упражнение' }).click();
      await expect(adminPage.getByText(`Matching prompt ${suffix}`)).toBeVisible({ timeout: 15000 });

      // 4.4 FillBlank
      await adminPage.getByRole('button', { name: 'Новое упражнение' }).click();
      await adminPage.locator('#exercise-type').selectOption('fill_blank');
      await adminPage.locator('#exercise-order').fill('4');
      await adminPage.locator('#exercise-prompt').fill(`FillBlank prompt ${suffix}: Good ___`);
      await adminPage.locator('#exercise-answers').fill('morning');
      await adminPage.getByRole('button', { name: 'Создать упражнение' }).click();
      await expect(adminPage.getByText(`FillBlank prompt ${suffix}: Good ___`)).toBeVisible({ timeout: 15000 });

      // 4.5 AudioStub
      await adminPage.getByRole('button', { name: 'Новое упражнение' }).click();
      await adminPage.locator('#exercise-type').selectOption('audio_stub');
      await adminPage.locator('#exercise-order').fill('5');
      await adminPage.locator('#exercise-prompt').fill(`AudioStub prompt ${suffix}`);
      await adminPage.locator('#exercise-answers').fill('привет');
      await adminPage.getByRole('button', { name: 'Создать упражнение' }).click();
      await expect(adminPage.getByText(`AudioStub prompt ${suffix}`)).toBeVisible({ timeout: 15000 });

      // 5. Публикуем курс и проверяем /courses + открытие модуля-якоря
      await adminPage.goto('/admin/courses');
      const createdCard = adminPage.locator('li', { hasText: courseTitle });
      await createdCard.getByRole('button', { name: 'Опубликовать' }).click();
      await expect(createdCard.getByText('Опубликован')).toBeVisible({ timeout: 15000 });

      const tree = await apiGet<{
        modules: Array<{ id: string; lessons: Array<{ id: string }> }>;
      }>(adminPage, `/admin/courses/${createdCourseId}`);
      const createdModuleId = tree.modules[0].id;
      const createdLessonId = tree.modules[0].lessons[0].id;

      await studentPage.goto('/courses');
      await expect(studentPage.getByText(courseTitle)).toBeVisible({ timeout: 15000 });

      await studentPage.goto(`/courses/${createdCourseId}#module-${createdModuleId}`);
      const moduleAnchor = studentPage.locator(`#module-${createdModuleId}`);
      await expect(moduleAnchor).toBeVisible({ timeout: 15000 });
      await expect(moduleAnchor.getByText(lessonTitle)).toBeVisible();

      // Студент проходит урок, чтобы контент стал «используемым» для 409 content_in_use
      const attempt = await apiPost<{ attemptId: string }>(
        studentPage,
        `/content/lessons/${createdLessonId}/attempts`,
        {},
      );
      await apiPost(studentPage, `/content/attempts/${attempt.attemptId}/complete`, {});

      // 6. Снимаем курс с публикации и проверяем 409 content_in_use при удалении используемого курса
      await adminPage.goto('/admin/courses');
      const publishedCard = adminPage.locator('li', { hasText: courseTitle });
      await publishedCard.getByRole('button', { name: 'Снять с публикации' }).click();
      await expect(publishedCard.getByText('Черновик')).toBeVisible({ timeout: 15000 });

      await publishedCard.getByRole('button', { name: 'Удалить' }).click();
      const deleteDialog = adminPage.getByRole('dialog');
      await deleteDialog.getByRole('button', { name: 'Удалить курс' }).click();
      await expect(deleteDialog.getByText('Не удалось удалить курс')).toBeVisible({ timeout: 10000 });
      await deleteDialog.getByRole('button', { name: 'Отмена' }).click();
      await expect(publishedCard).toBeVisible();

      // 7. Снятый с публикации курс виден в /admin/stats с бейджем «Черновик»
      await adminPage.goto('/admin/stats');
      await adminPage.locator('#lessons-limit-input').fill('100');
      await adminPage.locator('#lessons-limit-input').blur();
      await adminPage.locator('form').first().getByRole('button', { name: 'Применить' }).click();

      const statsLessonCard = adminPage.locator('li', { hasText: lessonTitle });
      await expect(statsLessonCard).toBeVisible({ timeout: 15000 });
      await expect(statsLessonCard.getByText('Черновик')).toBeVisible();

      // 8. Полный цикл очистки неиспользуемого контента: курс -> модуль -> урок -> удаление самого курса
      const cleanCourse = await apiPost<{ id: string }>(adminPage, '/admin/courses', {
        title: cleanCourseTitle,
        description: 'Чистый курс для проверки удаления',
        level: 1,
      });
      cleanCourseId = cleanCourse.id;

      const cleanMod = await apiPost<{ id: string }>(adminPage, `/admin/courses/${cleanCourseId}/modules`, {
        title: `Clean Mod ${suffix}`,
        order: 1,
      });
      const cleanLes = await apiPost<{ id: string }>(adminPage, `/admin/modules/${cleanMod.id}/lessons`, {
        title: `Clean Lesson ${suffix}`,
        order: 1,
      });

      await apiDelete(adminPage, `/admin/lessons/${cleanLes.id}`);
      await apiDelete(adminPage, `/admin/modules/${cleanMod.id}`);
      await apiDelete(adminPage, `/admin/courses/${cleanCourseId}`);
      cleanCourseId = undefined;
    } finally {
      if (cleanCourseId) {
        try {
          await loginViaApi(adminPage, adminUser.email, adminUser.password);
          await apiDelete(adminPage, `/admin/courses/${cleanCourseId}`);
        } catch {
          // Игнорируем ошибку повторной очистки
        }
      }
    }
  });
});
