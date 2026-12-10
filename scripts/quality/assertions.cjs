const assert = require('node:assert/strict');

function createChecks() {
    const checks = [];
    function check(label, condition) {
        assert.ok(condition, label);
        checks.push(label);
    }
    return { checks, check };
}

module.exports = { createChecks };
