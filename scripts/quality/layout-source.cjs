// Static inspection of the actual shared Razor head. Not a Razor renderer.
const fs = require('node:fs');
const path = require('node:path');
const assert = require('node:assert/strict');
function layoutSource(web, name) {
    assert.ok(['_Layout', '_AuthLayout'].includes(name));
    const shared = path.join(web, 'Views/Shared');
    const layout = fs.readFileSync(path.join(shared, name + '.cshtml'), 'utf8');
    const auth = name === '_AuthLayout';
    const call = /<partial name="_PageHead" model='@\(new PageHead\((?:pageTitle|ViewData\["Title"\]\?\.ToString\(\)), (true|false), !ViewData\.ModelState\.IsValid\)\)' \/>/g;
    const matches = [...layout.matchAll(call)];
    assert.equal(matches.length, 1, `${name}: expected exactly one shared head`);
    assert.equal(matches[0][1], String(auth));
    const head = fs.readFileSync(path.join(shared, '_PageHead.cshtml'), 'utf8');
    // Resolve only the outer auth/workspace branches. Preserve actual inner route guards.
    const projected = head.replace(/^@if \((!?Model\.Authentication)\)\n\{\n([\s\S]*?)^\}$/gm,
        (_, condition, content) => (condition.startsWith('!') ? !auth : auth) ? content : '');
    assert.ok(!projected.includes('Model.Authentication'), 'Unrecognized outer head condition');
    return layout.replace(call, () => projected.replace(/^@model [^\n]*\n|^@\{[^\n]*\}\n|^\s*<\/?text>\s*$/gm, ''));
}
module.exports = { layoutSource };
