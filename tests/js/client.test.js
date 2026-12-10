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
