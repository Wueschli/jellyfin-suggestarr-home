const test = require('node:test');
const assert = require('node:assert');
const c = require('../../src/Jellyfin.Plugin.SuggestArrHome/Web/client.js');

test('posterUrl only accepts TMDb paths', () => {
    assert.strictEqual(c.posterUrl('/abc.jpg'), 'https://image.tmdb.org/t/p/w300/abc.jpg');
    for (const bad of ['https://evil.test/x.jpg', '/..', '/a/b.jpg', 'abc.jpg', '', null, undefined, 42, '/x"onerror=1']) {
        assert.strictEqual(c.posterUrl(bad), null, String(bad));
    }
});

test('cardModel maps fields and tolerates missing ones', () => {
    const m = c.cardModel({ id: 3, title: 'T', mediaType: 'tv', year: 2020, rationale: 'why', posterPath: '/p.jpg' });
    assert.deepStrictEqual(m, { id: 3, title: 'T', sub: 'Series · 2020', rationale: 'why', poster: 'https://image.tmdb.org/t/p/w300/p.jpg' });
    const n = c.cardModel({ id: 4, title: 'U', mediaType: 'movie' });
    assert.strictEqual(n.sub, 'Movie');
    assert.strictEqual(n.rationale, '');
    assert.strictEqual(n.poster, null);
});

test('buildCard without handler has no buttons, with handler wires both actions', () => {
    const made = [];
    const fake = (tag) => {
        const e = { tag, children: [], style: {}, attrs: {}, listeners: {}, className: '', textContent: '',
            appendChild(c) { this.children.push(c); return c; },
            setAttribute(k, v) { this.attrs[k] = v; }, getAttribute(k) { return k in this.attrs ? this.attrs[k] : null; }, removeAttribute(k) { delete this.attrs[k]; },
            addEventListener(t, f) { this.listeners[t] = f; } };
        made.push(e);
        return e;
    };
    const doc = { createElement: fake };
    c.buildCard(doc, c.cardModel({ id: 1, title: 'T' }));
    assert.strictEqual(made.filter(e => e.tag === 'button').length, 0);
    made.length = 0;
    const calls = [];
    c.buildCard(doc, c.cardModel({ id: 7, title: 'T' }), (...a) => calls.push(a.slice(0, 2)));
    const buttons = made.filter(e => e.tag === 'button');
    assert.deepStrictEqual(buttons.map(b => b.attrs['data-sah-action']), ['approve', 'reject']);
    buttons.forEach(b => b.listeners.click());
    assert.deepStrictEqual(calls, [[7, 'approve'], [7, 'reject']]);
});
