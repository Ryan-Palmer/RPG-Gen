"""#568 (from #500): the blind sheet for the gate. Usage: python -I gate-sheets.py <head.jsonl> <new.jsonl> <ctx.jsonl> <out folder>"""
import json, sys, random, re
head, new, ctx, out = sys.argv[1:]
rd = lambda f: {x['Case']: x for x in map(json.loads, open(f, encoding='utf8'))}
arms, ctx = {'head': rd(head), 'new': rd(new)}, rd(ctx)
both = [c for c in ctx if all(c in a and a[c]['Page'] for a in arms.values()) and arms['head'][c]['Rolls'] == arms['new'][c]['Rolls']]
print('pages in both arms with the note:', len(both), 'left out:', [c for c in ctx if c not in both])
items = [(c, a) for c in both for a in arms]; random.seed(5681); random.shuffle(items)
key = open(out + '/key.tsv', 'w', encoding='utf8', newline='\n'); o = open(out + '/pages.md', 'w', encoding='utf8', newline='\n')
bullets = lambda xs: '\n'.join('- ' + x for x in xs) or '- (none)'
for n, (c, a) in enumerate(items, 1):
    x, k = arms[a][c], ctx[c]; key.write(f"P{n:03}\t{a}\t{k['Kind']}\t{c}\n")
    o.write(f"## P{n:03}\n\nTHE PLACE: {k['Place']}\nHERE: {'; '.join(k.get('Here') or []) or '(nothing listed)'}\nTHE PARTY: {', '.join(k['Party'])}\n\nFOUND EARLIER:\n{bullets((k.get('Found') or [])[-6:])}\n\n"
            f"THE DM'S CLUES (the players do not know them):\n{bullets(k.get('Clues') or [])}\n\nTHE PAGE BEFORE:\n{x['Before'][-1] if x['Before'] else ''}\n\nTHE PLAYER WROTE:\n{x['Input']}\n\nTHE DICE:\n{x['Rolls']}\n\nTHE PAGE:\n{x['Page']}\n\n")
pairs = open(out + '/pairs.md', 'w', encoding='utf8', newline='\n'); pkey = open(out + '/pairs-key.tsv', 'w', encoding='utf8', newline='\n')
random.shuffle(both)
for n, c in enumerate(both, 1):
    first, second = random.sample(['head', 'new'], 2); x = arms['head'][c]; pkey.write(f"Q{n:02}\t{first}\t{second}\t{ctx[c]['Kind']}\t{c}\n")
    pairs.write(f"## Q{n:02}\n\nTHE PAGE BEFORE:\n{x['Before'][-1] if x['Before'] else ''}\n\nYOU WROTE:\n{x['Input']}\n\nTHE DICE:\n{x['Rolls']}\n\nONE:\n{arms[first][c]['Page']}\n\nTWO:\n{arms[second][c]['Page']}\n\n")
