/* Dependency-free behavior tests for the browser appearance controller. */
const assert = require('node:assert/strict');
const fs = require('node:fs');
const vm = require('node:vm');
const path = require('node:path');
const code = fs.readFileSync(path.join(__dirname, '../user-documentation/assets/js/appearance.js'), 'utf8');
function load(store, blocked = false) {
  const buttons = Object.fromEntries(['light', 'dark'].map(value => [value, {
    disabled: true, attrs: {}, active: false,
    setAttribute(k, v) { this.attrs[k] = v; },
    classList: { toggle() {} },
    addEventListener(event, callback) { this.click = callback; }
  }]));
  const themes = [];
  const document = { documentElement: { style: {} }, getElementById(id) { return buttons[id.replace('appearance-', '')]; } };
  const window = { localStorage: {
    getItem(k) { if (blocked) throw Error('blocked'); return store[k]; },
    setItem(k,v) { if (blocked) throw Error('blocked'); store[k] = v; }
  }, jtd: { setTheme(value) { themes.push(value); }, onReady(callback) { callback(); } } };
  vm.runInNewContext(code, { window, document });
  return { buttons, themes, document };
}
const store = {};
let page = load(store);
assert.equal(page.themes.at(-1), 'default');
assert.equal(page.buttons.light.attrs['aria-pressed'], 'true');
assert.equal(page.buttons.dark.disabled, false);
page.buttons.dark.click();
assert.equal(page.themes.at(-1), 'dark');
assert.equal(page.buttons.dark.attrs['aria-pressed'], 'true');
assert.equal(page.buttons.light.attrs['aria-pressed'], 'false');
assert.equal(store['als-docs-appearance'], 'dark');
page = load(store); // New page/browser session uses the same persisted storage.
assert.equal(page.themes.at(-1), 'dark');
page.buttons.light.click();
assert.equal(load(store).themes.at(-1), 'default');
assert.equal(load({ 'als-docs-appearance': 'unexpected' }).themes.at(-1), 'default');
const restricted = load({}, true);
restricted.buttons.dark.click();
assert.equal(restricted.themes.at(-1), 'dark');
assert.equal(restricted.document.documentElement.style.colorScheme, 'dark');
console.log('PASS: default, switching, persistence, invalid preference, accessibility state and blocked storage');
