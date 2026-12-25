// #502: how the plan was marked against how the page ended (places not told). node steps.cjs <swap.txt from "swap.cjs <run2> all">
const t=require('fs').readFileSync(process.argv[2],'utf8').split('\n');const m={};let cur;
for(const l of t){const h=l.match(/^(head|new) \| (\d+) \| (\w+) \| (\w+) \| (\w+) \| ([^|]+) \| plan \| (\d)/);if(h){cur={arm:h[1],label:h[4],kind:h[5],plan:h[7]}}
 else if(cur&&l.startsWith('  PLAN')){const imp=(l.match(/\{"Impossible"/g)||[]).length,known=/known (exit|path|location|destination)|visible destination/i.test(l);const k=`${cur.kind} ${imp===2?'both Impossible':imp?'one Impossible':known?'NoRoll: "known way"':'other'}`;m[k]??={n:0,ELSEWHERE:0,ONWAY:0,THERE:0,NOT:0,REFUSED:0};m[k].n++;m[k][cur.label]++;cur=null}}
console.table(m);
