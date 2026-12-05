# FourLingo — гайд по Git и командной работе

Документ для всей команды: тим лида, двух frontend-разработчиков и тестировщика. Читать целиком перед первым коммитом.

---

## 1. Как устроена работа

- Единственная долгоживущая ветка — `main`. Она всегда рабочая.
- Прямой push в `main` **запрещён** (защита ветки на GitHub).
- Каждая задача — отдельная короткоживущая ветка и Pull Request (PR).
- PR проходит ревью минимум одним участником и зелёный CI, после чего squash-merge в `main`.
- Задачи ведутся в GitHub Issues и на доске GitHub Projects.
- Milestone = этап MVP или новая лабораторная.

```
main ──●────────────●────────────●──────────▶
         \          / \          /
          ●──●──●  /   ●──●────●
        feature   PR   fix
```

---

## 2. Установка и первичная настройка

### 2.1 Установить

1. **Git:** https://git-scm.com/download/win (Git for Windows).
2. **IDE:** Visual Studio 2022+ / Rider — для backend и Blazor-фронтенда (VS Code — опционально).
3. **GitHub CLI (рекомендуется):** https://cli.github.com/

Проверка:

```powershell
git --version
gh --version
```

### 2.2 Настроить имя и почту

Почта должна совпадать с GitHub-аккаунтом.

```powershell
git config --global user.name "Ваше Имя"
git config --global user.email "you@example.com"
git config --global init.defaultBranch main
git config --global pull.rebase true
```

Проверить:

```powershell
git config --global --list
```

### 2.3 Аутентификация

**Вариант А — GitHub CLI (проще):**

```powershell
gh auth login
```

Выбрать `GitHub.com` → `HTTPS` → `Login with a web browser`.

**Вариант Б — Personal Access Token (PAT):**

1. GitHub → Settings → Developer settings → Personal access tokens → Fine-grained tokens.
2. Доступ только к репозиторию `FourLingo`, права: `Contents: Read and write`, `Pull requests: Read and write`.
3. При первом `git push` ввести токен вместо пароля (или сохранить в Windows Credential Manager).

> Никогда не вставляйте токен в файлы проекта и не коммитьте его.

### 2.4 Клонировать репозиторий

```powershell
git clone https://github.com/1JOFFREY1/FourLingo.git
cd FourLingo
```

Если репозиторий приватный, попросите тим лида добавить вас в collaborators.

### 2.5 Секреты локальной разработки (JWT)

Ключ подписи JWT (`Jwt:SigningKey`) в репозитории не хранится. Для локального запуска задайте его через user-secrets — файл лежит вне репозитория, в профиле пользователя:

```powershell
dotnet user-secrets set "Jwt:SigningKey" "<ключ минимум 32 байта>" --project backend/src/FourLingo.Api
```

Сгенерировать ключ можно так:

```powershell
[Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(48))
```

- User-secrets применяются только в Development и в git не попадают.
- Для Docker Compose переменная `JWT_SIGNING_KEY` берётся из окружения или из `.env` в корне репозитория (файл в `.gitignore`, образец — `.env.example`):

```powershell
$env:JWT_SIGNING_KEY = "<ключ минимум 32 байта>"
docker compose up --build
```

- В production ключ передаётся переменной окружения `Jwt__SigningKey` (GitHub Secrets или переменные хостинга). Без ключа приложение падает на старте с сообщением `Jwt:SigningKey is not configured.` — это ожидаемое поведение, а не ошибка сборки.

---

## 3. Базовые понятия

| Понятие | Значение |
| --- | --- |
| Repository | Папка проекта под контролем Git |
| Commit | Снимок изменений с сообщением |
| Branch | Отдельная линия разработки |
| Remote (`origin`) | Копия репозитория на GitHub |
| Fetch | Скачать изменения, не трогая рабочую копию |
| Pull | Fetch + влить изменения в текущую ветку |
| Push | Отправить свои коммиты на GitHub |
| PR | Запрос на слияние ветки в `main` |
| Merge | Слияние веток |
| Rebase | Перенос коммитов поверх другой ветки |
| Conflict | Git не смог автоматически объединить изменения |

---

## 4. Ежедневный рабочий цикл

### Шаг 1. Начать день с обновления `main`

```powershell
git switch main
git pull --ff-only
```

### Шаг 2. Взять задачу

- Найти issue на GitHub Projects, взять в работу (Assign yourself, статус `In Progress`).
- Номер issue нужен для названия ветки.

### Шаг 3. Создать ветку

```powershell
git switch -c feature/12-auth-register
```

Формат: `<тип>/<номер-issue>-<краткое-имя>`.

| Тип | Когда |
| --- | --- |
| `feature/` | Новая функциональность |
| `fix/` | Исправление бага |
| `refactor/` | Переработка без изменения поведения |
| `test/` | Тесты |
| `docs/` | Документация |
| `chore/` | Инфраструктура, зависимости, конфиги |

Примеры: `feature/24-lesson-progress`, `fix/31-streak-timezone`, `docs/40-api-guide`.

### Шаг 4. Работать маленькими коммитами

```powershell
git status                 # что изменено
git diff                   # что именно изменено
git add src/...            # добавить конкретные файлы (не всё подряд)
git commit -m "feat(auth): add registration endpoint"
```

Правила:

- Один коммит = одна логическая правка.
- Не коммитить `bin/`, `obj/`, `node_modules/`, `.env`, секреты.
- Перед коммитом проверять `git status`.
- Сообщения — по Conventional Commits (раздел 6).

### Шаг 5. Отправить ветку на GitHub

```powershell
git push -u origin feature/12-auth-register
```

`-u` нужен только при первом push ветки.

#### Защита от устаревшего `tailwind.css` (pre-push хук)

В репозитории есть `.githooks/pre-push`: перед push он пересобирает CSS (`npm run build:css` в `frontend/`) и блокирует push, если `frontend/FourLingo.UI/wwwroot/tailwind.css` не совпадает со свежей сборкой. Хук не перезаписывает файл сам — он только даёт понятное сообщение, чтобы не тратить круг ревью на версию CSS.

Один раз включить локально:

```powershell
git config core.hooksPath .githooks
```

Хук срабатывает только если в пуше есть изменения во `frontend/`; backend-only push он пропускает. Если `node_modules` не установлен, проверка тоже пропускается (CSS проверится в CI).

### Шаг 6. Открыть Pull Request

Через сайт GitHub или CLI:

```powershell
gh pr create --fill
```

В PR обязательно:

- Ссылка на issue: `Closes #12`.
- Что сделано и как проверить.
- Скриншоты для UI-изменений.
- Отметка, что тесты и линтеры пройдены.

### Шаг 7. Ревью и правки

- Ревьюер оставляет комментарии.
- Правки — новыми коммитами в ту же ветку.
- Отвечать на комментарии или вносить изменения; «Resolve conversation» после исправления.

### Шаг 8. Merge

- Merge делает автор после approval или тим лид (по договорённости).
- Используется **Squash and merge**.
- Ветка удаляется после merge.

### Шаг 9. Обновить локальный `main`

```powershell
git switch main
git pull --ff-only
git branch -d feature/12-auth-register   # удалить локальную ветку
```

---

## 5. Синхронизация с `main`

Делать минимум раз в день, если ветка живёт долго.

```powershell
git fetch origin
git switch feature/12-auth-register
git rebase origin/main
```

Если конфликтов нет — продолжить работу. Если есть — раздел 8.

> Rebase переписывает историю вашей ветки. После rebase push только с `--force-with-lease`:
>
> ```powershell
> git push --force-with-lease
> ```
>
> Никогда не делайте rebase/rebase-push в `main`.

---

## 6. Конвенция коммитов

Формат:

```
<тип>(<область>): <краткое описание>

[необязательное тело]

[необязательная ссылка: Closes #12]
```

Типы:

| Тип | Смысл |
| --- | --- |
| `feat` | Новая функциональность |
| `fix` | Исправление бага |
| `refactor` | Рефакторинг без изменения поведения |
| `test` | Тесты |
| `docs` | Документация |
| `chore` | Сборка, зависимости, CI, конфиги |
| `style` | Форматирование без логики |
| `perf` | Производительность |

Области: `auth`, `api`, `lesson`, `gamification`, `ai`, `admin`, `ui`, `infra`, `db`.

Примеры:

```
feat(auth): add email confirmation flow
fix(lesson): prevent duplicate answer submission
test(gamification): cover streak timezone edge case
docs(api): describe lesson endpoints
chore(ci): run frontend tests on pull requests
```

Плохие сообщения: `fix`, `update`, `changes`, `asdf`, `работает`.

---

## 7. Pull Request: правила

### Заголовок

Как у коммита: `feat(lesson): add lesson completion endpoint`.

### Описание

Шаблон подставится автоматически (`.github/pull_request_template.md`). Кратко:

- Что и зачем.
- Как проверить.
- Риски и миграции.
- `Closes #<issue>`.

### Размер

- До ~400 изменённых строк — комфортно для ревью.
- Большая задача дробится на несколько PR.

### Ревью

- Минимум 1 approval.
- Автор не аппрувит свой PR.
- Нельзя мержить с красным CI.
- Конфликты с `main` решает автор ветки.

### Чек-лист ревьюера

- [ ] Логика соответствует issue.
- [ ] Нет секретов и отладочного кода.
- [ ] Обработаны ошибки и граничные случаи.
- [ ] Есть тесты на новую логику.
- [ ] Нейминг и структура соответствуют проекту.
- [ ] Нет лишних файлов и форматирования «на весь файл».
- [ ] Для UI — проверена адаптивность и клавиатура.

---

## 8. Конфликты

Конфликт возникает, когда две ветки изменили одни и те же строки.

```powershell
git status
```

Git покажет файлы со статусом `both modified`. В файле появятся маркеры:

```
<<<<<<< HEAD
ваш вариант
=======
вариант из main
>>>>>>> origin/main
```

Порядок действий:

1. Открыть файл, оставить корректный итоговый код, удалить маркеры.
2. Проверить, что проект собирается и тесты проходят.
3. Добавить файлы и завершить операцию:

```powershell
git add .
git rebase --continue     # если был rebase
# или
git commit               # если был merge
```

Если стало хуже:

```powershell
git rebase --abort
# или
git merge --abort
```

Правило: **не удалять чужой код вслепую**. Если непонятно — написать автору изменений.

---

## 9. Отмена изменений

### Убрать файл из staging

```powershell
git restore --staged path/to/file
```

### Отменить незакоммиченные изменения в файле

```powershell
git restore path/to/file
```

### Отложить изменения

```powershell
git stash
git stash list
git stash pop
```

### Исправить последний локальный коммит

```powershell
git add .
git commit --amend -m "feat(api): correct message"
```

Только если коммит ещё не запушен.

### Отменить уже запушенный коммит (безопасно)

```powershell
git revert <sha>
git push
```

Создаёт новый коммит, отменяющий изменения. Безопасно для общей ветки.

### Жёсткий сброс (опасно)

```powershell
git reset --hard <sha>
```

Уничтожает незакоммиченные изменения и локальные коммиты. Использовать только если понимаете последствия.

---

## 10. Полезные команды

```powershell
git status                     # состояние
git log --oneline --graph -15  # история
git diff                       # изменения до staging
git diff --staged              # изменения в staging
git branch -a                  # все ветки
git switch -c <branch>         # создать и переключиться
git switch <branch>            # переключиться
git fetch origin               # скачать изменения
git pull --ff-only             # обновить текущую ветку
git push                       # отправить коммиты
git push -u origin <branch>    # первый push ветки
git remote -v                  # список remote
git show <sha>                 # содержимое коммита
git blame <file>               # кто и когда менял строки
```

---

## 11. Секреты и чувствительные данные

**Нельзя коммитить:**

- Пароли, токены, API-ключи.
- Строки подключения к реальной БД.
- `.env`, `appsettings.*.local.json`, приватные ключи.
- Дампы БД с персональными данными.

**Как хранить:**

- Локально: `dotnet user-secrets` для backend и Blazor-фронтенда; локальные переменные окружения не коммитить.
- CI/CD: GitHub Secrets.
- В репозитории — только `.env.example` с пустыми значениями.

**Если секрет попал в коммит:**

1. Немедленно отозвать/перевыпустить ключ.
2. Сообщить тим лиду.
3. Удалить из истории (тим лид), но считать ключ скомпрометированным.

---

## 12. Правила по ролям

### Тим лид / Backend

- Настраивает защиту `main`, CI, шаблоны, milestones.
- Ревьюит backend, архитектурные и инфраструктурные PR.
- Мержит PR, следит за состоянием `main`.
- Ставит задачи, ведёт доску, проводит синхронизации.
- Не пушит напрямую в `main` (защита включена и для него).
- Создаёт теги релизов после milestone.

### Frontend-разработчики (Blazor)

- Работают в своих ветках, один PR = одна задача.
- Согласуют API-контракт с backend до реализации (Swagger/issue).
- Прикладывают скриншоты/видео UI-изменений.
- Не меняют backend-код без согласования.
- Перед PR: `dotnet build`, `dotnet test`; при изменении стилей — сборка Tailwind CSS.

### Тестировщик

- Баги оформляет issue по шаблону: шаги, ожидаемо, фактически, окружение, скриншот.
- Проверяет PR со статусом `Testing`, пишет результат в PR.
- Ведёт регрессионный чек-лист milestone.
- Может добавлять E2E-тесты в отдельной ветке `test/...`.
- Не мержит PR без согласования с тим лидом.

---

## 13. Работа с задачами

### Issue

Каждая задача — issue с:

- Заголовком в формате `[area] Действие`.
- Описанием, критериями приёмки, оценкой (S/M/L).
- Метками: `backend`, `frontend`, `qa`, `bug`, `docs`, `infra`.
- Milestone.

### Доска GitHub Projects

`Backlog → Ready → In Progress → Review → Testing → Done`.

- Задача попадает в `Ready`, когда есть критерии приёмки.
- `In Progress` — назначена и делается.
- `Review` — открыт PR.
- `Testing` — проверка QA (для пользовательских сценариев).
- `Done` — merge и проверка.

### Ветка ↔ issue

Название ветки содержит номер issue, PR содержит `Closes #N`. При merge issue закрывается автоматически.

---

## 14. Шпаргалка

```powershell
# Начало работы
git switch main
git pull --ff-only
git switch -c feature/12-auth-register

# В процессе
git status
git diff
git add <files>
git commit -m "feat(auth): add registration endpoint"

# Отправка
git push -u origin feature/12-auth-register
gh pr create --fill

# Обновление ветки
git fetch origin
git rebase origin/main

# После merge
git switch main
git pull --ff-only
git branch -d feature/12-auth-register
```

---

## 15. Типичные ошибки новичков

| Ошибка | Как правильно |
| --- | --- |
| Коммит в `main` | Создать ветку до начала работы |
| `git add .` без проверки | `git status`, затем добавлять осознанно |
| Огромный PR | Дробить задачу на маленькие PR |
| `git push --force` в общей ветке | Только `--force-with-lease` и только в своей ветке |
| Коммит `node_modules` / `bin` / `.env` | Проверить `.gitignore` и `git status` |
| «Починил» чужие файлы форматированием | Не трогать чужие файлы без необходимости |
| Merge без ревью | Минимум 1 approval и зелёный CI |
| Секрет в коде | user-secrets / env / GitHub Secrets |
| Долгая жизнь ветки | Синхронизироваться с `main` ежедневно |
| Коммит «на всякий случай» в чужую ветку | Работать только в своей ветке |

---

## 16. Чек-лист первого дня

- [ ] Git установлен, `user.name` и `user.email` настроены.
- [ ] Доступ к репозиторию получен (клонирование работает).
- [ ] Прочитаны `README.md` и `docs/PROJECT.md`.
- [ ] Настроены IDE и запуск проекта (после M0).
- [ ] Получена первая issue, создана ветка.
- [ ] Сделан первый PR по шаблону.
