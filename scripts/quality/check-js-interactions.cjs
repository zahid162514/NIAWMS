const {checks, check}=require('./assertions.cjs').createChecks();
const {layoutSource}=require('./layout-source.cjs');
// R05 shared utility contracts, exact boundaries and source wiring. Node only.
const fs = require('node:fs'), path = require('node:path'), vm = require('node:vm'), assert = require('node:assert/strict');
const root = path.resolve(__dirname, '../../src/NIAWMS.Web');
const read = p => fs.readFileSync(path.join(root, p), 'utf8');
const context = { AbortController };
vm.runInNewContext(read('wwwroot/js/core/interaction-utils.js'), context);
const { quantity: q, latestRead } = context.NiawmsInteractions;

for (const [input, signed, expected] of [
  ['0', false, 0n], ['0.001', false, 1n], ['0.1', false, 100n],
  ['00001.020', false, 1020n], ['999999999999999.999', false, q.maximum],
  ['-999999999999999.999', true, -q.maximum], ['+0.2', true, 200n], ['-0', true, 0n],
  ['+1', false, null], ['-1', false, null], ['', true, null], ['1.0001', true, null],
  ['1000000000000000', true, null], ['1e3', false, null], ['1,000', true, null],
  ['.1', true, null], ['1.', true, null], [' 1', false, null], ['NaN', true, null]
]) check(`Parse ${JSON.stringify(input)} signed=${signed}`, q.parse(input, signed) === expected);
check('Exact fractional addition', q.parse('0.1') + q.parse('0.2') === q.parse('0.3'));
check('Exact fractional subtraction', q.parse('0.3') - q.parse('0.1') === q.parse('0.2'));
for (const [n, unit, mode, expected] of [[0n,'EA','positive',false],[0n,'EA','nonnegative',true],[0n,'EA','correction',false],[-1n,'KG','correction',true],[-1n,'KG','nonnegative',false],[-1n,'KG','positive',false],[1n,'EA','positive',false],[1000n,'EA','positive',true],[q.maximum,'M','positive',true],[q.maximum+1n,'M','positive',false],[-q.maximum-1n,'M','correction',false],[null,'EA','positive',false]]) {
  check(`Validate ${n} ${unit} ${mode}`, q.valid(n,unit,mode) === expected);
}
check('Maximum display exact', q.format(q.maximum,'KG') === '999,999,999,999,999.999 KG');
check('Signed positive display', q.format(200n,'M',true) === '+0.2 M');
check('Negative display', q.format(-1234567n,'KG') === '−1,234.567 KG');
check('Zero has no sign', q.format(0n,'EA',true) === '0 EA');
check('Overflow can still be displayed as advisory', q.format(q.maximum+1n,'M') === '1,000,000,000,000,000 M');
const a = latestRead(), b = latestRead();
const first = a.invalidate(), one = a.start(first), other = b.invalidate(), two = b.start(other);
check('Both readers independently pending', a.pending() && b.pending());
const second = a.invalidate();
check('Invalidation aborts only its reader', one.signal.aborted && !two.signal.aborted && !a.pending());
check('Stale delayed start refused', a.start(first) === null);
const three = a.start(second);
check('Fresh request valid', a.current(second) && !a.current(first) && !three.signal.aborted);
a.finish(first);
check('Stale completion cannot clear new request', a.pending());
a.finish(second);
check('Current completion releases request', !a.pending());
b.invalidate();
check('Navigation invalidation cancels active read', two.signal.aborted && !b.current(other));
const layout = layoutSource(path.resolve(__dirname,'../../src/NIAWMS.Web'),'_Layout');
const dependency = layout.indexOf('~/js/core/interaction-utils.js');
check('Dependency scoped to exact consumers', layout.includes('controller is "Requests" or "Stock" or "StockReview"){<script src="~/js/core/interaction-utils.js"'));
for (const file of ['request-editor','stock-transactions','stock-review']) {
  check(`${file} loads after shared dependency`, dependency >= 0 && dependency < layout.indexOf(`~/js/features/${file}.js`));
  // No helper loaded: native forms are left untouched, rather than throwing.
  vm.runInNewContext(read(`wwwroot/js/features/${file}.js`), { document: { querySelector: () => ({}) }, window: { fetch: true, AbortController: true } });
  check(`${file} tolerates missing dependency`, true);
}
check('Request search URL validation inside recovery boundary', read('wwwroot/js/features/request-editor.js').includes("if (url.origin !== new URL(window.location.href).origin)"));
console.log(JSON.stringify({passed: checks.length, scope: 'Exact utility contracts and mocked cancellation; not compiled MVC.', checks},null,2));
