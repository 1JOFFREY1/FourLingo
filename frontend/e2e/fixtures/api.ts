import type { APIRequestContext, APIResponse } from '@playwright/test';
import type { UserCredentials } from './auth';

export const API_BASE = process.env.API_BASE_URL || 'http://localhost:5182/api/v1';

export interface DemoLesson {
  courseId: string;
  moduleId: string;
  lessonId: string;
}

export interface ApiExercise {
  id: string;
  type: string;
  options: { id: string; text: string }[];
  pairs: { left: string; right: string }[];
}

export interface ApiLessonDetail {
  id: string;
  courseId: string;
  moduleId: string;
  title: string;
  exercises: ApiExercise[];
}

export interface StartedAttempt {
  attemptId: string;
  lessonId: string;
  exerciseIds: string[];
}

export interface CompletedAttempt {
  attemptId: string;
  correctCount: number;
  exerciseCount: number;
  score: number;
  passed: boolean;
}

function authHeaders(accessToken: string): Record<string, string> {
  return { Authorization: `Bearer ${accessToken}` };
}

async function readJson<T>(response: APIResponse, what: string): Promise<T> {
  if (!response.ok()) {
    throw new Error(`${what}: ${response.status()} ${await response.text()}`);
  }
  return (await response.json()) as T;
}

/** Logs the user in through the API and returns a bearer token. */
export async function getAccessToken(
  request: APIRequestContext,
  user: UserCredentials,
): Promise<string> {
  const response = await request.post(`${API_BASE}/auth/login`, {
    data: { email: user.email, password: user.password },
  });
  const payload = await readJson<{ accessToken: string }>(response, `Вход через API для ${user.email}`);
  return payload.accessToken;
}

/** Resolves the seeded A1 course/module/lesson through the real catalog API. */
export async function findDemoLesson(
  request: APIRequestContext,
  accessToken: string,
): Promise<DemoLesson> {
  const courses = await readJson<{ id: string; level: number; moduleCount: number }[]>(
    await request.get(`${API_BASE}/content/courses`, { headers: authHeaders(accessToken) }),
    'Список курсов',
  );

  for (const course of courses.filter((item) => item.moduleCount > 0)) {
    const detail = await readJson<{
      id: string;
      modules: { id: string; lessons: { id: string }[] }[];
    }>(
      await request.get(`${API_BASE}/content/courses/${course.id}`, {
        headers: authHeaders(accessToken),
      }),
      'Карточка курса',
    );

    const module = detail.modules.find((item) => item.lessons.length > 0);
    if (module) {
      return {
        courseId: detail.id,
        moduleId: module.id,
        lessonId: module.lessons[0].id,
      };
    }
  }

  throw new Error('В каталоге нет опубликованного курса с уроками');
}

export async function getLessonDetail(
  request: APIRequestContext,
  accessToken: string,
  lessonId: string,
): Promise<ApiLessonDetail> {
  return readJson<ApiLessonDetail>(
    await request.get(`${API_BASE}/content/lessons/${lessonId}`, {
      headers: authHeaders(accessToken),
    }),
    'Карточка урока',
  );
}

export async function startAttempt(
  request: APIRequestContext,
  accessToken: string,
  lessonId: string,
): Promise<StartedAttempt> {
  const response = await request.post(`${API_BASE}/content/lessons/${lessonId}/attempts`, {
    headers: authHeaders(accessToken),
  });
  return readJson<StartedAttempt>(response, 'Старт попытки');
}

/**
 * Builds a structurally valid but deliberately wrong answer. The placement
 * bank and lesson answer keys stay server-side: the test never reads or
 * hardcodes correct options.
 */
function wrongAnswer(exercise: ApiExercise): Record<string, unknown> {
  switch (exercise.type) {
    case 'choice':
      return { optionId: exercise.options[0].id };

    case 'matching': {
      const rights = exercise.pairs.map((pair) => pair.right);
      return {
        pairs: exercise.pairs.map((pair, index) => ({
          left: pair.left,
          right: rights[(index + 1) % rights.length],
        })),
      };
    }

    default:
      return { text: 'definitely-wrong-answer' };
  }
}

/** Answers every exercise of an attempt with a wrong payload. */
export async function answerAllWrong(
  request: APIRequestContext,
  accessToken: string,
  attempt: StartedAttempt,
  lesson: ApiLessonDetail,
): Promise<void> {
  const exercises = new Map(lesson.exercises.map((exercise) => [exercise.id, exercise]));

  for (const exerciseId of attempt.exerciseIds) {
    const exercise = exercises.get(exerciseId);
    if (!exercise) {
      throw new Error(`Упражнение ${exerciseId} отсутствует в карточке урока`);
    }

    const response = await request.post(
      `${API_BASE}/content/attempts/${attempt.attemptId}/answers`,
      {
        headers: authHeaders(accessToken),
        data: { exerciseId, answer: wrongAnswer(exercise) },
      },
    );

    if (!response.ok()) {
      throw new Error(
        `Ответ на упражнение ${exerciseId}: ${response.status()} ${await response.text()}`,
      );
    }
  }
}

export async function completeAttempt(
  request: APIRequestContext,
  accessToken: string,
  attemptId: string,
): Promise<CompletedAttempt> {
  return readJson<CompletedAttempt>(
    await request.post(`${API_BASE}/content/attempts/${attemptId}/complete`, {
      headers: authHeaders(accessToken),
    }),
    'Завершение попытки',
  );
}

export async function createConversation(
  request: APIRequestContext,
  accessToken: string,
  scenario: string,
): Promise<{ id: string; title: string }> {
  return readJson<{ id: string; title: string }>(
    await request.post(`${API_BASE}/conversations`, {
      headers: authHeaders(accessToken),
      data: { scenario },
    }),
    'Создание диалога',
  );
}

export async function sendConversationMessage(
  request: APIRequestContext,
  accessToken: string,
  conversationId: string,
  text: string,
): Promise<{
  userMessage: { sequence: number; text: string };
  assistantMessage: { sequence: number; text: string };
  messagesRemainingToday: number;
  limitReached: boolean;
}> {
  return readJson(
    await request.post(`${API_BASE}/conversations/${conversationId}/messages`, {
      headers: authHeaders(accessToken),
      data: { text },
    }),
    'Отправка сообщения',
  );
}
