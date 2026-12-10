# SuggestArr Home

Unofficial Jellyfin plugin that shows each user's own open [SuggestArr](https://github.com/giuseppe99barchetta/SuggestArr) suggestions on the home screen (via the Home Screen Sections plugin) with approve and reject buttons. Not affiliated with or endorsed by the SuggestArr project.

**Status: work in progress.** The plugin has a settings page with a connection test, registers an empty row with Home Screen Sections, and serves each user's own open suggestions at `GET /SuggestArrHome/Items`. The page script (`client.js`, injected into the web client's index page) draws read-only cards with poster, title, year and the LLM rationale into that row. Each card has "Want this" (approve) and "Not interested" (reject) buttons; the server only lets a user decide their own suggestions.

## Requirements

- Jellyfin 12.2 or newer (built for `net10.0`, `targetAbi 12.2.0.0`)
- Home Screen Sections plugin

## Setup

1. Install the plugin and restart Jellyfin.
2. Open the plugin settings, enter the SuggestArr URL and the API key of a SuggestArr admin user.
3. In the Home Screen Sections settings, enable the row `SuggestArrHome`. Users with their own home layout must tick it in their Home settings.

## Build

```
dotnet build -c Release
dotnet test
node --test tests/js/client.test.js
```

## License

GPL-3.0, see `LICENSE`.
