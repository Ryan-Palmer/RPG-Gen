"""#500: the blind sheet for the gate. Usage: python -I gate-sheets.py <head.jsonl> <new.jsonl> <ctx.jsonl> <out folder>"""
import json, sys, random, re
head, new, ctx, out = sys.argv[1:]
rd = lambda f: {x['Case']: x for x in map(json.loads, open(f, encoding='utf8'))}
arms, ctx = {'head': rd(head), 'new': rd(new)}, rd(ctx)
both = [c for c in ctx if all(c in a and a[c]['Note'] and a[c]['Page'] for a in arms.values())]
print('pages in both arms with the note:', len(both), 'left out:', [c for c in ctx if c not in both])
items = [(c, a) for c in both for a in arms]; random.seed(5001); random.shuffle(items)
key = open(out + '/key.tsv', 'w', encoding='utf8', newline='\n'); o = open(out + '/pages.md', 'w', encoding='utf8', newline='\n')
bullets = lambda xs: '\n'.join('- ' + x for x in xs) or '- (none)'
for n, (c, a) in enumerate(items, 1):
    x, k = arms[a][c], ctx[c]; key.write(f"P{n:03}\t{a}\t{k['Kind']}\t{c}\n")
    o.write(f"## P{n:03}\n\nTHE PLACE: {k['Place']}\nHERE: {'; '.join(k.get('Here') or []) or '(nothing listed)'}\nTHE PARTY: {', '.join(k['Party'])}\n\nFOUND EARLIER:\n{bullets((k.get('Found') or [])[-6:])}\n\n"
            f"THE DM'S CLUES (the players do not know them):\n{bullets(k.get('Clues') or [])}\n\nTHE PAGE BEFORE:\n{x['Before'][-1] if x['Before'] else ''}\n\nTHE PLAYER WROTE:\n{x['Input']}\n\nTHE DICE:\n{x['Rolls']}\n\nTHE PAGE:\n{x['Page']}\n\n")
