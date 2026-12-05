import { test, expect, createConfirmedStudent } from '../fixtures/auth';
import {
  API_BASE,
  createConversation,
  getAccessToken,
  sendConversationMessage,
} from '../fixtures/api';

const CHAT_STORAGE_KEY = 'fourlingo.chat.conversationId';
const MESSAGES_PATH = '/api/v1/conversations';

const scenarios = [
  { code: 'intro', title: 'Знакомство' },
  { code: 'cafe', title: 'В кафе' },
  { code: 'airport', title: 'В аэропорту' },
  { code: 'interview', title: 'Собеседование' },
] as const;

function isMessageRequest(response: { url(): string; request(): { method(): string } }): boolean {
  return response.url().includes(`${MESSAGES_PATH}/`) &&
    response.url().endsWith('/messages') &&
    response.request().method() === 'POST';
}

async function openScenario(page: import('@playwright/test').Page, title: string): Promise<void> {
  await expect(page.getByRole('heading', { name: 'Выберите сценарий диалога' })).toBeVisible();
  await page.getByRole('button', { name: `Начать: ${title}` }).click();
  await expect(page).toHaveURL(/\/chat\/[0-9a-f-]{36}$/);
  await expect(page.getByRole('heading', { name: title })).toBeVisible();
}

async function sendFromUi(page: import('@playwright/test').Page, text: string) {
  await page.locator('#chat-message-input').fill(text);
  const responsePromise = page.waitForResponse(isMessageRequest);
  await page.getByRole('button', { name: 'Отправить' }).click();
  return responsePromise;
}

test.describe('FourLingo — E2E ИИ-собеседника (#131)', () => {
  test.describe.configure({ timeout: 120_000 });

  test('1. Все 4 сценария создают сессию с приветствием и полной квотой', async ({ studentPage }) => {
    await studentPage.goto('/chat');

    for (const [index, scenario] of scenarios.entries()) {
      if (index > 0) {
        await studentPage.getByRole('button', { name: 'Сменить сценарий' }).click();
        await expect(studentPage.getByRole('heading', { name: 'Выберите сценарий диалога' })).toBeVisible();
      }

      await openScenario(studentPage, scenario.title);

      await expect(studentPage.locator('#chat-message-input')).toBeVisible();
      await expect(studentPage.getByTestId('quota-counter')).toContainText('Осталось 50 из 50');

      const messages = studentPage.locator('[role="log"] [data-sequence]');
      await expect(messages).toHaveCount(1);
      await expect(messages.first()).toContainText('ИИ-собеседник');
      await expect(messages.first()).toHaveAttribute('data-sequence', '1');
    }
  });

  test('2. Сообщение и ответ ИИ идут по порядку sequence и восстанавливаются после F5', async ({ studentPage }) => {
    await studentPage.goto('/chat');
    await openScenario(studentPage, 'В кафе');

    const text = 'Hello! I would like a coffee, please.';
    const response = await sendFromUi(studentPage, text);
    expect(response.status()).toBe(200);

    const exchange = (await response.json()) as {
      userMessage: { sequence: number; text: string };
      assistantMessage: { sequence: number; text: string };
      messagesRemainingToday: number;
      limitReached: boolean;
    };

    expect(exchange.userMessage.sequence).toBe(2);
    expect(exchange.assistantMessage.sequence).toBe(3);
    expect(exchange.messagesRemainingToday).toBe(49);
    expect(exchange.limitReached).toBe(false);

    const conversationId = new URL(studentPage.url()).pathname.split('/').pop();
    expect(conversationId).toBeTruthy();

    const messages = studentPage.locator('[role="log"] [data-sequence]');
    await expect(messages).toHaveCount(3);
    await expect(studentPage.getByText(exchange.userMessage.text, { exact: true })).toBeVisible();
    await expect(studentPage.getByText(exchange.assistantMessage.text, { exact: true })).toBeVisible();
    await expect(studentPage.getByTestId('quota-counter')).toContainText('Осталось 49 из 50');

    const sequences = await messages.evaluateAll((nodes) =>
      nodes.map((node) => Number(node.getAttribute('data-sequence'))),
    );
    expect(sequences).toEqual([1, 2, 3]);

    const storedId = await studentPage.evaluate((key) => localStorage.getItem(key), CHAT_STORAGE_KEY);
    expect(storedId).toBe(conversationId);

    await studentPage.reload();
    await expect(studentPage.getByRole('heading', { name: 'В кафе' })).toBeVisible();
    await expect(studentPage.locator('[role="log"] [data-sequence]')).toHaveCount(3);
    await expect(studentPage.getByText(text, { exact: true })).toBeVisible();
    await expect(studentPage.getByText(exchange.assistantMessage.text, { exact: true })).toBeVisible();
    await expect(studentPage).toHaveURL(new RegExp(`/chat/${conversationId}$`));
  });

  test('3. Чужая/недоступная сессия показывает 404 и очищает сохранённый id', async ({ studentPage, request }) => {
    const otherUser = await createConfirmedStudent(request);
    const otherToken = await getAccessToken(request, otherUser);
    const foreign = await createConversation(request, otherToken, 'cafe');

    await studentPage.goto(`/chat/${foreign.id}`);

    await expect(studentPage.getByText('Предыдущая сессия не найдена или больше недоступна. Начните новый диалог.')).toBeVisible();
    await expect(studentPage.getByText('Не удалось загрузить сессию')).toBeVisible();

    const storedId = await studentPage.evaluate((key) => localStorage.getItem(key), CHAT_STORAGE_KEY);
    expect(storedId).toBeNull();

    await studentPage.getByRole('button', { name: 'Начать новый диалог' }).click();
    await expect(studentPage.getByRole('heading', { name: 'Выберите сценарий диалога' })).toBeVisible();
    await expect(studentPage).toHaveURL(/\/chat$/);
    expect(await studentPage.evaluate((key) => localStorage.getItem(key), CHAT_STORAGE_KEY)).toBeNull();
  });

  test('4. 50 сообщений в сутки: баннер, блокировка ввода, 429 и Retry-After на 51-м', async ({ studentPage, studentUser, request }) => {
    await studentPage.goto('/chat');
    await openScenario(studentPage, 'В кафе');

    const conversationId = new URL(studentPage.url()).pathname.split('/').pop()!;
    const token = await getAccessToken(request, studentUser);

    let lastExchange: Awaited<ReturnType<typeof sendConversationMessage>> | null = null;
    for (let index = 1; index <= 49; index++) {
      lastExchange = await sendConversationMessage(
        request,
        token,
        conversationId,
        `Daily quota message ${index}`,
      );
    }

    expect(lastExchange?.messagesRemainingToday).toBe(1);
    expect(lastExchange?.limitReached).toBe(false);

    const response = await sendFromUi(studentPage, 'Fiftieth message');
    expect(response.status()).toBe(200);
    const exchange = (await response.json()) as {
      messagesRemainingToday: number;
      limitReached: boolean;
    };
    expect(exchange.messagesRemainingToday).toBe(0);
    expect(exchange.limitReached).toBe(true);

    await expect(studentPage.getByText('Дневной лимит сообщений исчерпан').first()).toBeVisible();
    await expect(studentPage.getByTestId('quota-counter')).toContainText('Осталось 0 из 50');
    await expect(studentPage.locator('#chat-message-input')).toBeDisabled();
    await expect(studentPage.getByRole('button', { name: 'Отправить' })).toBeDisabled();

    const overflow = await request.post(`${API_BASE}/conversations/${conversationId}/messages`, {
      headers: { Authorization: `Bearer ${token}` },
      data: { text: 'Fifty-first message' },
    });
    expect(overflow.status()).toBe(429);
    expect(overflow.headers()['retry-after']).toBeTruthy();
    const problem = (await overflow.json()) as { code?: string };
    expect(problem.code).toBe('conversation_limit_reached');
  });

  test('5. 503 ai_unavailable показывает понятный текст и повтор проходит', async ({ studentPage }) => {
    await studentPage.goto('/chat');
    await openScenario(studentPage, 'В кафе');

    const text = 'Could I get a glass of water?';
    const routePattern = '**/api/v1/conversations/*/messages';
    const unavailableHandler = async (route: import('@playwright/test').Route) => {
      if (route.request().method() !== 'POST') {
        await route.continue();
        return;
      }

      await route.fulfill({
        status: 503,
        contentType: 'application/problem+json',
        body: JSON.stringify({
          type: 'https://tools.ietf.org/html/rfc9110#section-15.6.4',
          title: 'Service Unavailable',
          status: 503,
          detail: 'ИИ-провайдер временно недоступен.',
          code: 'ai_unavailable',
        }),
      });
    };

    await studentPage.route(routePattern, unavailableHandler);

    const failedResponse = await sendFromUi(studentPage, text);
    expect(failedResponse.status()).toBe(503);
    await expect(
      studentPage.getByText('ИИ-собеседник временно недоступен. Попробуйте отправить сообщение ещё раз.'),
    ).toBeVisible();
    await expect(studentPage.locator('#chat-message-input')).toHaveValue(text);

    await studentPage.unroute(routePattern, unavailableHandler);

    await studentPage.getByRole('button', { name: 'Отправить' }).click();
    await expect(studentPage.locator('[role="log"] [data-sequence]')).toHaveCount(3, { timeout: 15_000 });
    await expect(studentPage.getByText(text, { exact: true })).toBeVisible();
    await expect(
      studentPage.getByText('ИИ-собеседник временно недоступен. Попробуйте отправить сообщение ещё раз.'),
    ).toHaveCount(0);
    await expect(studentPage.getByTestId('quota-counter')).toContainText('Осталось 49 из 50');
  });
});
