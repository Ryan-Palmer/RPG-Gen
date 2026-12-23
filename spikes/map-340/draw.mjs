// #340 offline: draws sheets from trial.fsx in the mock-up's style, the whole shroud lifted. Names are made up here, as
// long as the real ones; drawings are picked by number. Needs the mock-up's source (.run/mockups/map-1.src.html).
// Usage: node draw.mjs <main checkout> <sheets.json> <out folder> [<words a set must hold>]
import fs from "node:fs";
import { createRequire } from "node:module";
const [, , main, sheetsPath, out, only = ""] = process.argv;
const { chromium } = createRequire(`${main}/package.json`)("@playwright/test");
const fonts = fs.readFileSync(`${main}/.run/mockups/map-1.html`, "utf8").match(/@font-face\{.*\}/g).join("\n");
const source = fs.readFileSync(`${main}/.run/mockups/map-1.src.html`, "utf8").replaceAll("\r\n", "\n");

const words = ["Tansy", "Hollin", "Crake", "Marl", "Sedge", "Osk", "Pell", "Thorn", "Wick", "Rook", "Adder", "Fen", "Gorse", "Hob", "Lower", "Old", "Bellwright", "Saltmarsh"], ends = ["Row", "Mill", "Steps", "Gate", "Yard", "Cross", "Barn", "Hollow", "Landing", "Stair", "Well", "End", "Inn", "Quay"];
const all = ["", "The "].flatMap((the) => ["", ...words].flatMap((before) => words.flatMap((word) => ends.map((end) => `${the}${before && before + " "}${word} ${end}`))));
/** A made-up name of just so many letters (longer than any: two of them). */
const named = (letters, seed) => {
  const fit = all.filter((name) => name.length === Math.max(7, letters));
  return fit.length ? fit[(seed * 37) % fit.length] : `${named(letters - 18, seed)} above ${named(11, seed + 1)}`;
};
const kinds = [["inn", "field"], ["mill", "wood"], ["hives", "wood"], ["stones", "moor"], ["quarry", "hill"], ["kilns", "field"], ["abbey", "wood"], ["farm", "field"], ["beacon", "hill"], ["town", "field"], ["mine", "peak"], ["pans", "marsh"]];

const once = (text, a, b) => { if (text.split(a).length !== 2) throw Error("not once: " + a.slice(0, 80)); return text.replace(a, () => b); };
const between = (text, a, b, put) => { const i = text.indexOf(a), j = text.indexOf(b, i); if (i < 0 || j < 0) throw Error("not found: " + a); return text.slice(0, i) + put + text.slice(j); };
function page(sheet) {
  const places = Object.fromEntries(sheet.Places.map((p, i) => { const [kind, land] = kinds[(i * 5 + sheet.Number) % kinds.length]; return [p.Id, { n: named(p.Letters, i + sheet.Number), kind, land, at: [p.X, p.Y], says: "" }]; }));
  let h = source.replace("/*FONTS*/", () => fonts);
  h = between(h, "const PLACES = {", "const WAYS", `const PLACES = ${JSON.stringify(places)};\n`);
  h = between(h, "const WAYS", "const COAST", `const WAYS = ${JSON.stringify(sheet.Roads.map((r) => [r.From, r.To, r.Bend]))};\n`);
  h = between(h, "const COAST", "// ---------- small tools", "const COAST = [[1900,-20],[1900,960]], RIVER = [[1900,-20],[1900,960]];\n\n");
  // the road exactly as Layout.road has it
  h = between(h, "  const mid = (t, k)", "  return { a, b, all", "  const all = Array.from({ length: 41 }, (_, i) => { const t = i / 40, lean = bend * 4 * t * (1 - t); return [p[0] + dx * t - dy * lean, p[1] + 14 + dy * t + dx * lean]; });\n");
  h = once(h, "!(at[0] < 470 && at[1] - tall < 262)", "!(at[0] < 470 && at[1] - tall < 262) && !(at[0] > 1270 && at[1] > 680)");
  h = once(h, `<g transform="translate(\${px} \${py})">`, `<g transform="translate(\${px} \${py}) scale(.76)">`);
  h = once(h, `y="42">\${p.n}</text>`, `y="42">\${broken(p.n).map((row, i) => \`<tspan x="0" dy="\${i ? 20 : 0}">\${row}</tspan>\`).join("")}</text>`);
  h = once(h, `const seeded =`, `const broken = (name) => { const rows = Math.max(1, Math.ceil(name.length / 18)), size = name.length / rows; return name.split(" ").reduce((all, word) => all.length && (all.at(-1) + " " + word).length <= size + 5 ? [...all.slice(0, -1), all.at(-1) + " " + word] : [...all, word], []); };\nconst seeded =`);
  h = once(h, `here: "ferry", been: { ferry: [1, 2, 8], heron: [3, 4, 5] }, gone: ["ferry|heron"], page: 8, think: ["light"], told: ["town"]`, `here: "${sheet.Places[0].Id}", been: Object.fromEntries(Object.keys(PLACES).map((id) => [id, [1]])), gone: WAYS.map(([a, b]) => a + "|" + b), page: 8, think: [], told: []`);
  h = once(h, " + ship + whale", "");
  return once(h, "</style>", ".workbench { display: none !important; }</style>");
}

fs.mkdirSync(out, { recursive: true });
const browser = await chromium.launch(), tab = await browser.newPage({ viewport: { width: 1600, height: 1000 } });
tab.on("pageerror", (error) => console.log("ERR", error.message));
for (const sheet of JSON.parse(fs.readFileSync(sheetsPath, "utf8")).filter((sheet) => sheet.Set.includes(only))) {
  const name = `${sheet.Set.replace(/[^a-z0-9]+/gi, "-")}-${sheet.Rank}`;
  fs.writeFileSync(`${out}/${name}.html`, page(sheet));
  await tab.goto(`file:///${out.replaceAll("\\", "/")}/${name}.html`); await tab.waitForTimeout(3200);
  // Do the names touch as the browser sets them? (The layout only guesses how wide a letter is.)
  const touching = await tab.evaluate(() => { const boxes = [...document.querySelectorAll(".label")].map((label) => label.getBoundingClientRect()); return boxes.flatMap((a, i) => boxes.slice(i + 1).filter((b) => a.left < b.right && b.left < a.right && a.top < b.bottom && b.top < a.bottom)).length; });
  await tab.screenshot({ path: `${out}/${name}.png` });
  console.log(`${name}: crossings ${sheet.Crossings}, names crossed ${sheet.OverNames}, roads lost ${sheet.Lost}, on slips ${sheet.NoRoom}, names touching in the browser ${touching}`);
}
await browser.close();
