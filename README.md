# FourLingo

Интерактивная веб-платформа для изучения английского языка. FourLingo сочетает академический подход (CEFR, контроль знаний, интервальные повторения) с мотивацией через геймификацию и ИИ-собеседника.

> Статус: M0 — каркас backend готов, frontend в разработке.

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
| AI | Абстракция `IConversationService`: mock в MVP, OpenAI позже через `Microsoft.Extensions.AI` |
| Тесты | xUnit, bUnit, Playwright |
| Инфраструктура | Docker Compose, GitHub Actions, бесплатные тарифы хостинга |

## Структура репозитория (план)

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
  FourLingo.Web/
    Components/
    Pages/
    Services/
    Layout/
docs/
.github/
docker-compose.yml
```

## Документация

- [Описание проекта и требования MVP](docs/PROJECT.md)
- [План команды и 6 этапов](docs/TEAM_PLAN.md)
- [Гайд по Git и командной работе](docs/GIT_GUIDE.md)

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

Blazor-проект появится после этапа 1 (зона Анны Х. и Анастасии).
