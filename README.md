# FourLingo

Интерактивная веб-платформа для изучения английского языка. FourLingo сочетает академический подход (CEFR, контроль знаний, интервальные повторения) с мотивацией через геймификацию и ИИ-собеседника.

> Статус: старт проекта. Идёт настройка репозитория и проектирование MVP.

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
  FourLingo.sln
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

Появится после создания каркаса приложения (см. milestone M0 в `docs/PROJECT.md`).
