# Контекст проекта FourLingo (для агентов)

## Что это

FourLingo — веб-платформа для изучения английского языка русскоязычной аудиторией (старт с A1–A2). Отличие от Duolingo: ИИ-собеседник, персонализация (SRS + рекомендации по ошибкам), контроль знаний и академический прогресс в связке с геймификацией.

Полное описание: `docs/PROJECT.md`. План команды: `docs/TEAM_PLAN.md`. Процесс и Git: `docs/GIT_GUIDE.md`.

## Стек

- Backend: C# / .NET 10, ASP.NET Core Web API, EF Core, SQLite, ASP.NET Identity + JWT.
- Frontend: Blazor WebAssembly, Razor Components, Tailwind CSS; состояние через DI (Scoped/Singleton).
- AI: `IConversationService`; `MockConversationService` по умолчанию, `OpenAiCompatibleConversationService` через бесплатный OpenRouter (`Ai:Provider=OpenRouter`) на `Microsoft.Extensions.AI`.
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
- Pre-push хук (защита от устаревшего `tailwind.css`): один раз выполнить `git config core.hooksPath .githooks`. Хук блокирует push с устаревшим CSS; срабатывает только при изменениях во `frontend/`, а без `node_modules` пропускает проверку.
- Инфраструктура: `docker compose up -d`
- Деплой и production-секреты: `docs/DEPLOY.md`

## Текущее состояние

- Этапы 1–2 завершены: каркас (solution, EF Core + SQLite, Identity-схема, Swagger, health-check, Docker, CI), UI-kit, аутентификация и профиль; QA auth закрыт (#20, #21).
- Этап 3 завершён: контент и уроки (#29–#36), каталог UI (#47), плеер и экран результата (#101/#105), компоненты упражнений (#115), E2E урока (#107).
- Этап 4 завершён: XP, уровни, стрик, дневная цель, достижения и аналитика (#66, PR #69–#72, #74, #75), дашборд `/progress` (#117), виджеты в профиле (PR #76), тест-кейсы (#112), E2E профиля и прогресса (#133).
- Этап 5 завершён: входной тест (#128), SRS и рекомендации (#84, PR #86/#87), чат `/chat` (#123, PR #88/#89), тест-кейсы (#116), E2E ИИ-чата (#131). Реальный ИИ-провайдер `Ai:Provider=OpenRouter` в Development использует общий demo-ключ из `appsettings.Development.json` с лимитом 30 запросов/сутки (PR #143).
- Этап 6 завершён: Admin API (#90–#94), UI курсов/модулей (#121), уроков/упражнений/тем (#127), пользователей/ролей (#129), статистики (#130), тест-кейсы (#120), E2E админ-панели (#132, PR #144).
- Открытые задачи: auth-тесты (#55), защита `tailwind.css` (#126), техдолг `LoadState<T>` (#134), главный экран `/` (#147), деплой MVP и production-секреты (#148).
- Инварианты: `main` защищена, только PR + 1 approval + squash-merge; ветки `feature/<issue>-<name>`, `fix/...`, `docs/...`, `test/...`, `chore/...`; UTF-8 без BOM, не менять переводы строк; генерируемый `frontend/FourLingo.UI/wwwroot/tailwind.css` пересобирать перед пушем (`cd frontend && npm run build:css`); секреты не коммитить.
- Подробно: `docs/TEAM_PLAN.md` §4–5, `docs/BACKEND_SLICES.md`.
