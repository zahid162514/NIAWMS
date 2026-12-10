const {checks, check}=require('../quality/assertions.cjs').createChecks();
const {layoutSource}=require('../quality/layout-source.cjs');
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict'),vm=require('node:vm');
const web=path.resolve(__dirname,'../../src/NIAWMS.Web'),read=p=>fs.readFileSync(path.join(web,p),'utf8');

const view=read('Views/Requests/Draft.cshtml'),controller=read('Controllers/RequestsController.cs'),layout=layoutSource(path.resolve(__dirname,'../../src/NIAWMS.Web'),'_Layout');
check('One native POST form, explicitly separate read-only search action',view.match(/<form\b/g).length===1&&view.includes('asp-action="Save"')&&view.includes('formaction="@searchUrl" formnovalidate'));
check('All request fields and original operation identity remain in same form',['Id','Version','OperationKey','AssetId','Purpose','From','Due'].every(n=>view.includes(`name="${n}"`)));
check('Native fallback search calls existing scoped services and never writes',controller.includes('[HttpPost("search-draft")]')&&controller.includes('requests.DetailsAsync(id)).CanEdit')&&controller.slice(controller.indexOf('public async Task<IActionResult> SearchDraft'),controller.indexOf('private async Task<IActionResult> Draft')).includes('return await Draft(input,term,page)')&&!controller.slice(controller.indexOf('public async Task<IActionResult> SearchDraft'),controller.indexOf('private async Task<IActionResult> Draft')).includes('SaveAsync'));
check('Search fallback preserves input on database failure',controller.includes('new RequestDraftPage(input,new([],0,1),term,')&&view.includes('Model.SearchUnavailable'));
check('JSON lookup uses same application authorization and no-store',controller.includes('[HttpGet("asset-options")]')&&controller.includes('[ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]')&&controller.includes('rows=assets.Rows.Select'));
check('Existing save and approval commands retained',controller.includes('requests.SaveAsync(new(input.Id,input.AssetId,input.Purpose')&&controller.includes('VersionToken.Parse(input.Version??"")')&&controller.includes('requests.SubmitAsync(command)')&&controller.includes('requests.DecideAsync(command)'));
check('Field-specific missing asset error',controller.includes('ModelState.AddModelError(nameof(input.AssetId)')&&view.includes('id="AssetId" tabindex="-1"')&&view.includes('AssetId-error asset-selection-help'));
check('Accessible status and paging',view.includes('role="status" aria-atomic="true"')&&view.includes('data-asset-prev')&&view.includes('data-asset-next')&&view.includes('aria-busy="false"'));
check('No browser persistent draft storage',!read('wwwroot/js/features/request-editor.js').match(/localStorage|sessionStorage|indexedDB/));
check('Layout loads external scripts and CSS', ['~/css/components/entity-picker.css','~/js/components/entity-picker.js','~/js/features/request-editor.js'].every(x=>layout.includes(x)));
const selectors=['Assets/Create','Catalog/Edit','Stock/Post','StockReview/Operation','Custody/Return','Admin/Accounts','Admin/_EmployeeEditor','Locations/_MasterEditor'];
check('Shared native selector enhancement across eight views',selectors.every(x=>read('Views/'+x+'.cshtml').includes('data-entity-select')));
class E {
 constructor(tag='div',props={}){Object.assign(this,{tag,events:{},children:[],dataset:{},attrs:{},value:'',hidden:false,textContent:'',checked:false},props)}
 addEventListener(k,fn,capture){this.events[k]=fn;if(k==='submit')this.capture=capture;}
 append(...nodes){for(const n of nodes){this.children.push(n);n.parent=this}}
 replaceChildren(...nodes){this.children=[];this.append(...nodes)}
 setAttribute(k,v){this.attrs[k]=v} focus(){doc.activeElement=this}
 contains(x){return this===x||this.children.some(n=>n.contains(x))}
 closest(){return this.parent} querySelector(s){return walk(this).find(n=>s==='[data-asset-label]'&&'assetLabel' in n.dataset)||null}
}
function walk(node){return node.children.flatMap(n=>[n,...walk(n)])}
let doc;
async function main(){
 const search=new E('input'),results=new E(),selected=new E(),status=new E(),prev=new E('button'),next=new E('button'),duration=new E(),purpose=new E('textarea',{value:'Preserve <draft>'}),from=new E('input',{value:'2026-12-01T10:00'}),due=new E('input',{value:'2026-12-02T11:30'});
 const key=new E('input',{value:'original-operation-key'}),version=new E('input',{value:'original-version'});
 const first=new E('label'),radio=new E('input',{name:'AssetId',value:'asset-a',checked:true}),title=new E('strong',{dataset:{assetLabel:''},textContent:'Asset A'});first.append(radio,title);results.append(first);
 const form=new E('form',{dataset:{pickerUrl:'/requests/asset-options',unsaved:'false'}});form.append(results,selected,search,status,prev,next,duration,purpose,from,due,key,version);
 const mapping={'[data-asset-search]':search,'[data-asset-results]':results,'[data-selected-asset]':selected,'[data-asset-status]':status,'[data-asset-prev]':prev,'[data-asset-next]':next,'[data-request-duration]':duration,'[name="Purpose"]':purpose,'[name="From"]':from,'[name="Due"]':due};
 form.querySelector=s=>s==='input[name="AssetId"]:checked'?walk(form).find(n=>n.name==='AssetId'&&n.checked)||null:mapping[s];
 doc={activeElement:search,querySelector:()=>form,createElement:t=>new E(t)};
 const window=new E('window',{fetch:true,AbortController:true,location:{href:'https://localhost/requests/new'}}),calls=[];
 const fetch=(url,opts)=>new Promise(resolve=>calls.push({url,opts,resolve}));
 let queued,cleared;const timers={setTimeout(fn,ms){queued={fn,ms};return 1},clearTimeout(){cleared=true;queued=null}};
 vm.runInNewContext(read('wwwroot/js/core/interaction-utils.js')+'\n'+read('wwwroot/js/features/request-editor.js'),{document:doc,window,fetch,URL,AbortController,queueMicrotask,...timers});
 const event=submitter=>({submitter,defaultPrevented:false,preventDefault(){this.defaultPrevented=true}});
 const button=new E('button',{dataset:{assetPage:'1'}}),save=new E('button');
 const response=(rows,total=rows.length,page=1,pages=1)=>({ok:true,redirected:false,headers:{get:()=> 'application/json'},json:async()=>({rows,total,page,pages})});
 const flush=()=>new Promise(resolve=>setImmediate(resolve));
 check('Duration computed explicitly in Dhaka time',duration.textContent.includes('1d 1h 30m'));
 search.value='Camera';search.events.input();check('Search uses a 250ms debounce and loading state',queued.ms===250&&results.attrs['aria-busy']==='true');queued.fn();
 check('Only search term and page sent, no draft fields',calls[0].url.searchParams.get('term')==='Camera'&&calls[0].url.searchParams.get('page')==='1'&&!calls[0].url.href.includes('draft'));
 search.value='Mic';let ev=event(button);form.events.submit(ev);check('Search submission intercepted before generic POST feedback',ev.defaultPrevented&&form.capture===true&&calls[0].opts.signal.aborted);
 calls[1].resolve(response([{id:'asset-b',label:'<img onerror=bad>',detail:'Mic'}],27,1,2));await flush();
 check('Search renders text safely and retains selected asset',selected.children[0].children[0].value==='asset-a'&&selected.children[0].children[0].checked&&results.children[0].children[1].children[0].textContent==='<img onerror=bad>');
 check('Purpose, dates and transaction metadata unchanged',purpose.value==='Preserve <draft>'&&from.value==='2026-12-01T10:00'&&due.value==='2026-12-02T11:30'&&key.value==='original-operation-key'&&version.value==='original-version');
 check('Pagination state updated',prev.hidden&&!next.hidden&&next.dataset.assetPage==='2'&&status.textContent.includes('27 matches'));
 calls[0].resolve(response([{id:'obsolete',label:'old',detail:''}]));await flush();check('Late stale responses cannot replace newer results',results.children[0].children[0].value==='asset-b');
 // The mocked DOM does not automatically group radio buttons; model the user's native selection explicitly.
 selected.children[0].children[0].checked=false;results.children[0].children[0].checked=true;
 ev=event(next);form.events.submit(ev);check('Next page requests matching search term and page',calls[2].url.searchParams.get('term')==='Mic'&&calls[2].url.searchParams.get('page')==='2');
 calls[2].resolve(response([],0,2,2));await flush();check('Newly selected radio retained across pagination and empty results',selected.children[0].children[0].value==='asset-b'&&results.children[0].textContent.includes('No eligible')&&next.hidden);
 ev=event(button);form.events.submit(ev);calls[3].resolve({ok:false});await flush();check('Failed search preserves previous selection and offers retry',selected.children[0].children[0].value==='asset-b'&&status.textContent.includes('retained')&&results.attrs['aria-busy']==='false');
 const unload=event(null);window.events.beforeunload(unload);check('Dirty draft warns before leaving',unload.defaultPrevented);
 due.value='2026-12-01T09:00';due.events.input();check('Invalid duration gets contextual feedback',duration.textContent.includes('after the start'));
 ev=event(save);form.events.submit(ev);await flush();const unload2=event(null);window.events.beforeunload(unload2);check('Real save is not intercepted and does not trigger discard warning',!ev.defaultPrevented&&!unload2.defaultPrevented);
 window.events.pageshow();const unload3=event(null);window.events.beforeunload(unload3);check('History restoration reinstates draft warning',unload3.defaultPrevented);
 // R05: malformed or off-origin search endpoints must not strand the draft in loading state.
 form.dataset.pickerUrl='https://other.invalid/asset-options';ev=event(button);form.events.submit(ev);await flush();
 check('Off-origin search rejected without network access; previous selection retained',calls.length===4&&status.textContent.includes('retained')&&results.attrs['aria-busy']==='false'&&selected.children[0].children[0].value==='asset-b');
 form.dataset.pickerUrl='/requests/asset-options';ev=event(button);form.events.submit(ev);calls[4].resolve(response([{id:'asset-c',label:'Camera C',detail:'Camera'}]));await flush();
 check('Valid same-origin search recovers after invalid URL',results.children[0].children[0].value==='asset-c'&&results.attrs['aria-busy']==='false');
 // Exercise native lookup filter independently, preserving option nodes and selected value.
 const opts=['','CAM Camera','MIC Mic','XLR Cable','HDMI Cable','Room A','Room B','Other'].map((textContent,i)=>new E('option',{textContent,value:i?String(i):''}));
 const select=new E('select',{id:'ItemId',value:'1',selectedIndex:1,options:opts,labels:[{textContent:'Catalog item'}],querySelector:()=>null,before(w){this.wrapper=w},replaceChildren(...o){this.options=o;this.children=o}});
 const doc2={querySelectorAll:()=>[select],createElement:t=>new E(t)},window2=new E('window');
 vm.runInNewContext(read('wwwroot/js/components/entity-picker.js'),{document:doc2,window:window2,setTimeout});
 const input=select.wrapper.children[1],note=select.wrapper.children[2];
 check('Native selector has independent unnamed labeled search',input.id==='ItemId-lookup'&&!input.name&&input.attrs['aria-controls']==='ItemId');
 input.value='mic';input.events.input();check('Filter preserves selected option and matching option',select.options.map(o=>o.value).join(',')===',1,2'&&select.value==='1'&&note.textContent.includes('Current selection retained'));
 input.value='missing';input.events.input();check('Zero matches preserve selected option and show recovery',select.options.map(o=>o.value).join(',')===',1'&&note.textContent.includes('Clear the search'));
 input.value='';input.events.input();check('Clearing restores every original option',select.options.length===8&&select.options[1]===opts[1]&&select.value==='1');
 const enter={key:'Enter',preventDefault(){this.prevented=true}};input.events.keydown(enter);check('Enter focuses native selector without submitting form',enter.prevented&&doc.activeElement===select);
 console.log(JSON.stringify({passed:checks.length,scope:'Static source and mocked DOM interactions, not MVC/browser acceptance.',checks},null,2));
}
main().catch(e=>{console.error(e);process.exitCode=1});
