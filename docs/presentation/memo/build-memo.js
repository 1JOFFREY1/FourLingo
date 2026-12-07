const fs = require("fs");
const path = require("path");
const { marked } = require("marked");

const DIR = __dirname;
const pages = [
  { file: "index.html", source: "README.md", label: "Все" },
  { file: "01-maksim.html", source: "01-maksim.md", label: "Максим" },
  { file: "02-anna-h.html", source: "02-anna-h.md", label: "Анна Х." },
  { file: "03-anastasia.html", source: "03-anastasia.md", label: "Анастасия" },
  { file: "04-anna-s.html", source: "04-anna-s.md", label: "Анна С." },
];

const css = `
:root {
  --ink: #22303C;
  --ink-soft: #2C3E50;
  --bg: #F7F1E8;
  --card: #FFFFFF;
  --accent: #D9661C;
  --accent-soft: #FFF1E6;
  --accent-line: #F3C7A8;
  --muted: #5D6870;
  --subtle: #8A949C;
  --line: #E3D8C8;
  --green: #216B1D;
}
* { box-sizing: border-box; }
html { scroll-behavior: smooth; }
body {
  margin: 0;
  background: var(--bg);
  color: var(--ink);
  font-family: Calibri, "Segoe UI", system-ui, -apple-system, Arial, sans-serif;
  font-size: 16px;
  line-height: 1.55;
  -webkit-font-smoothing: antialiased;
}
.page { max-width: 900px; margin: 0 auto; padding: 30px 24px 60px; }
.top {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 16px;
  flex-wrap: wrap;
  margin-bottom: 18px;
}
.brand {
  display: inline-flex;
  align-items: center;
  gap: 10px;
  color: var(--accent);
  font-size: 15px;
  font-weight: 700;
  text-decoration: none;
}
.brand img { width: 36px; height: 36px; display: block; }
.nav { display: flex; flex-wrap: wrap; gap: 6px; }
.nav a {
  color: var(--muted);
  text-decoration: none;
  font-size: 12.5px;
  line-height: 1;
  padding: 8px 11px;
  border: 1px solid transparent;
  border-radius: 999px;
}
.nav a:hover { background: var(--card); border-color: var(--line); color: var(--ink); }
.nav a.active { background: var(--ink); border-color: var(--ink); color: #fff; }
.hero {
  background: var(--ink);
  color: #fff;
  border-radius: 18px;
  padding: 30px 34px;
  margin-bottom: 22px;
  box-shadow: 0 10px 30px rgba(34, 48, 60, 0.12);
}
.kicker {
  color: #FFB37A;
  font-size: 11px;
  font-weight: 700;
  letter-spacing: 1.4px;
  text-transform: uppercase;
}
.hero h1 {
  font-family: Cambria, Georgia, "Times New Roman", serif;
  font-size: 34px;
  line-height: 1.2;
  margin: 8px 0 8px;
}
.hero .role { color: #C9D4DC; font-size: 15px; margin: 0; }
.hero .task { color: #C9D4DC; font-size: 13.5px; margin: 8px 0 0; }
.badges { display: flex; flex-wrap: wrap; gap: 8px; margin-top: 16px; }
.badge {
  background: rgba(255, 255, 255, 0.1);
  border: 1px solid rgba(255, 255, 255, 0.18);
  border-radius: 999px;
  padding: 6px 12px;
  font-size: 12.5px;
}
.content {
  background: var(--card);
  border: 1px solid var(--line);
  border-radius: 18px;
  padding: 30px 34px;
  box-shadow: 0 4px 18px rgba(34, 48, 60, 0.06);
}
.content > :first-child { margin-top: 0; }
.content > :last-child { margin-bottom: 0; }
h2 {
  font-family: Cambria, Georgia, "Times New Roman", serif;
  font-size: 22px;
  line-height: 1.25;
  color: var(--ink);
  margin: 30px 0 10px;
}
h2:first-child { margin-top: 0; }
p { margin: 0 0 12px; }
ul, ol { margin: 0 0 14px; padding-left: 22px; }
li { margin: 6px 0; }
strong { color: var(--ink); }
a { color: var(--accent); text-decoration: underline; text-underline-offset: 2px; }
a:hover { color: #A34A0D; }
code {
  background: #F2E8DC;
  border-radius: 4px;
  padding: 1px 5px;
  font-family: Consolas, "Courier New", monospace;
  font-size: 0.9em;
}
blockquote {
  margin: 14px 0;
  padding: 14px 18px;
  background: var(--accent-soft);
  border: 1px solid var(--accent-line);
  border-radius: 12px;
  color: #7A3A0C;
  font-size: 15px;
}
blockquote p { margin: 0; }
table {
  width: 100%;
  border-collapse: collapse;
  margin: 16px 0;
  font-size: 14px;
}
th {
  background: var(--ink);
  color: #fff;
  text-align: left;
  padding: 10px 12px;
  font-weight: 600;
}
td {
  padding: 9px 12px;
  border-bottom: 1px solid var(--line);
  vertical-align: top;
}
tbody tr:nth-child(even) td { background: #FBF7F1; }
.task-list-item { list-style: none; margin-left: -22px; }
.task-list-item input {
  accent-color: var(--accent);
  margin-right: 8px;
  transform: translateY(1px);
}
.footer {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  flex-wrap: wrap;
  margin-top: 18px;
  color: var(--muted);
  font-size: 12px;
}
@media (max-width: 640px) {
  .page { padding: 18px 14px 40px; }
  .hero { padding: 22px; border-radius: 14px; }
  .hero h1 { font-size: 26px; }
  .content { padding: 22px 18px; border-radius: 14px; }
  table { font-size: 13px; }
  th, td { padding: 8px; }
}
@media print {
  body { background: #fff; font-size: 12pt; }
  .page { max-width: none; padding: 0; }
  .top { display: none; }
  .hero {
    background: #fff;
    color: #000;
    box-shadow: none;
    border-radius: 0;
    border-bottom: 2px solid #22303C;
    padding: 0 0 14px;
    margin-bottom: 18px;
  }
  .hero h1, .hero .role, .hero .task, .kicker { color: #000; }
  .badge { background: #fff; border-color: #bbb; color: #000; }
  .content { box-shadow: none; border: 0; border-radius: 0; padding: 0; }
  h2 { break-after: avoid; page-break-after: avoid; }
  blockquote { background: #F3F3F3; border-color: #ddd; color: #000; }
  a { color: #000; text-decoration: none; }
  table { font-size: 10.5pt; }
  .footer { color: #555; }
}
`;

function extract(md) {
  const title = (md.match(/^# (.+)$/m) || [, "Памятка"])[1].trim();
  const meta = {};
  const body = md
    .replace(/^# .+\r?\n?/, "")
    .replace(/^\*\*(Роль|Слайды|Время|Задача):\*\*\s*(.+)$/gm, (_, key, value) => {
      meta[key] = value.trim();
      return "";
    });
  return { title, meta, body };
}

function nav(active) {
  return pages
    .map((p) => `<a href="${p.file}"${p.file === active ? ' class="active" aria-current="page"' : ""}>${p.label}</a>`)
    .join("");
}

function buildPage(page) {
  const md = fs.readFileSync(path.join(DIR, page.source), "utf8");
  const { title, meta, body } = extract(md);
  let html = marked.parse(body, { gfm: true, breaks: false });
  html = html.replace(/href="([^"]+)\.md"/g, 'href="$1.html"');

  const isIndex = page.file === "index.html";
  const kicker = isIndex ? "ПАМЯТКИ К ЗАЩИТЕ" : "ПАМЯТКА К ЗАЩИТЕ";
  const role = isIndex
    ? "Четыре памятки: кто какие слайды ведёт и что важно сказать."
    : meta["Роль"] || "";
  const task = !isIndex && meta["Задача"] ? `<p class="task">${meta["Задача"]}</p>` : "";

  const badges = isIndex
    ? ["10 минут", "4 участника", "12 слайдов"]
    : [meta["Слайды"] ? `Слайды: ${meta["Слайды"]}` : "", meta["Время"] ? `Время: ${meta["Время"]}` : ""].filter(Boolean);

  return `<!doctype html>
<html lang="ru">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<meta name="color-scheme" content="light">
<title>${isIndex ? "Памятки к защите" : title} · FourLingo</title>
<style>${css}</style>
</head>
<body>
<div class="page">
  <header class="top">
    <a class="brand" href="index.html"><img src="assets/logo.png" alt="">FourLingo</a>
    <nav class="nav" aria-label="Памятки">${nav(page.file)}</nav>
  </header>

  <section class="hero">
    <div class="kicker">${kicker}</div>
    <h1>${title}</h1>
    ${role ? `<p class="role">${role}</p>` : ""}
    ${task}
    ${badges.length ? `<div class="badges">${badges.map((b) => `<span class="badge">${b}</span>`).join("")}</div>` : ""}
  </section>

  <main class="content">
${html}
  </main>

  <footer class="footer">
    <span>FourLingo · командная работа · декабрь 2026</span>
  </footer>
</div>
</body>
</html>
`;
}

for (const page of pages) {
  const out = buildPage(page);
  fs.writeFileSync(path.join(DIR, page.file), out, "utf8");
  console.log(`wrote ${page.file}`);
}
