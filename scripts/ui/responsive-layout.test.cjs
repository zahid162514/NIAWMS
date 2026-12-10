const {checks, check}=require('../quality/assertions.cjs').createChecks();
const {layoutSource}=require('../quality/layout-source.cjs');
const fs=require('node:fs'),path=require('node:path'),vm=require('node:vm'),assert=require('node:assert/strict');
const web=path.resolve(__dirname,'../../src/NIAWMS.Web'),read=p=>fs.readFileSync(path.join(web,p),'utf8');

const css=read('wwwroot/css/layouts/mobile.css'),js=read('wwwroot/js/layouts/mobile-workspace.js'),layout=layoutSource(path.resolve(__dirname,'../../src/NIAWMS.Web'),'_Layout'),nav=read('Components/Navigation/WorkspaceNavigation.cs');
check('Mobile assets wired before print and site script',layout.indexOf('css/layouts/mobile.css')<layout.indexOf('css/components/feedback.css')&&css.indexOf('/* print: retained cascade section */')>css.indexOf('/* mobile: retained cascade section */')&&layout.includes('js/layouts/mobile-workspace.js'));
check('Operators have issue and return shortcuts',nav.includes('MobileLink(operate ? "issue" : "find")')&&nav.includes('MobileLink(operate ? "return"'));
check('General lookup stays permission-scoped',layout.includes('if(navigation.CanFind)')&&css.includes('.topbar .global-lookup {display:flex'));
check('Phone shell uses document scroll',css.includes('.workspace .shell-body {height:auto;overflow:visible'));
check('Short viewport avoids pinned navigation',css.includes('(max-height:480px)')&&css.includes('.mobile-nav {position:relative}'));
check('Safe area gutters and scroll clearance',css.includes('safe-area-inset-bottom')&&css.includes('safe-area-inset-left')&&css.includes('scroll-padding-bottom'));
check('48px touch token',read('wwwroot/css/core/foundation.css').includes('--touch-height:48px')&&css.includes('min-height:var(--touch-height)'));
check('Native input font at least 16px default',css.includes('font-size:1rem;min-height:var(--touch-height)'));
check('Actions stack without changing DOM order',css.includes('flex-direction:column;align-items:stretch')&&!/(^|[;{])\s*order\s*:/.test(css));
check('Screen-only sizing and print exclusion',css.includes('@media screen')&&css.includes('@media print {.table-scroll-tools {display:none!important}}'));
check('No mutation or network activity',!(/fetch\(|localStorage|sessionStorage|\.submit\(/.test(js)));
for(const name of ['Assets/Find','Custody/Find','Custody/Checkout','Custody/Return','Maintenance/Find']){const s=read('Views/'+name+'.cshtml');check(name+' tag keyboard hints',s.includes('autocapitalize="characters"')&&s.includes('spellcheck="false"')&&s.includes('enterkeyhint="search"'))}
function node(){return {attrs:{},handlers:{},children:[],hidden:false,addEventListener(k,v){this.handlers[k]=v},setAttribute(k,v){this.attrs[k]=v},getAttribute(k){return this.attrs[k]??null},append(...x){this.children.push(...x)},contains(x){return this===x||this.children.some(c=>c.contains(x))}}}
const hint={hidden:false,classList:{contains:s=>s==='directory-scroll-hint'}},region=node(),doc={createElement:node,querySelectorAll:()=>[region],activeElement:null},win=node();
Object.assign(region,{clientWidth:300,scrollWidth:900,scrollLeft:0,attrs:{'aria-label':'Asset register'},before(t){this.tools=t;this.previousElementSibling={previousElementSibling:hint}},scrollBy({left}){this.scrollLeft=Math.min(this.scrollWidth-this.clientWidth,Math.max(0,this.scrollLeft+left))},focus(){doc.activeElement=this},querySelector:()=>null});
vm.runInNewContext(js,{document:doc,window:win});
const [message,buttons]=region.tools.children,[left,right]=buttons.children;
check('Overflow controls visible and contextual',!region.tools.hidden&&right.attrs['aria-label']==='Scroll columns right: Asset register'&&hint.hidden);
check('Initial boundary state',left.attrs['aria-disabled']==='true'&&right.attrs['aria-disabled']==='false');
check('Non-submitting buttons',left.type==='button'&&right.type==='button');
left.handlers.click();check('Disabled left action is guarded',region.scrollLeft===0);
right.handlers.click();check('Right scroll advances',region.scrollLeft===240&&left.attrs['aria-disabled']==='false');
right.handlers.click();right.handlers.click();check('End boundary state',region.scrollLeft===600&&right.attrs['aria-disabled']==='true');
left.handlers.click();check('Left scroll recovers',region.scrollLeft===360&&right.attrs['aria-disabled']==='false');
region.scrollLeft=0;region.handlers.scroll();check('Swipe updates boundary state',left.attrs['aria-disabled']==='true');
doc.activeElement=right;region.clientWidth=900;win.handlers.resize();check('Resize hides controls and restores focus',region.tools.hidden&&doc.activeElement===region);
region.clientWidth=300;win.handlers.pageshow();check('History restore recalculates overflow',!region.tools.hidden);
console.log(JSON.stringify({passed:checks.length,scope:'Static and mocked DOM checks; not compiled MVC or device acceptance.',checks},null,2));
