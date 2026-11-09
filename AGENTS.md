# Контекст проекта FourLingo (для агентов)

## Что это

FourLingo — веб-платформа для изучения английского языка русскоязычной аудиторией (старт с A1–A2). Отличие от Duolingo: ИИ-собеседник, персонализация (SRS + рекомендации по ошибкам), контроль знаний и академический прогресс в связке с геймификацией.

Полное описание: `docs/PROJECT.md`. План команды: `docs/TEAM_PLAN.md`. Процесс и Git: `docs/GIT_GUIDE.md`.

## Стек

- Backend: C# / .NET 10, ASP.NET Core Web API, EF Core, SQLite, ASP.NET Identity + JWT.
- Frontend: Blazor WebAssembly, Razor Components, Tailwind CSS; состояние через DI (Scoped/Singleton).
- AI: `IConversationService`, mock в MVP, OpenAI позже через `Microsoft.Extensions.AI`.
- Тесты: xUnit, bUnit, Playwright.
- Инфраструктура: Docker Compose, GitHub Actions, бесплатные тарифы.

## Архитектура

Модульный монолит: `Api → Application → Domain`, `Infrastructure → Application/Domain`.
Планируемая структура — в `README.md` и `docs/PROJECT.md`.

## Правила работы

- `main` защищена; только через PR, squash-merge, 1 approval.
- Ветки: `feature/<issue>-<name>`, `fix/...`, `docs/...`, `test/...`, `chore/...`.
- Conventional Commits: `feat(scope): ...`.
- Задачи — GitHub Issues + Projects, milestone = лабораторная/этап MVP.
- Методология: Kanban (`Backlog → Ready → In Progress → Review → Testing → Done`).

## Правила кода

- Domain не зависит от инфраструктуры.
- Бизнес-логика — в Application/Domain, не в контроллерах.
- Валидация — FluentValidation; ошибки API — ProblemDetails.
- Секреты не коммитить: user-secrets / env / GitHub Secrets.
- Любая новая логика сопровождается тестами.

## Команды (появятся после M0)

- Backend: `dotnet build`, `dotnet test`, `dotnet run --project backend/src/FourLingo.Api`
- Frontend (Blazor): `dotnet build frontend/FourLingo.Web`, `dotnet run --project frontend/FourLingo.Web`
- Tailwind CSS: `npm install`, `npm run build:css` (после настройки сборки)
- Инфраструктура: `docker compose up -d`

## Текущее состояние

M0: репозиторий инициализирован, документация синхронизирована (Blazor, SQLite), добавлен план команды. Каркас приложения ещё не создан.
