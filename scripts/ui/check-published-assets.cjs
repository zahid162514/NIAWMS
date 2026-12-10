const fs=require('fs'),path=require('path'),crypto=require('crypto'),zlib=require('zlib'),assert=require('assert');
const source='src/NIAWMS.Web/wwwroot',published='artifacts/publish/wwwroot';
function walk(d){return fs.readdirSync(d,{withFileTypes:true}).flatMap(e=>e.isDirectory()?walk(path.join(d,e.name)):[path.join(d,e.name)]);}
const hash=p=>crypto.createHash('sha256').update(fs.readFileSync(p)).digest('hex').toUpperCase();
const assets=walk(source).filter(p=>/\.(css|js|woff2|svg)$/.test(p)||p.endsWith('LICENSE.txt')||p.endsWith('provenance.json'));
const changed=assets.filter(p=>{const target=path.join(published,path.relative(source,p));return !fs.existsSync(target)||hash(p)!==hash(target);});
const preview=walk('artifacts/publish').filter(p=>/PreviewHost|TestSupport/.test(path.basename(p)));
assert.deepEqual(changed,[]);assert.deepEqual(preview,[]);
const provenance=JSON.parse(fs.readFileSync(path.join(source,'fonts/inter/provenance.json'),'utf8'));
const fonts=assets.filter(p=>p.endsWith('.woff2'));assert.equal(fonts.length,1);assert.equal(hash(fonts[0]),provenance.sha256.toUpperCase());assert(fs.statSync(fonts[0]).size<=400*1024);
const css=assets.filter(p=>p.endsWith('.css')),js=assets.filter(p=>p.endsWith('.js'));
const result={success:true,cssFiles:css.length,cssGzipBytes:css.reduce((n,p)=>n+zlib.gzipSync(fs.readFileSync(p)).length,0),
 jsGzipBytes:js.reduce((n,p)=>n+zlib.gzipSync(fs.readFileSync(p)).length,0),fontFiles:fonts.length,fontBytes:fs.statSync(fonts[0]).size,fontSha256:hash(fonts[0]),
 publishedAssetsChecked:assets.length,missingOrChangedPublishedAssets:changed,previewFilesInProduction:preview,
 webSha256:hash('artifacts/publish/NIAWMS.Web.dll'),migrationSqlSha256:hash('artifacts/migrations.sql')};
fs.mkdirSync('artifacts/quality',{recursive:true});fs.writeFileSync('artifacts/quality/published-assets.json',JSON.stringify(result,null,2));console.log(JSON.stringify(result));
