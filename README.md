# FourLingo

Интерактивная веб-платформа для изучения английского языка. FourLingo сочетает академический подход (CEFR, контроль знаний, интервальные повторения) с мотивацией через геймификацию и ИИ-собеседника.

> Статус: этапы 1–6 завершены (backend, UI и E2E; в Development подключён demo-ключ OpenRouter с общим лимитом 30 запросов/сутки, PR #143). Открыты auth-тесты (#55), инфраструктурная #126, техдолг #134, главный экран `/` (#147) и деплой MVP (#148).

## Чем отличаемся от Duolingo

- **ИИ-собеседник** — диалоги на английском с разбором ответов и персональными рекомендациями.
- **Персонализация** — адаптивные повторения (SRS) и рекомендации на основе ошибок.
- **Контроль знаний** — прозрачная аналитика прогресса, а не только «очки».
- **Академичность + игра** — уровни CEFR, тесты и понятная траектория обучения.
- **Фокус на русскоязычной аудитории**, начинающей с A1.

## Стек

| Слой | Технологии |
| --- | --- |
| Backend | C# / .NET 10, ASP.NET Core Web API, EF Core, SQLite |
| Auth | ASP.NET Core Identity, JWT (access + refresh), подтверждение почты |
| Frontend | Blazor WebAssembly, Razor Components, Tailwind CSS |
| AI | Абстракция `IConversationService`: mock по умолчанию, реальный OpenRouter через `Microsoft.Extensions.AI` (`Ai:Provider=OpenRouter`) |
| Тесты | xUnit, bUnit, Playwright |
| Инфраструктура | Docker Compose, GitHub Actions, бесплатные тарифы хостинга |

## Структура репозитория

```
backend/
  FourLingo.slnx
  Directory.Build.props
  src/FourLingo.Api
  src/FourLingo.Domain
  src/FourLingo.Application
  src/FourLingo.Infrastructure
  tests/FourLingo.UnitTests
  tests/FourLingo.IntegrationTests
frontend/
  FourLingo.UI/            # UI-kit: компоненты, стили
  FourLingo.UI.Showcase/   # витрина UI-kit
  FourLingo.UI.Tests/      # bUnit-тесты компонентов
  FourLingo.Web/           # Blazor-приложение
    Components/
    Pages/
    Services/
    Layout/
  FourLingo.Web.Tests/     # тесты приложения
  scripts/                 # npm-скрипты (Tailwind, contrast)
  package.json
docs/
.github/
docker-compose.yml
```

## Документация

- [Описание проекта и требования MVP](docs/PROJECT.md)
- [План команды и 6 этапов](docs/TEAM_PLAN.md)
- [План срезов бэкенда и статус](docs/BACKEND_SLICES.md)
- [Тест-стратегия](docs/TEST_STRATEGY.md)
- [Контракт API аутентификации](docs/API_AUTH.md)
- [Контракт API учебного контента](docs/API_CONTENT.md)
- [Контракт API прогресса и геймификации](docs/API_PROGRESS.md)
- [Контракт API персонализации и ИИ](docs/API_PERSONALIZATION.md)
- [Контракт API админ-панели](docs/API_ADMIN.md)
- [Тест-кейсы и матрица прав этапа 2](docs/AUTH_TEST_CASES.md)
- [Тест-кейсы каталога и урока (этап 3)](docs/CONTENT_TEST_CASES.md)
- [Тест-кейсы прогресса и геймификации (этап 4)](docs/PROGRESS_TEST_CASES.md)
- [Тест-кейсы персонализации и ИИ (этап 5)](docs/PERSONALIZATION_TEST_CASES.md)
- [Тест-кейсы админ-панели (этап 6)](docs/ADMIN_TEST_CASES.md)
- [Гайд по Git и командной работе](docs/GIT_GUIDE.md)
- [Деплой MVP на бесплатном тарифе](docs/DEPLOY.md)

## Команда

| Роль | Человек |
| --- | --- |
| Тим лид / Backend | Максим Жданович |
| Frontend | Анна Хвайницкая |
| Frontend | Анастасия Гайдис |
| QA | Анна Сухая |

## Быстрый старт

Требования: .NET SDK 10.0.4xx.

### Backend

```powershell
dotnet restore backend/FourLingo.slnx
dotnet run --project backend/src/FourLingo.Api
```

В Development уже заданы dev-ключ JWT и demo-ключ OpenRouter в `appsettings.Development.json`, поэтому для локального запуска user-secrets не нужны. Для production секреты задаются через user-secrets/переменные окружения, как описано в [docs/GIT_GUIDE.md](docs/GIT_GUIDE.md), раздел 2.5.

ИИ-собеседник в Development сразу работает через OpenRouter. Это **публичный demo-ключ** с общим лимитом **30 запросов в сутки на всех**; он не предназначен для production. Если нужно больше или свой аккаунт:

```powershell
dotnet user-secrets set "Ai:OpenRouter:ApiKey" "sk-or-..." --project backend/src/FourLingo.Api
```

Модель по умолчанию — `nvidia/nemotron-3.5-lightning:free`. Free-модели могут тратить весь completion-бюджет на скрытый reasoning, поэтому провайдер отправляет `reasoning_effort = none`, а `MaxOutputTokens` по умолчанию 800. При `Ai:Provider=Mock` приложение работает без сети.

- API: `http://localhost:5182`
- Swagger: `http://localhost:5182/swagger`
- Health: `http://localhost:5182/health`

SQLite-файл создаётся автоматически при запуске в Development. Путь задаётся в `ConnectionStrings:Default` в `appsettings.json`.

### Тесты

```powershell
dotnet test backend/FourLingo.slnx
```

### Docker

```powershell
docker compose up --build
```

API будет доступен на `http://localhost:8080`, база — в volume `fourlingo-data`.

### Frontend

```powershell
dotnet run --project frontend/FourLingo.Web
npm install
npm run build:css
```
