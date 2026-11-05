# Контекст проекта FourLingo (для агентов)

## Что это

FourLingo — веб-платформа для изучения английского языка русскоязычной аудиторией (старт с A1–A2). Отличие от Duolingo: ИИ-собеседник, персонализация (SRS + рекомендации по ошибкам), контроль знаний и академический прогресс в связке с геймификацией.

Полное описание: `docs/PROJECT.md`. Процесс и Git: `docs/GIT_GUIDE.md`.

## Стек

- Backend: C# / .NET 10, ASP.NET Core Web API, EF Core, PostgreSQL, ASP.NET Identity + JWT.
- Frontend: React + TypeScript + Vite, Tailwind CSS, TanStack Query, Zustand, React Router.
- AI: `IConversationService`, mock в MVP, OpenAI позже.
- Тесты: xUnit, Vitest/RTL, Playwright.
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
- Frontend: `npm install`, `npm run dev`, `npm run build`, `npm run lint`, `npm run test`
- Инфраструктура: `docker compose up -d`

## Текущее состояние

M0: репозиторий инициализирован, документация и шаблоны добавлены. Каркас приложения ещё не создан.
