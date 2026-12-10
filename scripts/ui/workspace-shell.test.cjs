const {checks, check}=require('../quality/assertions.cjs').createChecks();
const {layoutSource}=require('../quality/layout-source.cjs');
const fs=require('node:fs'),path=require('node:path'),vm=require('node:vm'),assert=require('node:assert/strict');
const root=path.resolve(__dirname,'../..'),web=path.join(root,'src/NIAWMS.Web');
const read=p=>fs.readFileSync(path.join(web,p),'utf8');

const layout=layoutSource(path.resolve(__dirname,'../../src/NIAWMS.Web'),'_Layout'),nav=read('Views/Shared/_Navigation.cshtml'),model=read('Components/Navigation/WorkspaceNavigation.cs'),css=read('wwwroot/css/core/foundation.css');
check('One shared role-aware navigation model instantiated in shell', (layout.match(/WorkspaceNavigation\.Create\(/g)||[]).length===1);
check('Three responsive navigation surfaces use same model',(layout.match(/name="_Navigation" model="navigation"/g)||[]).length===3);
check('Navigation is route-based with exact current-page and separate parent active state',nav.includes('Model.AriaCurrent(item)')&&nav.includes('Model.IsActive(item)'));
check('No inline styles in shell (CSP-compatible)',!layout.includes(' style='));
check('Breadcrumbs use semantic list and current page',read('Views/Shared/_WorkspaceBreadcrumb.cshtml').includes('<ol>')&&read('Views/Shared/_WorkspaceBreadcrumb.cshtml').includes('aria-current="page"'));
check('Account logout remains native POST',read('Views/Shared/_WorkspaceAccount.cshtml').includes('asp-action="Logout" method="post"'));
check('Permission families sourced from existing application contracts',['CatalogPermissions','StockPermissions','RequestPermissions','CustodyPermissions'].every(x=>model.includes(x+'.ForRoles(roles)')));
check('Preview account suppression and admin exclusion exist',model.includes('!preview && user.Identity?.IsAuthenticated == true')&&model.includes('roles.Contains(Roles.Administrator) && !preview'));
check('Mobile navigation uses role-specific model',layout.includes('foreach(var item in navigation.Mobile)'));
check('Desktop rail and tablet/mobile breakpoints defined',css.includes('min-width:1024px')&&css.includes('max-width:1023px')&&css.includes('max-width:767px')&&css.includes('var(--sidebar-rail)'));
check('Native details menus provide no-JS fallback',layout.includes('<details class="tablet-menu')&&layout.includes('<details class="mobile-more'));
check('Stock, custody and admin tabs share route mapping',['Views/Shared/_StockTabs.cshtml','Views/Shared/_AdminTabs.cshtml','Views/Custody/_Tabs.cshtml'].every(p=>read(p).includes('WorkspaceNavigation.Section(')));
check('Print chrome remains excluded',read('wwwroot/css/layouts/mobile.css').includes('.sidebar,.topbar,.mobile-nav'));
check('No new frontend framework imported',!layout.includes('http://')&&!layout.includes('https://'));
function target(){return {handlers:{},attrs:{},hidden:false,open:false,addEventListener(k,v){this.handlers[k]=v},setAttribute(k,v){this.attrs[k]=v},contains(x){return x===this}};}
function fixture({initial=false,desktop=true,blocked=false}={}){
 const toggle=target(),menuA=target(),menuB=target(),shell={dataset:{},querySelector:()=>toggle,querySelectorAll:()=>[menuA,menuB]};
 const mediaD={...target(),matches:desktop},mediaP={...target(),matches:!desktop};
 const doc={...target(),querySelector:()=>shell};let stored=String(initial);
 const ctx={document:doc,window:{matchMedia:q=>q.includes('1024')?mediaD:mediaP},localStorage:{getItem(){if(blocked)throw Error('blocked');return stored},setItem(k,v){if(blocked)throw Error('blocked');stored=v}}};
 vm.runInNewContext(read('wwwroot/js/layouts/workspace-navigation.js'),ctx);
 return {toggle,menuA,menuB,shell,mediaD,mediaP,doc,stored:()=>stored};
}
let f=fixture();
check('Desktop initializes expanded',f.shell.dataset.sidebarCollapsed==='false'&&!f.toggle.hidden&&f.toggle.attrs['aria-expanded']==='true');
f.toggle.handlers.click();check('Desktop collapse updates state, accessible name and preference',f.shell.dataset.sidebarCollapsed==='true'&&f.toggle.attrs['aria-expanded']==='false'&&f.toggle.attrs['aria-label']==='Expand navigation'&&f.stored()==='true');
f.toggle.handlers.click();check('Desktop can expand again',f.shell.dataset.sidebarCollapsed==='false'&&f.stored()==='false');
f=fixture({initial:true});check('Saved collapse preference restored',f.shell.dataset.sidebarCollapsed==='true');
f.menuA.open=true;f.mediaD.matches=false;f.mediaD.handlers.change();check('Resize closes disclosure and hides desktop control',!f.menuA.open&&f.toggle.hidden&&f.shell.dataset.sidebarCollapsed==='false');
f.mediaD.matches=true;f.mediaD.handlers.change();check('Desktop preference restored after responsive resize',f.shell.dataset.sidebarCollapsed==='true');
f.menuA.open=true;f.menuB.open=true;f.menuB.handlers.toggle();check('Only one disclosure open',!f.menuA.open&&f.menuB.open);
f.doc.handlers.pointerdown({target:{}});check('Outside pointer closes disclosure',!f.menuB.open);
f=fixture({blocked:true});f.toggle.handlers.click();check('Storage denial does not break toggling',f.shell.dataset.sidebarCollapsed==='true');
f=fixture({desktop:false});check('Small screens do not expose desktop toggle',f.toggle.hidden&&f.shell.dataset.sidebarCollapsed==='false');
console.log(JSON.stringify({passed:checks.length,scope:'Source assertions and mocked browser event handling; not MVC rendering or real browser acceptance.',checks},null,2));
