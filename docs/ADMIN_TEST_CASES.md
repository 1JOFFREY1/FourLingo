# FourLingo — Тест-кейсы панели администратора (Этап 6)

Спецификация функционального, регрессионного и интеграционного тестирования админского API и управления контентом по контракту `docs/API_ADMIN.md`.

**Связанные документы:** `docs/API_ADMIN.md`, `docs/PERSONALIZATION_TEST_CASES.md`, `docs/PROGRESS_TEST_CASES.md`, `docs/CONTENT_TEST_CASES.md`, `docs/TEST_STRATEGY.md`.

**Обозначения:**
- `[API-AUTO]` — сценарий покрыт автоматическими интеграционными тестами бэкенда (`AdminCoursesEndpointsTests`, `AdminLessonsEndpointsTests`, `AdminUsersEndpointsTests`, `AdminStatsEndpointsTests`).
- Статусы проставлены по факту проверки API по контракту; UI-проверки админ-панели помечены `Заблокирован`, так как фронтенд этапа 6 ещё не начат.

---

## 1. Матрица прав доступа (RBAC)

| Группа эндпоинтов (`/api/v1/admin/...`) | Гость (без токена) | Student (валидный токен) | Admin | Примечание |
| --- | --- | --- | --- | --- |
| Курсы, модули, публикация (`/admin/courses*`, `/admin/modules*`) | `401 Unauthorized` | `403 forbidden` | `200` / `201` / `204` | Для `Student` возвращается `ProblemDetails` с `code: "forbidden"`. |
| Уроки, упражнения, теги (`/admin/lessons*`, `/admin/exercises*`, `/admin/tags*`) | `401 Unauthorized` | `403 forbidden` | `200` / `201` / `204` | Секретные поля `answerKeyJson` и `isCorrect` доступны только `Admin`. |
| Пользователи и роли (`/admin/users*`) | `401 Unauthorized` | `403 forbidden` | `200 OK` | `Student` не получает список и не может менять роли. |
| Статистика (`/admin/stats/overview`, `/lessons`, `/errors`) | `401 Unauthorized` | `403 forbidden` | `200 OK` | Доступ только по политике `AuthorizationPolicies.Admin`. |

| ID | Сценарий | Шаги и тестовые данные | Ожидаемый результат | Статус |
| --- | --- | --- | --- | --- |
| `TC-ADM-RBAC-01` | Запрет доступа для гостя ко всем маршрутам `/api/v1/admin/*` `[API-AUTO]` | 1. Выполнить запросы без заголовка `Authorization` к `GET /admin/courses`, `POST /admin/courses`, `GET /admin/tags`, `GET /admin/users`, `GET /admin/stats/overview`. | Все запросы возвращают `401 Unauthorized` (стандартный authentication challenge). | Проходит |
| `TC-ADM-RBAC-02` | Отказ `403 forbidden` для роли `Student` на чтение и изменение `[API-AUTO]` | 1. Авторизоваться под `Student`.<br>2. Отправить `GET /admin/courses`, `GET /admin/courses/{existingId}`, `GET /admin/courses/{randomGuid}`.<br>3. Отправить `POST /admin/courses`, `PATCH /admin/users/{id}/role`, `GET /admin/stats/overview`. | Все запросы возвращают `403 Forbidden` (`application/problem+json`, `code: "forbidden"`). Код ответа одинаков для существующего и несуществующего GUID (проверка роли происходит до обращения к сущности и не раскрывает её наличие). | Проходит |
| `TC-ADM-RBAC-03` | Полный доступ для роли `Admin` и изоляция секретных полей от learner-API `[API-AUTO]` | 1. Под `Admin` вызвать `GET /admin/courses/{courseId}` (включая неопубликованный курс).<br>2. Под `Student` вызвать `GET /content/courses/{courseId}` для опубликованного курса. | 1. `Admin` получает черновые курсы, `answerKeyJson` и `options[].isCorrect`.<br>2. `Student` никогда не получает `answerKeyJson` и `isCorrect`. | Проходит |

---

## 2. CRUD курсов и модулей, публикация и порядок (`order`)

| ID | Сценарий | Шаги и тестовые данные | Ожидаемый результат | Статус |
| --- | --- | --- | --- | --- |
| `TC-ADM-CRS-01` | Создание и обновление курса, валидация полей и уровней (`1..5`) `[API-AUTO]` | 1. Отправить `POST /api/v1/admin/courses` с `{ "title": "Английский A2", "description": "Уровень A2", "level": 2 }`.<br>2. Попробовать `POST` с пустым `title` (`"   "`), `level: 0` и `level: 6`.<br>3. Отправить `PUT /api/v1/admin/courses/{id}` с обновлёнными `title`, `description`, `level: 3`. | 1. `201 Created`, заголовок `Location: /api/v1/admin/courses/{id}`, `isPublished = false`.<br>2. Невалидные запросы возвращают `400 Bad Request` (`code: "validation_error"`).<br>3. `PUT` возвращает `200 OK` с обновлёнными полями; `isPublished` остаётся `false`. | Проходит |
| `TC-ADM-CRS-02` | Создание, валидация и уникальность `order` модулей `[API-AUTO]` | 1. Создать в курсе модуль M1 (`order: 1`) и модуль M2 (`order: 2`) через `POST /admin/courses/{courseId}/modules`.<br>2. Попытаться создать модуль M3 с занятым `order: 1`.<br>3. Поменять порядок M1 и M2 местами за два `PUT /admin/modules/{id}` через временный `order: 99`, затем проверить `GET /admin/courses/{courseId}`. | 1. Оба модуля созданы (`201 Created`, `Location` отсутствует).<br>2. Дубль `order: 1` возвращает `409 Conflict` (`code: "order_conflict"`).<br>3. В дереве курса и каталоге `GET /content/courses/{courseId}` модули отсортированы в новом порядке (`M2`, затем `M1`). | Проходит |
| `TC-ADM-CRS-03` | Удаление пустого курса/модуля vs блокировка при наличии попыток `[API-AUTO]` | 1. Удалить пустой модуль/курс без попыток (`DELETE /admin/modules/{id}`, `DELETE /admin/courses/{id}`).<br>2. Попытаться выполнить `DELETE /admin/courses/{courseId}` и `DELETE /admin/modules/{moduleId}` для курса, где у студента есть `LessonAttempt`. | 1. Возвращается `204 No Content`, сущность удалена.<br>2. Для курса/модуля с попытками возвращается `409 Conflict` (`code: "content_in_use"`), данные и история попыток не удаляются. | Проходит |
| `TC-ADM-CRS-04` | Публикация и снятие курса с публикации (`PATCH .../publication`) `[API-AUTO]` | 1. Отправить `PATCH /admin/courses/{courseId}/publication` `{ "isPublished": true }` -> проверить `GET /content/courses`.<br>2. Отправить `PATCH .../publication` `{ "isPublished": false }`.<br>3. Под `Student` запросить `GET /content/courses` и `GET /content/lessons/{lessonId}` (или `POST .../attempts`). | 1. Курс появляется в learner-каталоге (`200 OK`).<br>2. Курс пропадает из `GET /content/courses`.<br>3. Прямой запрос урока снятого курса или старт новой попытки возвращает `404 Not Found` (`code: "course_not_published"`). | Проходит |

---

## 3. Уроки, упражнения и теги

| ID | Сценарий | Шаги и тестовые данные | Ожидаемый результат | Статус |
| --- | --- | --- | --- | --- |
| `TC-ADM-LES-01` | CRUD урока в модуле и изменение порядка (`order`) `[API-AUTO]` | 1. Создать уроки L1 (`order: 1`) и L2 (`order: 2`) через `POST /admin/modules/{moduleId}/lessons`.<br>2. Попытаться создать урок с занятым `order: 1` -> проверить `409 order_conflict`.<br>3. Переставить порядок L1 и L2 через `PUT /admin/lessons/{id}` и проверить в `GET /admin/courses/{courseId}` и `GET /content/courses/{courseId}`. | Уроки создаются (`201 Created`), конфликт порядка даёт `409 order_conflict`, изменение порядка сразу отражается в админском дереве и ученическом каталоге. | Проходит |
| `TC-ADM-LES-02` | Создание и замена упражнений всех типов MVP (`choice`, `translation`, `matching`, `fill_blank`, `audio_stub`) `[API-AUTO]` | 1. Через `POST /admin/lessons/{lessonId}/exercises` создать по одному упражнению каждого типа:<br>- `choice`: 2 варианта, ровно один `isCorrect: true`, `answerKeyJson: null`;<br>- `translation`, `fill_blank`, `audio_stub`: массив строк в `answerKeyJson`, `options: []`;<br>- `matching`: JSON-объект 2+ пар в `answerKeyJson`, `options: []`.<br>2. Выполнить `PUT /admin/exercises/{id}` с новыми вариантами. | 1. Все 5 типов создаются (`201 Created`), сервер генерирует новые `id` вариантов.<br>2. `PUT` атомарно заменяет варианты и `tagCodes` целиком, возвращая новые `optionId`. | Проходит |
| `TC-ADM-LES-03` | Валидация некорректных упражнений и вариантов ответа `[API-AUTO]` | 1. Отправить `choice` с 1 вариантом; с 0 правильных (`isCorrect: true`); с 2 правильными вариантами; с непустым `answerKeyJson`.<br>2. Отправить `matching` с 1 парой или пустым ключом/значением.<br>3. Отправить `translation` с `answerKeyJson: "[]"` или непустым `options`.<br>4. Указать несуществующий тег в `tagCodes`. | 1–3. Возвращается `400 Bad Request` (`code: "validation_error"`).<br>4. Неизвестный код тега возвращает `404 Not Found` (`code: "topic_tag_not_found"`). | Проходит |
| `TC-ADM-LES-04` | Редактирование опубликованного урока во время активной попытки `[API-AUTO]` | 1. Студент начинает попытку (`POST /content/lessons/{lessonId}/attempts`) и отвечает на 1-е упражнение.<br>2. Админ обновляет теорию и текст/ответ 2-го упражнения через `PUT /admin/lessons/{lessonId}` и `PUT /admin/exercises/{exerciseId}`.<br>3. Студент завершает начатую попытку (`POST .../complete`). | Уже отправленные ответы (`ExerciseAttempt`) и прошлые завершённые попытки не переоцениваются и сохраняют свой снимок; новые попытки используют обновлённый контент. | Проходит |
| `TC-ADM-LES-05` | CRUD тегов, привязка к упражнению и влияние на `/progress/topics` `[API-AUTO]` | 1. Создать тег `{ "code": "travel_test", "name": "Путешествия" }` (`POST /admin/tags`).<br>2. Попытаться создать дубликат `code` -> проверить `409 tag_code_taken`.<br>3. Привязать `travel_test` к упражнению (`tagCodes: ["travel_test"]`), ответить на 5 упражнений с ошибками под студентом и вызвать `GET /api/v1/progress/topics`.<br>4. Попытаться удалить привязанный тег (`DELETE /admin/tags/{id}`), затем отвязать его и удалить. | 1. `201 Created`, `Location: /api/v1/admin/tags/{id}`.<br>2. Дубликат возвращает `409 tag_code_taken`.<br>3. Тег `travel_test` появляется в `GET /progress/topics` с рассчитанной точностью.<br>4. Удаление привязанного тега возвращает `409 content_in_use`; после отвязки — `204 No Content`. | Проходит |

---

## 4. Пользователи и роли (`/api/v1/admin/users`)

| ID | Сценарий | Шаги и тестовые данные | Ожидаемый результат | Статус |
| --- | --- | --- | --- | --- |
| `TC-ADM-USR-01` | Список пользователей, пагинация и пустая страница за пределами списка `[API-AUTO]` | 1. Вызвать `GET /api/v1/admin/users?page=1&pageSize=2`.<br>2. Вызвать `GET /api/v1/admin/users?page=999&pageSize=20`.<br>3. Вызвать с `page=0` и `pageSize=101`.<br>(Примечание: поиск и фильтрация по роли в `/admin/users` осознанно вынесены за рамки MVP согласно `docs/API_ADMIN.md` §14). | 1. `200 OK`, возвращаются до 2 записей (`createdAtUtc` по убыванию), `totalCount`, без чувствительных полей Identity (`passwordHash` и т.п.).<br>2. `200 OK` с `items: []` и реальным `totalCount` (не `404`).<br>3. `400 Bad Request` (`code: "validation_error"`). | Проходит |
| `TC-ADM-USR-02` | Смена роли (`Student` -> `Admin` и `Admin` -> `Student`) `[API-AUTO]` | 1. При наличии двух администраторов отправить `PATCH /api/v1/admin/users/{studentId}/role` с `{ "role": "Admin" }`.<br>2. Повторно отправить `{ "role": "Admin" }` (идемпотентность).<br>3. Отправить `{ "role": "Student" }` для второго администратора.<br>4. Отправить невалидное значение `{ "role": "Moderator" }`. | 1–3. Статус `200 OK`, роль атомарно обновляется через `UserManager` в транзакции.<br>4. Невалидная роль возвращает `400 Bad Request` (`code: "role_invalid"`). | Проходит |
| `TC-ADM-USR-03` | Защита от снятия роли с последнего администратора (`409 last_admin`) `[API-AUTO]` | 1. Оставить в системе ровно одного пользователя с ролью `Admin`.<br>2. Отправить `PATCH /api/v1/admin/users/{lastAdminId}/role` с `{ "role": "Student" }`. | Статус `409 Conflict`, `code: "last_admin"`. Единственный администратор сохраняет роль `Admin`. | Проходит |
| `TC-ADM-USR-04` | Доступ администратора к прогрессу пользователя и запрет для студента `[API-AUTO]` | 1. Под ролью `Admin` запросить данные пользователя `GET /api/v1/admin/users/{userId}` и статические/прогресс-эндпоинты (`/admin/stats/*`, `/progress`).<br>2. Под ролью `Student` попытаться вызвать `GET /api/v1/admin/users` и `GET /api/v1/admin/users/{otherUserId}`. | 1. `Admin` получает `200 OK`.<br>2. `Student` получает `403 forbidden` на все `/admin/users*` маршруты. | Проходит |

---

## 5. Статистика (`/api/v1/admin/stats/*`)

| ID | Сценарий | Шаги и тестовые данные | Ожидаемый результат | Статус |
| --- | --- | --- | --- | --- |
| `TC-ADM-STAT-01` | Обзор статистики `GET /api/v1/admin/stats/overview` на реальных данных `[API-AUTO]` | 1. Создать 2 студентов: Студент 1 начал и завершил 2 урока сегодня; Студент 2 только ответил на 1 упражнение без завершения урока.<br>2. Вызвать `GET /api/v1/admin/stats/overview`. | Статус `200 OK`. Цифры точно совпадают с ручным подсчётом: `activeToday = 2` (учитываются как завершённые уроки, так и отдельные ответы), `completedLessonsToday = 2` (считаются завершённые попытки, включая повторные), `totalUsers` включает всех зарегистрированных. | Проходит |
| `TC-ADM-STAT-02` | Статистика по урокам и частым ошибкам с проверкой `limit` `[API-AUTO]` | 1. На небольшой выборке попыток вручную посчитать `startedCount`, `completedCount`, `passedCount`, `averageScore` (округление вниз) и `incorrectCount` по тегам.<br>2. Вызвать `GET /api/v1/admin/stats/lessons?limit=20` и `GET /api/v1/admin/stats/errors?limit=20`.<br>3. Проверить пустую БД (без попыток) и невалидные границы `limit=0`, `limit=101`. | 1–2. Все агрегаты и сортировка (`completedCount` убыв. для уроков; `incorrectCount` убыв. для тегов) совпадают с ручным расчётом.<br>3. На пустых данных возвращается `200 { "items": [] }` (не `404`); для `limit=0` и `101` — `400 validation_error`.<br>(Примечание: произвольные параметры `from`/`to` в MVP не используются — окна «сегодня / 7 / 30 дней» фиксированы контрактом §9). | Проходит |

---

## 6. Регрессия прогресса и XP при снятии публикации и удалении контента

| ID | Сценарий | Шаги и тестовые данные | Ожидаемый результат | Статус |
| --- | --- | --- | --- | --- |
| `TC-ADM-REG-01` | Сохранение XP, уровня, стрика и SRS после снятия курса с публикации `[API-AUTO]` | 1. Студент проходит опубликованный курс на 100% (`totalXp = 60`, `level = 1`, `streak.current = 1`, создана карточка SRS).<br>2. Админ снимает курс с публикации (`PATCH /admin/courses/{courseId}/publication` `{ "isPublished": false }`).<br>3. Проверить `GET /api/v1/progress`, `GET /api/v1/progress/summary`, `GET /api/v1/progress/achievements`, `GET /api/v1/srs/due` и `GET /api/v1/admin/stats/lessons`. | `totalXp = 60`, `level`, `streak.current = 1`, полученные достижения и SRS-карточка студента полностью сохраняются и не обнуляются; в `/admin/stats/lessons` урок остаётся с флагом `courseIsPublished: false`. | Проходит |
| `TC-ADM-REG-02` | Сохранение прогресса и XP после удаления неиспользуемого контента `[API-AUTO]` | 1. Студент завершил Урок 1 (`totalXp = 60`).<br>2. Админ создаёт в том же курсе пустой Урок 2 (без попыток) и удаляет его (`DELETE /admin/lessons/{lesson2Id}`).<br>3. Проверить `GET /api/v1/progress` и `GET /api/v1/progress/summary`. | Урок 2 удаляется (`204 No Content`), а завершённый Урок 1, `totalXp = 60` и статистика прохождений студента остаются без изменений. | Проходит |

---

## 7. UI-проверки админ-панели (Этап 6)

| ID | Сценарий | Шаги и ожидаемый результат | Статус |
| --- | --- | --- | --- |
| `TC-ADM-UI-01` | Защита админских маршрутов UI (`/admin/*`) от гостя и студента | Попытаться открыть `/admin` и вложенные разделы без авторизации и под ролью `Student` — происходит редирект на вход или отображение экрана «Недостаточно прав». | Заблокирован (UI админ-панели этапа 6 ещё не начат, см. `docs/TEAM_PLAN.md` §5) |
| `TC-ADM-UI-02` | Визуальный редактор курсов, модулей, уроков, упражнений и публикация | Создать курс, модуль, урок и упражнения через UI админки, опубликовать курс и убедиться, что он появился в `/courses`. | Заблокирован (UI админ-панели этапа 6 ещё не начат, см. `docs/TEAM_PLAN.md` §5) |
| `TC-ADM-UI-03` | Управление ролями пользователей и защита последнего администратора в UI | Открыть список пользователей, переключить роль `Student` -> `Admin` и убедиться в корректном сообщении при попытке снять роль с последнего `Admin`. | Заблокирован (UI админ-панели этапа 6 ещё не начат, см. `docs/TEAM_PLAN.md` §5) |
| `TC-ADM-UI-04` | Дашборд статистики (активность, уроки, частые ошибки) | Открыть экран статистики в админке и сверить отображаемые карточки и таблицы с ответами `/api/v1/admin/stats/*`. | Заблокирован (UI админ-панели этапа 6 ещё не начат, см. `docs/TEAM_PLAN.md` §5) |
