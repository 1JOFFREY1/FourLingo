# Презентация о командной работе

`FourLingo-командная-работа.pptx` – 12 слайдов о проекте, ролях, методологии, процессе и результате. В каждом слайде есть заметки для выступления.

## Состав

| Слайд | Тема |
| --- | --- |
| 1 | Титул: команда, ключевые цифры |
| 2 | Проект FourLingo |
| 3 | Команда и роли |
| 4 | Kanban + GitHub Flow |
| 5 | Шесть этапов и 66 задач |
| 6 | Путь от issue до main |
| 7 | Ревью и качество |
| 8 | Вклад участников |
| 9 | Практики совместной работы |
| 10 | Риски и решения |
| 11 | Результат |
| 12 | Выводы |

## Источники

- `docs/TEAM_PLAN.md` – этапы, матрица участия, риски, Definition of Done.
- `docs/GIT_GUIDE.md` – ветки, PR, squash-merge.
- GitHub: 85 merged PR, 131 review, 66 issues (65 closed), 320 успешных CI из 356.
- `dotnet test` – 804 теста.
- Скриншоты: PR #152, Actions, Milestones, Issues, экраны `/progress` и `/courses`.

Данные зафиксированы на 7 декабря 2026.

## Пересборка

Нужен Node.js и `pptxgenjs`:

```powershell
npm install pptxgenjs --prefix docs/presentation
node docs/presentation/build.js
```

`build.js` использует изображения из `assets/`. Итоговый файл перезаписывается рядом со скриптом.

## Памятки

`memo/index.html` – краткие памятки для четырёх участников: кто какие слайды ведёт и что важно сказать. Открывать в браузере, есть кнопка печати.

Пересборка HTML из Markdown:

```powershell
npm install marked --prefix docs/presentation
node docs/presentation/memo/build-memo.js
```

## Просмотр

- `FourLingo-командная-работа.pptx` – для редактирования и показа.
- `FourLingo-командная-работа.pdf` – для быстрого просмотра и печати.
