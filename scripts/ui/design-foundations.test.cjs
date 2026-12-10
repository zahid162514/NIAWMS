const {checks, check}=require('../quality/assertions.cjs').createChecks();
const {layoutSource}=require('../quality/layout-source.cjs');
// Dependency-free source/behavior checks; DOM mocks are not browser acceptance.
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict'),vm=require('node:vm');
const root=path.resolve(__dirname,'../..'),web=path.join(root,'src/NIAWMS.Web'),www=path.join(web,'wwwroot');

const read=p=>fs.readFileSync(p,'utf8');
const files=dir=>fs.readdirSync(dir,{withFileTypes:true}).flatMap(e=>e.isDirectory()?files(path.join(dir,e.name)):[path.join(dir,e.name)]);
const css=files(path.join(www,'css')).filter(p=>p.endsWith('.css')).map(read).join('\n');
const defs=new Set([...css.matchAll(/(--[\w-]+)\s*:/g)].map(m=>m[1]));
check('All CSS custom properties referenced are defined',[...css.matchAll(/var\((--[\w-]+)/g)].every(m=>defs.has(m[1])));
const buttons=files(path.join(web,'Views')).filter(p=>p.endsWith('.cshtml')).flatMap(p=>[...read(p).matchAll(/<button\b[^>]*>/g)].map(m=>m[0]));
check(`${buttons.length} Razor button definitions opt in to explicit styling`,buttons.every(b=>b.includes('class="button ')||b.includes('class="nav-link sign-out"')));
for(const layout of ['_Layout','_AuthLayout'])check(`${layout} loads form state script`,layoutSource(web,layout).includes('~/js/core/form-state.js'));
const tokens=Object.fromEntries([...read(path.join(www,'css/core/foundation.css')).matchAll(/(--[\w-]+):\s*(#[0-9a-fA-F]{6})(?=;)/g)].map(m=>[m[1].slice(2),m[2]]));
const lum=h=>[1,3,5].map(i=>parseInt(h.slice(i,i+2),16)/255).map(v=>v<=.04045?v/12.92:((v+.055)/1.055)**2.4).reduce((a,v,i)=>a+v*[.2126,.7152,.0722][i],0);
for(const [a,b,min] of [['ink','surface',4.5],['muted','surface',4.5],['muted','canvas',4.5],['muted','surface-soft',4.5],['on-primary','primary',4.5],['on-primary','primary-hover',4.5],['on-primary','danger',4.5],['on-primary','danger-hover',4.5],['sidebar-muted','sidebar',4.5],['sidebar-text','sidebar-active',4.5],['accent','sidebar',4.5],['success','success-bg',4.5],['warning','warning-bg',4.5],['danger','danger-bg',4.5],['control-border','surface',3],['focus','surface',3],['disabled-ink','disabled-bg',4.5]]){
 const x=lum(tokens[a]),y=lum(tokens[b]),ratio=(Math.max(x,y)+.05)/(Math.min(x,y)+.05);check(`Contrast ${a}/${b}: ${ratio.toFixed(2)}:1`,ratio>=min);
}
function element(){const attrs=new Map();return {textContent:'',setAttribute:(k,v)=>attrs.set(k,v),getAttribute:k=>attrs.get(k)??null,removeAttribute:k=>attrs.delete(k),disabled:false};}
function form(){return {children:[],handlers:{},append(e){this.children.push(e)},addEventListener(k,v){this.handlers[k]=v}};}
const a=form(),b=form(),window={handlers:{},addEventListener(k,v){this.handlers[k]=v}},jobs=[];
const document={querySelectorAll:s=>{assert.equal(s,'form[method="post" i]');return [a,b]},createElement:element};
vm.runInNewContext(read(path.join(www,'js/core/form-state.js')),{document,window,queueMicrotask:fn=>jobs.push(fn)});
const submitter=element();submitter.name='Approve';submitter.value='false';
function event(btn,cancelled=false){return {submitter:btn,defaultPrevented:cancelled,preventDefault(){this.defaultPrevented=true}}}
function flush(){while(jobs.length)jobs.shift()()}
check('Live region initialized before submission',a.children[0].getAttribute('role')==='status'&&a.children[0].textContent==='');
let ev=event(submitter,true);a.handlers.submit(ev);check('Canceled submit does not lock the form',!submitter.getAttribute('data-pending'));
ev=event(submitter);a.handlers.submit(ev);flush();check('Valid submit enters pending state without preventing native submission',!ev.defaultPrevented&&submitter.getAttribute('data-pending')==='true'&&a.children[0].textContent==='Submitting…');
check('Named reject submitter preserved',!submitter.disabled&&submitter.name==='Approve'&&submitter.value==='false');
const dup=event(element());a.handlers.submit(dup);check('Repeated submit is blocked',dup.defaultPrevented);
const other=event(element());b.handlers.submit(other);flush();check('Independent forms have independent state',!other.defaultPrevented);
window.handlers.pageshow();check('Back/forward reset clears all pending attributes and status',submitter.getAttribute('aria-disabled')===null&&submitter.getAttribute('data-pending')===null&&a.children[0].textContent===''&&b.children[0].textContent==='');
ev=event(submitter);a.handlers.submit(ev);ev.preventDefault();flush();check('Later-canceled submission clears pending state',!submitter.getAttribute('data-pending'));
ev=event(null);a.handlers.submit(ev);flush();check('Implicit submit with no button handled',!ev.defaultPrevented&&a.children[0].textContent==='Submitting…');window.handlers.pageshow();
console.log(JSON.stringify({passed:checks.length,scope:'Static CSS/source checks and mocked DOM submission tests; no MVC or browser acceptance.',checks},null,2));
