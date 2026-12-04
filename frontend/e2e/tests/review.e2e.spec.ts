import { test, expect } from '../fixtures/auth';
import {
  API_BASE,
  answerAllWrong,
  completeAttempt,
  findDemoLesson,
  getAccessToken,
  getLessonDetail,
  startAttempt,
} from '../fixtures/api';

interface SrsDue {
  dueCount: number;
  items: { id: string; prompt: string; answer: string }[];
}

interface RecommendationItem {
  tagCode: string;
  tagName: string;
  accuracyPercent: number;
  answeredCount: number;
  suggestedLessonId: string | null;
}

interface RecommendationsResponse {
  items: RecommendationItem[];
  message: string | null;
}

const ratings = [
  { grade: 'again', label: 'Забыл' },
  { grade: 'hard', label: 'Трудно' },
  { grade: 'good', label: 'Хорошо' },
  { grade: 'easy', label: 'Легко' },
] as const;

test.describe('FourLingo — E2E SRS и рекомендаций (#131)', () => {
  test.describe.configure({ timeout: 90_000 });

  test('1. Готовая SRS-очередь: оценки again/hard/good/easy и завершение сессии', async ({ studentPage, studentUser, request }) => {
    const token = await getAccessToken(request, studentUser);
    const demo = await findDemoLesson(request, token);
    const lesson = await getLessonDetail(request, token, demo.lessonId);

    const attempt = await startAttempt(request, token, demo.lessonId);
    await answerAllWrong(request, token, attempt, lesson);
    const completed = await completeAttempt(request, token, attempt.attemptId);
    expect(completed.passed).toBe(false);

    const dueResponse = await request.get(`${API_BASE}/srs/due?limit=50`, {
      headers: { Authorization: `Bearer ${token}` },
    });
    expect(dueResponse.ok()).toBeTruthy();
    const due = (await dueResponse.json()) as SrsDue;
    expect(due.dueCount).toBeGreaterThanOrEqual(ratings.length);
    expect(due.items.length).toBe(due.dueCount);

    const submittedGrades: string[] = [];
    studentPage.on('request', (request) => {
      if (request.method() === 'POST' && request.url().includes('/api/v1/srs/') && request.url().endsWith('/review')) {
        const body = request.postDataJSON() as { grade: string } | null;
        if (body?.grade) {
          submittedGrades.push(body.grade);
        }
      }
    });

    await studentPage.goto('/review');
    await expect(studentPage.getByRole('heading', { name: 'Повторение' })).toBeVisible();
    await expect(studentPage.getByRole('button', { name: 'Начать повторение' })).toBeVisible();

    await studentPage.getByRole('button', { name: 'Начать повторение' }).click();

    for (let index = 0; index < due.dueCount; index++) {
      await expect(studentPage.getByText(`Карточка ${index + 1} из ${due.dueCount}`)).toBeVisible();
      await studentPage.getByRole('button', { name: 'Показать ответ' }).click();

      const rating = ratings[index % ratings.length];
      await studentPage.getByRole('button', { name: rating.label, exact: true }).click();
    }

    await expect(studentPage.getByRole('heading', { name: 'Карточки на сегодня повторены' })).toBeVisible();
    expect(submittedGrades.slice(0, ratings.length)).toEqual(ratings.map((rating) => rating.grade));
  });

  test('2. Слабая тема в рекомендациях ведёт по ссылке в урок', async ({ studentPage, studentUser, request }) => {
    const token = await getAccessToken(request, studentUser);
    const demo = await findDemoLesson(request, token);
    const lesson = await getLessonDetail(request, token, demo.lessonId);

    const attempt = await startAttempt(request, token, demo.lessonId);
    await answerAllWrong(request, token, attempt, lesson);
    // Попытка намеренно не завершается: урок остаётся непройденным,
    // чтобы рекомендация могла сослаться именно на него.

    const recommendationsResponse = await request.get(`${API_BASE}/recommendations`, {
      headers: { Authorization: `Bearer ${token}` },
    });
    expect(recommendationsResponse.ok()).toBeTruthy();
    const recommendations = (await recommendationsResponse.json()) as RecommendationsResponse;

    const item = recommendations.items.find((candidate) => candidate.tagCode === 'greetings');
    expect(item).toBeTruthy();
    expect(item!.answeredCount).toBeGreaterThanOrEqual(5);
    expect(item!.accuracyPercent).toBeLessThan(60);
    expect(item!.suggestedLessonId).toBe(demo.lessonId);

    await studentPage.goto('/review');
    await expect(studentPage.getByText(item!.tagName, { exact: true })).toBeVisible();
    await expect(studentPage.getByText(`Точность ${item!.accuracyPercent}%`, { exact: true })).toBeVisible();

    const lessonLink = studentPage.getByRole('link', { name: 'Повторить тему' });
    await expect(lessonLink).toBeVisible();
    await expect(lessonLink).toHaveAttribute('href', `/lessons/${demo.lessonId}`);

    await lessonLink.click();
    await expect(studentPage).toHaveURL(new RegExp(`/lessons/${demo.lessonId}$`));
    await expect(studentPage.getByRole('heading', { name: lesson.title })).toBeVisible();
  });
});
