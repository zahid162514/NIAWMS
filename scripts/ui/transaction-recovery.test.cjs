const {checks, check}=require('../quality/assertions.cjs').createChecks();
const {layoutSource}=require('../quality/layout-source.cjs');
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict'),vm=require('node:vm');
const root=path.resolve(__dirname,'../..','src/NIAWMS.Web'),read=p=>fs.readFileSync(path.join(root,p),'utf8');

const summary=read('Views/Shared/_AssetValidation.cshtml');
check('Explicit allowlist for server-rendered links',summary.includes('ValidationTargets')&&summary.includes('target is not null'));
check('Unknown keys stay plain text',summary.includes('else{@message}'));
check('No exception details exposed for empty message',summary.includes('string.IsNullOrWhiteSpace(error.ErrorMessage)')&&!summary.includes('error.Exception'));
for(const f of ['Account/Login','Account/ChangePassword','Account/ResetPassword','Account/Mfa','Account/SetupMfa','Assets/Create','Assets/Edit','Assets/Find','Catalog/Edit','Custody/Checkout','Custody/Return','Custody/Find','Maintenance/Find','Maintenance/Asset','Maintenance/Ticket','Requests/Draft','Stock/Post','StockReview/Operation','StockReview/Count','StockReview/Adjustment','Admin/Accounts','Admin/Organization','Locations/_MasterEditor']) check(`${f} supplies error targets`,read(`Views/${f}.cshtml`).includes('ValidationTargets'));
for(const f of ['Stock/Retry','StockReview/RetryAction','StockReview/RetryOperation','Requests/Retry','Custody/Retry','Maintenance/Retry']) {const s=read(`Views/${f}.cshtml`);check(`${f} shares uncertainty message and preserves retry key`,s.includes('_UnconfirmedNotice')&&s.includes('OperationKey')&&s.includes('method="post"'));}
for(const f of ['Assets/Index','Requests/Index','Reports/Table','StockReview/Counts','StockReview/Adjustments','Stock/Index','Stock/Movements','Custody/Approved','Custody/Index'])check(`${f} renders contextual empty message`,read(`Views/${f}.cshtml`).includes('_EmptyMessage'));
for(const f of ['_Layout','_AuthLayout'])check(`${f} includes feedback styles`,layoutSource(path.resolve(__dirname,'../../src/NIAWMS.Web'),f).includes('~/css/components/feedback.css'));
check('General error does not replay mutation',!read('Views/Home/Error.cshtml').includes('method="post"')&&read('Views/Home/Error.cshtml').includes('result may not be known'));
function element(){const attrs=new Map();return {textContent:'',setAttribute:(k,v)=>attrs.set(k,v),getAttribute:k=>attrs.get(k)??null,removeAttribute:k=>attrs.delete(k),disabled:false};}
const form={children:[],handlers:{},append(e){this.children.push(e)},addEventListener(k,v){this.handlers[k]=v}};
const jobs=[],timers=new Map();let id=0;const win={handlers:{},addEventListener(k,v){this.handlers[k]=v},setTimeout(fn,ms){assert.equal(ms,8000);timers.set(++id,fn);return id},clearTimeout(i){timers.delete(i)}};
vm.runInNewContext(read('wwwroot/js/core/form-state.js'),{document:{querySelectorAll:()=>[form],createElement:element},window:win,queueMicrotask:fn=>jobs.push(fn)});
const button=element();button.name='Approve';button.value='false';const evt=()=>({submitter:button,defaultPrevented:false,preventDefault(){this.defaultPrevented=true}});const flush=()=>{while(jobs.length)jobs.shift()()};
let e=evt();form.handlers.submit(e);flush();check('Pending leaves named submitter enabled',!e.defaultPrevented&&!button.disabled&&button.value==='false');
check('Delayed feedback scheduled',timers.size===1);const stale=[...timers.values()][0];stale();check('Slow state is not a failure or success',form.children[0].textContent.includes('Still waiting')&&button.getAttribute('data-pending')==='true');
e=evt();form.handlers.submit(e);check('Long wait never unlocks duplicate submission',e.defaultPrevented);
win.handlers.pageshow();check('History reset clears delay and status',timers.size===0&&form.children[0].textContent==='');
stale();check('Old timer cannot update a reset form',form.children[0].textContent==='');
e=evt();form.handlers.submit(e);e.preventDefault();flush();check('Canceled search or action clears delay',timers.size===0&&!button.getAttribute('data-pending'));
console.log(JSON.stringify({passed:checks.length,scope:'Static source and mocked submission checks; not compiled MVC.',checks},null,2));
