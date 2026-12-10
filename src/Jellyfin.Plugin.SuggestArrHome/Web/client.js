/* SuggestArr Home: draws the user's own suggestions into the Home Screen Sections row "SuggestArrHome".
 * HSS hides the (empty) section and jellyfin-web wipes it on every refresh, so we re-render on DOM changes.
 * All text is set with textContent; images only come from image.tmdb.org with a validated path. */
(function (root) {
    'use strict';

    var SECTION = 'SuggestArrHome';
    var TMDB_PATH = /^\/[A-Za-z0-9][A-Za-z0-9._-]*$/;
    var REFRESH_MS = 30000;

    function posterUrl(path, size) {
        return typeof path === 'string' && path.length <= 100 && TMDB_PATH.test(path)
            ? 'https://image.tmdb.org/t/p/' + (size || 'w300') + path : null;
    }

    /** Link to the title in Seerr, only for an http(s) base URL and an integer TMDb id. */
    function seerrLink(base, m) {
        if (typeof base !== 'string' || !/^https?:\/\//i.test(base) || !Number.isInteger(m.tmdbId) || m.tmdbId <= 0) { return null; }
        return base.replace(/\/+$/, '') + '/' + (m.mediaType === 'tv' ? 'tv' : 'movie') + '/' + m.tmdbId;
    }

    /** Pure mapping from an API item to display strings. */
    function cardModel(item) {
        var year = typeof item.year === 'number' ? String(item.year) : '';
        return {
            id: item.id,
            title: String(item.title || ''),
            sub: [item.mediaType === 'tv' ? 'Series' : 'Movie', year].filter(Boolean).join(' · '),
            rationale: typeof item.rationale === 'string' ? item.rationale : '',
            poster: posterUrl(item.posterPath),
            mediaType: item.mediaType === 'tv' ? 'tv' : 'movie',
            tmdbId: typeof item.tmdbId === 'number' ? item.tmdbId : null,
            year: year,
            rating: typeof item.rating === 'number' && item.rating > 0 ? item.rating.toFixed(1) : '',
            overview: typeof item.overview === 'string' ? item.overview : '',
            backdrop: posterUrl(item.backdropPath, 'w780'),
            posterLarge: posterUrl(item.posterPath, 'w500'),
            jobName: typeof item.jobName === 'string' ? item.jobName : '',
            userName: typeof item.userName === 'string' ? item.userName : ''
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
        '.sah-btns{box-sizing:border-box;width:100%;min-width:0}',
        '.sah-card .sah-btn,.sah-ov .sah-btn{box-sizing:border-box!important;display:inline-flex!important;align-items:center!important;justify-content:center!important;margin:0!important;min-width:0!important;text-align:center!important;text-indent:0!important;white-space:normal!important;overflow-wrap:anywhere;line-height:1.2!important}',
        '.sah-card .sah-btn{flex:1 1 0!important;padding:.6em .35em!important;font-size:.8em!important}',
        '.sah-msg{min-height:1.2em;margin-top:.3em;font-size:.8em;opacity:.8}',
        '.sah-open{cursor:pointer}',
        '.sah-ov{position:fixed;inset:0;z-index:100000;display:flex;align-items:center;justify-content:center;padding:1em;background:rgba(0,0,0,.72)}',
        '.sah-dlg{position:relative;box-sizing:border-box;width:100%;max-width:56em;max-height:100%;overflow:auto;border-radius:.8em;background:#16161c;color:#eee;box-shadow:0 10px 40px rgba(0,0,0,.6)}',
        '.sah-hd{position:relative;display:flex;gap:1.2em;padding:1.4em;background-size:cover;background-position:center top}',
        '.sah-hd:before{content:"";position:absolute;inset:0;background:linear-gradient(90deg,rgba(22,22,28,.96),rgba(22,22,28,.8))}',
        '.sah-hd>*{position:relative}',
        '.sah-dp{flex:0 0 11em;align-self:flex-start;width:11em;border-radius:.5em;overflow:hidden;background:rgba(128,128,128,.2)}',
        '.sah-dp .sah-poster{border-radius:0}',
        '.sah-info{flex:1 1 auto;min-width:0}',
        '.sah-meta{opacity:.75;font-size:.9em}',
        '.sah-h{margin:.25em 0 .5em;font-size:1.7em;font-weight:700;line-height:1.15}',
        '.sah-ovw{margin:0 0 .9em;line-height:1.5;opacity:.9;max-height:12em;overflow:auto}',
        '.sah-ov .sah-x{position:absolute!important;top:.6em!important;right:.6em!important;z-index:2;box-sizing:border-box!important;display:inline-flex!important;align-items:center!important;justify-content:center!important;width:2.4em!important;height:2.4em!important;min-width:0!important;margin:0!important;padding:0!important;border-radius:50%!important;font-size:1em!important;line-height:1!important;text-align:center!important;text-indent:0!important}',
        '.sah-why-box{margin:1em 1.4em;padding:1em 1.2em;border-radius:.6em;background:rgba(120,100,255,.12);border:1px solid rgba(120,100,255,.3)}',
        '.sah-why-h{font-size:.75em;font-weight:700;letter-spacing:.06em;text-transform:uppercase;color:#b3a6ff;margin-bottom:.4em}',
        '.sah-why-t{line-height:1.5}',
        '.sah-why-f{margin-top:.8em;padding-top:.6em;border-top:1px solid rgba(255,255,255,.12);font-size:.82em;opacity:.7}',
        '.sah-ft{display:flex;flex-wrap:wrap;align-items:center;gap:.6em;padding:0 1.4em 1.4em}',
        '.sah-ov .sah-ft .sah-btn{flex:0 1 auto!important;padding:.7em 1.2em!important;font-size:.95em!important}',
        '.sah-link{margin-left:auto;color:inherit;opacity:.8;font-size:.9em}',
        '@media (max-width:600px){.sah-hd{flex-direction:column}.sah-dp{width:8em;flex-basis:auto}}'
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

    function buildCard(doc, m, onDecide, onOpen) {
        var card = el(doc, 'div', 'card portraitCard overflowPortraitCard sah-card');
        card.setAttribute('data-sah-card', String(m.id));
        var poster = buildPoster(doc, m);
        var title = el(doc, 'div', 'sah-title', m.title);
        title.title = m.title;
        if (onOpen) {
            [poster, title].forEach(function (t) {
                t.className += ' sah-open';
                t.setAttribute('role', 'button');
                t.setAttribute('tabindex', '0');
                t.setAttribute('aria-label', 'Details: ' + m.title);
                t.addEventListener('click', function () { onOpen(m); });
                t.addEventListener('keydown', function (e) {
                    if (e && (e.key === 'Enter' || e.key === ' ')) { if (e.preventDefault) { e.preventDefault(); } onOpen(m); }
                });
            });
        }
        card.appendChild(poster);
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

    /** Detail popup. onDecide(action, buttons, msg) is called for the two decision buttons. */
    function buildModal(doc, m, seerrUrl, onDecide, onClose) {
        var ov = el(doc, 'div', 'sah-ov');
        ov.setAttribute('data-sah-modal', String(m.id));
        var dlg = el(doc, 'div', 'sah-dlg');
        dlg.setAttribute('role', 'dialog');
        dlg.setAttribute('aria-modal', 'true');
        dlg.setAttribute('aria-labelledby', 'sah-dlg-title');
        dlg.setAttribute('tabindex', '-1');
        var close = el(doc, 'button', 'emby-button raised sah-x');
        var NS = 'http://www.w3.org/2000/svg';
        var svg = doc.createElementNS(NS, 'svg');
        svg.setAttribute('viewBox', '0 0 14 14');
        svg.setAttribute('width', '14');
        svg.setAttribute('height', '14');
        svg.setAttribute('aria-hidden', 'true');
        var path = doc.createElementNS(NS, 'path');
        path.setAttribute('d', 'M2 2L12 12M12 2L2 12');
        path.setAttribute('stroke', 'currentColor');
        path.setAttribute('stroke-width', '2');
        path.setAttribute('stroke-linecap', 'round');
        path.setAttribute('fill', 'none');
        svg.appendChild(path);
        close.appendChild(svg);
        close.type = 'button';
        close.setAttribute('aria-label', 'Close');
        close.addEventListener('click', onClose);
        dlg.appendChild(close);

        var hd = el(doc, 'div', 'sah-hd');
        if (m.backdrop) { hd.style.backgroundImage = 'url("' + m.backdrop + '")'; }
        var dp = el(doc, 'div', 'sah-dp');
        dp.appendChild(buildPoster(doc, { title: m.title, poster: m.posterLarge || m.poster }));
        hd.appendChild(dp);
        var info = el(doc, 'div', 'sah-info');
        var meta = [m.mediaType === 'tv' ? 'Series' : 'Movie', m.year, m.rating ? '\u2605 ' + m.rating : ''].filter(Boolean).join(' \u00b7 ');
        info.appendChild(el(doc, 'div', 'sah-meta', meta));
        var h = el(doc, 'h2', 'sah-h', m.title);
        h.id = 'sah-dlg-title';
        info.appendChild(h);
        if (m.overview) { info.appendChild(el(doc, 'p', 'sah-ovw', m.overview)); }
        hd.appendChild(info);
        dlg.appendChild(hd);

        if (m.rationale) {
            var box = el(doc, 'div', 'sah-why-box');
            box.appendChild(el(doc, 'div', 'sah-why-h', 'Why it was suggested'));
            box.appendChild(el(doc, 'div', 'sah-why-t', m.rationale));
            var from = [m.jobName ? 'From ' + m.jobName : '', m.userName ? 'for ' + m.userName : ''].filter(Boolean).join(' \u00b7 ');
            if (from) { box.appendChild(el(doc, 'div', 'sah-why-f', from)); }
            dlg.appendChild(box);
        }

        var ft = el(doc, 'div', 'sah-ft');
        var yes = el(doc, 'button', 'emby-button raised button-submit sah-btn', 'Want this');
        var no = el(doc, 'button', 'emby-button raised sah-btn', 'Not interested');
        yes.type = 'button'; no.type = 'button';
        yes.setAttribute('data-sah-action', 'approve');
        no.setAttribute('data-sah-action', 'reject');
        var msg = el(doc, 'div', 'sah-msg');
        msg.setAttribute('role', 'status');
        [yes, no].forEach(function (b) {
            b.addEventListener('click', function () { onDecide(b.getAttribute('data-sah-action'), [yes, no], msg); });
        });
        ft.appendChild(yes);
        ft.appendChild(no);
        var href = seerrLink(seerrUrl, m);
        if (href) {
            var a = el(doc, 'a', 'sah-link', 'Open in Seerr');
            a.href = href;
            a.target = '_blank';
            a.rel = 'noopener noreferrer';
            ft.appendChild(a);
        }
        dlg.appendChild(ft);
        dlg.appendChild(msg);
        ov.appendChild(dlg);
        ov.addEventListener('click', function (e) { if (e && e.target === ov) { onClose(); } });
        return { overlay: ov, dialog: dlg, closeButton: close };
    }

    /** Fills the container; makes the section visible when there is something to show. */
    function renderInto(doc, container, items, onDecide, onOpen) {
        ensureStyle(doc);
        while (container.firstChild) { container.removeChild(container.firstChild); }
        items.forEach(function (it) { container.appendChild(buildCard(doc, cardModel(it), onDecide, onOpen)); });
        var section = container.closest ? container.closest('.verticalSection') : null;
        if (section) {
            if (items.length) { section.classList.remove('hide'); } else { section.classList.add('hide'); }
        }
    }

    function start(win) {
        if (win.__suggestArrHomeClient) { return; }
        win.__suggestArrHomeClient = true;
        var doc = win.document;
        var state = { items: null, fetchedAt: 0, loading: false, timer: null, user: null, seerr: null, modal: null };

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
                    state.seerr = r && typeof r.seerrUrl === 'string' ? r.seerrUrl : null;
                    state.fetchedAt = Date.now();
                }, function () {
                    if (forUser !== currentUser()) { return; }
                    state.items = []; state.fetchedAt = Date.now();
                })
                .then(function () { state.loading = false; render(true); });
        }

        function closeModal() {
            var md = state.modal;
            if (!md) { return; }
            state.modal = null;
            doc.removeEventListener('keydown', md.onKey, true);
            if (md.overlay.parentNode) { md.overlay.parentNode.removeChild(md.overlay); }
            if (md.opener && md.opener.focus) { try { md.opener.focus(); } catch (e) { /* ignore */ } }
        }

        function openModal(m) {
            closeModal();
            var opener = doc.activeElement;
            var parts = buildModal(doc, m, state.seerr, function (action, buttons, msg) {
                var card = doc.querySelector('[data-sah-card="' + m.id + '"]') || doc.createElement('div');
                decide(m.id, action, card, buttons, msg, closeModal);
            }, closeModal);
            var md = { overlay: parts.overlay, opener: opener, onKey: null };
            md.onKey = function (e) {
                if (e.key === 'Escape') { e.stopPropagation(); closeModal(); return; }
                if (e.key === 'Tab') {
                    var f = parts.dialog.querySelectorAll('button:not([disabled]),a[href]');
                    if (!f.length) { return; }
                    var first = f[0], last = f[f.length - 1];
                    if (e.shiftKey && (doc.activeElement === first || doc.activeElement === parts.dialog)) { e.preventDefault(); last.focus(); }
                    else if (!e.shiftKey && doc.activeElement === last) { e.preventDefault(); first.focus(); }
                }
            };
            doc.addEventListener('keydown', md.onKey, true);
            state.modal = md;
            ensureStyle(doc);
            doc.body.appendChild(parts.overlay);
            parts.closeButton.focus();
        }

        function decide(id, action, card, buttons, msg, afterSuccess) {
            buttons.forEach(function (b) { b.disabled = true; });
            msg.textContent = '';
            function finish() {
                state.items = (state.items || []).filter(function (i) { return i.id !== id; });
                if (card.parentNode) { card.parentNode.removeChild(card); }
                var sec = doc.querySelector('.verticalSection.' + SECTION);
                if (sec && !sec.querySelector('[data-sah-card]')) { sec.classList.add('hide'); }
                if (afterSuccess) { afterSuccess(); }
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
            if (!container) { closeModal(); return; }
            var user = win.ApiClient && win.ApiClient.getCurrentUserId ? win.ApiClient.getCurrentUserId() : null;
            if (user !== state.user) { state.user = user; state.items = null; closeModal(); }
            var stale = state.items === null || Date.now() - state.fetchedAt > REFRESH_MS;
            if (stale) { load(); }
            if (!state.items || !state.items.length) { return; }
            if (!force && container.querySelector('[data-sah-card]')) {
                var sec = container.closest('.verticalSection');
                if (sec && sec.classList.contains('hide')) { sec.classList.remove('hide'); }
                return;
            }
            renderInto(doc, container, state.items, decide, openModal);
        }

        function schedule() {
            if (state.timer) { return; }
            state.timer = win.setTimeout(function () { state.timer = null; render(); }, 300);
        }

        new win.MutationObserver(schedule).observe(doc.documentElement, { childList: true, subtree: true, attributes: true, attributeFilter: ['class'] });
        schedule();
    }

    var api = { posterUrl: posterUrl, seerrLink: seerrLink, buildModal: buildModal, cardModel: cardModel, buildCard: buildCard, renderInto: renderInto, start: start };
    if (typeof module !== 'undefined' && module.exports) { module.exports = api; }
    else { start(root); }
})(typeof window !== 'undefined' ? window : this);
