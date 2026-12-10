const {checks, check}=require('../quality/assertions.cjs').createChecks();
const {layoutSource}=require('../quality/layout-source.cjs');
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict');
const root=path.resolve(__dirname,'../..','src/NIAWMS.Web'),read=p=>fs.readFileSync(path.join(root,p),'utf8');

const layout=layoutSource(path.resolve(__dirname,'../../src/NIAWMS.Web'),'_Layout'),auth=layoutSource(path.resolve(__dirname,'../../src/NIAWMS.Web'),'_AuthLayout');
for(const [name,source] of [['_Layout',layout],['_AuthLayout',auth]]){
  const resources=[...source.matchAll(/(?:href|src)="~\/([^"\s]+)"/g)].map(m=>m[1]);
  check(`${name} local asset paths resolve`,resources.every(p=>fs.existsSync(path.join(root,'wwwroot',p))));
  check(`${name} has no duplicate asset references`,new Set(resources).size===resources.length);
  check(`${name} scripts are deferred and versioned`,[...source.matchAll(/<script\b[^>]+>/g)].every(m=>m[0].includes('defer')&&m[0].includes('asp-append-version="true"')));
  check(`${name} has keyboard skip target`,source.includes('href="#main"')&&source.includes('id="main" tabindex="-1"'));
}
function scopes(asset){const line=layout.split('\n').find(l=>l.includes(`~/${asset}`));return [...line.split('{')[0].matchAll(/"([A-Za-z]+)"/g)].map(m=>m[1]);}
const selectors=new Set();const requestEditors=new Set();
for(const controller of fs.readdirSync(path.join(root,'Views'),{withFileTypes:true}).filter(e=>e.isDirectory())){
  for(const f of fs.readdirSync(path.join(root,'Views',controller.name)).filter(f=>f.endsWith('.cshtml'))){
    const s=read(`Views/${controller.name}/${f}`);if(s.includes('data-entity-select'))selectors.add(controller.name);if(s.includes('data-request-editor'))requestEditors.add(controller.name);
  }
}
check('Entity filter script matches actual Razor consumers',JSON.stringify(scopes('js/components/entity-picker.js').sort())===JSON.stringify([...selectors].sort()));
check('Request editor script matches actual Razor consumers',JSON.stringify(scopes('js/features/request-editor.js').sort())===JSON.stringify([...requestEditors].sort()));
check('Picker styles cover both types of consumer',JSON.stringify(scopes('css/components/entity-picker.css').sort())===JSON.stringify([...new Set([...selectors,...requestEditors])].sort()));
for(const view of ['Assets/Label','Reports/Table','Reports/Reconciliation','Admin/Audit']){
  const s=read(`Views/${view}.cshtml`);check(`${view} hides JS-only print until ready and offers native fallback`,s.includes('data-print hidden')&&s.includes('<noscript>'));
}
const js=read('wwwroot/js/core/site.js'),picker=read('wwwroot/js/components/entity-picker.js'),css=read('wwwroot/css/components/feedback.css');
check('Print handler is installed before unhide',js.indexOf("button.addEventListener('click'")<js.indexOf('button.hidden = false'));
check('Print checks disabled control',js.includes('if (!button.disabled) window.print()'));
check('Validation excludes hidden and inert ancestors',js.includes("target.closest('[hidden], [inert]')"));
check('Obsolete inline account editor hash listeners removed',!js.includes('openAccountCreation'));
check('Picker uses set membership and cached normalized labels',picker.includes('new Set(named.filter')&&picker.includes('matches.has(o)')&&picker.includes('searchText:'));
check('Picker avoids unchanged DOM replacement and live announcement',picker.includes('if (!unchanged)')&&picker.includes('if (status.textContent !== message)'));
check('Forced-colors styles use system focus and selection colors',css.includes('@media (forced-colors:active)')&&css.includes('outline-color:Highlight')&&css.includes('border:2px solid Highlight'));
console.log(JSON.stringify({passed:checks.length,scope:'Static source checks; not compiled Razor.',checks},null,2));
