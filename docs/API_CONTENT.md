# Контракт API учебного контента (этап 3)

Статус: черновик, версия 1. Документ фиксирует поведение API до начала реализации.
Связанные документы: `docs/PROJECT.md`, `docs/TEAM_PLAN.md`, `docs/API_AUTH.md`, `docs/TEST_STRATEGY.md`.

## 1. Общие правила

- Базовый путь: `/api/v1`.
- Формат: JSON, `camelCase`.
- Аутентификация: `Authorization: Bearer <access_token>`.
- Все эндпоинты доступны только `Student` и `Admin`; гость получает `401`.
- Ошибки: `application/problem+json` (`ProblemDetails`) с полем `code`, как в `docs/API_AUTH.md`.
- Даты: ISO 8601 UTC.
- Идентификаторы: GUID.
- Пагинация в MVP не нужна: каталог маленький, возвращаем весь список.

## 2. Понятия

| Сущность | Описание |
| --- | --- |
| `Course` | Курс, например «Английский A1». Имеет флаг публикации. |
| `Module` | Раздел курса: тема и порядок. |
| `Lesson` | Урок внутри модуля: теория + последовательность упражнений. |
| `Exercise` | Одно задание в уроке. |
| `ExerciseOption` | Вариант ответа для упражнений с выбором. |
| `LessonAttempt` | Попытка прохождения урока пользователем. |
| `ExerciseAttempt` | Ответ пользователя на конкретное упражнение в рамках попытки. |

Типы упражнений MVP:

| Тип | Описание | Формат ответа |
| --- | --- | --- |
| `choice` | Выбор одного варианта | `optionId` |
| `translation` | Перевод предложения | `text` |
| `matching` | Сопоставление пар | `pairs` |
| `fill_blank` | Заполнение пропуска | `text` |
| `audio_stub` | Заготовка аудирования, текстовая проверка | `text` |

## 3. Каталог

### 3.1. Список курсов

`GET /api/v1/content/courses`

Ответ `200 OK`:

```json
[
  {
    "id": "6d1f1a1e-0a8e-4a67-9f2e-5b1c0d7a2f10",
    "title": "Английский A1",
    "description": "Базовый курс для начинающих",
    "level": 1,
    "moduleCount": 3,
    "lessonCount": 12,
    "completedLessonCount": 4,
    "progressPercent": 33
  }
]
```

Поведение:
- Возвращаются только опубликованные курсы.
- `completedLessonCount` — уроки, у которых есть хотя бы одна завершённая попытка.
- `progressPercent` — целое, `completedLessonCount / lessonCount * 100`, округление вниз; `0`, если уроков нет.
- Если курсов нет, возвращается пустой массив `[]`, не `404`.

### 3.2. Курс с модулями и уроками

`GET /api/v1/content/courses/{courseId}`

Ответ `200 OK`:

```json
{
  "id": "6d1f1a1e-0a8e-4a67-9f2e-5b1c0d7a2f10",
  "title": "Английский A1",
  "description": "Базовый курс для начинающих",
  "level": 1,
  "progressPercent": 33,
  "modules": [
    {
      "id": "9b2c3d4e-5f60-4718-9a1b-2c3d4e5f6a70",
      "title": "Приветствие",
      "description": "Первые фразы",
      "order": 1,
      "progressPercent": 50,
      "lessons": [
        {
          "id": "1c2d3e4f-5a60-4718-9b2c-3d4e5f6a7b80",
          "title": "Hello",
          "order": 1,
          "exerciseCount": 6,
          "completed": true,
          "bestScore": 100,
          "attemptCount": 2
        },
        {
          "id": "2d3e4f5a-6b70-4819-8c3d-4e5f6a7b8c90",
          "title": "Good morning",
          "order": 2,
          "exerciseCount": 5,
          "completed": false,
          "bestScore": null,
          "attemptCount": 0
        }
      ]
    }
  ]
}
```

Поведение:
- `modules` и `lessons` сортируются по `order`.
- `bestScore` — лучший результат среди завершённых попыток, `null` если попыток нет.
- `attemptCount` — число завершённых попыток.
- В прогресс идёт лучший результат, как требует `docs/PROJECT.md` §6.2.

Ошибки:
- `404` — `course_not_found`, `course_not_published`.

## 4. Урок

`GET /api/v1/content/lessons/{lessonId}`

Ответ `200 OK`:

```json
{
  "id": "1c2d3e4f-5a60-4718-9b2c-3d4e5f6a7b80",
  "moduleId": "9b2c3d4e-5f60-4718-9a1b-2c3d4e5f6a70",
  "courseId": "6d1f1a1e-0a8e-4a67-9f2e-5b1c0d7a2f10",
  "title": "Hello",
  "order": 1,
  "theory": "Фраза Hello используется при приветствии...",
  "exerciseCount": 3,
  "exercises": [
    {
      "id": "3e4f5a6b-7c80-491a-9d4e-5f6a7b8c9d01",
      "order": 1,
      "type": "choice",
      "prompt": "Как поздороваться утром?",
      "tags": ["greetings"],
      "options": [
        { "id": "4f5a6b7c-8d90-4a1b-9e5f-6a7b8c9d0e12", "text": "Good morning" },
        { "id": "5a6b7c8d-9e01-4b2c-8f6a-7b8c9d0e1f23", "text": "Good night" }
      ]
    },
    {
      "id": "6b7c8d9e-0f12-4c3d-9a7b-8c9d0e1f2a34",
      "order": 2,
      "type": "translation",
      "prompt": "Переведите: Здравствуйте",
      "tags": ["greetings", "polite_forms"],
      "options": []
    },
    {
      "id": "7c8d9e0f-1a23-4d4e-8b8c-9d0e1f2a3b45",
      "order": 3,
      "type": "matching",
      "prompt": "Сопоставьте фразы и перевод",
      "tags": ["greetings"],
      "pairs": [
        { "left": "Hello", "right": "Привет" },
        { "left": "Goodbye", "right": "Пока" }
      ],
      "options": []
    }
  ]
}
```

Поведение:
- Возвращаются только данные, необходимые для отображения.
- **Правильные ответы не возвращаются никогда:** нет `isCorrect`, `correctOptionId`, `answer`, `correctPairs`.
- `options` сортируются по порядку в контенте, не перемешиваются на сервере: перемешивание — задача клиента, но ответ отправляется по `optionId`.
- Для `matching` правые части возвращаются в том же порядке, что и левые, перемешивание — на клиенте.
- `tags` — теги темы для будущей аналитики ошибок; клиент их только отображает при необходимости.

Ошибки:
- `404` — `lesson_not_found`, `course_not_published`.

## 5. Попытка прохождения

### 5.1. Старт попытки

`POST /api/v1/content/lessons/{lessonId}/attempts`

Тело пустое.

Ответ `201 Created`:

```json
{
  "attemptId": "8d9e0f1a-2b34-4e5f-9c9d-0e1f2a3b4c56",
  "lessonId": "1c2d3e4f-5a60-4718-9b2c-3d4e5f6a7b80",
  "startedAt": "2026-11-16T09:15:00Z",
  "exerciseCount": 3,
  "exerciseIds": [
    "3e4f5a6b-7c80-491a-9d4e-5f6a7b8c9d01",
    "6b7c8d9e-0f12-4c3d-9a7b-8c9d0e1f2a34",
    "7c8d9e0f-1a23-4d4e-8b8c-9d0e1f2a3b45"
  ]
}
```

Поведение:
- Создаёт `LessonAttempt` со статусом «в процессе».
- Порядок упражнений фиксируется в попытке и возвращается в `exerciseIds`; клиент идёт по нему, а не по порядку урока. Если контент изменили, попытка продолжает использовать свой снимок порядка.
- Одновременно может быть несколько незавершённых попыток одного урока; они независимы.
- Повторное прохождение разрешено и не влияет на прошлые попытки.

Ошибки:
- `404` — `lesson_not_found`, `course_not_published`.

### 5.2. Отправка ответа

`POST /api/v1/content/attempts/{attemptId}/answers`

```json
{
  "exerciseId": "3e4f5a6b-7c80-491a-9d4e-5f6a7b8c9d01",
  "answer": {
    "optionId": "4f5a6b7c-8d90-4a1b-9e5f-6a7b8c9d0e12"
  }
}
```

Формы `answer` по типам упражнений:

```json
{ "optionId": "4f5a6b7c-8d90-4a1b-9e5f-6a7b8c9d0e12" }
```

```json
{ "text": "Здравствуйте" }
```

```json
{ "pairs": [ { "left": "Hello", "right": "Привет" } ] }
```

Ответ `200 OK`:

```json
{
  "exerciseId": "3e4f5a6b-7c80-491a-9d4e-5f6a7b8c9d01",
  "isCorrect": true,
  "answeredCount": 1,
  "exerciseCount": 3
}
```

Поведение:
- Ответ проверяется **только на сервере**; клиент не передаёт признак корректности.
- `isCorrect` возвращается после проверки: это обратная связь для UI, а не вход.
- `answeredCount` — сколько упражнений в попытке уже отвечено.
- Повторная отправка на то же упражнение запрещена.
- Отправка ответа на завершённую попытку запрещена.
- Чужая попытка неотличима от несуществующей.

Ошибки:
- `400` — `invalid_answer` (пустой или несоответствующий типу ответ).
- `404` — `attempt_not_found`, `exercise_not_found`.
- `409` — `answer_already_submitted`, `attempt_already_completed`.

### 5.3. Завершение попытки

`POST /api/v1/content/attempts/{attemptId}/complete`

Тело пустое.

Ответ `200 OK`:

```json
{
  "attemptId": "8d9e0f1a-2b34-4e5f-9c9d-0e1f2a3b4c56",
  "lessonId": "1c2d3e4f-5a60-4718-9b2c-3d4e5f6a7b80",
  "completedAt": "2026-11-16T09:18:42Z",
  "correctCount": 2,
  "exerciseCount": 3,
  "score": 67,
  "passed": true,
  "exercises": [
    {
      "exerciseId": "3e4f5a6b-7c80-491a-9d4e-5f6a7b8c9d01",
      "isCorrect": true,
      "answered": true
    },
    {
      "exerciseId": "6b7c8d9e-0f12-4c3d-9a7b-8c9d0e1f2a34",
      "isCorrect": false,
      "answered": true
    },
    {
      "exerciseId": "7c8d9e0f-1a23-4d4e-8b8c-9d0e1f2a3b45",
      "isCorrect": false,
      "answered": false
    }
  ]
}
```

Поведение:
- `score` — целое `correctCount / exerciseCount * 100`, округление вниз.
- `passed` — `score >= 60`. Порог фиксирован в конфигурации, значение по умолчанию `60`.
- Неотвеченные упражнения считаются неправильными (`isCorrect: false`, `answered: false`).
- Завершение идемпотентно по результату: повторный вызов на завершённой попытке возвращает `409`, а не новый результат.
- XP и геймификация здесь **не** начисляются: это этап 4. Попытка сохраняет всё нужное для будущего начисления.

Ошибки:
- `404` — `attempt_not_found`.
- `409` — `attempt_already_completed`.

## 6. Коды ошибок

| Код | HTTP | Когда |
| --- | --- | --- |
| `validation_error` | 400 | Невалидные поля запроса |
| `invalid_answer` | 400 | Ответ не соответствует типу упражнения |
| `course_not_found` | 404 | Курс не существует |
| `course_not_published` | 404 | Курс снят с публикации или не опубликован |
| `lesson_not_found` | 404 | Урок не существует |
| `attempt_not_found` | 404 | Попытка не существует или принадлежит другому пользователю |
| `exercise_not_found` | 404 | Упражнение не принадлежит уроку попытки |
| `answer_already_submitted` | 409 | На это упражнение в попытке уже ответили |
| `attempt_already_completed` | 409 | Попытка уже завершена |

Код `attempt_not_found` для чужой попытки выбран намеренно: клиент не должен узнавать о существовании чужих данных.

## 7. Валидация

| Поле | Правила |
| --- | --- |
| `courseId`, `lessonId`, `attemptId` | GUID, обязательное |
| `exerciseId` | GUID, обязательное, должно принадлежать уроку попытки |
| `answer` | Объект, обязательный, форма зависит от типа упражнения |
| `answer.optionId` | GUID, обязательное для `choice` |
| `answer.text` | 1–500 символов для `translation`, `fill_blank`, `audio_stub` |
| `answer.pairs` | Непустой массив для `matching`, каждая пара с непустыми `left` и `right` |

Валидация формы выполняется до обращения к БД. Сервер — источник истины.

## 8. Что остаётся за рамками этапа 3

- Начисление XP, уровней и стрика — этап 4.
- Аналитика ошибок по тегам — этап 4.
- SRS и рекомендации — этап 5.
- CRUD контента и публикация — этап 6. В этапе 3 контент появляется только через seed.

## 9. Сценарий целиком

1. `GET /content/courses` → список опубликованных курсов.
2. `GET /content/courses/{courseId}` → модули и уроки с прогрессом.
3. `GET /content/lessons/{lessonId}` → теория и упражнения без правильных ответов.
4. `POST /content/lessons/{lessonId}/attempts` → `attemptId`.
5. `POST /content/attempts/{attemptId}/answers` на каждое упражнение → `isCorrect`.
6. `POST /content/attempts/{attemptId}/complete` → результат урока.
7. Повторное прохождение — с шага 4; в прогресс идёт лучший результат.

## 10. Разбиение на срезы

| Срез | Содержание | Зависит от |
| --- | --- | --- |
| 3.1 | Этот документ | — |
| 3.2 | Домен, EF Core-конфигурации, миграция, seed | 3.1 |
| 3.3 | Каталог курсов, модулей и уроков | 3.2 |
| 3.4 | Попытки, проверка ответов, результат урока | 3.3 |
