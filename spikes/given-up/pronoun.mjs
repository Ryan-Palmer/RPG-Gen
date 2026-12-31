// Lines that give up "it" or "them": the wide net of count.fsx reads only a thing's name. node pronoun.mjs <evals/runs> <first run> <file with other pages.jsonl>
import fs from 'fs'; import path from 'path';
const [, , runs, first, others] = process.argv, files = fs.readFileSync(others, 'utf8').split(/\r?\n/).filter(Boolean);
const walk = (dir, deep) => { for (const e of fs.readdirSync(dir, { withFileTypes: true })) { const p = path.join(dir, e.name); if (e.isDirectory() && deep < 3) walk(p, deep + 1); else if (e.name === 'pages.jsonl') files.push(p); } };
for (const run of fs.readdirSync(runs)) if (run >= first && !run.includes('sheet') && fs.statSync(path.join(runs, run)).isDirectory()) walk(path.join(runs, run), 0);
const stay = /\b(?:(?:leaves?|puts?|sets?|lays?|drops?|throws?|toss(?:es)?|flings?|hurls?|heaves?|casts?|kicks?)\s+(?:it|them)\s+(?:\w+\s+)?(?:here|there|behind|away|down|aside|over\s?board|lying|hanging|tied|in|into|on|off|over|under|by|beside)\b|(?:throws?|puts?|lays?|sets?)\s+(?:away|down|aside)\s+(?:his|her|their|my|our)\b)/i;
const seen = new Set(); let pages = 0;
const lines = [];
for (const f of files) { let text; try { text = fs.readFileSync(f, 'utf8'); } catch { continue; }
  for (const l of text.split('\n')) { if (!l.trim()) continue; let p; try { p = JSON.parse(l); } catch { continue; } p = p.Page ?? p.page ?? p; const input = p.Input ?? p.input; if (typeof input !== 'string' || !input) continue; pages++;
    const m = input.replace(/["“][^"”]*["”]/g, '_').match(stay); if (m && !seen.has(input)) { seen.add(input); lines.push(`${path.relative(runs, f).slice(0, 60)} p${p.Number} [${m[0]}] ${input}`); } } }
console.log('lines of pages', pages, 'hits', lines.length); lines.forEach(l => console.log(l));
