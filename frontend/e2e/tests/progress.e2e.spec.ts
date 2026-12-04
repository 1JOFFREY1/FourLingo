import { APIRequestContext, Page } from '@playwright/test';
import { expect, loginWithRequest, test } from '../fixtures/auth';

const API_BASE = process.env.API_BASE_URL || 'http://localhost:5182/api/v1';

interface StreakInfo {
  current: number;
  best: number;
  freezeCount: number;
}

interface DailyGoalInfo {
  targetXp: number;
  todayXp: number;
  goalMet: boolean;
}

interface ProgressCourse {
  courseId: string;
  title: string;
  level: number;
  lessonCount: number;
  completedLessonCount: number;
  progressPercent: number;
}

interface ProgressOverview {
  totalXp: number;
  level: number;
  nextLevelXp: number;
  streak: StreakInfo;
  dailyGoal: DailyGoalInfo;
  courses: ProgressCourse[];
}

interface ProgressSummary {
  totalXp: number;
  level: number;
  nextLevelXp: number;
  levelProgressPercent: number;
  streak: StreakInfo;
  dailyGoal: DailyGoalInfo;
  lessonsCompletedCount: number;
  overallAccuracyPercent: number;
}

interface AchievementItem {
  code: string;
  title: string;
  description: string;
  earned: boolean;
  earnedAt: string | null;
}

interface AchievementCatalog {
  achievements: AchievementItem[];
}

interface TopicAccuracy {
  code: string;
  name: string;
  answeredCount: number;
  correctCount: number;
  accuracyPercent: number;
  weak: boolean;
}

interface TopicsResponse {
  topics: TopicAccuracy[];
}

function authHeaders(accessToken: string): Record<string, string> {
  return { Authorization: `Bearer ${accessToken}` };
}

async function apiGet<T>(
  request: APIRequestContext,
  path: string,
  accessToken: string,
): Promise<T> {
  const res = await request.get(`${API_BASE}${path}`, { headers: authHeaders(accessToken) });
  expect(res.status(), `GET ${path}`).toBe(200);
  return (await res.json()) as T;
}

function russianDays(count: number): string {
  const lastTwo = Math.abs(count) % 100;
  const last = lastTwo % 10;
  if (lastTwo >= 11 && lastTwo <= 14) return `${count} дней`;
  if (last === 1) return `${count} день`;
  if (last >= 2 && last <= 4) return `${count} дня`;
  return `${count} дней`;
}

async function startAttempt(page: Page): Promise<void> {
  const startPromise = page.waitForResponse(
    (res) => res.url().includes('/attempts') && res.request().method() === 'POST',
  );
  await page.getByRole('button', { name: 'Начать урок' }).click();
  const res = await startPromise;
  expect(res.status()).toBe(201);
  await expect(page.getByText('Упражнение 1 из 5')).toBeVisible();
}

async function answerFirstFourExercises(page: Page): Promise<void> {
  // 1. Choice
  await expect(page.getByText('Упражнение 1 из 5')).toBeVisible();
  await page.getByText('Good morning', { exact: true }).click();
  await page.getByRole('button', { name: 'Ответить' }).click();
  await expect(page.getByText('Верно')).toBeVisible();
  await page.getByRole('button', { name: 'Дальше' }).click();

  // 2. Translation
  await expect(page.getByText('Упражнение 2 из 5')).toBeVisible();
  await page.getByLabel(/Ваш перевод/i).fill('hello');
  await page.getByRole('button', { name: 'Ответить' }).click();
  await expect(page.getByText('Верно')).toBeVisible();
  await page.getByRole('button', { name: 'Дальше' }).click();

  // 3. Matching
  await expect(page.getByText('Упражнение 3 из 5')).toBeVisible();
  await page.getByRole('button', { name: 'hello', exact: true }).click();
  await page.getByRole('button', { name: 'привет', exact: true }).click();
  await page.getByRole('button', { name: 'goodbye', exact: true }).click();
  await page.getByRole('button', { name: 'пока', exact: true }).click();
  await page.getByRole('button', { name: 'Ответить' }).click();
  await expect(page.getByText('Верно')).toBeVisible();
  await page.getByRole('button', { name: 'Дальше' }).click();

  // 4. Fill blank
  await expect(page.getByText('Упражнение 4 из 5')).toBeVisible();
  await page.getByLabel(/Пропущенное слово/i).fill('morning');
  await page.getByRole('button', { name: 'Ответить' }).click();
  await expect(page.getByText('Верно')).toBeVisible();
  await page.getByRole('button', { name: 'Дальше' }).click();
}

async function submitLastExerciseAndComplete(page: Page): Promise<void> {
  await expect(page.getByText('Упражнение 5 из 5')).toBeVisible();
  await page.getByLabel(/Что вы услышали\?/i).fill('пока');
  await page.getByRole('button', { name: 'Ответить' }).click();
  await expect(page.getByText('Верно')).toBeVisible();

  const completePromise = page.waitForResponse(
    (res) => res.url().includes('/complete') && res.request().method() === 'POST',
  );
  await page.getByRole('button', { name: 'Показать результат' }).click();
  const res = await completePromise;
  expect(res.status()).toBe(200);

  const result = (await res.json()) as {
    correctCount: number;
    exerciseCount: number;
    score: number;
    passed: boolean;
  };
  expect(result.exerciseCount).toBe(5);
  expect(result.correctCount).toBe(5);
  expect(result.score).toBe(100);
  expect(result.passed).toBe(true);
  await expect(page.getByText('Урок пройден')).toBeVisible();
}

async function openHelloLesson(page: Page): Promise<void> {
  await page.goto('/courses');
  await expect(page.locator('h1')).toContainText('Курсы');
  await page
    .locator('li', { hasText: 'Английский A1' })
    .getByRole('link', { name: 'Открыть курс' })
    .click();
  await expect(page.locator('h1')).toContainText('Английский A1');
  await page.getByRole('link', { name: /1\.\s*Hello!/i }).click();
  await expect(page.locator('h1')).toContainText('Hello!');
}

async function completeHelloLesson(page: Page): Promise<void> {
  await openHelloLesson(page);
  await startAttempt(page);
  await answerFirstFourExercises(page);
  await submitLastExerciseAndComplete(page);
}

async function assertProgressUi(
  page: Page,
  overview: ProgressOverview,
  summary: ProgressSummary,
  achievements: AchievementCatalog,
  topics: TopicsResponse,
): Promise<void> {
  await expect(page.locator('h1')).toContainText('Прогресс');

  // Сводка XP / уровня / стрика / дневной цели.
  await expect(
    page.getByRole('heading', { name: `${overview.totalXp} XP`, exact: true }),
  ).toBeVisible();
  await expect(
    page.getByRole('heading', { name: `Уровень ${overview.level}`, exact: true }),
  ).toBeVisible();
  await expect(
    page.getByRole('heading', { name: russianDays(overview.streak.current), exact: true }),
  ).toBeVisible();
  await expect(
    page.getByText(`лучшая серия: ${overview.streak.best}`, { exact: false }),
  ).toBeVisible();
  await expect(
    page.getByRole('heading', {
      name: `${overview.dailyGoal.todayXp} из ${overview.dailyGoal.targetXp} XP`,
      exact: true,
    }),
  ).toBeVisible();

  // Полоса XP до следующего уровня и текст «N из M XP до уровня L+1».
  await expect(page.getByRole('progressbar', { name: 'Прогресс уровня' })).toHaveAttribute(
    'aria-valuenow',
    String(summary.levelProgressPercent),
  );
  await expect(
    page.getByText(
      `${overview.totalXp} из ${overview.nextLevelXp} XP до уровня ${overview.level + 1}`,
      { exact: true },
    ),
  ).toBeVisible();

  // Статус дневной цели.
  await expect(
    page.getByText(
      overview.dailyGoal.goalMet ? 'Цель дня достигнута' : 'Цель дня не достигнута',
      { exact: true },
    ),
  ).toBeVisible();

  // Прогресс по курсу берётся из GET /progress, а не считается на клиенте.
  for (const course of overview.courses) {
    await expect(
      page.getByRole('progressbar', { name: `Прогресс курса ${course.title}` }),
    ).toHaveAttribute('aria-valuenow', String(course.progressPercent));
  }

  // Слабые темы: у идеального прохождения их нет.
  const weakTopics = topics.topics.filter((topic) => topic.weak);
  if (weakTopics.length === 0) {
    await expect(page.getByText('Слабых тем нет')).toBeVisible();
  } else {
    for (const topic of weakTopics) {
      await expect(page.getByText(topic.name, { exact: true })).toBeVisible();
    }
  }

  // Каталог достижений: 8 записей, флаги совпадают с API.
  await expect(page.locator('.fl-achievement')).toHaveCount(achievements.achievements.length);
  await expect(page.locator('.fl-achievement--earned')).toHaveCount(
    achievements.achievements.filter((item) => item.earned).length,
  );
  await expect(page.locator('.fl-achievement--locked')).toHaveCount(
    achievements.achievements.filter((item) => !item.earned).length,
  );

  // Ни один блок не упал в состояние ошибки.
  await expect(page.getByText('Не удалось загрузить прогресс')).toHaveCount(0);
  await expect(page.getByText('Не удалось загрузить прогресс по курсам')).toHaveCount(0);
  await expect(page.getByText('Не удалось загрузить темы')).toHaveCount(0);
  await expect(page.getByText('Не удалось загрузить достижения')).toHaveCount(0);
}

test.describe('FourLingo — E2E прогресса и геймификации (Задача #133)', () => {
  test('1. Пустое состояние /progress согласовано с API: 0 XP, пустые темы, 8 закрытых достижений', async ({
    studentPage,
    studentUser,
    request,
  }) => {
    const { accessToken } = await loginWithRequest(request, studentUser.email, studentUser.password);

    const overview = await apiGet<ProgressOverview>(request, '/progress', accessToken);
    const summary = await apiGet<ProgressSummary>(request, '/progress/summary', accessToken);
    const achievements = await apiGet<AchievementCatalog>(
      request,
      '/progress/achievements',
      accessToken,
    );
    const topics = await apiGet<TopicsResponse>(request, '/progress/topics', accessToken);

    // Нулевая граница: новый пользователь ещё ничего не завершил.
    expect(overview.totalXp).toBe(0);
    expect(overview.level).toBe(1);
    expect(overview.nextLevelXp).toBe(100); // threshold(2) = 50 * 2 * 1
    expect(overview.streak).toEqual({ current: 0, best: 0, freezeCount: 0 });
    expect(overview.dailyGoal).toEqual({ targetXp: 50, todayXp: 0, goalMet: false });
    expect(overview.courses.length).toBeGreaterThan(0);
    for (const course of overview.courses) {
      expect(course.completedLessonCount).toBe(0);
      expect(course.progressPercent).toBe(0);
    }

    expect(summary.totalXp).toBe(0);
    expect(summary.level).toBe(1);
    expect(summary.nextLevelXp).toBe(100);
    expect(summary.levelProgressPercent).toBe(0);
    expect(summary.lessonsCompletedCount).toBe(0);
    expect(summary.overallAccuracyPercent).toBe(0);
    expect(summary.dailyGoal).toEqual(overview.dailyGoal);
    expect(summary.streak).toEqual(overview.streak);

    expect(topics.topics).toEqual([]);
    expect(achievements.achievements).toHaveLength(8);
    for (const achievement of achievements.achievements) {
      expect(achievement.earned).toBe(false);
      expect(achievement.earnedAt).toBeNull();
    }

    await studentPage.goto('/progress');
    await expect(studentPage.locator('h1')).toContainText('Прогресс');

    // Пустое состояние дашборда и пустое состояние слабых тем.
    await expect(studentPage.getByText('Прогресс пока пуст')).toBeVisible();
    await expect(studentPage.getByRole('link', { name: 'Открыть каталог' })).toBeVisible();
    await expect(studentPage.getByRole('heading', { name: 'Дневная цель', exact: true })).toBeVisible();
    await expect(studentPage.getByText('Слабых тем нет')).toBeVisible();
    await expect(studentPage.getByRole('heading', { name: 'Достижения', exact: true })).toBeVisible();
    await expect(studentPage.locator('.fl-achievement')).toHaveCount(8);
    await expect(studentPage.locator('.fl-achievement--locked')).toHaveCount(8);
    await expect(studentPage.locator('.fl-achievement--earned')).toHaveCount(0);

    for (const achievement of achievements.achievements) {
      await expect(studentPage.getByText(achievement.title, { exact: true })).toBeVisible();
    }

    // Ни один блок не показывает ошибку загрузки.
    await expect(studentPage.getByText('Не удалось загрузить прогресс')).toHaveCount(0);
    await expect(studentPage.getByText('Не удалось загрузить темы')).toHaveCount(0);
    await expect(studentPage.getByText('Не удалось загрузить достижения')).toHaveCount(0);
  });

  test('2. Пройденный урок и повторное прохождение: UI совпадает с API, достижения не дублируются, уровень растёт по порогам', async ({
    studentPage,
    studentUser,
    request,
  }) => {
    const { accessToken } = await loginWithRequest(request, studentUser.email, studentUser.password);

    // --- Первое прохождение: 100%, 5 из 5, +60 XP ---
    await completeHelloLesson(studentPage);

    const overviewAfterFirst = await apiGet<ProgressOverview>(request, '/progress', accessToken);
    const summaryAfterFirst = await apiGet<ProgressSummary>(
      request,
      '/progress/summary',
      accessToken,
    );
    const achievementsAfterFirst = await apiGet<AchievementCatalog>(
      request,
      '/progress/achievements',
      accessToken,
    );
    const topicsAfterFirst = await apiGet<TopicsResponse>(
      request,
      '/progress/topics',
      accessToken,
    );

    expect(overviewAfterFirst.totalXp).toBe(60);
    expect(overviewAfterFirst.level).toBe(1);
    expect(overviewAfterFirst.nextLevelXp).toBe(100);
    expect(overviewAfterFirst.streak.current).toBeGreaterThanOrEqual(1);
    expect(overviewAfterFirst.dailyGoal.todayXp).toBe(60); // 5 * 12 XP за идеальный урок
    expect(overviewAfterFirst.dailyGoal.goalMet).toBe(true);

    expect(summaryAfterFirst.totalXp).toBe(overviewAfterFirst.totalXp);
    expect(summaryAfterFirst.level).toBe(overviewAfterFirst.level);
    expect(summaryAfterFirst.nextLevelXp).toBe(overviewAfterFirst.nextLevelXp);
    expect(summaryAfterFirst.levelProgressPercent).toBe(60);
    expect(summaryAfterFirst.streak).toEqual(overviewAfterFirst.streak);
    expect(summaryAfterFirst.dailyGoal).toEqual(overviewAfterFirst.dailyGoal);
    expect(summaryAfterFirst.lessonsCompletedCount).toBe(1);
    expect(summaryAfterFirst.overallAccuracyPercent).toBe(100);

    const firstLessonAchievement = achievementsAfterFirst.achievements.find(
      (item) => item.code === 'first_lesson',
    );
    const perfectLessonAchievement = achievementsAfterFirst.achievements.find(
      (item) => item.code === 'perfect_lesson',
    );
    expect(firstLessonAchievement?.earned).toBe(true);
    expect(firstLessonAchievement?.earnedAt).not.toBeNull();
    expect(perfectLessonAchievement?.earned).toBe(true);
    expect(achievementsAfterFirst.achievements.filter((item) => item.earned)).toHaveLength(2);

    const greetingsAfterFirst = topicsAfterFirst.topics.find((topic) => topic.code === 'greetings');
    expect(greetingsAfterFirst).toMatchObject({
      answeredCount: 5,
      correctCount: 5,
      accuracyPercent: 100,
      weak: false,
    });

    const courseAfterFirst = overviewAfterFirst.courses.find(
      (course) => course.title === 'Английский A1',
    );
    expect(courseAfterFirst?.completedLessonCount).toBe(1);
    expect(courseAfterFirst?.progressPercent).toBe(100);

    await studentPage.goto('/progress');
    await assertProgressUi(
      studentPage,
      overviewAfterFirst,
      summaryAfterFirst,
      achievementsAfterFirst,
      topicsAfterFirst,
    );

    // --- Второе прохождение (повтор): +30 XP, но достижения не дублируются ---
    await completeHelloLesson(studentPage);

    const overviewAfterRepeat = await apiGet<ProgressOverview>(request, '/progress', accessToken);
    const summaryAfterRepeat = await apiGet<ProgressSummary>(
      request,
      '/progress/summary',
      accessToken,
    );
    const achievementsAfterRepeat = await apiGet<AchievementCatalog>(
      request,
      '/progress/achievements',
      accessToken,
    );
    const topicsAfterRepeat = await apiGet<TopicsResponse>(
      request,
      '/progress/topics',
      accessToken,
    );

    expect(overviewAfterRepeat.totalXp).toBe(90); // 60 + floor(60 * 0.5)
    expect(overviewAfterRepeat.level).toBe(1);
    expect(summaryAfterRepeat.lessonsCompletedCount).toBe(1); // урок тот же
    expect(summaryAfterRepeat.streak.current).toBe(overviewAfterFirst.streak.current);

    expect(achievementsAfterRepeat.achievements).toHaveLength(8);
    expect(achievementsAfterRepeat.achievements.filter((item) => item.earned)).toHaveLength(2);
    expect(
      achievementsAfterRepeat.achievements.find((item) => item.code === 'first_lesson')?.earnedAt,
    ).toBe(firstLessonAchievement?.earnedAt);
    expect(
      achievementsAfterRepeat.achievements.find((item) => item.code === 'perfect_lesson')?.earnedAt,
    ).toBe(perfectLessonAchievement?.earnedAt);

    const greetingsAfterRepeat = topicsAfterRepeat.topics.find(
      (topic) => topic.code === 'greetings',
    );
    expect(greetingsAfterRepeat).toMatchObject({
      answeredCount: 10,
      correctCount: 10,
      accuracyPercent: 100,
      weak: false,
    });

    await studentPage.goto('/progress');
    await assertProgressUi(
      studentPage,
      overviewAfterRepeat,
      summaryAfterRepeat,
      achievementsAfterRepeat,
      topicsAfterRepeat,
    );

    // --- Третье прохождение: 120 XP перешагивает threshold(2) = 100 ---
    await completeHelloLesson(studentPage);

    const overviewAfterThird = await apiGet<ProgressOverview>(request, '/progress', accessToken);
    const summaryAfterThird = await apiGet<ProgressSummary>(
      request,
      '/progress/summary',
      accessToken,
    );
    const achievementsAfterThird = await apiGet<AchievementCatalog>(
      request,
      '/progress/achievements',
      accessToken,
    );
    const topicsAfterThird = await apiGet<TopicsResponse>(
      request,
      '/progress/topics',
      accessToken,
    );

    expect(overviewAfterThird.totalXp).toBe(120);
    expect(overviewAfterThird.level).toBe(2);
    expect(overviewAfterThird.nextLevelXp).toBe(300); // threshold(3) = 50 * 3 * 2
    expect(summaryAfterThird.levelProgressPercent).toBe(10); // (120 - 100) / (300 - 100)
    expect(summaryAfterThird.lessonsCompletedCount).toBe(1);
    expect(achievementsAfterThird.achievements.filter((item) => item.earned)).toHaveLength(2);

    const greetingsAfterThird = topicsAfterThird.topics.find((topic) => topic.code === 'greetings');
    expect(greetingsAfterThird).toMatchObject({
      answeredCount: 15,
      correctCount: 15,
      accuracyPercent: 100,
      weak: false,
    });

    await studentPage.goto('/progress');
    await assertProgressUi(
      studentPage,
      overviewAfterThird,
      summaryAfterThird,
      achievementsAfterThird,
      topicsAfterThird,
    );
  });
});
