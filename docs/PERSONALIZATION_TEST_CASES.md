# FourLingo — Тест-кейсы персонализации, SRS, рекомендаций и ИИ-чата (Этап 5)

Спецификация функционального и интеграционного тестирования модуля персонализации и ИИ-собеседника по контракту `docs/API_PERSONALIZATION.md`.

**Связанные документы:** `docs/API_PERSONALIZATION.md`, `docs/PROGRESS_TEST_CASES.md`, `docs/CONTENT_TEST_CASES.md`, `docs/AUTH_TEST_CASES.md`, `docs/TEAM_PLAN.md`.

**Обозначения:**
- `[API-AUTO]` — сценарий покрыт автоматическими интеграционными/unit-тестами бэкенда (`PlacementEndpointsTests`, `SrsEndpointsTests`, `RecommendationsEndpointsTests`, `ConversationsEndpointsTests`, `ConversationSessionServiceTests`, `ConversationQuotaTests`, `PlacementCalculatorTests`, `SrsCalculatorTests`, `SrsCardFactoryTests`, `ConversationScenariosTests`).
- Статусы проставлены по факту проверки API по контракту; UI-проверки экранов без готового интерфейса помечены `Заблокирован` с указанием состояния из `docs/TEAM_PLAN.md`.

---

## 1. Матрица прав доступа (RBAC)

| Эндпоинт | Гость (без токена) | Student | Admin | Чужой ресурс (`Student B`) |
| --- | --- | --- | --- | --- |
| `POST /api/v1/placement-test` | `401 Unauthorized` | `200 OK` | `200 OK` | Не применимо (привязка к `sub`) |
| `GET /api/v1/srs/due` | `401 Unauthorized` | `200 OK` | `200 OK` | Не применимо (выборка по `sub`) |
| `POST /api/v1/srs/{cardId}/review` | `401 Unauthorized` | `200 OK` | `200 OK` | `404 srs_card_not_found` |
| `GET /api/v1/recommendations` | `401 Unauthorized` | `200 OK` | `200 OK` | Не применимо (выборка по `sub`) |
| `POST /api/v1/conversations` | `401 Unauthorized` | `201 Created` | `201 Created` | Не применимо |
| `POST /api/v1/conversations/{id}/messages` | `401 Unauthorized` | `200 OK` | `200 OK` | `404 conversation_not_found` |
| `GET /api/v1/conversations/{id}` | `401 Unauthorized` | `200 OK` | `200 OK` | `404 conversation_not_found` |

| ID | Сценарий | Шаги и тестовые данные | Ожидаемый результат | Статус |
| --- | --- | --- | --- | --- |
| `TC-PERS-RBAC-01` | Запрет доступа для гостя ко всем эндпоинтам этапа 5 `[API-AUTO]` | 1. Выполнить запросы без заголовка `Authorization` ко всем 7 эндпоинтам (`POST /placement-test`, `GET /srs/due`, `POST /srs/{id}/review`, `GET /recommendations`, `POST /conversations`, `POST /conversations/{id}/messages`, `GET /conversations/{id}`). | Все 7 запросов возвращают `401 Unauthorized`. | Проходит |
| `TC-PERS-RBAC-02` | Доступ для ролей `Student` и `Admin` `[API-AUTO]` | 1. Авторизоваться под `Student` и выполнить запросы к своим ресурсам.<br>2. Авторизоваться под `Admin` и выполнить запросы к своим ресурсам. | Обе роли получают `200 OK` (`201 Created` при создании сессии). | Проходит |
| `TC-PERS-RBAC-03` | Изоляция чужих карточек SRS и диалогов (`404`, не `403`) `[API-AUTO]` | 1. Под `Student A` создать SRS-карточку `cardA` (завершив урок) и сессию диалога `convA`.<br>2. Под `Student B` отправить `POST /api/v1/srs/{cardA}/review` `{ "grade": "good" }`.<br>3. Под `Student B` отправить `GET /api/v1/conversations/{convA}` и `POST /api/v1/conversations/{convA}/messages` `{ "text": "Hi" }`. | Все три запроса возвращают `404 Not Found` (`srs_card_not_found` / `conversation_not_found`), а не `403 Forbidden`, чтобы клиент не узнавал о существовании чужих объектов. | Проходит |

---

## 2. Входной тест (`POST /api/v1/placement-test`)

| ID | Сценарий | Шаги и тестовые данные | Ожидаемый результат | Статус |
| --- | --- | --- | --- | --- |
| `TC-PLC-01` | Старт входного теста без тела или с `{}` `[API-AUTO]` | 1. Отправить `POST /api/v1/placement-test` без тела (и повторно с телом `{}`). | Статус `200 OK`. Возвращаются `questionCount = 15`, `estimatedMinutes = 7`, массив `questions` из 15 элементов (`pt-a1-1` … `pt-c1-3`, по 4 варианта ответа). Поля правильного ответа в DTO отсутствуют. Побочных эффектов в БД нет. | Проходит |
| `TC-PLC-02` | Частичные ответы на тест `[API-AUTO]` | 1. Отправить `POST /api/v1/placement-test` только с 5 ответами на вопросы A1 и A2 (остальные 10 вопросов пропущены). | Статус `200 OK`. Пропущенные 10 вопросов засчитаны как неверные, `questionCount = 15`, уровень корректно вычислен по отвеченным вопросам. | Проходит |
| `TC-PLC-03` | Валидация некорректного массива ответов `[API-AUTO]` | 1. Отправить `{ "answers": [] }`.<br>2. Отправить `{ "answers": [{ "questionId": "unknown-id", "optionId": "a" }] }`.<br>3. Отправить дубликат `questionId` (`pt-a1-1` дважды).<br>4. Отправить несуществующий `optionId` (`"z"`). | Все 4 запроса возвращают `400 Bad Request` (`application/problem+json`, `code: "placement_answers_invalid"`). | Проходит |
| `TC-PLC-04` | Расчёт уровня по правилу «2 из 3» с остановкой на первом непройденном `[API-AUTO]` | 1. Отправить ответы: A1 — `3/3` верно, A2 — `2/3` верно, B1 — `1/3` верно, B2 — `3/3` верно, C1 — `3/3` верно.<br>2. Отправить полностью неверные ответы (`0/15`). | 1. Цепочка прерывается на непройденном B1 (`1/3 < 2`): `level = 2`, `levelCode = "A2"`, `perLevel` отражает баллы по каждому уровню.<br>2. При `0/15` возвращается минимальный уровень `level = 1` (`levelCode = "A1"`). | Проходит |
| `TC-PLC-05` | Идемпотентность повышения уровня (повторный проход с худшим результатом) `[API-AUTO]` | 1. Пройти тест на уровень `3` (`B1`) -> `level = 3`, `previousLevel = 1`, `levelRaised = true`.<br>2. Повторно пройти тест на уровень `1` (`A1`).<br>3. Повторно отправить те же ответы на уровень `3`. | 2. Уровень пользователя **не понижается**: `level = 3`, `previousLevel = 3`, `levelRaised = false`.<br>3. При тех же ответах возвращается `level = 3`, `previousLevel = 3`, `levelRaised = false`. В историю `PlacementTestResult` записывается каждый проход. | Проходит |

---

## 3. Интервальные повторения — SRS (`GET /srs/due`, `POST /srs/{cardId}/review`)

| ID | Сценарий | Шаги и тестовые данные | Ожидаемый результат | Статус |
| --- | --- | --- | --- | --- |
| `TC-SRS-01` | Автосоздание карточек при завершении урока и дедупликация `[API-AUTO]` | 1. Завершить урок с 1 верным ответом (тег `greetings`) и 1 неверным (тег `travel`).<br>2. Повторно пройти этот же урок. | Создаются 2 карточки (`intervalDays = 1`, `repetitions = 0`, `ease = 2.5`): для неверного ответа `nextReviewAtUtc <= now` (сразу в очереди), для верного `nextReviewAtUtc = now + 1 день`. Повторный проход дублей не создаёт и расписание не сбрасывает. | Проходит |
| `TC-SRS-02` | Выборка очереди `GET /api/v1/srs/due` и сортировка `[API-AUTO]` | 1. Иметь 3 карточки: `C1` (`nextReviewAtUtc = T - 10m`), `C2` (`nextReviewAtUtc = T - 10m`, `Id > C1.Id`), `C3` (`nextReviewAtUtc = T + 1d`).<br>2. Вызвать `GET /api/v1/srs/due?limit=1`.<br>3. Вызвать с `limit=0` и `limit=51`. | 2. `dueCount = 2` (общее число готовых без учёта `limit`), в `items` возвращается 1 карточка — `C1` (сортировка по `nextReviewAtUtc` возрастанию, tie-breaker `Id` возрастанию). `C3` не попадает.<br>3. Для `limit=0` и `51` — `400 validation_error`. | Проходит |
| `TC-SRS-03` | Пересчёт SM-2 для всех 4 оценок (`again`, `hard`, `good`, `easy`) `[API-AUTO]` | 1. Для новой карточки (`ease = 2.5`, `intervalDays = 1`, `repetitions = 0`) выполнить `POST /api/v1/srs/{cardId}/review` с каждой оценкой:<br>- `again` (`quality = 0`)<br>- `hard` (`quality = 3`)<br>- `good` (`quality = 4`)<br>- `easy` (`quality = 5`)<br>2. Проверить повторные `good` и `easy` при `repetitions >= 2`. | 1. `again`: `repetitions = 0`, `intervalDays = 1`, `ease = 2.30`.<br>2. `hard`: `repetitions = 1`, `intervalDays = 1`, `ease = 2.35`.<br>3. `good` (1-й раз): `repetitions = 1`, `intervalDays = 1`, `ease = 2.50`; (2-й раз): `repetitions = 2`, `intervalDays = 6`; (3-й раз): `intervalDays = round(6 * 2.5) = 15`.<br>4. `easy` (1-й раз): `repetitions = 1`, `intervalDays = 1`, `ease = 2.65`; (3-й раз, после `interval = 6, ease = 2.8`): `intervalDays = round(6 * 2.8 * 1.3) = 22`, `ease <= 2.8`.<br>Во всех случаях `nextReviewAtUtc = now + intervalDays`. | Проходит |
| `TC-SRS-04` | Сброс повторений на `again` и максимальный интервал на `easy` `[API-AUTO]` | 1. Взять карточку с `repetitions = 3`, `intervalDays = 15`, `ease = 2.5`.<br>2. Оценить `again`, затем в другой карточке с теми же параметрами оценить `easy`. | При `again`: `repetitions` сбрасывается в `0`, `intervalDays` сбрасывается в `1`, `ease = 2.30`.<br>При `easy`: `repetitions = 4`, `ease = 2.65`, `intervalDays = round(15 * 2.5 * 1.3) = 49` (максимальный рост среди всех оценок). | Проходит |
| `TC-SRS-05` | Валидация некорректной оценки и несуществующей карточки `[API-AUTO]` | 1. Отправить `POST /api/v1/srs/{cardId}/review` с `{ "grade": "perfect" }` (и `{ "grade": "" }`).<br>2. Отправить валидный `{ "grade": "good" }` на случайный `Guid.NewGuid()`. | 1. `400 Bad Request`, `code: "srs_grade_invalid"`.<br>2. `404 Not Found`, `code: "srs_card_not_found"`. | Проходит |

---

## 4. Рекомендации (`GET /api/v1/recommendations`)

| ID | Сценарий | Шаги и тестовые данные | Ожидаемый результат | Статус |
| --- | --- | --- | --- | --- |
| `TC-REC-01` | Выдача слабых тем со ссылками на существующий контент `[API-AUTO]` | 1. Набрать по теме `greetings` 5 ответов с 2 верными (`accuracyPercent = 40 < 60`, `answeredCount = 5`).<br>2. Вызвать `GET /api/v1/recommendations`.<br>3. Проверить возвращённые `suggestedLessonId` и `suggestedExerciseId` через `GET /api/v1/content/lessons/{suggestedLessonId}`. | Статус `200 OK`. В `items` присутствует тема `greetings` с готовой строкой `reason`, а `suggestedLessonId` и `suggestedExerciseId` ведут на реально существующий опубликованный урок и упражнение с этим тегом. | Проходит |
| `TC-REC-02` | Пустое состояние для нового пользователя или без слабых тем `[API-AUTO]` | 1. Зарегистрировать нового студента без ответов (или с точностью `>= 60%` по всем темам).<br>2. Вызвать `GET /api/v1/recommendations`. | Статус `200 OK` (без `500`). В ответе `items: []` и поле `message: "Пройдите уроки — здесь появятся рекомендации"`. | Проходит |
| `TC-REC-03` | Непройденные уроки vs отсутствие доступного нового контента `[API-AUTO]` | 1. Иметь слабую тему (`accuracyPercent < 60`, `answeredCount >= 5`), по которой все опубликованные уроки уже пройдены (или уроков с этим тегом больше нет).<br>2. Вызвать `GET /api/v1/recommendations`. | Слабая тема остаётся в `items`, а поля `suggestedLessonId` и `suggestedExerciseId` равны `null`. | Проходит |

---

## 5. ИИ-собеседник и лимиты сообщений (`/api/v1/conversations`)

| ID | Сценарий | Шаги и тестовые данные | Ожидаемый результат | Статус |
| --- | --- | --- | --- | --- |
| `TC-CHAT-01` | Создание сессии по каждому из 4 сценариев и валидация неизвестного `[API-AUTO]` | 1. Поочерёдно отправить `POST /api/v1/conversations` для `intro`, `cafe`, `airport`, `interview`.<br>2. Отправить `POST /api/v1/conversations` с `{ "scenario": "space_station" }`. | 1. Каждый запрос возвращает `201 Created`, `messageLimitPerDay = 50`, `messagesRemainingToday = 50` и 1 начальную реплику ассистента (`sequence = 1`, `role = "assistant"`).<br>2. Неизвестный сценарий возвращает `400 Bad Request`, `code: "conversation_scenario_invalid"`. | Проходит |
| `TC-CHAT-02` | Обмен сообщениями, рост `sequence` и детерминированность mock-провайдера `[API-AUTO]` | 1. Создать сессию `cafe` (`sequence = 1`).<br>2. Отправить `POST /api/v1/conversations/{id}/messages` с `{ "text": "A coffee, please." }`.<br>3. Повторить тот же запрос в новой сессии `cafe`.<br>4. Отправить пустую строку `{ "text": "   " }`. | 2. Статус `200 OK`: возвращены `userMessage` (`sequence = 2`, `role = "user"`) и `assistantMessage` (`sequence = 3`, `role = "assistant"`), `messagesRemainingToday = 49`, `limitReached = false`.<br>3. Mock-провайдер возвращает детерминированный ответ без сетевых вызовов OpenAI.<br>4. Пустой текст возвращает `400 validation_error`. | Проходит |
| `TC-CHAT-03` | Дневной лимит 50 сообщений, `429` на 51-м и восстановление на следующий день `[API-AUTO]` | 1. Отправить 50 валидных сообщений пользователя в течение одних локальных суток (в одной или нескольких сессиях).<br>2. Отправить 51-е сообщение.<br>3. Перевести локальные сутки пользователя (`UserDayClock` / `TimeZoneId`) через полночь и отправить 52-е сообщение. | 1. После 50-го сообщения `messagesRemainingToday = 0`, `limitReached = true`.<br>2. 51-е сообщение возвращает `429 Too Many Requests`, `code: "conversation_limit_reached"`, заголовок `Retry-After > 0` и `detail: "Дневной лимит сообщений исчерпан: 50 из 50"`.<br>3. После локальной полуночи квота сбрасывается (`messagesRemainingToday = 49`), сообщение проходит с `200 OK`. | Проходит |
| `TC-CHAT-04` | Получение истории сессии `GET /api/v1/conversations/{id}` `[API-AUTO]` | 1. Вызвать `GET /api/v1/conversations/{id}` сразу после создания сессии (до отправки сообщений пользователя).<br>2. Вызвать после отправки 2 сообщений пользователя. | 1. Валидный ответ `200 OK` с 1 приветственной репликой (`sequence = 1`).<br>2. Все 5 сообщений возвращаются строго в порядке возрастания `sequence` (1, 2, 3, 4, 5). | Проходит |

---

## 6. UI-проверки (Этап 5)

| ID | Сценарий | Шаги и ожидаемый результат | Статус |
| --- | --- | --- | --- |
| `TC-PERS-UI-01` | Прохождение входного теста в UI и отображение стартового уровня | Открыть экран входного теста, ответить на 15 вопросов, убедиться, что отображается вычисленный CEFR-уровень и ссылка на стартовый модуль. | Заблокирован (UI-экран входного теста ещё не заведён в issue, см. `docs/TEAM_PLAN.md` §4) |
| `TC-PERS-UI-02` | Карточки SRS и блок рекомендаций на странице `/review` | Открыть `/review` (реализовано в PR #84), оценить готовую карточку (`again`/`hard`/`good`/`easy`) и перейти по ссылке из блока рекомендаций в урок. | Проходит (реализовано в PR #84; редирект анонима закрыт в #54) |
| `TC-PERS-UI-03` | Интерфейс ИИ-собеседника на странице `/chat` и баннер дневного лимита | Открыть `/chat`, выбрать сценарий (`intro`, `cafe`, `airport`, `interview`), отправить сообщение, убедиться в сохранении истории после F5 и отображении сообщения об исчерпании 50 сообщений. | Заблокирован (UI `/chat` пока в виде заглушки, отдельная frontend-issue не заведена, см. `docs/TEAM_PLAN.md` §4) |
