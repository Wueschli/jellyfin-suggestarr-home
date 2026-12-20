# SuggestArr Home

Unofficial Jellyfin plugin that shows each user's own open [SuggestArr](https://github.com/giuseppe99barchetta/SuggestArr) suggestions on the home screen, using the [Home Screen Sections](https://github.com/IAmParadox27/jellyfin-plugin-home-sections) plugin. Each card shows poster, title, year and (if SuggestArr provides it) the LLM rationale, with **Want this** (approve) and **Not interested** (reject) buttons.

This project is not affiliated with or endorsed by the SuggestArr project. Licensed under GPL-3.0.

## How it works

- The Jellyfin server talks to SuggestArr's public API (`/api/v1`) with one API key. The key never reaches browsers.
- Each user only sees suggestions that SuggestArr attributes to their own Jellyfin user id. Decisions are checked on the server: a user can only approve or reject suggestions from their own open list, even though the key could decide any suggestion.
- Only `approve` and `reject` are exposed. **Approve queues the suggestion in SuggestArr**; SuggestArr submits it to Seerr later, so the request can still fail or wait for admin approval there.
- Results are cached for 15 seconds per user because SuggestArr's rate limits (120 reads and 20 actions per minute) apply per API key, not per user.
- If SuggestArr is unreachable, the row simply stays empty.

## Requirements

- Jellyfin 12.2 or newer (built for `net10.0`, `targetAbi 12.2.0.0`; CI also builds against 12.4)
- Home Screen Sections plugin
- SuggestArr with an API key of an **admin** user, and *Request visibility* set to `all` or `own` (not `own_all`)

## Install from the plugin repository

1. In Jellyfin open **Dashboard > Plugins > Repositories > +** and add one of these URLs:
   - Stable releases only: `https://github.com/Wueschli/jellyfin-suggestarr-home/releases/download/manifests/manifest.json`
   - Everything, including alpha and beta builds that are still being tested: `https://github.com/Wueschli/jellyfin-suggestarr-home/releases/download/manifests/manifest-beta.json`
2. Open the **Catalog**, install **SuggestArr Home**, and restart Jellyfin.
3. Continue with step 3 of the manual install below (plugin settings). Updates appear in the catalog like any other plugin.

Every merged change is released: the release workflow runs when release notes for a new version (`release-notes/<tag>.md`) are merged to main, and creates the tag, the GitHub release and the manifests. Changes that are not yet tested on a live server go out as `vX.Y.Z-alpha.N` or `vX.Y.Z-beta.N` (GitHub prereleases); tested ones as `vX.Y.Z`. The manifest URLs above are fixed and also list prereleases, which GitHub's `releases/latest` link would skip. The older URL `.../releases/latest/download/manifest.json` still works for stable releases.

Plugin versions have four numbers, and the last one encodes the stage so that updates sort correctly: `X.Y.Z.1` to `X.Y.Z.29` alpha, `X.Y.Z.31` to `X.Y.Z.99` beta, `X.Y.Z.100` stable (`0.1.0.0` was the very first release). Each release is built for Jellyfin 12.2.0.0 and newer 12.x servers. A release needs `release-notes/<tag>.md` to exist.

## Install (manual)

1. Download the `SuggestArrHome-plugin` artifact from a CI run, or build it (below).
2. Unzip `Jellyfin.Plugin.SuggestArrHome.dll` and `meta.json` into a folder `SuggestArrHome_0.1.0.0` inside the Jellyfin `plugins` directory. **The folder and its files must be owned by the user Jellyfin runs as** (in the linuxserver image the `PUID`/`PGID` user, for example `chown -R 1000:1000 <config>/data/plugins/SuggestArrHome_0.1.0.0`). Jellyfin writes `meta.json` at startup, and a read-only folder makes the whole server fail to start. Then restart Jellyfin.
3. Plugin settings: enter the SuggestArr URL (as reachable from the Jellyfin server, for example `http://suggestarr:5000` in Docker) and the API key, save, and press **Test connection**.
4. In the Home Screen Sections settings enable the row `SuggestArrHome`. Users with their own home layout must tick it in their Home settings.
5. Changing the row title needs a Jellyfin restart.

## What should be in place for it to work well

The plugin only shows and decides suggestions. Everything else is up to your setup. "Checked" means we read the code of SuggestArr or the other plugins; "tested live" means it worked on a real server (see below); "assumed" means we infer it and did not verify it.

**Tested live** on one server with Jellyfin 12.4.0, Home Screen Sections 3.0.4.0, Reco+ 1.7.1 and Jellyfin Enhanced 12.19.0: approve and reject reach SuggestArr and the requests arrive in Seerr; the row updates right after a decision without reloading the page; each user sees only their own suggestions; the row comes back after playing something and returning to the home screen; Reco+ and Jellyfin Enhanced keep working next to it; the connection test and the Home Screen Sections registration work.

**Jellyfin**
- The **Home Screen Sections** plugin is installed, and the row `SuggestArrHome` is enabled in its settings. Users who changed their own home layout must tick the row in their Home settings (checked).
- The plugin folder is owned by the user Jellyfin runs as (see install above).
- Users use the web client; native apps do not show the row (checked).
- The settings page shows "Home Screen Sections row registered: yes" after **Test connection**. If it says no, HSS was not found or changed.

**SuggestArr**
- The API key belongs to an **admin** user of SuggestArr. The plugin shows each user only their own suggestions (tested live), but the key itself can decide any suggestion, so keep it private (checked).
- *Request visibility* is `all` or `own`, not `own_all`. Under `own_all` the admin key would only see its own rows (checked).
- Suggestions must carry a Jellyfin user. Only per-user jobs do: `recommendation` jobs (built from each user's history) and Trakt jobs. Suggestions from discover jobs have no user and never appear here (checked).
- Each suggestion's user id is the Jellyfin user id as SuggestArr got it from Jellyfin. The plugin compares it with the logged-in user ignoring dashes and case (checked in code, tested live).
- On the job, use **Request as: Matching Seer user** and **Approve first**, so suggestions wait for the user and the request is later made as that user. "Matching Seer user" maps each Jellyfin user to their Seerr user for `recommendation` jobs; other job types fall back to the job owner's Seerr user (checked).
- A per-user limit on the job (for example 24 h for daily runs) keeps the row from growing without bound (recommendation, not required).

**Seerr**
- Your Jellyfin users are imported into Seerr, so SuggestArr can find the matching Seerr user (assumed from how "Matching Seer user" works).
- No auto-approve for those users if you want to approve requests yourself in Seerr. The usual flow: user presses **Want this**, SuggestArr queues it, then requests it in Seerr as that user, and you approve it there.
- The optional **Seerr URL** in the plugin settings is the address your users open in their browser (not the container address). It only adds an "Open in Seerr" link.

**What "Want this" does**
- The suggestion is **queued** in SuggestArr, not requested at once. SuggestArr submits it to Seerr later, and that can still fail or wait for approval there (checked). If someone already handled the suggestion in SuggestArr's own UI, the plugin shows nothing special and removes the card.
- SuggestArr's rate limits (120 reads and 20 actions per minute) apply to the whole API key, not per user. The plugin caches lists for 15 seconds, so many users clicking at once can hit "Too many requests" for a minute (checked).

## Compatibility and when an update is needed

- **Jellyfin:** built against Jellyfin 12.2 (`net10.0`, `targetAbi 12.2.0.0`) and tested in CI against 12.2 and 12.4. Jellyfin loads a plugin when the server version is at least the `targetAbi`, with no upper limit, so new 12.x minor versions normally keep working (checked in Jellyfin's plugin loader). A new Jellyfin **major** version (13.x is already in development) can need a rebuilt plugin: if the plugin does not load after such an update, check the Jellyfin log and wait for a new release (assumed).
- **Home Screen Sections:** the plugin registers its row with HSS through reflection on HSS internals (`PluginInterface.RegisterSection`), and the web script finds the row by HSS's page structure. An HSS update that renames or moves those can make the row disappear. Symptom: **Test connection** says "registered: no", or the row stays hidden. Then a new plugin release is needed.
- **Jellyfin web client:** the script is added to the web client's `index.html` and uses its CSS classes (`.verticalSection`, `.itemsContainer`, `emby-button`). A web client redesign can break the layout and needs a new release.
- **SuggestArr:** the plugin uses `/api/v1/suggestions`, `/api/v1/suggestions/actions` and `/api/v1/me`. Compatible with SuggestArr v3.8.0 (checked by reading its code: the endpoints and actions are unchanged; not tested live). If SuggestArr changes these or the fields of a suggestion, the row can go empty or decisions can fail. The `rationale` field is not in SuggestArr's published API description, so it may change without notice.
- **No update needed** for: changing the SuggestArr or Seerr address, the API key, the row title or the number of cards. These are settings. A row title change needs a Jellyfin restart.
- After updating Jellyfin, Home Screen Sections or SuggestArr, press **Test connection** once. If it is green and the row shows up, nothing more is needed.

## Limits

- Clicking a poster or title opens a detail popup (overview, rating, rationale with job and user, approve and reject, optional "Open in Seerr" link when a Seerr URL is configured). Runtime, genres, cast and trailer are not shown because SuggestArr's suggestion list does not carry them.
- Works in the Jellyfin web client only (Home Screen Sections does not render in native apps).
- Unofficial: relies on Home Screen Sections internals through reflection and may need updates when it changes.

## Build

```
dotnet build -c Release
dotnet test
node --test tests/js/client.test.js
```

## License

GPL-3.0, see `LICENSE`.
