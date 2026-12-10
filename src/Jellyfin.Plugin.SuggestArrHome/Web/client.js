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

    function buildCard(doc, m, onDecide) {
        var card = el(doc, 'div', 'card portraitCard overflowPortraitCard card-hoverable');
        card.setAttribute('data-sah-card', String(m.id));
        var box = el(doc, 'div', 'cardBox cardBox-bottompadded');
        var scalable = el(doc, 'div', 'cardScalable');
        scalable.appendChild(el(doc, 'div', 'cardPadder cardPadder-portrait'));
        var img = el(doc, 'div', 'cardImageContainer coveredImage cardContent');
        if (m.poster) { img.style.backgroundImage = 'url("' + m.poster + '")'; }
        scalable.appendChild(img);
        box.appendChild(scalable);
        var text = el(doc, 'div', 'cardText cardTextCentered');
        text.appendChild(el(doc, 'div', 'cardText cardTextCentered', m.title));
        text.appendChild(el(doc, 'div', 'cardText cardText-secondary cardTextCentered', m.sub));
        if (m.rationale) {
            var r = el(doc, 'div', 'cardText cardText-secondary cardTextCentered', m.rationale);
            r.setAttribute('data-sah-rationale', '');
            r.style.whiteSpace = 'normal';
            text.appendChild(r);
        }
        box.appendChild(text);
        if (onDecide) {
            var actions = el(doc, 'div', 'cardText cardTextCentered');
            var msg = el(doc, 'div', 'cardText cardText-secondary cardTextCentered');
            msg.setAttribute('data-sah-message', '');
            msg.setAttribute('role', 'status');
            var yes = el(doc, 'button', 'emby-button raised', 'Want this');
            var no = el(doc, 'button', 'emby-button raised', 'Not interested');
            yes.type = 'button'; no.type = 'button';
            yes.setAttribute('data-sah-action', 'approve');
            no.setAttribute('data-sah-action', 'reject');
            [yes, no].forEach(function (b) {
                b.addEventListener('click', function () {
                    onDecide(m.id, b.getAttribute('data-sah-action'), card, [yes, no], msg);
                });
            });
            actions.appendChild(yes);
            actions.appendChild(no);
            box.appendChild(actions);
            box.appendChild(msg);
        }
        card.appendChild(box);
        return card;
    }

    /** Fills the container; makes the section visible when there is something to show. */
    function renderInto(doc, container, items, onDecide) {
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
