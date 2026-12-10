/* Shared advisory quantity arithmetic and latest-read cancellation. No mutations or persistence. */
(() => {
  const maximum = 999999999999999999n;
  function parse(value, signed = false) {
    const match = /^([+-]?)(\d{1,15})(?:\.(\d{1,3}))?$/.exec(value);
    if (!match || (!signed && match[1])) return null;
    const n = BigInt(match[2]) * 1000n + BigInt((match[3] || '').padEnd(3, '0'));
    return match[1] === '-' ? -n : n;
  }
  function format(n, unit, signed = false) {
    const abs = n < 0n ? -n : n;
    const fraction = (abs % 1000n).toString().padStart(3, '0').replace(/0+$/, '');
    const whole = (abs / 1000n).toString().replace(/\B(?=(\d{3})+(?!\d))/g, ',');
    return `${n < 0n ? '−' : signed && n > 0n ? '+' : ''}${whole}${fraction ? '.' + fraction : ''} ${unit}`;
  }
  function valid(n, unit, mode) {
    if (n === null || n < -maximum || n > maximum || (unit === 'EA' && n % 1000n !== 0n)) return false;
    return mode === 'positive' ? n > 0n : mode === 'nonnegative' ? n >= 0n : mode === 'correction' && n !== 0n;
  }
  // Each reader owns its own generation. Invalidate before debouncing or clearing state.
  function latestRead() {
    let generation = 0, active = null;
    const current = token => token === generation;
    function invalidate() {
      generation++;
      active?.abort();
      active = null;
      return generation;
    }
    function start(token) {
      if (!current(token)) return null;
      active?.abort();
      active = new AbortController();
      return active;
    }
    function finish(token) {
      if (current(token)) active = null;
    }
    return Object.freeze({ invalidate, start, current, finish, pending: () => active !== null });
  }
  globalThis.NiawmsInteractions = Object.freeze({ quantity: Object.freeze({ maximum, parse, format, valid }), latestRead });
})();
