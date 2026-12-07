const pptxgen = require("pptxgenjs");
const path = require("path");

const A = (f) => path.join(__dirname, "assets", f);

const C = {
  ink: "22303C",
  ink2: "2C3E50",
  bg: "F7F1E8",
  card: "FFFFFF",
  orange: "E86F1E",
  orangeBright: "FF8A32",
  orangeSoft: "FFF1E6",
  orangeLine: "F3C7A8",
  green: "216B1D",
  greenSoft: "E7F4E4",
  blue: "1769AA",
  blueSoft: "E7F1FB",
  muted: "5D6870",
  subtle: "8A949C",
  line: "E3D8C8",
  white: "FFFFFF",
  darkCard: "2E3F4D",
  darkLine: "445463",
};

const F = { head: "Cambria", body: "Calibri" };

const pres = new pptxgen();
pres.layout = "LAYOUT_WIDE";
pres.author = "FourLingo team";
pres.company = "FourLingo";
pres.title = "FourLingo: командная работа над MVP";
pres.subject = "Процесс, роли и результаты команды из четырёх человек";

const TOTAL = 12;

function shadow(op = 0.1) {
  return { type: "outer", color: "000000", blur: 5, angle: 45, offset: 1, opacity: op };
}

function bg(slide, color) {
  slide.background = { color };
}

function footer(slide, n, dark = false) {
  if (!dark) {
    slide.addImage({ path: A("logo.png"), x: 0.55, y: 7.03, w: 0.3, h: 0.3 });
    slide.addText("FourLingo", {
      x: 0.9, y: 7.02, w: 2, h: 0.3, margin: 0,
      fontFace: F.body, fontSize: 9, color: C.muted, valign: "mid",
    });
    slide.addText(`${String(n).padStart(2, "0")} / ${TOTAL}`, {
      x: 12.0, y: 7.02, w: 0.8, h: 0.3, margin: 0,
      fontFace: F.body, fontSize: 9, color: C.subtle, align: "right", valign: "mid",
    });
  } else {
    slide.addText(`${String(n).padStart(2, "0")} / ${TOTAL}`, {
      x: 12.0, y: 7.02, w: 0.8, h: 0.3, margin: 0,
      fontFace: F.body, fontSize: 9, color: "8FA0AC", align: "right", valign: "mid",
    });
  }
}

function kicker(slide, text, dark = false, x = 0.6, y = 0.5) {
  slide.addText(text.toUpperCase(), {
    x, y, w: 8, h: 0.28, margin: 0,
    fontFace: F.body, fontSize: 10.5, bold: true,
    color: dark ? C.orangeBright : C.orange, charSpacing: 1.2, valign: "mid",
  });
}

function title(slide, text, dark = false, y = 0.82, size = 30, x = 0.6, w = 12.1) {
  slide.addText(text, {
    x, y, w, h: 1.0, margin: 0,
    fontFace: F.head, fontSize: size, bold: true,
    color: dark ? C.white : C.ink, valign: "top", fit: "shrink",
  });
}

function card(slide, x, y, w, h, fill = C.card, op = 0.1) {
  slide.addShape(pres.ShapeType.roundRect, {
    x, y, w, h, rectRadius: 0.08,
    fill: { color: fill },
    line: { color: C.line, width: 0.75 },
    shadow: shadow(op),
  });
}

function numCircle(slide, x, y, d, n, color = C.orange, textColor = C.white, size = 14) {
  slide.addShape(pres.ShapeType.ellipse, {
    x, y, w: d, h: d,
    fill: { color },
    line: { color, width: 0 },
  });
  slide.addText(String(n), {
    x, y, w: d, h: d, margin: 0,
    fontFace: F.body, fontSize: size, bold: true, color: textColor,
    align: "center", valign: "mid",
  });
}

function pill(slide, text, x, y, w, fill = C.orangeSoft, color = C.orange, h = 0.36) {
  slide.addShape(pres.ShapeType.roundRect, {
    x, y, w, h, rectRadius: h / 2,
    fill: { color: fill }, line: { color: fill, width: 0 },
  });
  slide.addText(text, {
    x: x + 0.12, y, w: w - 0.24, h, margin: 0,
    fontFace: F.body, fontSize: 10.5, bold: true, color,
    align: "center", valign: "mid", fit: "shrink",
  });
}

function bigStat(slide, x, y, w, number, label, color = C.ink, h = 1.15) {
  card(slide, x, y, w, h, C.card, 0.08);
  slide.addText(number, {
    x: x + 0.18, y: y + 0.08, w: w - 0.36, h: h * 0.55, margin: 0,
    fontFace: F.head, fontSize: 30, bold: true, color, valign: "mid",
  });
  slide.addText(label, {
    x: x + 0.18, y: y + h * 0.6, w: w - 0.36, h: h * 0.33, margin: 0,
    fontFace: F.body, fontSize: 10.5, color: C.muted, valign: "top", fit: "shrink",
  });
}

function bullet(slide, x, y, w, h, n, head, text, color = C.orange) {
  numCircle(slide, x, y + 0.02, 0.34, n, color, C.white, 11);
  slide.addText(head, {
    x: x + 0.48, y, w: w - 0.48, h: 0.3, margin: 0,
    fontFace: F.body, fontSize: 12.5, bold: true, color: C.ink, valign: "mid",
  });
  slide.addText(text, {
    x: x + 0.48, y: y + 0.3, w: w - 0.48, h: h - 0.3, margin: 0,
    fontFace: F.body, fontSize: 10.5, color: C.muted, valign: "top", fit: "shrink",
  });
}

/* ---------------------------------------------------------------- 1. TITLE */
{
  const s = pres.addSlide();
  bg(s, C.ink);

  s.addShape(pres.ShapeType.ellipse, {
    x: 0.6, y: 0.55, w: 1.0, h: 1.0,
    fill: { color: C.white }, line: { color: C.white, width: 0 },
  });
  s.addImage({ path: A("logo.png"), x: 0.68, y: 0.63, w: 0.84, h: 0.84 });

  s.addText("КОМАНДНАЯ РАБОТА · MVP · НОЯБРЬ 2026", {
    x: 1.85, y: 0.63, w: 7, h: 0.3, margin: 0,
    fontFace: F.body, fontSize: 11, bold: true, color: C.orangeBright, charSpacing: 1.4,
  });
  s.addText("FourLingo", {
    x: 1.82, y: 0.9, w: 4, h: 0.42, margin: 0,
    fontFace: F.body, fontSize: 18, bold: true, color: C.white,
  });

  s.addText("MVP, который собрала\nкоманда из четырёх человек", {
    x: 0.62, y: 2.0, w: 10.6, h: 1.7, margin: 0,
    fontFace: F.head, fontSize: 40, bold: true, color: C.white, valign: "top",
    lineSpacing: 42,
  });

  s.addText("Как мы распределили роли, выстроили процесс и довели продукт до демонстрации за месяц", {
    x: 0.65, y: 3.85, w: 9.6, h: 0.8, margin: 0,
    fontFace: F.body, fontSize: 17, color: "C9D4DC", valign: "top",
  });

  const keyNumbers = [
    ["4", "человека"],
    ["6", "этапов"],
    ["85", "PR в main"],
    ["804", "теста"],
  ];
  keyNumbers.forEach((k, i) => {
    const x = 0.65 + i * 3.08;
    s.addText(k[0], {
      x, y: 4.72, w: 0.9, h: 0.52, margin: 0,
      fontFace: F.head, fontSize: 26, bold: true, color: C.orangeBright, valign: "mid",
    });
    s.addText(k[1], {
      x: x + 0.72, y: 4.72, w: 2.0, h: 0.52, margin: 0,
      fontFace: F.body, fontSize: 10.5, color: "9FB0BC", valign: "mid",
    });
  });

  const members = [
    ["Максим", "тимлид · backend"],
    ["Анна Хвайницкая", "frontend · Blazor"],
    ["Анастасия Гайдис", "UI/UX · компоненты"],
    ["Анна Сухая", "QA · приёмка"],
  ];
  members.forEach((m, i) => {
    const x = 0.65 + i * 3.08;
    s.addText(m[0], {
      x, y: 5.78, w: 2.8, h: 0.3, margin: 0,
      fontFace: F.body, fontSize: 13.5, bold: true, color: C.white,
    });
    s.addText(m[1], {
      x, y: 6.09, w: 2.8, h: 0.28, margin: 0,
      fontFace: F.body, fontSize: 10.5, color: "9FB0BC",
    });
  });

  s.addText("github.com/1JOFFREY1/FourLingo", {
    x: 0.65, y: 6.7, w: 6, h: 0.3, margin: 0,
    fontFace: F.body, fontSize: 10.5, color: "8FA0AC",
  });
  footer(s, 1, true);
  s.addNotes("Титул. FourLingo – учебная платформа, которую мы делали командой из четырёх человек с ноября по декабрь 2026. Дальше покажу, как распределили роли, по какому процессу работали и что получилось.");
}

/* ---------------------------------------------------------------- 2. PROJECT */
{
  const s = pres.addSlide();
  bg(s, C.bg);
  kicker(s, "01 · Проект");
  title(s, "FourLingo – платформа для изучения английского", false, 0.82, 28, 0.6, 7.1);

  s.addText("Веб-приложение для русскоязычной аудитории A1–A2: короткие уроки, повторения по SRS, ИИ-собеседник и прозрачный прогресс.", {
    x: 0.62, y: 2.12, w: 6.2, h: 0.8, margin: 0,
    fontFace: F.body, fontSize: 13, color: C.muted, valign: "top",
  });

  const items = [
    ["Уроки", "5 типов упражнений и проверка ответов на сервере"],
    ["ИИ-собеседник", "Mock по умолчанию, OpenRouter – опционально"],
    ["Персонализация", "Входной тест, SRS и рекомендации по ошибкам"],
    ["Мотивация и админка", "XP, стрик, достижения и CRUD контента"],
  ];
  items.forEach((it, i) => bullet(s, 0.62, 2.95 + i * 0.75, 6.1, 0.7, i + 1, it[0], it[1]));

  const stats = [["3", "модуля"], ["5", "уроков"], ["21", "упражнение"]];
  stats.forEach((st, i) => {
    const x = 0.62 + i * 2.06;
    card(s, x, 6.0, 1.9, 0.82, C.card, 0.07);
    s.addText(st[0], {
      x: x + 0.15, y: 6.04, w: 0.55, h: 0.72, margin: 0,
      fontFace: F.head, fontSize: 24, bold: true, color: C.orange, valign: "mid",
    });
    s.addText(st[1], {
      x: x + 0.66, y: 6.04, w: 1.05, h: 0.72, margin: 0,
      fontFace: F.body, fontSize: 10.5, color: C.muted, valign: "mid",
    });
  });

  card(s, 7.05, 1.55, 5.65, 3.96, C.card, 0.14);
  s.addImage({ path: A("app-progress.jpg"), x: 7.15, y: 1.65, w: 5.45, h: 3.76, sizingCrop: true });
  s.addText("Экран прогресса: 108 XP, уровень 2, дневная цель выполнена", {
    x: 7.1, y: 5.58, w: 5.55, h: 0.3, margin: 0,
    fontFace: F.body, fontSize: 9.5, italic: true, color: C.subtle, align: "center",
  });

  s.addText("Демо-курс: 3 модуля · 5 уроков · 21 упражнение · все 5 типов упражнений", {
    x: 7.05, y: 6.12, w: 5.65, h: 0.62, margin: 0,
    fontFace: F.body, fontSize: 11.5, bold: true, color: C.ink2, valign: "mid",
    align: "center",
  });

  footer(s, 2);
  s.addNotes("Один слайд о продукте. FourLingo – не учебный пример, а собранный MVP: уроки, ИИ-чат, SRS, прогресс и админка. На скриншоте реальный экран прогресса из локального запуска: 108 XP, два завершённых урока.");
}

/* ---------------------------------------------------------------- 3. TEAM */
{
  const s = pres.addSlide();
  bg(s, C.bg);
  kicker(s, "02 · Команда");
  title(s, "Четыре роли – одна ответственность за результат", false, 0.82, 29);

  const team = [
    {
      img: "avatar-1JOFFREY1.png", name: "Максим", role: "ТИМЛИД · BACKEND",
      duties: ["Архитектура и API", "Identity, JWT, роли", "Ревью каждого PR"],
      metrics: "45 PR · 53 коммита", color: C.orange,
    },
    {
      img: "avatar-ankhvai.png", name: "Анна Хвайницкая", role: "FRONTEND · BLAZOR",
      duties: ["Каталог и плеер урока", "Главная и профиль", "Админ-редактор контента"],
      metrics: "18 PR · 18 коммитов", color: C.blue,
    },
    {
      img: "avatar-lolRR-del.png", name: "Анастасия Гайдис", role: "UI/UX · КОМПОНЕНТЫ",
      duties: ["UI-kit и дизайн-токены", "Компоненты упражнений", "Достижения и графики"],
      metrics: "6 PR · 6 коммитов", color: C.green,
    },
    {
      img: "avatar-1249832-cmyk.png", name: "Анна Сухая", role: "QA · ПРИЁМКА",
      duties: ["Тест-стратегия и кейсы", "Playwright E2E в CI", "Админ-UI и чат"],
      metrics: "16 PR · 16 коммитов", color: C.ink2,
    },
  ];

  team.forEach((m, i) => {
    const x = 0.55 + i * 3.1;
    card(s, x, 1.62, 2.95, 4.72, C.card, 0.09);
    s.addImage({ path: A(m.img), x: x + 1.0, y: 1.82, w: 0.95, h: 0.95, rounding: true });
    s.addText(m.name, {
      x: x + 0.15, y: 2.88, w: 2.65, h: 0.42, margin: 0,
      fontFace: F.body, fontSize: 15.5, bold: true, color: C.ink, align: "center", fit: "shrink",
    });
    s.addText(m.role, {
      x: x + 0.15, y: 3.28, w: 2.65, h: 0.26, margin: 0,
      fontFace: F.body, fontSize: 9, bold: true, color: m.color, align: "center", charSpacing: 0.6,
    });
    m.duties.forEach((d, j) => {
      s.addText(d, {
        x: x + 0.28, y: 3.72 + j * 0.42, w: 2.4, h: 0.38, margin: 0,
        fontFace: F.body, fontSize: 10.5, color: C.muted, align: "center", valign: "mid",
      });
    });
    s.addShape(pres.ShapeType.line, {
      x: x + 0.45, y: 5.28, w: 2.05, h: 0, line: { color: C.line, width: 0.75 },
    });
    s.addText(m.metrics, {
      x: x + 0.15, y: 5.42, w: 2.65, h: 0.3, margin: 0,
      fontFace: F.body, fontSize: 11, bold: true, color: m.color, align: "center",
    });
    s.addText("PR и коммиты в main", {
      x: x + 0.15, y: 5.75, w: 2.65, h: 0.25, margin: 0,
      fontFace: F.body, fontSize: 8.5, color: C.subtle, align: "center",
    });
  });

  s.addText("На каждом этапе участвовали все четверо: бэкенд, два фронтенда и QA. Роль менялась, ответственность за этап – нет.", {
    x: 0.6, y: 6.55, w: 12.1, h: 0.45, margin: 0,
    fontFace: F.body, fontSize: 11.5, italic: true, color: C.muted, align: "center", valign: "mid",
  });

  footer(s, 3);
  s.addNotes("Состав команды и зоны ответственности. Максим закрывал архитектуру, бэкенд и ревью. Анна Хвайницкая – основные экраны и плеер. Анастасия – UI-kit, компоненты упражнений и визуальную систему. Анна Сухая – тест-стратегию, E2E и приёмку, а также помогала с админ-UI и чатом. Метрики – слитые PR и коммиты в main.");
}

/* ---------------------------------------------------------------- 4. METHOD */
{
  const s = pres.addSlide();
  bg(s, C.bg);
  kicker(s, "03 · Методология");
  title(s, "Kanban внутри шести этапов и GitHub Flow для каждого изменения", false, 0.82, 26);

  const cols = [
    ["Backlog", "идеи и задачи этапа", C.card],
    ["Ready", "описана и оценена", C.card],
    ["In Progress", "WIP ≤ 2", C.orangeSoft],
    ["Review", "PR + approval", C.blueSoft],
    ["Testing", "QA-приёмка", C.orangeSoft],
    ["Done", "в main, CI зелёный", C.greenSoft],
  ];
  cols.forEach((c, i) => {
    const x = 0.55 + i * 2.06;
    card(s, x, 1.98, 1.92, 1.78, c[2], 0.07);
    s.addText(c[0], {
      x: x + 0.12, y: 2.1, w: 1.68, h: 0.3, margin: 0,
      fontFace: F.body, fontSize: 10.5, bold: true, color: C.ink, align: "center",
    });
    s.addText(c[1], {
      x: x + 0.12, y: 2.44, w: 1.68, h: 1.15, margin: 0,
      fontFace: F.body, fontSize: 9.5, color: C.muted, align: "center", valign: "top", fit: "shrink",
    });
    if (i < cols.length - 1) {
      s.addText("→", {
        x: x + 1.86, y: 2.65, w: 0.22, h: 0.3, margin: 0,
        fontFace: F.body, fontSize: 13, bold: true, color: C.orange, align: "center",
      });
    }
  });

  const principles = [
    ["1", "6 этапов = 6 эпиков", "На каждом этапе участвуют все четверо."],
    ["2", "Одна issue – один PR", "Отдельная короткая ветка под каждую задачу."],
    ["3", "PR с одобрением", "1 approval, зелёный CI и squash-merge."],
    ["4", "QA с первого этапа", "Тесты и приёмка – часть процесса, а не финал."],
  ];
  principles.forEach((p, i) => {
    const x = 0.55 + i * 3.1;
    card(s, x, 4.0, 2.95, 1.6, C.card, 0.08);
    numCircle(s, x + 0.18, 4.18, 0.4, p[0], C.ink, C.white, 12);
    s.addText(p[1], {
      x: x + 0.68, y: 4.1, w: 2.1, h: 0.56, margin: 0,
      fontFace: F.body, fontSize: 11.5, bold: true, color: C.ink, valign: "mid", fit: "shrink",
    });
    s.addText(p[2], {
      x: x + 0.18, y: 4.74, w: 2.6, h: 0.72, margin: 0,
      fontFace: F.body, fontSize: 9.5, color: C.muted, valign: "top", fit: "shrink",
    });
  });

  s.addShape(pres.ShapeType.roundRect, {
    x: 0.55, y: 5.88, w: 12.2, h: 0.72, rectRadius: 0.1,
    fill: { color: C.ink }, line: { color: C.ink, width: 0 },
  });
  s.addText("Еженедельная синхронизация: сделано · блокеры · дальше. WIP-лимит – не более двух задач на разработчика.", {
    x: 0.8, y: 5.88, w: 11.7, h: 0.72, margin: 0,
    fontFace: F.body, fontSize: 12, color: C.white, valign: "mid", align: "center",
  });

  footer(s, 4);
  s.addNotes("Методология. Внутри каждого этапа – Kanban-доска с шестью состояниями и WIP-лимитом. Изменения в main – только через GitHub Flow: issue, ветка, PR, ревью и CI, squash-merge. Это задавало предсказуемый ритм.");
}

/* ---------------------------------------------------------------- 5. PLAN */
{
  const s = pres.addSlide();
  bg(s, C.bg);
  kicker(s, "04 · Планирование");
  title(s, "MVP: шесть этапов и 66 задач", false, 0.82, 29, 0.6, 7.0);

  const stages = [
    ["Ядро и инфраструктура", "Максим · каркас, SQLite, CI"],
    ["Аутентификация и профиль", "Максим · вход, роли, refresh"],
    ["Контент и уроки", "Анна Х. · каталог, плеер, проверка"],
    ["Прогресс и геймификация", "Анастасия · XP, стрик, дашборд"],
    ["ИИ и персонализация", "Анастасия · SRS, рекомендации, чат"],
    ["Админ-панель и аналитика", "Анастасия · CRUD, роли, статистика"],
  ];
  const x0 = 0.75;
  s.addShape(pres.ShapeType.line, {
    x: x0 + 0.19, y: 2.14, w: 0, h: 4.2, line: { color: C.orangeLine, width: 1.5 },
  });
  stages.forEach((st, i) => {
    const y = 1.98 + i * 0.73;
    numCircle(s, x0, y, 0.38, i + 1, i < 2 ? C.ink2 : C.orange, C.white, 11);
    s.addText(st[0], {
      x: x0 + 0.55, y: y - 0.02, w: 5.6, h: 0.3, margin: 0,
      fontFace: F.body, fontSize: 12.5, bold: true, color: C.ink,
    });
    s.addText(st[1], {
      x: x0 + 0.55, y: y + 0.28, w: 5.6, h: 0.26, margin: 0,
      fontFace: F.body, fontSize: 9.5, color: C.muted,
    });
  });

  card(s, 7.0, 1.56, 5.72, 4.0, C.card, 0.12);
  s.addImage({ path: A("github-milestones.jpg"), x: 7.1, y: 1.66, w: 5.52, h: 3.8, sizingCrop: true });
  s.addText("Этапы 3–6 закрыты на 100%; связи и зависимости зафиксированы в TEAM_PLAN", {
    x: 7.0, y: 5.62, w: 5.72, h: 0.36, margin: 0,
    fontFace: F.body, fontSize: 9.5, italic: true, color: C.subtle, align: "center",
  });

  const stats = [["66", "issues"], ["17", "меток"], ["85", "PR"]];
  stats.forEach((st, i) => {
    const x = 7.0 + i * 1.95;
    bigStat(s, x, 6.02, 1.8, st[0], st[1], C.orange, 0.85);
  });

  footer(s, 5);
  s.addNotes("Планирование. Шесть этапов описаны в TEAM_PLAN как эпики, у каждого – ведущий, состав работ, зависимости и критерии готовности. Всего 66 issues, 17 меток и 85 слитых PR. Milestone на GitHub показывают этапы 3–6 закрытыми на 100%.");
}

/* ---------------------------------------------------------------- 6. FLOW */
{
  const s = pres.addSlide();
  bg(s, C.bg);
  kicker(s, "05 · Процесс");
  title(s, "От issue до main – пять шагов, одинаковых для всех", false, 0.82, 28);

  const steps = [
    ["Issue", "задача и критерии"],
    ["Ветка", "feature/<issue>"],
    ["PR", "Summary и тесты"],
    ["Review + CI", "1 approval + зелёный"],
    ["Squash-merge", "в main"],
  ];
  steps.forEach((st, i) => {
    const x = 0.55 + i * 2.52;
    card(s, x, 1.55, 2.25, 0.98, C.card, 0.08);
    numCircle(s, x + 0.14, 1.67, 0.32, i + 1, C.orange, C.white, 10);
    s.addText(st[0], {
      x: x + 0.54, y: 1.62, w: 1.62, h: 0.3, margin: 0,
      fontFace: F.body, fontSize: 11.5, bold: true, color: C.ink, valign: "mid",
    });
    s.addText(st[1], {
      x: x + 0.54, y: 1.93, w: 1.62, h: 0.45, margin: 0,
      fontFace: F.body, fontSize: 9, color: C.muted, valign: "top", fit: "shrink",
    });
    if (i < steps.length - 1) {
      s.addText("→", {
        x: x + 2.25, y: 1.82, w: 0.27, h: 0.35, margin: 0,
        fontFace: F.body, fontSize: 14, bold: true, color: C.orange, align: "center",
      });
    }
  });

  s.addText("Что в PR", {
    x: 0.6, y: 2.92, w: 5.2, h: 0.35, margin: 0,
    fontFace: F.head, fontSize: 17, bold: true, color: C.ink,
  });
  const prItems = [
    ["Summary", "что и зачем изменилось"],
    ["Зависимости", "порядок merge, если PR связаны"],
    ["Тесты", "какие сценарии проверены"],
    ["UI", "скриншот или чек-лист"],
  ];
  prItems.forEach((it, i) => bullet(s, 0.6, 3.42 + i * 0.66, 5.2, 0.58, i + 1, it[0], it[1], C.ink2));

  s.addShape(pres.ShapeType.roundRect, {
    x: 0.6, y: 6.18, w: 5.2, h: 0.62, rectRadius: 0.08,
    fill: { color: C.orangeSoft }, line: { color: C.orangeLine, width: 0.75 },
  });
  s.addText("Ветки короткие: одна issue – один PR. Конфликты решаем до ревью.", {
    x: 0.75, y: 6.18, w: 4.9, h: 0.62, margin: 0,
    fontFace: F.body, fontSize: 10.5, bold: true, color: C.orange, valign: "mid",
  });

  card(s, 6.2, 2.7, 6.55, 4.02, C.card, 0.14);
  s.addImage({ path: A("github-pr152.jpg"), x: 6.3, y: 2.8, w: 6.35, h: 3.82, sizingCrop: true });
  s.addText("PR #152: 7 коммитов, 15 файлов, 3/3 проверки, approved", {
    x: 6.2, y: 6.76, w: 6.55, h: 0.3, margin: 0,
    fontFace: F.body, fontSize: 9, italic: true, color: C.subtle, align: "center",
  });

  footer(s, 6);
  s.addNotes("Процесс изменения. Одна issue – одна ветка – один PR. В описании PR фиксировали Summary, зависимости и порядок merge, тесты и UI-чек-лист. Справа реальный PR #152: 7 коммитов, 15 файлов, три проверки и approval. Такие PR было легко ревьюить и откатывать.");
}

/* ---------------------------------------------------------------- 7. QUALITY */
{
  const s = pres.addSlide();
  bg(s, C.bg);
  kicker(s, "06 · Качество");
  title(s, "Ревью и CI ловили ошибки до main", false, 0.82, 30);

  const stats = [
    ["85", "слитых PR", C.orange],
    ["131", "ревью", C.blue],
    ["804", "теста", C.green],
    ["90%", "успешных CI", C.ink2],
  ];
  stats.forEach((st, i) => bigStat(s, 0.55 + i * 3.1, 1.55, 2.95, st[0], st[1], st[2], 1.12));

  s.addText("Четыре уровня проверки", {
    x: 0.6, y: 3.0, w: 6.5, h: 0.35, margin: 0,
    fontFace: F.head, fontSize: 17, bold: true, color: C.ink,
  });
  const checks = [
    ["Unit + integration", "xUnit: бизнес-логика, API и база"],
    ["bUnit", "компоненты Blazor и состояния страниц"],
    ["Playwright E2E", "вход, урок, прогресс, чат, админка"],
    ["QA-приёмка", "тест-кейсы и регрессия перед этапом"],
  ];
  checks.forEach((it, i) => bullet(s, 0.6, 3.52 + i * 0.66, 6.9, 0.58, i + 1, it[0], it[1], i % 2 ? C.blue : C.orange));

  card(s, 8.05, 2.95, 4.7, 3.3, C.card, 0.13);
  s.addImage({ path: A("github-actions.jpg"), x: 8.15, y: 3.05, w: 4.5, h: 3.1, sizingCrop: true });
  s.addText("320 успешных запусков CI из 356", {
    x: 8.05, y: 6.3, w: 4.7, h: 0.3, margin: 0,
    fontFace: F.body, fontSize: 9, italic: true, color: C.subtle, align: "center",
  });

  s.addShape(pres.ShapeType.roundRect, {
    x: 0.6, y: 6.35, w: 6.9, h: 0.52, rectRadius: 0.08,
    fill: { color: C.ink }, line: { color: C.ink, width: 0 },
  });
  s.addText("Definition of Done: тесты, Swagger, нет секретов, зелёный CI, приёмка QA.", {
    x: 0.75, y: 6.35, w: 6.6, h: 0.52, margin: 0,
    fontFace: F.body, fontSize: 10, color: C.white, valign: "mid",
  });

  footer(s, 7);
  s.addNotes("Качество. 131 ревью на 85 PR – ревью проходил каждый PR. 804 теста: unit и integration на xUnit, bUnit для компонентов, Playwright E2E для сквозных сценариев. CI прогнал 356 запусков, 320 успешных. Definition of Done требовал тесты, Swagger, отсутствие секретов и приёмку QA.");
}

/* ---------------------------------------------------------------- 8. CONTRIBUTION */
{
  const s = pres.addSlide();
  bg(s, C.bg);
  kicker(s, "07 · Вклад");
  title(s, "Кто какой объём закрыл", false, 0.82, 30, 0.6, 7.2);

  s.addText("Слитые PR в main", {
    x: 0.65, y: 1.62, w: 5, h: 0.3, margin: 0,
    fontFace: F.body, fontSize: 10, bold: true, color: C.subtle, charSpacing: 0.8,
  });

  const data = [
    ["Максим", 45, C.orange],
    ["Анна Хвайницкая", 18, C.blue],
    ["Анна Сухая", 16, C.green],
    ["Анастасия Гайдис", 6, C.ink2],
  ];
  const max = 45;
  const barX = 2.85;
  const maxW = 3.65;
  data.forEach((d, i) => {
    const y = 2.05 + i * 0.92;
    s.addText(d[0], {
      x: 0.65, y, w: 2.05, h: 0.5, margin: 0,
      fontFace: F.body, fontSize: 11.5, bold: true, color: C.ink, valign: "mid",
    });
    s.addShape(pres.ShapeType.roundRect, {
      x: barX, y: y + 0.06, w: maxW, h: 0.38, rectRadius: 0.19,
      fill: { color: "EDE4D8" }, line: { color: "EDE4D8", width: 0 },
    });
    s.addShape(pres.ShapeType.roundRect, {
      x: barX, y: y + 0.06, w: Math.max(0.28, (d[1] / max) * maxW), h: 0.38, rectRadius: 0.19,
      fill: { color: d[2] }, line: { color: d[2], width: 0 },
    });
    s.addText(String(d[1]), {
      x: barX + Math.max(0.28, (d[1] / max) * maxW) + 0.16, y, w: 0.7, h: 0.5, margin: 0,
      fontFace: F.body, fontSize: 12, bold: true, color: d[2], valign: "mid",
    });
  });

  s.addText("Считаем слитые PR и коммиты. За каждой цифрой – задачи, ревью и тесты.", {
    x: 0.65, y: 5.85, w: 6.35, h: 0.45, margin: 0,
    fontFace: F.body, fontSize: 9.5, italic: true, color: C.subtle, valign: "top",
  });

  const rightStats = [
    ["93", "коммита в main"],
    ["85", "слитых PR"],
    ["131", "ревью"],
  ];
  rightStats.forEach((st, i) => {
    bigStat(s, 7.55, 1.55 + i * 1.22, 5.1, st[0], st[1], C.ink, 1.05);
  });

  s.addShape(pres.ShapeType.roundRect, {
    x: 7.55, y: 5.3, w: 5.1, h: 1.22, rectRadius: 0.08,
    fill: { color: C.orangeSoft }, line: { color: C.orangeLine, width: 0.75 },
  });
  s.addText("Анастасия собрала UI-kit – фундамент, на котором работали оба фронтенда. Её вклад не измеряется числом PR.", {
    x: 7.72, y: 5.4, w: 4.76, h: 1.02, margin: 0,
    fontFace: F.body, fontSize: 10, color: C.orange, valign: "mid", fit: "shrink",
  });

  footer(s, 8);
  s.addNotes("Вклад команды. 45 PR у Максима – это архитектура, сложная логика и ревью. 18 у Анны Хвайницкой – основные пользовательские экраны. 16 у Анны Сухой – QA и часть админ-UI. 6 у Анастасии, но это UI-kit и компоненты, на которых строился весь интерфейс. Поэтому цифры PR не равны вкладу.");
}

/* ---------------------------------------------------------------- 9. COLLAB */
{
  const s = pres.addSlide();
  bg(s, C.bg);
  kicker(s, "08 · Взаимодействие");
  title(s, "Четыре практики, которые держали команду в одном ритме", false, 0.82, 27);

  const practices = [
    ["Контракт до кода", "API-контракты в docs и Swagger. Фронтенд стартует параллельно бэкенду, не ожидая реализации.", "docs/API_*.md + Swagger"],
    ["Эталонный срез", "Тимлид делает вертикальный срез, затем передаёт простые CRUD фронтенду. Сложная логика остаётся у бэкенда.", "PR #152: главная и профиль"],
    ["QA внутри процесса", "Тест-кейсы и E2E с первого этапа. Приёмка – до merge, а не после релиза.", "#107 · #131 · #144: E2E в CI"],
    ["Ревью и разблокировка", "131 ревью, короткие ветки, WIP-лимит и еженедельная синхронизация по блокерам.", "PR #151 → #152: merge order"],
  ];
  practices.forEach((p, i) => {
    const x = 0.55 + (i % 2) * 6.2;
    const y = 1.55 + Math.floor(i / 2) * 2.02;
    card(s, x, y, 6.0, 1.82, C.card, 0.09);
    numCircle(s, x + 0.22, y + 0.2, 0.42, i + 1, i % 2 ? C.blue : C.orange, C.white, 12);
    s.addText(p[0], {
      x: x + 0.78, y: y + 0.16, w: 4.9, h: 0.36, margin: 0,
      fontFace: F.body, fontSize: 14, bold: true, color: C.ink, valign: "mid",
    });
    s.addText(p[1], {
      x: x + 0.78, y: y + 0.58, w: 4.95, h: 0.82, margin: 0,
      fontFace: F.body, fontSize: 10.5, color: C.muted, valign: "top", fit: "shrink",
    });
    s.addText(p[2], {
      x: x + 0.78, y: y + 1.42, w: 4.95, h: 0.24, margin: 0,
      fontFace: F.body, fontSize: 9, bold: true, color: i % 2 ? C.blue : C.orange,
    });
  });

  s.addText("#149 – синхронизация README, AGENTS и TEAM_PLAN после шести этапов: документация обновлялась вместе с кодом.", {
    x: 0.6, y: 6.36, w: 12.1, h: 0.5, margin: 0,
    fontFace: F.body, fontSize: 10.5, italic: true, color: C.subtle, align: "center", valign: "mid",
  });

  footer(s, 9);
  s.addNotes("Совместная работа. Главное – контракты до кода и эталонный срез. Фронтенд не ждал бэкенд, а QA не ждал финала. Плюс постоянное ревью и короткие ветки. Пример – PR #149, где после шести этапов синхронизировали README, AGENTS и TEAM_PLAN.");
}

/* ---------------------------------------------------------------- 10. RISKS */
{
  const s = pres.addSlide();
  bg(s, C.bg);
  kicker(s, "09 · Риски");
  title(s, "Что могло сломать проект и как мы это закрыли", false, 0.82, 29);

  const rows = [
    ["Риск", "Мера", "Результат"],
    ["Один бэкендер на все этапы", "Эталонный срез, затем передача CRUD фронтенду", "Все 6 этапов закрыты"],
    ["Низкий опыт в Blazor", "Парное программирование, ревью, единые паттерны", "UI-kit переиспользован на всех экранах"],
    ["SQLite и конкурентная запись", "WAL, один экземпляр API, persistent volume", "Данные переживают перезапуск"],
    ["QA загружен на всех этапах", "Тест-план заранее, P0-сценарии, автоматизация", "804 теста, E2E в CI"],
    ["Конфликты в коде", "Короткие ветки, модульные границы, синхронизация", "85 PR слито по процессу"],
  ];

  const tRows = rows.map((r, ri) => r.map((c) => ({
    text: c,
    options: {
      fontFace: F.body,
      fontSize: ri === 0 ? 10.5 : 10.2,
      bold: ri === 0,
      color: ri === 0 ? C.white : C.ink,
      fill: { color: ri === 0 ? C.ink : (ri % 2 ? C.card : "F2E8DC") },
      margin: 0.12,
    },
  })));

  s.addTable(tRows, {
    x: 0.55, y: 1.55, w: 12.2, colW: [3.5, 5.1, 3.6],
    rowH: [0.5, 0.74, 0.74, 0.74, 0.74, 0.74],
    border: { type: "solid", color: C.line, pt: 0.5 },
  });

  s.addShape(pres.ShapeType.roundRect, {
    x: 0.55, y: 6.18, w: 12.2, h: 0.62, rectRadius: 0.08,
    fill: { color: C.ink }, line: { color: C.ink, width: 0 },
  });
  s.addText("Главный риск – один бэкендер – закрыли эталонным срезом и передачей CRUD фронтенду. Риски пересматривали на каждой синхронизации.", {
    x: 0.75, y: 6.18, w: 11.8, h: 0.62, margin: 0,
    fontFace: F.body, fontSize: 10.5, color: C.white, valign: "mid", align: "center", fit: "shrink",
  });

  footer(s, 10);
  s.addNotes("Риски. Главный – один бэкендер. Решили эталонным срезом и передачей простых CRUD фронтенду. Низкий опыт в Blazor закрыли парной работой и ревью. SQLite – WAL и один экземпляр API. QA – заранее расставленными приоритетами и автоматизацией. Конфликты – короткими ветками и границами модулей.");
}

/* ---------------------------------------------------------------- 11. RESULT */
{
  const s = pres.addSlide();
  bg(s, C.bg);
  kicker(s, "10 · Результат");
  title(s, "MVP готов к демонстрации", false, 0.82, 31, 0.6, 7.0);

  const stats = [
    ["6/6", "этапов", C.orange],
    ["85", "PR в main", C.blue],
    ["65", "issues закрыто", C.green],
    ["804", "теста", C.ink2],
  ];
  stats.forEach((st, i) => bigStat(s, 0.55 + i * 3.1, 1.55, 2.95, st[0], st[1], st[2], 1.05));

  s.addText("Что получилось", {
    x: 0.6, y: 2.95, w: 6.0, h: 0.35, margin: 0,
    fontFace: F.head, fontSize: 17, bold: true, color: C.ink,
  });
  const res = [
    "Полный путь ученика: регистрация → урок → XP → прогресс",
    "Админка: курсы, уроки, упражнения, роли и статистика",
    "ИИ-чат: Mock для репетиции, OpenRouter для показа",
    "Документация: API-контракты, тест-кейсы, demo-чеклист",
  ];
  res.forEach((r, i) => {
    s.addText("✓", {
      x: 0.62, y: 3.48 + i * 0.54, w: 0.3, h: 0.4, margin: 0,
      fontFace: F.body, fontSize: 13, bold: true, color: C.green, valign: "mid",
    });
    s.addText(r, {
      x: 0.98, y: 3.46 + i * 0.54, w: 5.9, h: 0.44, margin: 0,
      fontFace: F.body, fontSize: 11.5, color: C.ink2, valign: "mid", fit: "shrink",
    });
  });

  card(s, 7.0, 2.92, 5.72, 3.72, C.card, 0.14);
  s.addImage({ path: A("app-courses.jpg"), x: 7.1, y: 3.02, w: 5.52, h: 3.52, sizingCrop: true });
  s.addText("3 модуля · 5 уроков · 21 упражнение · 5 типов упражнений", {
    x: 7.0, y: 6.72, w: 5.72, h: 0.3, margin: 0,
    fontFace: F.body, fontSize: 9.5, italic: true, color: C.subtle, align: "center",
  });

  footer(s, 11);
  s.addNotes("Результат. Все шесть этапов закрыты. 85 PR в main, 66 issues, 804 теста. Продукт готов к локальной демонстрации: полный путь ученика, админка, чат и документация. Демо-курс – три модуля, пять уроков, 21 упражнение.");
}

/* ---------------------------------------------------------------- 12. TAKEAWAYS */
{
  const s = pres.addSlide();
  bg(s, C.ink);
  kicker(s, "11 · Выводы", true);
  title(s, "Что мы забираем из этой командной работы", true, 0.82, 30, 0.6, 11.8);

  const lessons = [
    ["Процесс важнее героизма", "WIP-лимит и короткие PR не дали команде утонуть в задачах.", "85 PR · WIP ≤ 2"],
    ["Контракт экономит время", "API-документация позволила фронтенду и бэкенду работать параллельно.", "docs/API_*.md + Swagger"],
    ["Качество – не финальный этап", "Тесты и QA шли с первого этапа, а не перед защитой.", "804 теста · E2E в CI"],
    ["Документация – часть продукта", "TEAM_PLAN, AGENTS и demo-чеклист обновлялись вместе с кодом.", "#149: синхронизация docs"],
  ];
  lessons.forEach((l, i) => {
    const x = 0.55 + (i % 2) * 6.2;
    const y = 1.78 + Math.floor(i / 2) * 1.72;
    s.addShape(pres.ShapeType.roundRect, {
      x, y, w: 6.0, h: 1.5, rectRadius: 0.08,
      fill: { color: C.darkCard }, line: { color: C.darkLine, width: 0.75 },
    });
    numCircle(s, x + 0.2, y + 0.18, 0.4, i + 1, C.orangeBright, C.ink, 12);
    s.addText(l[0], {
      x: x + 0.75, y: y + 0.13, w: 4.95, h: 0.35, margin: 0,
      fontFace: F.body, fontSize: 13.5, bold: true, color: C.white, valign: "mid",
    });
    s.addText(l[1], {
      x: x + 0.75, y: y + 0.5, w: 4.95, h: 0.6, margin: 0,
      fontFace: F.body, fontSize: 10.5, color: "C9D4DC", valign: "top", fit: "shrink",
    });
    s.addText(l[2], {
      x: x + 0.75, y: y + 1.12, w: 4.95, h: 0.24, margin: 0,
      fontFace: F.body, fontSize: 9, bold: true, color: C.orangeBright,
    });
  });

  s.addText("Спасибо! Вопросы?", {
    x: 0.6, y: 5.95, w: 8, h: 0.6, margin: 0,
    fontFace: F.head, fontSize: 26, bold: true, color: C.white,
  });
  s.addText("github.com/1JOFFREY1/FourLingo", {
    x: 0.62, y: 6.55, w: 6, h: 0.3, margin: 0,
    fontFace: F.body, fontSize: 10.5, color: "8FA0AC",
  });

  footer(s, 12, true);
  s.addNotes("Выводы. Четыре вещи, которые мы заберём в следующий проект: процесс, контракты, качество с первого этапа и документация как часть продукта. Спасибо, готовы к вопросам.");
}

pres.writeFile({ fileName: path.join(__dirname, "FourLingo-командная-работа.pptx") });
