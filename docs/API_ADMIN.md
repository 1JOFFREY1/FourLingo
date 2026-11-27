# Контракт админского API (этап 6)

Статус: черновик, версия 1. Документ фиксирует поведение API до начала реализации.
Связанные документы: `docs/PROJECT.md`, `docs/TEAM_PLAN.md`, `docs/API_CONTENT.md`, `docs/API_PROGRESS.md`, `docs/API_PERSONALIZATION.md`, `docs/API_AUTH.md`, `docs/TEST_STRATEGY.md`.

## 1. Общие правила

- Базовый путь: `/api/v1/admin`.
- Формат: JSON, `camelCase`.
- Аутентификация: `Authorization: Bearer <access_token>`.
- Даты: ISO 8601 UTC. Идентификаторы: GUID.
- Все эндпоинты доступны только роли `Admin`; контроллеры помечены `[Authorize(Policy = AuthorizationPolicies.Admin)]`:
  - гость без токена → `401`;
  - `Student` → `403` с кодом `forbidden`;
  - `Admin` → доступ.
- `403` для `Student` — осознанный сигнал «роль не та», а не сокрытие ресурса. В отличие от чужих сессий чата (`404`), админские маршруты не скрываются: клиент должен понимать, что ему нужна другая роль.
- Для `403` нужен обработчик результата авторизации: аутентифицированный пользователь без роли `Admin` получает ProblemDetails с `code: forbidden`, а не пустое тело. `401` остаётся стандартным authentication challenge, как в остальных API.
- Ошибки — `application/problem+json` (`ProblemDetails`) с полями `code` и `traceId`, как в `docs/API_AUTH.md` §6. Ошибки валидации дополнительно содержат `errors`.
- `type` и `title` — стандартные поля ProblemDetails; клиент должен опираться на `status` и `code`, а не на текст `title`.
- `201 Created` возвращает созданный ресурс; `Location` выставляется только там, где есть `GET` этого ресурса (курс и тег). Для модуля, урока и упражнения отдельного `GET` нет — читайте их через дерево курса (§3.2), поэтому `Location` не выставляется.
- `204 No Content` — успешное удаление, тело пустое.
- Неизвестные поля в теле запроса игнорируются. `id` в теле `POST`/`PUT` игнорируется: идентификаторы генерирует сервер.
- Контент возвращается полным списком без пагинации: каталог маленький, как и в `docs/API_CONTENT.md` §1. Пагинация есть только у пользователей; статистика использует ограниченные top-N списки (§1.3).

### 1.1. Пагинация и ограничения списков

| Раздел | Пагинация | Параметры | Обоснование |
| --- | --- | --- | --- |
| Контент (курсы, теги) | Нет | — | Контент редактируется вручную и мал; полный список проще для админ-UI. |
| Пользователи | Есть | `page` (с 1, по умолчанию 1), `pageSize` (1..100, по умолчанию 20) | Таблица пользователей растёт неограниченно; полный список не нужен и дорог. |
| Статистика | Нет страниц, есть `limit` | `limit` (1..100, по умолчанию 20) | Дашборду нужен top-N, а не постраничный обход всей истории. |

- `page < 1`, `pageSize` вне `1..100`, `limit` вне `1..100` → `400 validation_error`.
- `page` за последней страницей — валидный `200` с пустым `items` и реальным `totalCount`, не `404`.
- Порядок пользователей: `createdAtUtc` по убыванию, затем `id` по возрастанию.

### 1.2. Граница с learner-facing API

Админские и ученические DTO — разные типы, даже если поля совпадают:

| Поле | Learner-каталог (`/content/...`) | Админский API (`/admin/...`) |
| --- | --- | --- |
| `Exercise.AnswerKeyJson` | Никогда не возвращается | Возвращается как `answerKeyJson` |
| `ExerciseOption.IsCorrect` | Никогда не возвращается | Возвращается как `isCorrect` |
| Черновые курсы (`IsPublished = false`) | Не видны | Видны всегда |
| `Course.IsPublished` | Влияет на видимость | Редактируется через `PATCH .../publication` |

- Публикация меняет **только** `Course.IsPublished`. У модуля, урока и упражнения своего флага публикации нет; они видны ученику тогда и только тогда, когда опубликован их курс.
- Learner-каталог уже фильтрует `Course.IsPublished`; его DTO, маршруты и поведение этим контрактом не меняются. Админские DTO добавляются отдельно.
- `GET /admin/courses/{id}` возвращает и черновые, и опубликованные курсы; `404 course_not_found` — только если курса нет.

## 2. Понятия

### 2.1. Сущности

| Сущность | Описание | Родитель |
| --- | --- | --- |
| `Course` | Курс CEFR-уровня, например «Английский A1». Единственный носитель флага публикации. | — |
| `Module` | Раздел курса с порядком. | `Course` |
| `Lesson` | Урок модуля: теория и упражнения. | `Module` |
| `Exercise` | Одно задание урока. | `Lesson` |
| `ExerciseOption` | Вариант ответа для `choice`; хранит `IsCorrect` только на сервере. | `Exercise` |
| `ExerciseTag` | Связь упражнения с тегом; редактируется через `tagCodes` упражнения. | `Exercise` + `TopicTag` |
| `TopicTag` | Тема для аналитики, SRS и рекомендаций. | — |
| `LessonAttempt` | Попытка прохождения урока; блокирует физическое удаление урока. | `Lesson` + пользователь |
| `ExerciseAttempt` | Ответ на упражнение; блокирует удаление упражнения. | `LessonAttempt` + `Exercise` |

Типы упражнений MVP и формат ответа ученика — как в `docs/API_CONTENT.md` §2:

| Тип (wire) | Описание | `answerKeyJson` | `options` |
| --- | --- | --- | --- |
| `choice` | Выбор одного варианта | `null` | 2..10 вариантов, ровно один `isCorrect: true` |
| `translation` | Перевод предложения | JSON-массив принятых строк | Пусто |
| `matching` | Сопоставление пар | JSON-объект `left → right` | Пусто |
| `fill_blank` | Заполнение пропуска | JSON-массив принятых строк | Пусто |
| `audio_stub` | Текстовая заготовка аудирования | JSON-массив принятых строк | Пусто |

### 2.2. Какие поля редактируются

| Сущность | Редактируемые поля | Только для админа | Создаёт сервер |
| --- | --- | --- | --- |
| `Course` | `title`, `description`, `level`; `isPublished` — только через `PATCH .../publication` | — | `id` |
| `Module` | `title`, `description`, `order` | — | `id`; `courseId` берётся из маршрута и не меняется |
| `Lesson` | `title`, `order`, `theory` | — | `id`; `moduleId` берётся из маршрута и не меняется |
| `Exercise` | `order`, `type`, `prompt`, `answerKeyJson`, `tagCodes`, `options` | `answerKeyJson` (в learner-каталоге отсутствует) | `id`; `lessonId` берётся из маршрута и не меняется; `id` вариантов |
| `ExerciseOption` | `order`, `text`, `isCorrect` — только внутри `PUT /admin/exercises/{id}` | `isCorrect` (в learner-каталоге отсутствует) | `id` |
| `TopicTag` | `code`, `name` | — | `id` |
| `ExerciseTag` | Не имеет отдельных эндпоинтов; задаётся массивом `tagCodes` упражнения | — | Состав связи |

`level` курса — CEFR `1..5` = A1..C1, как в `docs/API_PERSONALIZATION.md` §2. Это не XP-уровень из `docs/API_PROGRESS.md` §4. В `docs/API_CONTENT.md` диапазон `Course.Level` явно не задан; источником правила служит `API_PERSONALIZATION.md` §2.

### 2.3. Формат `answerKeyJson`

`answerKeyJson` — строка с JSON внутри, ровно как хранится в `Exercise.AnswerKeyJson`. Сервер проверяет, что строка парсится и соответствует типу; в ответах возвращается сохранённое компактное представление.

| Тип | Формат | Пример значения поля |
| --- | --- | --- |
| `choice` | `null` или отсутствует | `null` |
| `translation`, `fill_blank`, `audio_stub` | JSON-массив 1..20 непустых строк, каждая 1..500 символов; первый элемент — эталонный ответ для SRS | `"[\"hello\",\"good morning\"]"` |
| `matching` | JSON-объект 2..20 пар, ключи и значения — непустые строки 1..200 символов | `"{\"hello\":\"привет\",\"goodbye\":\"пока\"}"` |

- Для `choice` правильность задаётся только `options[].isCorrect`; `answerKeyJson` должен быть `null`.
- Для остальных типов `options` должен быть пустым; правильность задаётся `answerKeyJson`.
- Порядок строк в массиве текстовых ответов значим: первый элемент используется как эталон в SRS. Порядок пар `matching` не значим.
- Learner-facing API это поле не возвращает никогда.

## 3. Курсы

### 3.1. Список курсов

`GET /api/v1/admin/courses`

Ответ `200 OK`:

```json
[
  {
    "id": "6d1f1a1e-0a8e-4a67-9f2e-5b1c0d7a2f10",
    "title": "Английский A1",
    "description": "Базовый курс для начинающих",
    "level": 1,
    "isPublished": true,
    "moduleCount": 2,
    "lessonCount": 8
  },
  {
    "id": "7e2f2b2f-1b9f-4b78-8f3f-6c2d1e8b3a21",
    "title": "Английский A2",
    "description": "Черновик следующего уровня",
    "level": 2,
    "isPublished": false,
    "moduleCount": 0,
    "lessonCount": 0
  }
]
```

- Возвращаются все курсы, включая неопубликованные.
- `moduleCount`, `lessonCount` — вычисляемые поля чтения, в домене не хранятся.
- Порядок: `level` по возрастанию, затем `title` (`Ordinal`), затем `id`.
- Пустой список — `200 []`, не `404`.

### 3.2. Курс с полным деревом

`GET /api/v1/admin/courses/{courseId}`

Ответ `200 OK`:

```json
{
  "id": "6d1f1a1e-0a8e-4a67-9f2e-5b1c0d7a2f10",
  "title": "Английский A1",
  "description": "Базовый курс для начинающих",
  "level": 1,
  "isPublished": true,
  "moduleCount": 1,
  "lessonCount": 1,
  "modules": [
    {
      "id": "9b2c3d4e-5f60-4718-9a1b-2c3d4e5f6a70",
      "courseId": "6d1f1a1e-0a8e-4a67-9f2e-5b1c0d7a2f10",
      "title": "Приветствие",
      "description": "Первые фразы",
      "order": 1,
      "lessonCount": 1,
      "lessons": [
        {
          "id": "1c2d3e4f-5a60-4718-9b2c-3d4e5f6a7b80",
          "moduleId": "9b2c3d4e-5f60-4718-9a1b-2c3d4e5f6a70",
          "title": "Hello!",
          "order": 1,
          "theory": "Используйте Hello для приветствия.",
          "exerciseCount": 2,
          "exercises": [
            {
              "id": "3e4f5a6b-7c80-491a-9d4e-5f6a7b8c9d01",
              "lessonId": "1c2d3e4f-5a60-4718-9b2c-3d4e5f6a7b80",
              "order": 1,
              "type": "choice",
              "prompt": "Как поздороваться утром?",
              "answerKeyJson": null,
              "tagCodes": ["greetings"],
              "options": [
                {
                  "id": "4f5a6b7c-8d90-4a1b-9e5f-6a7b8c9d0e12",
                  "order": 1,
                  "text": "Good morning",
                  "isCorrect": true
                },
                {
                  "id": "5a6b7c8d-9e01-4b2c-8f6a-7b8c9d0e1f23",
                  "order": 2,
                  "text": "Good night",
                  "isCorrect": false
                }
              ]
            },
            {
              "id": "6b7c8d9e-0f12-4c3d-9a7b-8c9d0e1f2a34",
              "lessonId": "1c2d3e4f-5a60-4718-9b2c-3d4e5f6a7b80",
              "order": 2,
              "type": "translation",
              "prompt": "Переведите: Здравствуйте",
              "answerKeyJson": "[\"hello\",\"good morning\"]",
              "tagCodes": ["greetings", "polite_forms"],
              "options": []
            }
          ]
        }
      ]
    }
  ]
}
```

- Это единственная точка чтения модулей, уроков и упражнений: отдельных `GET` для них нет.
- `modules` сортируются по `order`, затем `id`; `lessons` — по `order`, затем `id`; `exercises` — по `order`, затем `id`; `options` — по `order`, затем `id`; `tagCodes` — по `code` (`Ordinal`).
- `answerKeyJson` и `options[].isCorrect` присутствуют только здесь и только для `Admin`.
- Для пустого курса `modules: []`.
- Ошибки: `404 course_not_found`.

### 3.3. Создание курса

`POST /api/v1/admin/courses`

```json
{
  "title": "Английский A2",
  "description": "Следующий уровень",
  "level": 2
}
```

Ответ `201 Created` с `CourseAdminSummary` (как элемент §3.1). `Location: /api/v1/admin/courses/{id}`.

- Новый курс всегда создаётся с `isPublished: false`. Поле `isPublished` в `POST`/`PUT` не принимается; публикация — только через §3.6.
- `description` можно опустить — сохранится пустая строка.
- Ошибки: `400 validation_error`.

### 3.4. Обновление курса

`PUT /api/v1/admin/courses/{courseId}`

Тело — как в §3.3. Ответ `200 OK` с `CourseAdminSummary`.

- Полная замена `title`, `description`, `level`; `isPublished` не меняется.
- `id` в теле игнорируется.
- Ошибки: `400 validation_error`, `404 course_not_found`.

### 3.5. Удаление курса

`DELETE /api/v1/admin/courses/{courseId}`

- `204 No Content`, если у курса нет попыток прохождения.
- Удаляются модули, уроки, упражнения, варианты и связи тегов (каскад).
- Если есть хотя бы один `LessonAttempt` по любому уроку курса → `409 content_in_use`. Безопасный путь — снять курс с публикации (§3.6), а не удалять.
- Ошибки: `404 course_not_found`, `409 content_in_use`.

### 3.6. Публикация и снятие с публикации

`PATCH /api/v1/admin/courses/{courseId}/publication`

```json
{ "isPublished": true }
```

Ответ `200 OK` с `CourseAdminSummary`. Операция идемпотентна: повтор с тем же значением возвращает `200` и то же состояние.

- `true` — курс и все его модули/уроки/упражнения становятся видимы ученикам.
- `false` — курс исчезает из learner-каталога; `GET /content/...` и старт новой попытки возвращают `404 course_not_published`. Уже начатые попытки можно продолжить и завершить, попытки/XP/прогресс/SRS не удаляются.
- Публиковать пустой курс разрешено: он появится в каталоге с `lessonCount: 0`. Это осознанно: админ может подготовить курс заранее, а UI покажет пустое состояние.
- Ошибки: `400 validation_error` (нет `isPublished` или это не bool), `404 course_not_found`.

## 4. Модули

### 4.1. Создание модуля

`POST /api/v1/admin/courses/{courseId}/modules`

```json
{
  "title": "Новый модуль",
  "description": "Описание раздела",
  "order": 2
}
```

Ответ `201 Created`:

```json
{
  "id": "9b2c3d4e-5f60-4718-9a1b-2c3d4e5f6a70",
  "courseId": "6d1f1a1e-0a8e-4a67-9f2e-5b1c0d7a2f10",
  "title": "Новый модуль",
  "description": "Описание раздела",
  "order": 2,
  "lessonCount": 0
}
```

- `Location` не выставляется: отдельного `GET` модуля нет, читайте через §3.2.
- `description` можно опустить — пустая строка.
- `order` уникален в рамках курса. Занятый `order` → `409 order_conflict`.
- Ошибки: `400 validation_error`, `404 course_not_found`, `409 order_conflict`.

### 4.2. Обновление модуля

`PUT /api/v1/admin/modules/{moduleId}`

Тело — как в §4.1. Ответ `200 OK` с тем же DTO.

- Полная замена `title`, `description`, `order`.
- `courseId` не меняется: модуль нельзя перенести в другой курс. Для переноса создайте модуль в нужном курсе и перенесите уроки вручную (в MVP не поддерживается).
- `PUT` с тем же `order`, что у этого же модуля, — норма, не конфликт.
- Ошибки: `400 validation_error`, `404 module_not_found`, `409 order_conflict`.

### 4.3. Удаление модуля

`DELETE /api/v1/admin/modules/{moduleId}`

- `204 No Content`, если в модуле нет попыток.
- Если есть `LessonAttempt` по любому уроку модуля → `409 content_in_use`.
- Ошибки: `404 module_not_found`, `409 content_in_use`.

## 5. Уроки

### 5.1. Создание урока

`POST /api/v1/admin/modules/{moduleId}/lessons`

```json
{
  "title": "Hello!",
  "order": 1,
  "theory": "Используйте Hello для приветствия."
}
```

Ответ `201 Created`:

```json
{
  "id": "1c2d3e4f-5a60-4718-9b2c-3d4e5f6a7b80",
  "moduleId": "9b2c3d4e-5f60-4718-9a1b-2c3d4e5f6a70",
  "title": "Hello!",
  "order": 1,
  "theory": "Используйте Hello для приветствия.",
  "exerciseCount": 0
}
```

- `Location` не выставляется: отдельного `GET` урока нет.
- `theory` можно опустить — пустая строка.
- `order` уникален в рамках модуля; занятый → `409 order_conflict`.
- Ошибки: `400 validation_error`, `404 module_not_found`, `409 order_conflict`.

### 5.2. Обновление урока

`PUT /api/v1/admin/lessons/{lessonId}`

Тело — как в §5.1. Ответ `200 OK` с тем же DTO.

- Полная замена `title`, `order`, `theory`.
- `moduleId` не меняется: урок нельзя перенести в другой модуль.
- `PUT` с тем же `order` — норма.
- Изменение урока не пересчитывает прошлые попытки: `LessonAttempt` и `ExerciseAttempt` хранят снимок на момент попытки.
- Ошибки: `400 validation_error`, `404 lesson_not_found`, `409 order_conflict`.

### 5.3. Удаление урока

`DELETE /api/v1/admin/lessons/{lessonId}`

- `204 No Content`, если нет `LessonAttempt` по уроку.
- Иначе `409 content_in_use`.
- Ошибки: `404 lesson_not_found`, `409 content_in_use`.

## 6. Упражнения и варианты ответа

### 6.1. Создание упражнения

`POST /api/v1/admin/lessons/{lessonId}/exercises`

Для `choice`:

```json
{
  "order": 1,
  "type": "choice",
  "prompt": "Как поздороваться утром?",
  "answerKeyJson": null,
  "tagCodes": ["greetings"],
  "options": [
    { "order": 1, "text": "Good morning", "isCorrect": true },
    { "order": 2, "text": "Good night", "isCorrect": false }
  ]
}
```

Для `translation`:

```json
{
  "order": 2,
  "type": "translation",
  "prompt": "Переведите: Здравствуйте",
  "answerKeyJson": "[\"hello\",\"good morning\"]",
  "tagCodes": ["greetings", "polite_forms"],
  "options": []
}
```

Для `matching`:

```json
{
  "order": 3,
  "type": "matching",
  "prompt": "Сопоставьте фразы и перевод",
  "answerKeyJson": "{\"hello\":\"привет\",\"goodbye\":\"пока\"}",
  "tagCodes": ["greetings"],
  "options": []
}
```

Ответ `201 Created`:

```json
{
  "id": "3e4f5a6b-7c80-491a-9d4e-5f6a7b8c9d01",
  "lessonId": "1c2d3e4f-5a60-4718-9b2c-3d4e5f6a7b80",
  "order": 1,
  "type": "choice",
  "prompt": "Как поздороваться утром?",
  "answerKeyJson": null,
  "tagCodes": ["greetings"],
  "options": [
    {
      "id": "4f5a6b7c-8d90-4a1b-9e5f-6a7b8c9d0e12",
      "order": 1,
      "text": "Good morning",
      "isCorrect": true
    },
    {
      "id": "5a6b7c8d-9e01-4b2c-8f6a-7b8c9d0e1f23",
      "order": 2,
      "text": "Good night",
      "isCorrect": false
    }
  ]
}
```

- `Location` не выставляется: отдельного `GET` упражнения нет.
- `id` вариантов генерирует сервер; `id` в телах вариантов игнорируется.
- `tagCodes` можно опустить — это пустой массив. Если упражнение без тегов, оно не даёт карточку SRS и не участвует в аналитике тем; админ должен явно предупредить об этом в UI.
- `order` уникален в рамках урока; занятый → `409 order_conflict`.
- Неизвестный код тега → `404 topic_tag_not_found`.
- Ошибки: `400 validation_error`, `404 lesson_not_found`, `404 topic_tag_not_found`, `409 order_conflict`.

### 6.2. Обновление упражнения (полная замена)

`PUT /api/v1/admin/exercises/{exerciseId}`

Тело — как в §6.1. Ответ `200 OK` с тем же DTO.

- Полная замена `order`, `type`, `prompt`, `answerKeyJson`, `tagCodes`, `options`.
- `lessonId` не меняется.
- `options` заменяются целиком: старые варианты удаляются, новые создаются с новыми `id`. Клиент должен перечитать упражнение после `PUT`; старые `optionId` недействительны.
- `tagCodes` заменяются целиком: если поле опущено, это означает пустой массив, а не «оставить как было».
- Смена `type` разрешена, но исторические `ExerciseAttempt` не переоцениваются: `IsCorrect` и `AnswerJson` остаются как были. Новые попытки используют новый тип. Для уже отвеченного упражнения в незавершённой попытке ответ не меняется; для неотвеченного — ученик увидит новый тип.
- `PUT` с тем же `order` — норма.
- Ошибки: `400 validation_error`, `404 exercise_not_found`, `404 topic_tag_not_found`, `409 order_conflict`.

### 6.3. Удаление упражнения

`DELETE /api/v1/admin/exercises/{exerciseId}`

- `204 No Content`, если на упражнение нет `ExerciseAttempt`.
- Иначе `409 content_in_use`.
- SRS-карточки — снимки: они не удаляются вместе с упражнением и продолжают работать, потому что хранят `Prompt`, `Answer`, `TagCode`, `TagName`. Это осознанно: история повторений ученика не ломается.
- Ошибки: `404 exercise_not_found`, `409 content_in_use`.

## 7. Теги

### 7.1. Список тегов

`GET /api/v1/admin/tags`

Ответ `200 OK`:

```json
[
  {
    "id": "a1000000-0000-4000-8000-000000000004",
    "code": "greetings",
    "name": "Приветствия",
    "exerciseCount": 12
  },
  {
    "id": "b2000000-0000-4000-8000-000000000030",
    "code": "polite_forms",
    "name": "Вежливые формы",
    "exerciseCount": 5
  }
]
```

- Возвращаются все теги, включая теги с `exerciseCount: 0`.
- Порядок: `code` (`Ordinal`) по возрастанию.
- `exerciseCount` — вычисляемое поле чтения.

### 7.2. Тег по id

`GET /api/v1/admin/tags/{tagId}`

Ответ `200 OK` с `TopicTagAdmin` (как элемент §7.1). Ошибки: `404 topic_tag_not_found`.

### 7.3. Создание тега

`POST /api/v1/admin/tags`

```json
{ "code": "travel", "name": "Путешествия" }
```

Ответ `201 Created` с `TopicTagAdmin`, `exerciseCount: 0`. `Location: /api/v1/admin/tags/{id}`.

- `code` уникален (Ordinal). Занятый код → `409 tag_code_taken`.
- Ошибки: `400 validation_error`, `409 tag_code_taken`.

### 7.4. Обновление тега

`PUT /api/v1/admin/tags/{tagId}`

Тело — как в §7.3. Ответ `200 OK` с `TopicTagAdmin`.

- Полная замена `code`, `name`.
- Смена `code` меняет ключ аналитики для будущих ответов; прошлые ответы агрегируются по текущему коду тега. Это осознанно: код — стабильный идентификатор темы, переименование должно быть редким.
- Ошибки: `400 validation_error`, `404 topic_tag_not_found`, `409 tag_code_taken`.

### 7.5. Удаление тега

`DELETE /api/v1/admin/tags/{tagId}`

- `204 No Content`, если тег не привязан ни к одному упражнению.
- Если тег привязан хотя бы к одному упражнению → `409 content_in_use`. Безопасный путь: сначала убрать код из `tagCodes` затронутых упражнений, затем удалить тег.
- Ошибки: `404 topic_tag_not_found`, `409 content_in_use`.

## 8. Пользователи и роли

### 8.1. Список пользователей

`GET /api/v1/admin/users?page=1&pageSize=20`

Ответ `200 OK`:

```json
{
  "items": [
    {
      "id": "f1e2d3c4-b5a6-4978-8c9d-0e1f2a3b4c5d",
      "email": "student@example.com",
      "displayName": "Студент",
      "level": 1,
      "role": "Student",
      "createdAtUtc": "2026-11-01T10:00:00Z",
      "timeZoneId": "Europe/Moscow"
    }
  ],
  "page": 1,
  "pageSize": 20,
  "totalCount": 57
}
```

- `email` — email аккаунта; `displayName` и `timeZoneId` nullable.
- `level` — CEFR-уровень профиля `1..5`, не XP-уровень.
- `role` — одна из `Student`/`Admin`. В MVP у пользователя одна роль; если в данных оказались обе, побеждает `Admin`.
- Никогда не возвращаются `passwordHash`, `securityStamp`, `concurrencyStamp`, refresh-токены и другие внутренние поля Identity.
- Порядок: `createdAtUtc` по убыванию, затем `id`.
- Ошибки: `400 validation_error` (некорректные `page`/`pageSize`).

### 8.2. Пользователь по id

`GET /api/v1/admin/users/{userId}`

Ответ `200 OK` с `AdminUser` (как элемент §8.1). Ошибки: `404 user_not_found`.

### 8.3. Смена роли

`PATCH /api/v1/admin/users/{userId}/role`

```json
{ "role": "Admin" }
```

Ответ `200 OK` с обновлённым `AdminUser`.

- Допустимые значения — ровно `Admin` и `Student`; иначе `400 role_invalid`.
- Роль меняется через `UserManager.AddToRoleAsync`/`RemoveFromRoleAsync`, не прямым полем. Сначала добавляется новая роль, затем удаляется старая; обе операции — в одной транзакции, чтобы не оставить пользователя без роли.
- Повторное назначение той же роли идемпотентно: `200`, состояние не меняется.
- Нельзя снять роль у последнего `Admin`: если целевой пользователь — единственный администратор и запрошен `Student`, ответ `409 last_admin`.
- Менять свою роль разрешено, кроме случая последнего администратора. После смены собственной роли текущий access token продолжает нести старую роль до истечения (15 минут); новая роль применяется к следующему выданному токену. Для немедленного применения нужно перелогиниться. Это осознанное ограничение MVP.
- Ошибки: `400 role_invalid`, `404 user_not_found`, `409 last_admin`.

## 9. Статистика

Все окна считаются по локальному дню пользователя через `UserDayClock` и `AppUser.TimeZoneId`; пользователь без часового пояса считается по UTC, как и везде в проекте. «Сегодня» — текущий локальный день; «7 дней» — сегодня и 6 предыдущих локальных дней; «30 дней» — сегодня и 29 предыдущих. Это не скользящее окно в часах.

### 9.1. Обзор

`GET /api/v1/admin/stats/overview`

Ответ `200 OK`:

```json
{
  "totalUsers": 120,
  "activeToday": 18,
  "activeLast7Days": 64,
  "activeLast30Days": 95,
  "completedLessonsToday": 42,
  "completedLessonsLast7Days": 310,
  "completedLessonsLast30Days": 1200
}
```

Определения:

- `totalUsers` — все аккаунты, включая `Admin`.
- **Активный пользователь** в окне — пользователь, у которого в этом локальном окне есть хотя бы одно из:
  - `LessonAttempt.StartedAtUtc`,
  - `LessonAttempt.CompletedAtUtc`,
  - `ExerciseAttempt.AnsweredAtUtc`.

  То есть активность — это начатый/завершённый урок или отвеченное упражнение. Только чат или только SRS-повтор без урока в это определение не входят; расширение — за рамками MVP.
- **Прохождение урока** — `LessonAttempt` с `CompletedAtUtc != null`. `completedLessons*` считает количество таких попыток (не уникальных уроков): повторное прохождение даёт ещё одно прохождение.
- Пустые данные — `200` с нулями, не `404`.

### 9.2. Прохождения по урокам

`GET /api/v1/admin/stats/lessons?limit=20`

Ответ `200 OK`:

```json
{
  "items": [
    {
      "lessonId": "1c2d3e4f-5a60-4718-9b2c-3d4e5f6a7b80",
      "courseId": "6d1f1a1e-0a8e-4a67-9f2e-5b1c0d7a2f10",
      "moduleId": "9b2c3d4e-5f60-4718-9a1b-2c3d4e5f6a70",
      "title": "Hello!",
      "courseTitle": "Английский A1",
      "moduleTitle": "Приветствие",
      "courseIsPublished": true,
      "startedCount": 40,
      "completedCount": 35,
      "passedCount": 28,
      "averageScore": 74,
      "lastCompletedAtUtc": "2026-11-27T18:00:00Z"
    }
  ]
}
```

- `startedCount` — все `LessonAttempt` урока, включая незавершённые.
- `completedCount` — `CompletedAtUtc != null`.
- `passedCount` — завершённые с `Passed == true`.
- `averageScore` — среднее `Score` завершённых попыток, округление вниз; `null`, если завершённых нет.
- `lastCompletedAtUtc` — максимум `CompletedAtUtc`; `null`, если завершённых нет.
- В список попадают уроки, у которых `startedCount >= 1`. Сортировка: `completedCount` по убыванию, затем `startedCount` по убыванию, затем `lessonId`.
- `courseIsPublished` — вычисляемое поле; статистика **включает неопубликованный контент**, потому что попытки уже произошли, и исключение исказило бы историю. UI может пометить такие уроки.
- `limit` — `1..100`, по умолчанию `20`; вне диапазона → `400 validation_error`.
- Пусто — `200 { "items": [] }`.

### 9.3. Частые ошибки по темам

`GET /api/v1/admin/stats/errors?limit=20`

Ответ `200 OK`:

```json
{
  "items": [
    {
      "tagCode": "polite_forms",
      "tagName": "Вежливые формы",
      "answeredCount": 120,
      "correctCount": 60,
      "incorrectCount": 60,
      "accuracyPercent": 50,
      "weak": true
    }
  ]
}
```

- Агрегация — та же, что в `GET /progress/topics` (`docs/API_PROGRESS.md` §8, §9.7), но по всем пользователям:
  - учитываются только `ExerciseAttempt` с `IsCorrect != null`;
  - один ответ входит в каждый тег своего упражнения (как в `/progress/topics`);
  - `accuracyPercent = ProgressCalculator.Percent(correctCount, answeredCount)`, округление вниз;
  - `weak = TopicWeaknessRules.IsWeak(answeredCount, accuracyPercent)`, тот же порог `>= 5` ответов и `< 60%`. Второго порога нет.
- `incorrectCount = answeredCount - correctCount`.
- В список попадают теги с `incorrectCount >= 1`; теги без ошибок не показываются.
- Сортировка: `incorrectCount` по убыванию, затем `accuracyPercent` по возрастанию, затем `tagCode` (`Ordinal`).
- Статистика **включает неопубликованный контент**: ответы уже даны, и исключение скрыло бы реальные ошибки. `tagName` берётся из текущего `TopicTag`; ключ — `tagCode`.
- `limit` — `1..100`, по умолчанию `20`; вне диапазона → `400 validation_error`.
- Пусто — `200 { "items": [] }`.

### 9.4. Индексы для статистики

Семантика статистики не зависит от индексов, но для запросов окон и группировок в #81a/#81b добавляются аддитивные индексы (без новых полей):

| Срез | Индекс | Зачем |
| --- | --- | --- |
| #81a | `AspNetUsers(CreatedAtUtc)` | Пагинация списка пользователей по `createdAtUtc`. |
| #81b | `LessonAttempts(StartedAtUtc)` | Окно «активные» по начатым урокам. |
| #81b | `LessonAttempts(CompletedAtUtc)` | Окно «прохождения». |
| #81b | `LessonAttempts(LessonId, CompletedAtUtc)` | Группировка прохождений по уроку. |
| #81b | `ExerciseAttempts(AnsweredAtUtc)` | Окно «активные» по ответам. |

Это миграции соответствующих срезов; в #80a кода и миграций нет.

## 10. Сводная таблица эндпоинтов

Все строки доступны только `Admin`; гость получает `401`, `Student` — `403 forbidden`. В колонке «Ошибки» указаны коды, специфичные для операции; `401`/`403` подразумеваются везде.

| Метод | Путь | Тело / параметры | Успех | Ошибки |
| --- | --- | --- | --- | --- |
| `POST` | `/admin/courses` | `title`, `description?`, `level` | `201` + `CourseAdminSummary` | `400 validation_error` |
| `GET` | `/admin/courses` | — | `200` + `CourseAdminSummary[]` | — |
| `GET` | `/admin/courses/{courseId}` | — | `200` + `CourseAdminDetail` | `404 course_not_found` |
| `PUT` | `/admin/courses/{courseId}` | `title`, `description?`, `level` | `200` + `CourseAdminSummary` | `400 validation_error`, `404 course_not_found` |
| `DELETE` | `/admin/courses/{courseId}` | — | `204` | `404 course_not_found`, `409 content_in_use` |
| `PATCH` | `/admin/courses/{courseId}/publication` | `isPublished` | `200` + `CourseAdminSummary` | `400 validation_error`, `404 course_not_found` |
| `POST` | `/admin/courses/{courseId}/modules` | `title`, `description?`, `order` | `201` + `ModuleAdminSummary` | `400 validation_error`, `404 course_not_found`, `409 order_conflict` |
| `PUT` | `/admin/modules/{moduleId}` | `title`, `description?`, `order` | `200` + `ModuleAdminSummary` | `400 validation_error`, `404 module_not_found`, `409 order_conflict` |
| `DELETE` | `/admin/modules/{moduleId}` | — | `204` | `404 module_not_found`, `409 content_in_use` |
| `POST` | `/admin/modules/{moduleId}/lessons` | `title`, `order`, `theory?` | `201` + `LessonAdminSummary` | `400 validation_error`, `404 module_not_found`, `409 order_conflict` |
| `PUT` | `/admin/lessons/{lessonId}` | `title`, `order`, `theory?` | `200` + `LessonAdminSummary` | `400 validation_error`, `404 lesson_not_found`, `409 order_conflict` |
| `DELETE` | `/admin/lessons/{lessonId}` | — | `204` | `404 lesson_not_found`, `409 content_in_use` |
| `POST` | `/admin/lessons/{lessonId}/exercises` | `order`, `type`, `prompt`, `answerKeyJson?`, `tagCodes?`, `options?` | `201` + `ExerciseAdmin` | `400 validation_error`, `404 lesson_not_found`, `404 topic_tag_not_found`, `409 order_conflict` |
| `PUT` | `/admin/exercises/{exerciseId}` | То же, полная замена | `200` + `ExerciseAdmin` | `400 validation_error`, `404 exercise_not_found`, `404 topic_tag_not_found`, `409 order_conflict` |
| `DELETE` | `/admin/exercises/{exerciseId}` | — | `204` | `404 exercise_not_found`, `409 content_in_use` |
| `POST` | `/admin/tags` | `code`, `name` | `201` + `TopicTagAdmin` | `400 validation_error`, `409 tag_code_taken` |
| `GET` | `/admin/tags` | — | `200` + `TopicTagAdmin[]` | — |
| `GET` | `/admin/tags/{tagId}` | — | `200` + `TopicTagAdmin` | `404 topic_tag_not_found` |
| `PUT` | `/admin/tags/{tagId}` | `code`, `name` | `200` + `TopicTagAdmin` | `400 validation_error`, `404 topic_tag_not_found`, `409 tag_code_taken` |
| `DELETE` | `/admin/tags/{tagId}` | — | `204` | `404 topic_tag_not_found`, `409 content_in_use` |
| `GET` | `/admin/users` | `page?`, `pageSize?` | `200` + `AdminUserPage` | `400 validation_error` |
| `GET` | `/admin/users/{userId}` | — | `200` + `AdminUser` | `404 user_not_found` |
| `PATCH` | `/admin/users/{userId}/role` | `role` | `200` + `AdminUser` | `400 role_invalid`, `404 user_not_found`, `409 last_admin` |
| `GET` | `/admin/stats/overview` | — | `200` + `StatsOverview` | — |
| `GET` | `/admin/stats/lessons` | `limit?` | `200` + `LessonStatsResponse` | `400 validation_error` |
| `GET` | `/admin/stats/errors` | `limit?` | `200` + `TopicErrorStatsResponse` | `400 validation_error` |

## 11. Коды ошибок

Переиспользуются из `ContentErrorCodes`: `validation_error`, `course_not_found`, `lesson_not_found`, `exercise_not_found`. Новые — в `AdminErrorCodes` (snake_case, `public const string`).

| Код | HTTP | Когда |
| --- | --- | --- |
| `validation_error` | 400 | Невалидные поля запроса (переиспользуется) |
| `forbidden` | 403 | Аутентифицированный пользователь без роли `Admin` |
| `course_not_found` | 404 | Курс не существует (переиспользуется) |
| `module_not_found` | 404 | Модуль не существует |
| `lesson_not_found` | 404 | Урок не существует (переиспользуется) |
| `exercise_not_found` | 404 | Упражнение не существует (переиспользуется) |
| `topic_tag_not_found` | 404 | Тег не существует или код тега в `tagCodes` неизвестен |
| `user_not_found` | 404 | Пользователь не существует |
| `role_invalid` | 400 | `role` не `Admin` и не `Student` |
| `tag_code_taken` | 409 | `TopicTag.Code` уже занят |
| `order_conflict` | 409 | `order` уже занят соседом в рамках родителя |
| `content_in_use` | 409 | Удаление невозможно: есть попытки, ответы или привязки тега |
| `last_admin` | 409 | Попытка снять роль у последнего администратора |
| `course_not_published` | 404 | Learner-ошибка; в админских эндпоинтах не используется |

Пример `403`:

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.4",
  "title": "Forbidden",
  "status": 403,
  "code": "forbidden",
  "detail": "Требуется роль Admin.",
  "instance": "/api/v1/admin/courses",
  "traceId": "00-..."
}
```

Пример `409 content_in_use`:

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.10",
  "title": "Conflict",
  "status": 409,
  "code": "content_in_use",
  "detail": "У курса есть попытки прохождения. Снимите курс с публикации вместо удаления.",
  "instance": "/api/v1/admin/courses/6d1f1a1e-0a8e-4a67-9f2e-5b1c0d7a2f10",
  "traceId": "00-..."
}
```

- `401` — стандартный authentication challenge; тело не требуется.
- `403` — ProblemDetails с `forbidden`: это осознанный ответ «роль не та».
- При гонке уникальный индекс БД может сработать раньше предварительной проверки; такие нарушения маппятся на `409 order_conflict`/`tag_code_taken`, а нарушение FK `Restrict` — на `409 content_in_use`, не на `500`.

## 12. Валидация

Строки обрезаются по краям; обязательная строка после trim не может быть пустой. Опущенные необязательные строки сохраняются как `""`.

### 12.1. Курс, модуль, урок

| Поле | Правила |
| --- | --- |
| `title` курса/модуля/урока | 1..160 символов |
| `description` курса | 0..2000 символов; по умолчанию `""` |
| `description` модуля | 0..1000 символов; по умолчанию `""` |
| `theory` урока | 0..10000 символов; по умолчанию `""` |
| `level` курса | целое `1..5` (A1..C1) |
| `order` модуля/урока | целое `>= 1`; уникален в рамках родителя |

### 12.2. Упражнение

| Поле | Правила |
| --- | --- |
| `order` | целое `>= 1`; уникален в рамках урока |
| `type` | `choice`, `translation`, `matching`, `fill_blank`, `audio_stub` |
| `prompt` | 1..2000 символов |
| `answerKeyJson` | `null` для `choice`; для текстовых — JSON-массив 1..20 строк по 1..500; для `matching` — JSON-объект 2..20 пар с непустыми ключами/значениями по 1..200 |
| `options` | Для `choice`: 2..10, `text` 1..500, `order >= 1` уникален внутри запроса, ровно один `isCorrect: true`. Для остальных типов: пусто/отсутствует |
| `tagCodes` | 0..10 уникальных кодов (`Ordinal`), каждый 1..64 и существует; неизвестный → `404 topic_tag_not_found` |
| `id` варианта | Игнорируется; `id` генерирует сервер |

- Дубликат `order` внутри `options` — `400 validation_error`; конфликт с существующим соседом — `409 order_conflict`.
- Для `choice` `answerKeyJson` должен быть `null`; для остальных типов `options` должен быть пустым.
- При `PUT` отсутствующий `tagCodes` означает пустой массив, отсутствующий `options` — пустой массив.

### 12.3. Тег

| Поле | Правила |
| --- | --- |
| `code` | 1..64, `^[a-z][a-z0-9_]*$`, уникален (`Ordinal`) |
| `name` | 1..120 символов |

### 12.4. Пользователи и параметры запросов

| Поле | Правила |
| --- | --- |
| `role` | ровно `Admin` или `Student` |
| `page` | целое `>= 1`, по умолчанию 1 |
| `pageSize` | целое `1..100`, по умолчанию 20 |
| `limit` | целое `1..100`, по умолчанию 20 |
| `isPublished` | bool, обязателен в `PATCH` |
| `{courseId}`, `{moduleId}`, `{lessonId}`, `{exerciseId}`, `{tagId}`, `{userId}` | GUID; невалидный GUID не совпадает с маршрутом → `404` |

## 13. Решённые вопросы

1. **403, а не 404, для `Student`.** Админские маршруты не скрываются: пользователь должен понимать, что ему не хватает роли, а не что ресурс исчез. Это отличается от чужих сессий чата, где `404` защищает данные.
2. **Админские DTO отдельные.** `answerKeyJson` и `isCorrect` — серверные поля; learner-каталог их не получает. Публикация меняет только `Course.IsPublished`, поэтому learner-каталог и его DTO не переписываются.
3. **Создание вложенное, обновление/удаление по id.** Новый модуль/урок/упражнение не может существовать без родителя, поэтому родитель задаётся маршрутом. Обновление и удаление — по глобально уникальному id, чтобы не дублировать родителя в пути и не позволять «перенос» через тело.
4. **Варианты ответа заменяются целиком в `PUT` упражнения.** Отдельный CRUD вариантов добавил бы четыре эндпоинта и позволил бы временно оставить `choice` без правильного варианта. Полная замена сохраняет инвариант «ровно один правильный» и уникальность `order` атомарно.
5. **Связи с тегами — через `tagCodes` упражнения.** Отдельные эндпоинты `ExerciseTag` позволили бы частичные и дублирующиеся состояния. `PUT` упражнения заменяет набор тегов целиком.
6. **Теги — отдельный ресурс.** Без CRUD тегов рекомендации и SRS не получат новые темы. Тег нельзя удалить, пока он привязан к упражнению: иначе историческая аналитика молча потеряет тему.
7. **Удаление с попытками → `409 content_in_use`.** FK `LessonAttempt → Lesson` и `ExerciseAttempt → Exercise` имеют `DeleteBehavior.Restrict`; физическое удаление с историей невозможно. Безопасный путь — снять курс с публикации: прогресс, XP и SRS сохраняются.
8. **`Order` уникален в рамках родителя.** Это уже закреплено уникальными индексами EF. Нарушение даёт `409 order_conflict`; `PUT` с тем же `order` у той же сущности — норма. Массового reorder в MVP нет: для перестановки используйте временный свободный `order` за два `PUT`.
9. **`PUT` — полная замена, `PATCH` — только публикация.** Один способ изменения каждого поля уменьшает расхождение между клиентами. `isPublished` не принимается в `POST`/`PUT`, чтобы публикация всегда шла через идемпотентный `PATCH`.
10. **Id генерирует сервер.** Клиентский `id` в теле игнорируется; это исключает подмену существующих строк и конфликты с чужими идентификаторами.
11. **Контент — без пагинации, пользователи — с пагинацией, статистика — top-N.** Контент мал и редактируется вручную; пользователей может быть много; дашборду нужен top-N, а не вся история.
12. **Роли — через `UserManager`.** Прямая запись в `AspNetUserRoles` обошла бы инварианты Identity. Смена роли идёт в транзакции: сначала добавить новую, затем убрать старую.
13. **Свою роль менять можно, кроме последнего админа.** Это делает `last_admin` достижимым и не запрещает нормальную ротацию админов. Текущий access token после смены роли живёт до истечения (15 минут); для немедленного эффекта нужен перелогин. Отзыв refresh-токенов — за рамками MVP.
14. **Активность — по урокам и ответам.** Активный пользователь в окне — тот, у кого в этом локальном окне есть старт урока, завершение урока или ответ на упражнение. Это покрывает и завершивших, и отвечавших, и не зависит от одной метрики. Чат/SRS без урока не входят.
15. **Прохождение — это попытка, а не уникальный урок.** `LessonAttempt.CompletedAtUtc != null`; повторное прохождение считается ещё раз, как в контракте прогресса.
16. **Статистика включает неопубликованный контент.** Попытки уже произошли; исключение исказило бы историю и занизило бы активность. В статистике уроков есть `courseIsPublished`, чтобы UI пометил такие строки.
17. **Ошибки по темам переиспользуют расчёт прогресса.** Та же агрегация `answeredCount/correctCount/accuracyPercent` и тот же `TopicWeaknessRules.IsWeak`; второй порог не вводится. Один ответ входит в каждый тег упражнения, как в `/progress/topics`.
18. **Пустые состояния — `200` с нулями/пустыми массивами.** Отсутствие данных — валидное состояние, а не `404`; это совпадает с прогрессом и каталогом.
19. **Публиковать пустой курс можно.** Это позволяет подготовить курс заранее; каталог покажет `lessonCount: 0`. Отдельный код `course_empty` не вводится.
20. **`tag_code_taken` добавлен к списку кодов.** У `TopicTag.Code` есть уникальный индекс; без отдельного кода конфликт пришлось бы отдавать как `500` или размывать `validation_error`. Код добавлен осознанно, как `email_taken` в `API_AUTH`.
21. **`answerKeyJson` — строка с JSON, а не типизированный объект.** Это 1:1 с доменом `Exercise.AnswerKeyJson`; сервер валидирует вложенный JSON по типу. Типизированный DTO потребовал бы отдельного маппинга и не добавил бы гарантий.
22. **`GET /admin/courses/{id}` — единственная точка чтения дерева.** Отдельные `GET` для модуля/урока/упражнения не вводятся: дерево курса даёт консистентный снимок и уменьшает число маршрутов. Поэтому `Location` для вложенных `POST` не выставляется.
23. **Изменения контента не переоценивают историю.** `ExerciseAttempt.IsCorrect`, `LessonAttempt.Score`, XP и SRS-снимки остаются как были. Правка `AnswerKeyJson`/`options` влияет на новые ответы; незавершённые попытки могут увидеть новый контент. Для крупных правок безопаснее снять курс с публикации.
24. **Гонки закрываются БД.** Уникальные индексы и FK `Restrict` — последняя линия защиты; сервис маппит их нарушения на `409`, а не на `500`. Last-admin проверка выполняется в транзакции вместе со сменой роли.

## 14. Что остаётся за рамками этапа 6

- Массовый reorder, drag-and-drop и bulk-импорт/экспорт контента.
- Перемещение модуля/урока между родителями.
- Версионирование контента, аудит изменений и soft delete.
- Загрузка изображений/аудио, реальное аудирование.
- Поиск и фильтры в списках пользователей и контента.
- Блокировка, удаление и создание пользователей админом; смена чужих паролей.
- Отзыв refresh-токенов при смене роли.
- Произвольные окна статистики, кэширование и материализованные агрегаты.
- Мультиролевость сверх `Student`/`Admin`.
- ETag/`If-Match` и оптимистичная блокировка: при параллельном редактировании действует last-write-wins.

## 15. Разбиение на срезы

| Срез | Содержание | Закрывает |
| --- | --- | --- |
| #80a | Этот документ | — |
| #80b | `AdminErrorCodes`, обработчик `403 forbidden`, базовые админские DTO, `GET /admin/courses`, `GET /admin/courses/{id}` (полное дерево, только чтение), `POST/PUT/DELETE /admin/courses`, `POST/PUT/DELETE /admin/modules`, `PATCH .../publication` | — |
| #80c | `POST/PUT/DELETE /admin/lessons`, `POST/PUT/DELETE /admin/exercises` с полной заменой `options`/`tagCodes`, CRUD `/admin/tags` | `Closes #80` |
| #81a | `GET /admin/users`, `GET /admin/users/{id}`, `PATCH /admin/users/{id}/role`, `last_admin`, индекс `AspNetUsers(CreatedAtUtc)` | — |
| #81b | `GET /admin/stats/overview`, `/lessons`, `/errors`, переиспользование расчёта `/progress/topics`, индексы статистики | `Closes #81` |

Порядок: #80a → #80b → #80c → #81a → #81b. #80b не реализует запись уроков/упражнений/тегов; #80c добавляет её, не меняя прочитанное дерево и learner-каталог. #81a/#81b не меняют контентные DTO.
