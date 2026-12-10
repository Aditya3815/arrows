const path=require('path'),Module=require('module');
const o=Module._load;Module._load=function(r){if(r==='./config')return{CONFIG:{HEARTS:3}};if(r==='./rng')return{rng:s=>()=>0.5};return o.apply(this,arguments)};
const E=require(''+__dirname+'/../Docs/reference-js/engine.js');Module._load=o;
function rnd(seed){let a=seed;return()=>{a|=0;a=a+0x6d2b79f5|0;let t=Math.imul(a^a>>>15,1|a);t=t+Math.imul(t^t>>>7,61|t)^t;return((t^t>>>14)>>>0)/4294967296}}
function stats(level,runs=300){const R=rnd(7);let wasted=0,steps=0,firstFree=0,minFrac=1,sumFrac=0;
 for(let k=0;k<runs;k++){let s=E.createState(level);let n=0,sf=0;
  while(s.status==='playing'){const free=E.freeArrows(s);const alive=s.alive.filter(Boolean).length;
   wasted+=alive/free.length-1;sf+=free.length/alive;n++;
   s=E.tap(s,free[Math.floor(R()*free.length)]).state;}
  steps+=n;sumFrac+=sf/n;}
 return{blindWaste:wasted/runs,freeFrac:sumFrac/runs}}
const f=process.argv[2];const d=JSON.parse(require('fs').readFileSync(f));
const arr=d.map(e=>e.level||e);
arr.forEach((l,i)=>{const s=stats(l);console.log(String(i+1).padStart(3),l.name.padEnd(8),(l.W+'x'+l.H).padEnd(6),'cab',String(l.arrows.length).padStart(2),'mir',l.mirrors.length,'blind-wasted-taps',s.blindWaste.toFixed(1).padStart(5),'free/alive',s.freeFrac.toFixed(2))});
