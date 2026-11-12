import { readFile } from "node:fs/promises";

const source = await readFile(new URL("../FourLingo.UI/wwwroot/tokens.css", import.meta.url), "utf8");
const declarations = new Map(
    [...source.matchAll(/--fl-color-([a-z0-9-]+):\s*([^;]+);/gi)]
        .map(([, name, value]) => [name, value.trim()]),
);

function resolveColor(name) {
    const value = declarations.get(name);
    if (!value) {
        return undefined;
    }
    if (/^#[0-9a-f]{6}$/i.test(value)) {
        return value.toLowerCase();
    }
    const alias = value.match(/^var\(--fl-color-([a-z0-9-]+)\)$/i)?.[1];
    return alias ? resolveColor(alias) : undefined;
}

function luminance(hex) {
    const [red, green, blue] = hex.match(/[0-9a-f]{2}/gi).map((channel) => parseInt(channel, 16) / 255);
    const linear = [red, green, blue].map((channel) =>
        channel <= 0.04045 ? channel / 12.92 : ((channel + 0.055) / 1.055) ** 2.4,
    );
    return 0.2126 * linear[0] + 0.7152 * linear[1] + 0.0722 * linear[2];
}

function contrast(foreground, background) {
    const first = luminance(foreground);
    const second = luminance(background);
    return (Math.max(first, second) + 0.05) / (Math.min(first, second) + 0.05);
}

const pairs = [
    ["text", "canvas", 4.5],
    ["text-muted", "canvas", 4.5],
    ["text", "surface", 4.5],
    ["text", "brand-500", 4.5],
    ["text", "success", 4.5],
    ["locked-text", "locked", 4.5],
    ["brand-700", "brand-50", 4.5],
    ["brand-600", "canvas", 4.5],
    ["success-strong", "success", 4.5],
    ["warning-text", "warning-surface", 4.5],
    ["danger", "danger-surface", 4.5],
    ["info", "info-surface", 4.5],
    ["text-on-brand", "brand-600", 4.5],
    ["text-on-brand", "brand-700", 4.5],
    ["text-on-brand", "danger", 4.5],
    ["border-strong", "surface", 3],
    ["focus-ring", "surface", 3],
];

let failed = false;
for (const [foregroundName, backgroundName, minimum] of pairs) {
    const foreground = resolveColor(foregroundName);
    const background = resolveColor(backgroundName);
    if (!foreground || !background) {
        console.error(`Missing color token: ${foregroundName} or ${backgroundName}`);
        failed = true;
        continue;
    }

    const ratio = contrast(foreground, background);
    const result = ratio >= minimum ? "PASS" : "FAIL";
    console.log(`${result} ${foregroundName}/${backgroundName}: ${ratio.toFixed(2)}:1 (minimum ${minimum}:1)`);
    failed ||= ratio < minimum;
}

if (failed) {
    process.exitCode = 1;
}
