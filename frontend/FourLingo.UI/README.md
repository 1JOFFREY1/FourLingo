# FourLingo.UI

Переиспользуемая Razor Class Library с доступными UI-компонентами, адаптивными стилями и единой темой для FourLingo.

## Компоненты

| Компонент | Возможности |
| --- | --- |
| `Button` | Primary/secondary/ghost/danger, размеры, block, disabled и loading |
| `Input`, `PasswordInput`, `Textarea` | Подпись, `@bind-Value`, подсказка, ошибка, required/disabled, дополнительные HTML-атрибуты |
| `Card` | Заголовок, eyebrow, содержимое, footer и цветовые акценты (brand/success/muted) |
| `Badge`, `Avatar` | Семантические варианты, размеры, подписи для скринридеров |
| `Dialog` | Escape и клик по фону, блокировка прокрутки, начальный фокус, ограничение Tab-фокуса, возврат фокуса |
| `ProgressBar`, `Spinner` | Определённая/неопределённая загрузка и доступные подписи |
| `Alert`, `Toast`, `EmptyState` | Информационные состояния, закрытие, автоскрытие с собственным live-region и пустое содержимое с текстовой или SVG-иконкой |

`wwwroot/tokens.css` — источник цветовых, типографических, spacing, radius и shadow токенов. Токены доступны CSS как `--fl-*` и Tailwind v4 как theme utilities.
`wwwroot/ui.css` содержит базовые адаптивные стили компонентов.

## Подключение

```xml
<ProjectReference Include="..\FourLingo.UI\FourLingo.UI.csproj" />
```

Подключите Tailwind-тему и стили UI-kit в таком порядке:

```html
<link rel="stylesheet" href="_content/FourLingo.UI/tailwind.css" />
<link rel="stylesheet" href="_content/FourLingo.UI/ui.css" />
```

```razor
@using FourLingo.UI

<Input Label="Email" @bind-Value="_email" Type="email" ErrorText="@_error" />
<ProgressBar Label="Дневная цель" Value="30" Max="50" ShowValue="true" />
```

## Разработка и проверка

Из каталога `frontend`:

```sh
npm ci
npm run build:css
```

Из корня репозитория:

```sh
dotnet build frontend/FourLingo.UI.Showcase
dotnet test frontend/FourLingo.UI.Tests
dotnet run --project frontend/FourLingo.UI.Showcase --launch-profile http
```

Витрина показывает состояния компонентов и доступна от ширины 360 px. Клавиатурой Tab можно пройти интерактивные элементы; в открытом диалоге фокус остаётся внутри окна, Escape закрывает его.
