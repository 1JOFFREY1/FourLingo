# Контракт API авторизации (этап 2)

Статус: черновик, версия 1. Документ фиксирует поведение API до начала реализации.
Связанные документы: `docs/PROJECT.md`, `docs/TEAM_PLAN.md`, `docs/TEST_STRATEGY.md`.

## 1. Общие правила

- Базовый путь: `/api/v1`.
- Формат: JSON, `camelCase`.
- Аутентификация: `Authorization: Bearer <access_token>`.
- Ошибки: `application/problem+json` (`ProblemDetails`).
- Даты: ISO 8601 UTC.
- Идентификаторы пользователя: GUID.

## 2. Роли

| Роль | Где хранится | Доступ |
| --- | --- | --- |
| `Guest` | Не хранится | Только публичные эндпоинты |
| `Student` | ASP.NET Identity | Учебные эндпоинты, профиль |
| `Admin` | ASP.NET Identity | Всё, включая админ-панель |

`Guest` — это отсутствие аутентификации, а не запись в БД. При регистрации пользователь получает роль `Student`.
Роли `Student` и `Admin` создаются при инициализации БД.

## 3. Токены и cookie

### Access token

- JWT, подпись HMAC-SHA256.
- Время жизни: 15 минут.
- Claims: `sub` (id), `email`, `role`, `jti`, `iat`, `exp`.
- Передаётся в заголовке `Authorization: Bearer <token>`.
- В БД не хранится.

### Refresh token

- Непрозрачная строка: 32 случайных байта, `base64url`.
- Время жизни: 7 дней.
- В БД хранится только SHA-256 хеш.
- Один активный refresh на сессию. При обновлении старый отзывается, выдаётся новый (ротация).
- Повторное использование отозванного токена отзывает всю цепочку сессии.
- Передаётся только через cookie.

### Cookie

| Параметр | Значение |
| --- | --- |
| Имя | `refresh_token` |
| `HttpOnly` | да |
| `Secure` | да вне `Development`; локальная отладка по HTTP — только в `Development` |
| `SameSite` | `Lax` |
| `Path` | `/api/v1/auth` |
| `Max-Age` | 604800 (7 дней) |

Для приёма cookie с фронтенда CORS должен быть настроен с `AllowCredentials` и конкретным origin из конфигурации. `AllowAnyOrigin` не использовать.

## 4. Эндпоинты

| Метод | Путь | Доступ | Успех | Основные ошибки |
| --- | --- | --- | --- | --- |
| POST | `/api/v1/auth/register` | Guest | 201 | 400, 409, 429 |
| POST | `/api/v1/auth/confirm-email` | Guest | 204 | 400 |
| POST | `/api/v1/auth/resend-confirmation` | Guest | 202 | 429 |
| POST | `/api/v1/auth/login` | Guest | 200 | 400, 401, 403, 423, 429 |
| POST | `/api/v1/auth/refresh` | Guest (cookie) | 200 | 401 |
| POST | `/api/v1/auth/logout` | Student/Admin | 204 | 401 |
| POST | `/api/v1/auth/forgot-password` | Guest | 202 | 429 |
| POST | `/api/v1/auth/reset-password` | Guest | 204 | 400 |
| GET | `/api/v1/users/me` | Student/Admin | 200 | 401 |
| PATCH | `/api/v1/users/me` | Student/Admin | 200 | 400, 401 |

### 4.1. Регистрация

`POST /api/v1/auth/register`

```json
{
  "email": "student@example.com",
  "password": "Passw0rd123",
  "displayName": "Анна"
}
```

Ответ `201 Created`:

```json
{
  "userId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "email": "student@example.com",
  "requiresEmailConfirmation": true
}
```

Поведение:
- Создаёт пользователя с ролью `Student`.
- Отправляет письмо подтверждения. В development письмо пишется в лог.
- Пароль хранится только в виде хеша Identity.
- Email приводится к нижнему регистру и обрезается по краям.

Ошибки:
- `400` — невалидные поля.
- `409` — `email_taken`.
- `429` — превышен лимит регистраций.
- `502` — `email_send_failed`.

### 4.2. Подтверждение email

`POST /api/v1/auth/confirm-email`

```json
{
  "userId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "token": "CfDJ8..."
}
```

Ответ `204 No Content`.

Ошибки:
- `400` — `invalid_token`, `expired_token`.

Ссылка в письме ведёт на страницу фронтенда `/confirm-email?userId=...&token=...`, страница вызывает этот эндпоинт.

### 4.3. Повторная отправка подтверждения

`POST /api/v1/auth/resend-confirmation`

```json
{ "email": "student@example.com" }
```

Ответ `202 Accepted` всегда, независимо от существования адреса (защита от перебора).

### 4.4. Вход

`POST /api/v1/auth/login`

```json
{
  "email": "student@example.com",
  "password": "Passw0rd123"
}
```

Ответ `200 OK`:

```json
{
  "accessToken": "eyJ...",
  "tokenType": "Bearer",
  "expiresIn": 900,
  "user": {
    "id": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
    "email": "student@example.com",
    "displayName": "Анна",
    "roles": ["Student"],
    "emailConfirmed": true
  }
}
```

Заголовок ответа:

```
Set-Cookie: refresh_token=<token>; HttpOnly; Path=/api/v1/auth; SameSite=Lax; Max-Age=604800
```

Поведение:
- Неподтверждённый email не пускает в систему.
- Одинаковый ответ на неверный email и неверный пароль.

Ошибки:
- `400` — невалидные поля.
- `401` — `invalid_credentials`.
- `403` — `email_not_confirmed`.
- `423` — `account_locked`.
- `429` — `too_many_requests`.

### 4.5. Обновление токена

`POST /api/v1/auth/refresh`

Тело пустое, refresh берётся из cookie.

Ответ `200 OK`:

```json
{
  "accessToken": "eyJ...",
  "tokenType": "Bearer",
  "expiresIn": 900
}
```

Ответ содержит новый `Set-Cookie` с ротированным refresh.

Ошибки:
- `401` — `invalid_refresh_token`, `refresh_token_expired`, `refresh_token_reused`.

### 4.6. Выход

`POST /api/v1/auth/logout`

Требует access token. Отзывает текущий refresh, очищает cookie.

Ответ `204 No Content`:

```
Set-Cookie: refresh_token=; HttpOnly; Path=/api/v1/auth; SameSite=Lax; Max-Age=0
```

### 4.7. Восстановление пароля

`POST /api/v1/auth/forgot-password`

```json
{ "email": "student@example.com" }
```

Ответ `202 Accepted` всегда, чтобы не раскрывать наличие аккаунта.
Ссылка в письме ведёт на `/reset-password?email=...&token=...` на `Frontend:BaseUrl`.

`POST /api/v1/auth/reset-password`

```json
{
  "email": "student@example.com",
  "token": "CfDJ8...",
  "newPassword": "NewPassw0rd"
}
```

Ответ `204 No Content`. После сброса все refresh-токены пользователя отзываются.
Ссылка действует 1 час.

Ошибки:
- `400` — `invalid_token`, `expired_token`, `weak_password`.

### 4.8. Профиль

`GET /api/v1/users/me`

Ответ `200 OK`:

```json
{
  "id": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "email": "student@example.com",
  "displayName": "Анна",
  "roles": ["Student"],
  "timeZone": "Europe/Minsk",
  "dailyGoalXp": 50,
  "level": 1,
  "emailConfirmed": true,
  "createdAt": "2026-11-13T10:00:00Z"
}
```

`PATCH /api/v1/users/me`

```json
{
  "displayName": "Анна Х.",
  "timeZone": "Europe/Minsk",
  "dailyGoalXp": 80,
  "level": 3
}
```

Все поля необязательные, но хотя бы одно должно быть передано.
Ответ `200 OK` — обновлённый профиль.
`level` — уровень CEFR: `1` = A1, `2` = A2, `3` = B1, `4` = B2, `5` = C1.

## 5. Валидация

| Поле | Правила |
| --- | --- |
| `email` | RFC 5322, до 256 символов, обязательное |
| `password` | 8–128 символов, минимум одна буква и одна цифра |
| `displayName` | 2–50 символов, обрезается по краям |
| `timeZone` | IANA, например `Europe/Minsk` |
| `dailyGoalXp` | 10–200, кратно 10 |
| `level` | 1–5 (A1–C1) |
| `token` | Непустая строка |

Валидация выполняется на клиенте и на сервере. Сервер — источник истины.

## 6. Формат ошибок

Все ошибки возвращаются в `ProblemDetails`:

```json
{
  "type": "https://httpstatuses.com/409",
  "title": "Conflict",
  "status": 409,
  "detail": "Пользователь с таким email уже существует.",
  "instance": "/api/v1/auth/register",
  "code": "email_taken",
  "traceId": "00-..."
}
```

Ошибки валидации дополнительно содержат `errors`:

```json
{
  "type": "https://httpstatuses.com/400",
  "title": "Validation failed",
  "status": 400,
  "code": "validation_error",
  "errors": {
    "password": ["Пароль должен содержать минимум одну цифру."]
  },
  "traceId": "00-..."
}
```

| Код | HTTP | Когда |
| --- | --- | --- |
| `validation_error` | 400 | Невалидные поля |
| `registration_failed` | 400 | Не удалось создать пользователя |
| `invalid_token` | 400 | Неверный токен подтверждения или сброса |
| `expired_token` | 400 | Истёк токен подтверждения или сброса |
| `weak_password` | 400 | Пароль не соответствует политике |
| `profile_update_failed` | 400 | Не удалось сохранить профиль |
| `invalid_credentials` | 401 | Неверный email или пароль |
| `invalid_refresh_token` | 401 | Refresh отсутствует или неизвестен |
| `refresh_token_expired` | 401 | Refresh истёк |
| `refresh_token_reused` | 401 | Повторно использован отозванный refresh |
| `user_not_found` | 401 | Пользователь из токена не найден |
| `email_not_confirmed` | 403 | Email не подтверждён |
| `email_taken` | 409 | Email уже занят |
| `account_locked` | 423 | Аккаунт заблокирован после неудачных входов |
| `too_many_requests` | 429 | Превышен лимит запросов |
| `email_send_failed` | 502 | Не удалось отправить письмо |

## 7. Rate limiting и блокировка

| Эндпоинт | Лимит | Ключ |
| --- | --- | --- |
| `login` | 5 запросов в минуту | IP + email |
| `register` | 3 запроса в час | IP |
| `forgot-password` | 3 запроса в час | IP + email |
| `resend-confirmation` | 3 запроса в час | IP + email |
| `refresh` | 30 запросов в минуту | IP + сессия |

При превышении — `429` и заголовок `Retry-After` в секундах.

Блокировка аккаунта: 5 неудачных входов подряд → блокировка на 15 минут → `423 account_locked`.
Успешный вход сбрасывает счётчик.

## 8. Email в development

- Письма не отправляются по SMTP.
- Ссылка подтверждения и ссылка сброса пишутся в лог.
- Базовый адрес фронтенда берётся из `Frontend:BaseUrl`.
- В production подключается SMTP через конфигурацию, секреты — в user-secrets или переменных окружения.

## 9. Сценарий целиком

1. `POST /auth/register` → пользователь создан, письмо в логе.
2. Пользователь открывает ссылку → страница фронтенда → `POST /auth/confirm-email`.
3. `POST /auth/login` → access token в теле, refresh в cookie.
4. Фронтенд хранит access token в памяти, не в `localStorage`.
5. При `401` фронтенд вызывает `POST /auth/refresh` → новый access и ротированный refresh.
6. `POST /auth/logout` → refresh отозван, cookie очищена.

## 10. Разбиение на срезы

| Срез | Содержание | Зависит от |
| --- | --- | --- |
| 2.1 | Этот документ | — |
| 2.2 | Группа `/api/v1`, базовый контроллер, тесты маршрутов | 2.1 |
| 2.3 | Регистрация, подтверждение email, resend | 2.2 |
| 2.4 | Вход, JWT, refresh, logout | 2.3 |
| 2.5 | Роли и политики доступа | 2.4 |
| 2.6 | Rate limiting и блокировка | 2.4 |
| 2.7 | Профиль `GET/PATCH /users/me` | 2.5 |
