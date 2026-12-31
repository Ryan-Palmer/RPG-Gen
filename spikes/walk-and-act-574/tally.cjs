// node tally.cjs <rows.tsv> : the counts of count.fsx, and the rule against #574's two blind labellers (gate, tune, gate-2).
const fs=require('fs');const dir='spikes/swallowed-walk-574/';
const rows=fs.readFileSync(process.argv[2],'utf8').split('\n').filter(Boolean).map(l=>{l=l.trimEnd();const c=l.split('\t');return{run:c[0],story:c[1],page:c[2],fires:c[3]=='fires',near:c[4]=='near',open:c[5]=='open',today:c[6]=='today',more:c[7]=='more',rolled:c[8]=='rolled',log:c[9],place:c[10],words:c[11],quiet:c[12]=='quiet',clear:c[13]=='clear',checks:c[14]}});
const lines=l=>new Set(l.map(r=>r.words)).size;
const show=(name,l)=>{const n=k=>l.filter(r=>r.log==k).length;console.log(name.padEnd(58),`pages ${l.length} lines ${lines(l)} | there ${n('there')} stayed ${n('stayed')} elsewhere ${n('elsewhere')}`)};
for(const[era,l]of[['all',rows],['since 27 Dec',rows.filter(r=>r.run>='20261227')]]){
 console.log('==',era);show('names a known place, word of going',l);
 const near=l.filter(r=>r.near&&r.open);show(' near and open',near);
 const f=near.filter(r=>r.fires);show(' the rule fires',f);
 for(const m of[false,true])for(const d of[false,true])show(`   ${m?'more after the name':'the going only'}, ${d?'rolled':'no roll'}`,f.filter(r=>r.more==m&&r.rolled==d));
 show('   of these fires today already (a told way)',f.filter(r=>r.today));
 show(' near and open, rule silent',near.filter(r=>!r.fires));
 const w=near.filter(r=>r.fires||r.quiet);show(' the rule, "quietly" allowed',w);show('   and nothing stands against it',w.filter(r=>r.clear));show('     of these the wide rule adds to today',w.filter(r=>r.clear&&!r.today));
 const s={};for(const r of w.filter(r=>r.clear&&r.log!='there'))for(const c of (r.checks||'none').split(','))s[c]=(s[c]??0)+1;console.log('     rolls where they did not arrive',JSON.stringify(s));
 show(' far, rule fires',l.filter(r=>!r.near&&r.fires));
}
const key=r=>[r.run,r.story,r.page].join('|');const by=new Map(rows.map(r=>[key(r),r]));
const lab=f=>new Map(fs.readFileSync(dir+f,'utf8').split('\n').filter(Boolean).map(l=>l.trim().split('\t').slice(0,2)));
const t={};const wrong=[],missed=[];
for(const[set,a,b]of[['gate','labels-one.txt','labels-two.txt'],['tune','labels-one.txt','labels-two.txt'],['gate-2','labels-2-one.txt','labels-2-two.txt']]){
 const A=lab(a),B=lab(b);for(const l of fs.readFileSync(dir+set+'.tsv','utf8').split('\n').filter(Boolean)){const c=l.split('\t');const x=A.get(c[0]),y=B.get(c[0]);const r=by.get([c[1],c[2],c[3]].join('|'));
 const k=x==y?x:'differ';const g=!r?'not counted':(r.fires||r.quiet)&&r.near&&r.open&&(process.argv[3]!='clear'||r.clear)?(r.place==c[5]?'fires':'fires, other place'):'silent';(t[k]??={})[g]=(t[k][g]??0)+1;
 if(g.startsWith('fires')&&k!='ALL')wrong.push(k+' '+c[5]+' | '+r.words);if(g=='silent'&&k=='ALL')missed.push(r.words)}}
console.table(t);console.log('WRONG\n'+wrong.join('\n'));console.log('MISSED\n'+missed.slice(0,45).map(w=>w.slice(0,190)).join('\n'));
