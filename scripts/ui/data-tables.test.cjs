const {checks, check}=require('../quality/assertions.cjs').createChecks();
const {layoutSource}=require('../quality/layout-source.cjs');
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict');
const root=path.resolve(__dirname,'../..'),web=path.join(root,'src/NIAWMS.Web');
const read=p=>fs.readFileSync(path.join(web,p),'utf8');

const lists=['Assets/Index','Catalog/Index','Stock/Index','Stock/Movements','Requests/Index','Custody/Index','Custody/Approved','Maintenance/Index','StockReview/Counts','StockReview/Adjustments','Reports/Table'];
const pager=read('Views/Shared/_DirectoryPagination.cshtml'),model=read('Components/Pagination/DirectoryPagination.cs'),css=read('wwwroot/css/components/directory.css'),report=read('Views/Reports/Table.cshtml');
for(const name of lists){const v=read('Views/'+name+'.cshtml');check(name+' shared pager',v.includes('DirectoryPagination.Create(')&&v.includes('<partial name="_DirectoryPagination" model="pager"'));}
for(const name of lists.filter(n=>n!=='Maintenance/Index').concat(['Maintenance/_Rows','Admin/Audit'])){const v=read('Views/'+name+'.cshtml');check(name+' semantic scrollable table',v.includes('directory-scroll" role="region"')&&v.includes('tabindex="0"><table class="directory-table')&&v.includes('<caption')&&v.includes('scope="col"')&&v.includes('<partial name="_DirectoryScrollHint" />')&&read('Views/Shared/_DirectoryScrollHint.cshtml').includes('directory-scroll-hint'));}
check('Explicit route map not raw request query',model.includes('params (string Key, object? Value)[] filters')&&!model.includes('Request.Query'));
check('Server limit retained and page route clamped',model.includes('Math.Clamp(Pages, 1, 10000)')&&model.includes('Math.Clamp(page, 1, LastPage)'));
check('Page range uses actual row count',model.includes('(Number - 1) * PageSize + 1')&&model.includes('FirstRecord + RowCount - 1'));
check('Empty results do not invent record range',model.includes('RowCount == 0 ? 0')&&pager.includes('0 matching records'));
check('Out-of-range direct recovery',pager.includes('Model.OutOfRange')&&pager.includes('First page')&&pager.includes('Last available page'));
check('Current page and previous/next native links',pager.includes('aria-current="page"')&&pager.includes('rel="prev"')&&pager.includes('rel="next"'));
check('Audit retains unknown count rather than fabricated total',read('Views/Admin/Audit.cshtml').includes('Model.Entries.Count==25 && Model.Page<10000')&&!read('Views/Admin/Audit.cshtml').includes('DirectoryPagination.Create'));
for(const name of ['Assets/Index','Catalog/Index','Stock/Index']){const v=read('Views/'+name+'.cshtml');check(name+' removable GET filters and native search',v.includes('type="search"')&&v.includes('aria-label="Remove search filter"')&&v.includes('class="filter-chip" asp-action="Index"')&&v.includes('method="get"'));}
check('Report sort and page size exposed, full query scope retained',report.includes('name="sort"')&&report.includes('name="pageSize"')&&report.includes('new[]{10,25,50,100,s.PageSize}')&&['kind','view','assetId','from','to','sort','term','pageSize'].every(k=>report.includes(`("${k}",`)));
check('Date semantics remain inclusive/exclusive',report.includes('From (inclusive)')&&report.includes('To (exclusive)'));
check('Report empty page differs from no results',report.includes('Model.Data.Rows.Count==0')&&report.includes('No records on this page'));
const rc=read('Controllers/ReportsController.cs');check('Report bad filters remain HTTP 400; authorization and availability not swallowed',rc.includes('Response.StatusCode=400')&&rc.includes('error.Code is "InvalidReportFilter" or "InvalidReportDates"')&&rc.includes('Response.StatusCode=503'));
check('Report filter error is actionable',read('Views/Reports/InvalidFilters.cshtml').includes('Reset report filters')&&read('Views/Reports/InvalidFilters.cshtml').includes('role="alert"'));
check('No fake client sorting; native table layout across breakpoints',css.includes('display:table-header-group')&&css.includes('display:table-row-group')&&css.includes('display:table-cell')&&!css.includes('display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:var(--space-4)'));
check('Responsive overflow and print behavior',css.includes('overflow-x:auto')&&css.includes('@media print')&&css.includes('min-width:0;table-layout:fixed')&&css.includes('max-width:767px'));
check('New stylesheet after legacy modules',layoutSource(path.resolve(__dirname,'../../src/NIAWMS.Web'),'_Layout').indexOf('~/css/components/directory.css')>layoutSource(path.resolve(__dirname,'../../src/NIAWMS.Web'),'_Layout').indexOf('~/css/features/stock.css'));
console.log(JSON.stringify({passed:checks.length,scope:'Static source assertions only; no compiled MVC/browser acceptance.',checks},null,2));
