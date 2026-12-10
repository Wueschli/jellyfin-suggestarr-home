/* SuggestArr Home: draws the user's own suggestions into the Home Screen Sections row "SuggestArrHome".
 * HSS hides the (empty) section and jellyfin-web wipes it on every refresh, so we re-render on DOM changes.
 * All text is set with textContent; images only come from image.tmdb.org with a validated path. */
(function (root) {
    'use strict';

    var SECTION = 'SuggestArrHome';
    var TMDB_PATH = /^\/[A-Za-z0-9][A-Za-z0-9._-]*$/;
    var REFRESH_MS = 30000;

    function posterUrl(path) {
        return typeof path === 'string' && path.length <= 100 && TMDB_PATH.test(path)
            ? 'https://image.tmdb.org/t/p/w300' + path : null;
    }

    /** Pure mapping from an API item to display strings. */
    function cardModel(item) {
        var year = typeof item.year === 'number' ? String(item.year) : '';
        return {
            id: item.id,
            title: String(item.title || ''),
            sub: [item.mediaType === 'tv' ? 'Series' : 'Movie', year].filter(Boolean).join(' · '),
            rationale: typeof item.rationale === 'string' ? item.rationale : '',
            poster: posterUrl(item.posterPath)
        };
    }

    function el(doc, tag, cls, text) {
        var e = doc.createElement(tag);
        if (cls) { e.className = cls; }
        if (text) { e.textContent = text; }
        return e;
    }

    var CSS = [
        '.sah-card{display:flex;flex-direction:column;box-sizing:border-box;flex:0 0 auto;margin-right:.6em;vertical-align:top;white-space:normal}',
        '.sah-poster{position:relative;width:100%;padding-bottom:150%;border-radius:.4em;overflow:hidden;background:rgba(128,128,128,.18)}',
        '.sah-poster img{position:absolute;inset:0;width:100%;height:100%;object-fit:cover}',
        '.sah-ph{position:absolute;inset:0;display:flex;align-items:center;justify-content:center;padding:.6em;text-align:center;font-weight:600;opacity:.7}',
        '.sah-title{margin-top:.5em;font-weight:600;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}',
        '.sah-sub{opacity:.7;font-size:.85em;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}',
        '.sah-why{margin-top:.3em;opacity:.75;font-size:.82em;line-height:1.35;height:4.05em;overflow:hidden;display:-webkit-box;-webkit-line-clamp:3;-webkit-box-orient:vertical;cursor:pointer}',
        '.sah-why[data-open]{height:auto;max-height:12em;overflow:auto;display:block}',
        '.sah-btns{display:flex;gap:.4em;margin-top:.5em}',
        '.sah-btn{flex:1 1 0;min-width:0;margin:0;padding:.55em .3em;font-size:.82em;line-height:1.2;white-space:normal;text-align:center}',
        '.sah-msg{min-height:1.2em;margin-top:.3em;font-size:.8em;opacity:.8}'
    ].join('');

    function ensureStyle(doc) {
        if (doc.getElementById && doc.getElementById('sah-style')) { return; }
        var st = doc.createElement('style');
        st.id = 'sah-style';
        st.textContent = CSS;
        (doc.head || doc.documentElement).appendChild(st);
    }

    function buildPoster(doc, m) {
        var wrap = el(doc, 'div', 'sah-poster');
        var ph = el(doc, 'div', 'sah-ph', m.title);
        wrap.appendChild(ph);
        if (m.poster) {
            var img = el(doc, 'img');
            img.alt = '';
            img.loading = 'lazy';
            img.referrerPolicy = 'no-referrer';
            img.addEventListener('error', function () { if (img.parentNode) { img.parentNode.removeChild(img); } });
            img.src = m.poster;
            wrap.appendChild(img);
        }
        return wrap;
    }

    function buildCard(doc, m, onDecide) {
        var card = el(doc, 'div', 'card portraitCard overflowPortraitCard sah-card');
        card.setAttribute('data-sah-card', String(m.id));
        card.appendChild(buildPoster(doc, m));
        var title = el(doc, 'div', 'sah-title', m.title);
        title.title = m.title;
        card.appendChild(title);
        card.appendChild(el(doc, 'div', 'sah-sub', m.sub));
        var why = el(doc, 'div', 'sah-why', m.rationale);
        if (m.rationale) {
            why.setAttribute('data-sah-rationale', '');
            why.title = m.rationale;
            why.addEventListener('click', function () {
                if (why.getAttribute('data-open') !== null && why.getAttribute('data-open') !== undefined) { why.removeAttribute('data-open'); }
                else { why.setAttribute('data-open', ''); }
            });
        }
        card.appendChild(why);
        if (onDecide) {
            var btns = el(doc, 'div', 'sah-btns');
            var msg = el(doc, 'div', 'sah-msg');
            msg.setAttribute('data-sah-message', '');
            msg.setAttribute('role', 'status');
            var yes = el(doc, 'button', 'emby-button raised button-submit sah-btn', 'Want this');
            var no = el(doc, 'button', 'emby-button raised sah-btn', 'Not interested');
            yes.type = 'button'; no.type = 'button';
            yes.setAttribute('data-sah-action', 'approve');
            no.setAttribute('data-sah-action', 'reject');
            yes.title = 'Queue this in SuggestArr';
            no.title = 'Remove this suggestion';
            [yes, no].forEach(function (b) {
                b.addEventListener('click', function () {
                    onDecide(m.id, b.getAttribute('data-sah-action'), card, [yes, no], msg);
                });
            });
            btns.appendChild(yes);
            btns.appendChild(no);
            card.appendChild(btns);
            card.appendChild(msg);
        }
        return card;
    }

    /** Fills the container; makes the section visible when there is something to show. */
    function renderInto(doc, container, items, onDecide) {
        ensureStyle(doc);
        while (container.firstChild) { container.removeChild(container.firstChild); }
        items.forEach(function (it) { container.appendChild(buildCard(doc, cardModel(it), onDecide)); });
        var section = container.closest ? container.closest('.verticalSection') : null;
        if (section) {
            if (items.length) { section.classList.remove('hide'); } else { section.classList.add('hide'); }
        }
    }

    function start(win) {
        if (win.__suggestArrHomeClient) { return; }
        win.__suggestArrHomeClient = true;
        var doc = win.document;
        var state = { items: null, fetchedAt: 0, loading: false, timer: null, user: null };

        function currentUser() {
            return win.ApiClient && win.ApiClient.getCurrentUserId ? win.ApiClient.getCurrentUserId() : null;
        }

        function load() {
            if (state.loading || !win.ApiClient) { return; }
            state.loading = true;
            var forUser = currentUser();
            win.ApiClient.ajax({ type: 'GET', url: win.ApiClient.getUrl('SuggestArrHome/Items'), dataType: 'json' })
                .then(function (r) {
                    if (forUser !== currentUser()) { return; }
                    state.items = r && Array.isArray(r.items) ? r.items : [];
                    state.fetchedAt = Date.now();
                }, function () {
                    if (forUser !== currentUser()) { return; }
                    state.items = []; state.fetchedAt = Date.now();
                })
                .then(function () { state.loading = false; render(true); });
        }

        function decide(id, action, card, buttons, msg) {
            buttons.forEach(function (b) { b.disabled = true; });
            msg.textContent = '';
            function finish() {
                state.items = (state.items || []).filter(function (i) { return i.id !== id; });
                if (card.parentNode) { card.parentNode.removeChild(card); }
                var sec = doc.querySelector('.verticalSection.' + SECTION);
                if (sec && !sec.querySelector('[data-sah-card]')) { sec.classList.add('hide'); }
            }
            win.ApiClient.ajax({
                type: 'POST',
                url: win.ApiClient.getUrl('SuggestArrHome/Decide'),
                data: JSON.stringify({ id: id, action: action }),
                contentType: 'application/json',
                dataType: 'json'
            }).then(finish, function (err) {
                var status = err && err.status;
                if (status === 404) { finish(); return; }
                msg.textContent = status === 429 ? 'Too many requests. Try again in a minute.' : 'Could not save. Try again later.';
                buttons.forEach(function (b) { b.disabled = false; });
            });
        }

        function render(force) {
            var container = doc.querySelector('.verticalSection.' + SECTION + ' .itemsContainer');
            if (!container) { return; }
            var user = win.ApiClient && win.ApiClient.getCurrentUserId ? win.ApiClient.getCurrentUserId() : null;
            if (user !== state.user) { state.user = user; state.items = null; }
            var stale = state.items === null || Date.now() - state.fetchedAt > REFRESH_MS;
            if (stale) { load(); }
            if (!state.items || !state.items.length) { return; }
            if (!force && container.querySelector('[data-sah-card]')) {
                var sec = container.closest('.verticalSection');
                if (sec && sec.classList.contains('hide')) { sec.classList.remove('hide'); }
                return;
            }
            renderInto(doc, container, state.items, decide);
        }

        function schedule() {
            if (state.timer) { return; }
            state.timer = win.setTimeout(function () { state.timer = null; render(); }, 300);
        }

        new win.MutationObserver(schedule).observe(doc.documentElement, { childList: true, subtree: true, attributes: true, attributeFilter: ['class'] });
        schedule();
    }

    var api = { posterUrl: posterUrl, cardModel: cardModel, buildCard: buildCard, renderInto: renderInto, start: start };
    if (typeof module !== 'undefined' && module.exports) { module.exports = api; }
    else { start(root); }
})(typeof window !== 'undefined' ? window : this);
