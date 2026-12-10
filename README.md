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

## SuggestArr setup notes

- Only per-user jobs (type `recommendation`, and Trakt jobs) attach a user to a suggestion. Suggestions from discover jobs have no user and are never shown here.
- Use *Request as: Matching Seer user* and *Approve first* on the job so suggestions wait for the user's decision.
- The `rationale` field is not in SuggestArr's OpenAPI document; the plugin treats it as optional.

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
