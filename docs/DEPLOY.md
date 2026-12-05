# Деплой FourLingo MVP (Railway, бесплатный тариф)

Документ описывает развёртывание демо-MVP из этого репозитория на бесплатном тарифе
Railway: два контейнера (API и Blazor Web), SQLite на постоянном диске, production-секреты
только через переменные окружения.

**Статус:** инструкция подготовлена в PR к #148. Публичный URL и результаты smoke-проверки
появляются здесь только после реального деплоя — заранее они не выдумываются.

## Почему Railway

| Критерий | Railway Free | Fly.io Free |
| --- | --- | --- |
| Карта при регистрации | не нужна | нужна |
| Постоянный диск | 0,5 ГБ, один volume | есть, но платно сверх лимита |
| Публичный HTTPS-домен | `*.up.railway.app` из коробки | нужен `fly certs` / `fly ips` |
| Git-деплой | из GitHub, без CLI | через `flyctl deploy` |
| Стоимость | $0, лимит использования | нет бесплатного тарифа для новых аккаунтов |

Ограничения, с которыми мирится демо: сервис засыпает через 5–10 минут без исходящего
трафика и просыпается на следующий запрос (первый запрос после сна — холодный старт),
кредит $1–5 в месяц, 0,5 ГБ диска, один volume, нет custom domain. Горизонтального
масштабирования нет: SQLite и volume привязаны к одному инстансу.

## Архитектура

```
Интернет ──HTTPS──> fourlingo-web (nginx, статика Blazor WASM)
                         │  /api/, /health, /swagger
                         ▼  приватная сеть Railway
                    fourlingo-api (.NET 10)
                         │  /data/fourlingo.db (volume fourlingo-data)
```

- Браузер всегда общается с тем же origin, что и страница: nginx проксирует API.
  Поэтому `ApiBaseUrl` остаётся относительным (`/`), CORS для обычных запросов не нужен.
- API всё равно получает allow-list `Cors__AllowedOrigins__0` — на случай прямого
  обращения к API и для Swagger.
- Обновление схемы БД выполняется на старте (`Database__MigrateOnStartup=true`),
  WAL включается на каждом старте. Оба сидера идемпотентны.

## Переменные окружения

Секреты задаются **только** в Railway Variables / локальном `.env`, в репозиторий не
попадают. На Railway файл `.env` не нужен — переменные вводятся в
Settings → Variables (или `railway variables --set "KEY=VALUE" --service fourlingo-api`).

### Сервис `fourlingo-api` (обязательные)

| Переменная | Значение | Комментарий |
| --- | --- | --- |
| `ASPNETCORE_ENVIRONMENT` | `Production` | Secure-cookies, строгий CORS, без dev-ключей |
| `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | `true` | реальный IP клиента из `X-Forwarded-For` для rate-limit (API стоит за nginx) |
| `Jwt__SigningKey` | случайные 48+ байт base64 | `openssl rand -base64 48`; **не** dev-ключ из `appsettings.Development.json` |
| `ConnectionStrings__Default` | `Data Source=/data/fourlingo.db;Default Timeout=30` | путь на volume |
| `Database__MigrateOnStartup` | `true` | миграции на старте |
| `Database__SeedOnStartup` | `true` | роли и демо-контент (идемпотентно) |
| `Cors__AllowedOrigins__0` | `https://<web-домен>` | точный origin web-сервиса, без слэша на конце |
| `Frontend__BaseUrl` | `https://<web-домен>` | ссылки подтверждения почты и сброса пароля |

### Сервис `fourlingo-api` (необязательные)

| Переменная | Значение по умолчанию | Комментарий |
| --- | --- | --- |
| `Swagger__Enabled` | `false` | `true` только для демо-инстанса |
| `Ai__Provider` | `Mock` | `Mock` не требует ключа и не тратит квоту |
| `Ai__OpenRouter__ApiKey` | пусто | собственный ключ OpenRouter; public demo-ключ из репозитория не используется |
| `Ai__OpenRouter__Model` | `nvidia/nemotron-3.5-lightning:free` | |
| `Ai__OpenRouter__DailyRequestLimit` | `30` | дневная квота на инстанс |
| `Ai__OpenRouter__MaxOutputTokens` | `800` | |

### Сервис `fourlingo-web`

| Переменная | Значение | Комментарий |
| --- | --- | --- |
| `API_UPSTREAM` | `http://fourlingo-api.railway.internal:8080` | приватный DNS Railway, подставляется в nginx |

`PORT` Railway задаёт сам (по умолчанию 8080), контейнеры слушают именно его; target port
публичного домена должен совпадать со значением `PORT`.

## Первичный деплой

Предварительно: аккаунт Railway (вход через GitHub), установленный и авторизованный
Railway CLI (`npm i -g @railway/cli`, `railway login`) — либо всё то же самое в веб-UI.

1. Форк/клон репозитория и переключение на `main` после мержа PR.
2. Создать проект: `railway init` (Free plan, один проект).
3. Создать API-сервис из репозитория:
   - `railway add --service fourlingo-api --repo <owner>/<repo>`;
   - Settings → Source → Root Directory: `backend`;
   - Builder: Dockerfile (путь уже задан в `backend/railway.json`);
   - Variables: заполнить обязательные переменные из таблицы, `Jwt__SigningKey`
     сгенерировать заново;
   - Volumes → New Volume, mount path `/data`;
   - Settings → Networking → Generate Domain; target port — значение `PORT` (обычно 8080),
     записать `https://<api-домен>`.
4. Создать web-сервис:
   - `railway add --service fourlingo-web --repo <owner>/<repo>`;
   - Root Directory: `frontend`, Builder: Dockerfile (`frontend/railway.json`);
   - Variables: `API_UPSTREAM=http://fourlingo-api.railway.internal:8080`;
   - Generate Domain, target port — значение `PORT`; полученный `https://<web-домен>`
     прописать в API как `Cors__AllowedOrigins__0` и `Frontend__BaseUrl`.
5. Дождаться обоих деплоев (Build → Deploy), открыть `https://<web-домен>/health`.

### Что остаётся за владельцем аккаунта

- регистрация/вход в Railway и привязка репозитория;
- генерация и ввод `Jwt__SigningKey`, ключа OpenRouter (если нужен живой ИИ);
- создание volume и доменов;
- собственно запуск smoke-проверки и фиксация URL в issue #148.

## Smoke-проверка (после деплоя)

1. `GET https://<web-домен>/health` → `200`, тело `Healthy`.
2. `https://<web-домен>/swagger` открывает Swagger UI (при `Swagger__Enabled=true`).
3. Регистрация → ссылка подтверждения берётся из логов API (Deployments → Logs) →
   вход → `/courses` → урок → XP на `/progress`.
4. `/chat` отвечает в режиме Mock (пока `Ai__Provider=Mock`).
5. `/admin/stats` доступен под `Admin`, `Student` получает «Недостаточно прав».
6. Перезапуск API-сервиса (Deployments → Restart) → вход тем же пользователем →
   прогресс на месте; файл `/data/fourlingo.db` существует.

Проверки повторяются на каждом релизе, результат — комментарием в PR/issue.

## Обновление

```powershell
git switch main
git pull
railway up ./backend --service fourlingo-api
railway up ./frontend --service fourlingo-web
```

Или push в `main` при подключённом автодеплое сервиса (Root Directory уже задан в
настройках сервиса). Миграции применяются на старте; перед обновлением с изменением схемы
скачайте копию БД (см. ниже). Откат — Deployments → выбрать предыдущий успешный деплой →
Redeploy.

## Логи и диагностика

- Railway → сервис → Deployments → Logs (build и runtime).
- Ссылки подтверждения почты и сброса пароля пишутся в лог (`LogEmailSender`).
- `/health` — единственный публичный health-эндпоинт; 502 от nginx означает, что API
  не поднялся — смотрите его логи.

## Данные и резервные копии

- SQLite: `/data/fourlingo.db` (+ `-wal`, `-shm`) на volume, смонтированном в `/data`
  (в compose это том `fourlingo-data`).
- Volume переживает рестарты и редеплои; удаление сервиса/volume — нет.
- Копия перед рискованным обновлением:

```powershell
railway ssh --service fourlingo-api
# внутри контейнера:
sqlite3 /data/fourlingo.db ".backup '/data/backup.db'"
```

Затем скачать файл через `railway ssh` (`base64 /data/backup.db`) или смонтировать volume
локально. Полноценный бэкап-пайплайн и миграция на Postgres — вне рамок MVP.

## Лимиты бесплатного тарифа

- 1 проект, до 3 сервисов, 1 volume 0,5 ГБ, 1 bucket;
- $1 кредита в месяц (новым аккаунтам — trial $5 на 30 дней); при исчерпании сервисы
  останавливаются до следующего цикла, volume сохраняется;
- сон через 5–10 минут без исходящего трафика, холодный старт на следующем запросе;
- нет custom domain и выбора региона;
- один инстанс: SQLite не масштабируется горизонтально.

## Локальная проверка production-сборки

```powershell
Copy-Item .env.example .env
# заполнить JWT_SIGNING_KEY:
#   openssl rand -base64 48
# или PowerShell:
#   [Convert]::ToBase64String((1..48 | ForEach-Object { Get-Random -Maximum 256 }))
docker compose up --build
```

- Web: `http://localhost:8081`, API напрямую: `http://localhost:8080`.
- `docker compose down` останавливает контейнеры, volume сохраняется;
  `docker compose down -v` удаляет и данные.

## Безопасность

- `Jwt__SigningKey` — уникальный для каждого окружения, не из репозитория.
- `Ai__Provider=Mock` по умолчанию: без ключа чат работает на заглушке, квота не тратится.
- Публичный demo-ключ OpenRouter в `appsettings.Development.json` намеренно оставлен
  только для Development.
- Swagger выключен в production, включается точечно на демо.
- `.env` и `appsettings.*.local.json` в `.gitignore`.
