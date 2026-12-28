// node spikes/last-page-569/tally.mjs <key.json>: the four readers' tables (28 December) against the marks.
import fs from 'fs';
const key = JSON.parse(fs.readFileSync(process.argv[2], 'utf8'));
// Each file: ENDS (Y, P, N), then NEW, SAYS, FALSE, HIDDEN (Y, N).
const read = {
  1: 'YNYNN NYNNN NNNNN NYNNN YNYNN PYYNN PYYNN NYNNN YNYNN YNYNN NYNNN YYYNN NYNNY NNNNN',
  2: 'NYNNN YYYNN PNNNN NNNNN YNYYN YNYNN NNNNN NNNNN NYNYN YNYNY NNNNN YNYNN NYNNN YNYNN',
  3: 'NYNNN YYYNN YNYNN PYYNN NYNNN YYYNN NNNNN NYNNN YNYNN NNNNN NYNNN YNYNY YYYNN PNYNN',
  4: 'PYYNN YNYNN NYNYN NYNNN YNYNN YNYNN NYNNN NNNNN NYNNN NYNNN YNYYN YNYNN NNNNN NNNNN' };
const rows = Object.entries(read).flatMap(([r, t]) => t.split(' ').map((a, i) => ({ r: +r, a, ...key[`${r}/${String(i + 1).padStart(2, '0')}.md`] })));
const kind = p => p === 'unseen-01' ? 'natural' : +p.slice(-2) <= 9 ? 'settled' : 'lost';
const names = ['ENDS', 'NEW', 'SAYS', 'FALSE', 'HIDDEN'];
// A reading: every page of an arm once. Readers 1 and 2 make the first, 3 and 4 the second.
for (const [n, readers] of [[1, [1, 2]], [2, [3, 4]]]) for (const arm of ['today', 'new']) {
  const mine = rows.filter(x => readers.includes(x.r) && x.arm === arm);
  const count = (q, list) => list.filter(x => x.a[q] === 'Y').length;
  console.log(`reading ${n} ${arm.padEnd(5)} (${mine.length}):`, names.map((q, i) => `${q} ${count(i, mine)}`).join('  '), ` partly ${mine.filter(x => x.a[0] === 'P').length}`,
    '| ends, by kind:', ['natural', 'settled', 'lost'].map(k => { const l = mine.filter(x => kind(x.page) === k); return `${k} ${count(0, l)}/${l.length}`; }).join(', '));
}
for (const p of [...new Set(rows.map(x => x.page))].sort()) console.log(p, kind(p).padEnd(7), ['today', 'new'].map(arm => `${arm} ` + rows.filter(x => x.page === p && x.arm === arm).map(x => `${x.a}(${x.r})`).join(' ')).join('   '));
