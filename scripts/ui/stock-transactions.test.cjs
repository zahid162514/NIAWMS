const {checks, check}=require('../quality/assertions.cjs').createChecks();
const {layoutSource}=require('../quality/layout-source.cjs');
const fs=require('fs'),path=require('path'),assert=require('assert'),vm=require('vm');
const root=path.resolve(__dirname,'../../src/NIAWMS.Web'),read=p=>fs.readFileSync(path.join(root,p),'utf8');

const post=read('Views/Stock/Post.cshtml'),transfer=read('Views/StockReview/Operation.cshtml'),partial=read('Views/Stock/_BalancePreview.cshtml'),controller=read('Controllers/StockController.cs'),movement=read('Views/Stock/Movement.cshtml');
check('Receipt and issue share exact preview component',post.includes('new StockBalancePreview(Model.Target, Model.Issue ? "issue" : "receive")'));
check('Transfer shares preview, count and adjustment do not',transfer.includes('@if(transfer){<partial name="~/Views/Stock/_BalancePreview.cshtml"'));
check('Server preview is authorized and read-only',controller.includes('await stock.TargetAsync(itemId,locationId)')&&controller.includes('[HttpGet("balance-preview")]'));
check('Server returns exact decimal as string and no-store response',controller.includes('balance=StockPayload.Number(target.Balance)')&&controller.includes('ResponseCache(NoStore=true, Location=ResponseCacheLocation.None)'));
check('Advisory notice visible without JS',partial.includes('Without JavaScript')&&partial.includes('server checks the latest balances'));
check('Both destination and source are shown',partial.includes('data-destination-after')&&partial.includes('data-source-after'));
check('Destination refresh cannot submit transaction',partial.includes('type="button"')&&partial.includes('data-destination-refresh hidden'));
check('Recipient field errors link to group',post.includes('id="RecipientChoice"')&&post.includes('IdentityFieldError("RecipientChoice"'));
check('Transfer destination field errors rendered',transfer.includes('IdentityFieldError("ToId"'));
check('Transfer source cannot appear as destination',transfer.includes('Where(l=>l.Id!=input.LocationId)'));
check('Transfer selection preserves original link',transfer.includes('name="relatedMovementId"')&&transfer.includes('name="toId"'));
check('Posted receipt derived from immutable movement leg',movement.includes('leg.BalanceAfter-leg.Delta')&&movement.includes('leg.BalanceAfter')&&movement.includes('leg.CurrentBalance'));
check('Retry retains original payload',['Views/Stock/Retry.cshtml','Views/StockReview/RetryOperation.cshtml'].every(p=>read(p).includes('name="OperationKey"')&&read(p).includes('name="Quantity"')));
check('Scope scripts to stock controllers',layoutSource(path.resolve(__dirname,'../../src/NIAWMS.Web'),'_Layout').includes('controller is "Stock" or "StockReview"){<script src="~/js/features/stock-transactions.js"'));
function element(value=''){return {value,events:{},textContent:'',classList:{toggle(k,v){this[k]=v}},addEventListener(k,fn){this.events[k]=fn}}}
function fixture(mode,unit,balance){
 const q=element(),to=element(),nodes={},pending=[],windowEvents={};
 const form={querySelector:s=>s.includes('Quantity')?q:to};
 const preview={dataset:{mode,unit,balance,itemId:'item',previewUrl:'/stock/balance-preview'},closest:()=>form,querySelector:s=>nodes[s]??=element()};
 const context={document:{querySelectorAll:s=>s==='[data-stock-preview]'?[preview]:[]},window:{addEventListener(k,fn){(windowEvents[k]??=[]).push(fn)}},location:{origin:'https://local.test'},URL,AbortController,fetch:(url,opts)=>new Promise(resolve=>pending.push({url,opts,resolve}))};
 vm.runInNewContext(read('wwwroot/js/core/interaction-utils.js')+'\n'+read('wwwroot/js/features/stock-transactions.js'),context);
 return {q,to,nodes,pending,windowEvents,get:key=>nodes[`[data-${key}]`]?.textContent,set:v=>{q.value=v;q.events.input()}};
}
async function main(){
 let f=fixture('receive','M','0.1');f.set('0.2');check('Fractional receipt exact',f.get('source-after')==='0.3 M');
 f=fixture('receive','M','999999999999999.998');f.set('0.001');check('Maximum exact with no float rounding',f.get('source-after')==='999,999,999,999,999.999 M');f.set('0.002');check('Overflow flagged',f.get('stock-message').includes('exceeds'));
 f=fixture('issue','EA','120');f.set('25');check('Issue subtracts exact quantity',f.get('source-after')==='95 EA'&&f.get('source-change')==='−25 EA');f.set('121');check('Insufficient stock is advisory',f.get('stock-message').includes('insufficient'));f.set('1.5');check('Whole-unit rule applied',f.get('stock-message').includes('whole')&&f.get('source-after')==='—');f.set('0');check('Zero quantity rejected in preview',f.get('source-after')==='—');f.set('');check('Blank quantity resets preview',f.get('stock-message').includes('Enter a quantity'));
 f=fixture('transfer','KG','8.125');f.set('2.125');check('Transfer source estimate exact',f.get('source-after')==='6 KG');f.to.value='A';const first=f.to.events.change();f.to.value='B';const second=f.to.events.change();check('Previous destination fetch canceled',f.pending[0].opts.signal.aborted);check('Read requests same-origin and no-store',f.pending[1].url.origin==='https://local.test'&&f.pending[1].opts.cache==='no-store');
 f.pending[1].resolve({ok:true,json:async()=>({balance:'1.125',unit:'KG'})});await second;check('Destination addition exact',f.get('destination-after')==='3.25 KG');f.pending[0].resolve({ok:true,json:async()=>({balance:'100',unit:'KG'})});await first;check('Stale response ignored',f.get('destination-after')==='3.25 KG');
 f.to.value='C';const third=f.to.events.change();check('Changing destination clears old estimate',f.get('destination-after')==='—');f.pending[2].resolve({ok:false});await third;check('Failed fetch preserves source and reports retry',f.get('destination-status').includes('Refresh')&&f.get('source-after')==='6 KG');
 const employee=element('e1'),department=element(),eField={},dField={},radios=[element('employee'),element('department')],modes={querySelectorAll:()=>radios};const group={querySelector:s=>({'[name="RecipientEmployeeId"]':employee,'[name="RecipientDepartmentId"]':department,'[data-recipient-employee]':eField,'[data-recipient-department]':dField,'[data-recipient-modes]':modes})[s]};
 vm.runInNewContext(read('wwwroot/js/core/interaction-utils.js')+'\n'+read('wwwroot/js/features/stock-transactions.js'),{document:{querySelectorAll:s=>s==='[data-recipient]'?[group]:[]},window:{addEventListener(){}}});
 check('Existing employee selection remains active',employee.required&&!employee.disabled&&department.disabled);radios[1].events.change();check('Department switch excludes employee without destroying value',employee.disabled&&employee.value==='e1'&&department.required&&!department.disabled);radios[0].events.change();check('Switching back restores original choice',employee.value==='e1'&&!employee.disabled&&department.disabled);
 console.log(JSON.stringify({passed:checks.length,scope:'Static and mocked interactions; not browser or .NET acceptance',checks},null,2));
}
main().catch(e=>{console.error(e);process.exitCode=1});
