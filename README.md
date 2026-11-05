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
| Backend | C# / .NET 10, ASP.NET Core Web API, EF Core, PostgreSQL |
| Auth | ASP.NET Core Identity, JWT (access + refresh), подтверждение почты |
| Frontend | React + TypeScript + Vite, Tailwind CSS, TanStack Query |
| AI | Абстракция `IConversationService`: mock в MVP, OpenAI позже |
| Тесты | xUnit, Vitest, React Testing Library, Playwright |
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
docs/
.github/
docker-compose.yml
```

## Документация

- [Описание проекта и требования MVP](docs/PROJECT.md)
- [Гайд по Git и командной работе](docs/GIT_GUIDE.md)

## Команда

| Роль | Человек |
| --- | --- |
| Тим лид / Backend | 1JOFFREY1 |
| Frontend | — |
| Frontend | — |
| QA | — |

## Быстрый старт

Появится после создания каркаса приложения (см. milestone M0 в `docs/PROJECT.md`).
