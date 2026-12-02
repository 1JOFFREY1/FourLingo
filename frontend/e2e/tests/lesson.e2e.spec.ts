import { test, expect } from '../fixtures/auth';

const API_BASE = process.env.API_BASE_URL || 'http://localhost:5182/api/v1';

test.describe('FourLingo — E2E прохождения урока (Задача #37)', () => {

  test('1. Happy path: вход -> каталог -> курс -> урок -> 5 упражнений -> сверка результата с сервером -> повторное прохождение', async ({ studentPage }) => {
    // 1. Каталог курсов (/courses уже открыт фикстурой studentPage)
    await expect(studentPage.locator('h1')).toContainText('Курсы');
    const courseCard = studentPage.locator('li', { hasText: 'Английский A1' });
    await expect(courseCard).toBeVisible();
    await courseCard.getByRole('link', { name: 'Открыть курс' }).click();

    // 2. Страница курса -> переход к уроку "Hello!" (кликаем напрямую по ссылке урока)
    await expect(studentPage.locator('h1')).toContainText('Английский A1');
    await studentPage.getByRole('link', { name: /1\.\s*Hello!/i }).click();

    // 3. Экран теории урока -> старт попытки
    await expect(studentPage.locator('h1')).toContainText('Hello!');
    const startAttemptPromise = studentPage.waitForResponse(
      (res) => res.url().includes('/attempts') && res.request().method() === 'POST'
    );
    await studentPage.getByRole('button', { name: 'Начать урок' }).click();
    const startAttemptRes = await startAttemptPromise;
    expect(startAttemptRes.status()).toBe(201);

    // 4. Упражнение 1 из 5 (Choice)
    await expect(studentPage.getByText('Упражнение 1 из 5')).toBeVisible();
    await studentPage.getByText('Good morning', { exact: true }).click();
    await studentPage.getByRole('button', { name: 'Ответить' }).click();
    await expect(studentPage.getByText('Верно')).toBeVisible();
    await studentPage.getByRole('button', { name: 'Дальше' }).click();

    // 5. Упражнение 2 из 5 (Translation)
    await expect(studentPage.getByText('Упражнение 2 из 5')).toBeVisible();
    await studentPage.getByLabel(/Ваш перевод/i).fill('hello');
    await studentPage.getByRole('button', { name: 'Ответить' }).click();
    await expect(studentPage.getByText('Верно')).toBeVisible();
    await studentPage.getByRole('button', { name: 'Дальше' }).click();

    // 6. Упражнение 3 из 5 (Matching)
    await expect(studentPage.getByText('Упражнение 3 из 5')).toBeVisible();
    await studentPage.getByRole('button', { name: 'hello', exact: true }).click();
    await studentPage.getByRole('button', { name: 'привет', exact: true }).click();
    await studentPage.getByRole('button', { name: 'goodbye', exact: true }).click();
    await studentPage.getByRole('button', { name: 'пока', exact: true }).click();
    await studentPage.getByRole('button', { name: 'Ответить' }).click();
    await expect(studentPage.getByText('Верно')).toBeVisible();
    await studentPage.getByRole('button', { name: 'Дальше' }).click();

    // 7. Упражнение 4 из 5 (FillBlank)
    await expect(studentPage.getByText('Упражнение 4 из 5')).toBeVisible();
    await studentPage.getByLabel(/Пропущенное слово/i).fill('morning');
    await studentPage.getByRole('button', { name: 'Ответить' }).click();
    await expect(studentPage.getByText('Верно')).toBeVisible();
    await studentPage.getByRole('button', { name: 'Дальше' }).click();

    // 8. Упражнение 5 из 5 (AudioStub) -> завершение попытки
    await expect(studentPage.getByText('Упражнение 5 из 5')).toBeVisible();
    await studentPage.getByLabel(/Что вы услышали\?/i).fill('пока');
    await studentPage.getByRole('button', { name: 'Ответить' }).click();
    await expect(studentPage.getByText('Верно')).toBeVisible();

    const completePromise = studentPage.waitForResponse(
      (res) => res.url().includes('/complete') && res.request().method() === 'POST'
    );
    await studentPage.getByRole('button', { name: 'Показать результат' }).click();
    const completeRes = await completePromise;
    expect(completeRes.status()).toBe(200);

    // 9. Проверка совпадения результата UI с ответом сервера
    const payload = (await completeRes.json()) as {
      score: number;
      passed: boolean;
      correctCount: number;
      exerciseCount: number;
    };
    expect(payload.passed).toBe(true);
    expect(payload.correctCount).toBe(5);
    await expect(studentPage.getByText(`оценка ${payload.score}%`, { exact: false })).toBeVisible();
    await expect(studentPage.getByText('Урок пройден')).toBeVisible();

    // 10. Повторное прохождение урока (сброс на экран теории)
    await studentPage.getByRole('button', { name: 'Пройти снова' }).click();
    await expect(studentPage.getByRole('button', { name: 'Начать урок' })).toBeVisible();
  });

  test('2. Негативный сценарий: защита от двойной отправки в UI и серверный 409 answer_already_submitted', async ({ studentPage }) => {
    await studentPage.locator('li', { hasText: 'Английский A1' })
      .getByRole('link', { name: 'Открыть курс' })
      .click();
    await studentPage.getByRole('link', { name: /1\.\s*Hello!/i }).click();

    const startAttemptPromise = studentPage.waitForResponse(
      (res) => res.url().includes('/attempts') && res.request().method() === 'POST'
    );
    await studentPage.getByRole('button', { name: 'Начать урок' }).click();
    const attemptData = (await (await startAttemptPromise).json()) as {
      attemptId: string;
      exerciseIds: string[];
    };

    // Считаем реальное количество POST-запросов /answers при попытке двойного клика
    let answerRequestsCount = 0;
    let submittedBody: unknown = null;
    let authHeader = '';
    studentPage.on('request', (req) => {
      if (req.method() === 'POST' && req.url().includes(`/attempts/${attemptData.attemptId}/answers`)) {
        answerRequestsCount++;
        submittedBody = req.postDataJSON();
        authHeader = req.headers()['authorization'] || '';
      }
    });

    await studentPage.getByText('Good morning', { exact: true }).click();
    const submitBtn = studentPage.getByRole('button', { name: 'Ответить' });

    const firstAnswerPromise = studentPage.waitForResponse(
      (res) => res.url().includes('/answers') && res.request().method() === 'POST'
    );
    await submitBtn.dblclick();
    const firstAnswerRes = await firstAnswerPromise;
    expect(firstAnswerRes.status()).toBe(200);
    await expect(studentPage.getByText('Верно')).toBeVisible();

    // UI заблокировал повторный клик — ушёл строго 1 запрос
    expect(answerRequestsCount).toBe(1);

    // Прямая повторная отправка того же ответа с токеном авторизации возвращает 409 answer_already_submitted
    const duplicateRes = await studentPage.request.post(
      `${API_BASE}/content/attempts/${attemptData.attemptId}/answers`,
      {
        data: submittedBody,
        headers: { Authorization: authHeader },
      }
    );
    expect(duplicateRes.status()).toBe(409);
    const problem = (await duplicateRes.json()) as { code?: string };
    expect(problem.code).toBe('answer_already_submitted');

    // UI при этом не ломается — можно штатно продолжить урок
    await studentPage.getByRole('button', { name: 'Дальше' }).click();
    await expect(studentPage.getByText('Упражнение 2 из 5')).toBeVisible();
  });
});
