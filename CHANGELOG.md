# Changelog

All notable changes to the Twice SDK are documented here. This project adheres to
[Semantic Versioning](https://semver.org/).

## [1.11.1] - 2026-12-10
### Fixed
- **A/B experiments when the game fetches remote config itself in RequireBootstrap mode.** A
  `TwiceRemoteConfig.Fetch()` made before `Twice.Initialize()` had brought analytics up — typically from a
  loading screen's `Start`, which can run before `TwiceBootstrap.Start` — went out without `X-User-Id`:
  the backend returned the base config and the player was never enrolled (no variant values, no
  `experiment_assigned`, no `ab_group`). The fetch now gives `TwiceBootstrap` one frame to start the SDK
  and, while the SDK is initialising with analytics on, waits for the player id (at most 30 s, normally
  one version-check round trip) before sending.
### Unchanged
- Auto initialization, and RequireBootstrap with `autoFetchRemoteConfig` on, already fetched after
  analytics. A game that keeps the SDK gated (`Twice.Initialize()` not called yet) or has analytics off
  is not held up: its fetch goes out at once, without experiments, as before.

## [1.11.0] - 2026-10-14
### Added
- **Strict version gate** (opt-in, `TwiceSettings > Version Check > Retry Until Answered`): a version check
  that gets no answer (offline, timeout, server error) is retried — 2, 4, 8, 15 s, then every 15 s, at
  once when the device comes back online or the game calls `TwiceVersionChecker.RetryNow()` — instead of
  counting as "no update". Analytics and remote config start as before; only the gate waits.
- `Twice.VersionGatePassed`, `Twice.IsUpdateForced`, `Twice.OnVersionGatePassed`: what a loading screen
  waits on (`VersionGatePassed && !IsUpdateForced`). Also set without the strict gate (then a failed
  request counts as "no update", as before).
- `TwiceSettings > Prompt Optional Update` (default on): off shows the update window only for a forced
  update; an optional one opens the game without a window.
- `TwiceSettings > Fallback Apple App Id`: store link for the Update button when the panel has no iOS App ID.
- `UpdateStatus.Answered`: true when the backend answered (false for a failed request).
### Unchanged
- With the new settings at their defaults the SDK behaves exactly like 1.10: one attempt, every update
  (optional or forced) shows the window when `TwiceSDK > Check For Updates` is on.

## [1.10.0] - 2026-10-09
### Changed
- **Twice Package Hub** redesigned in UI Toolkit: tabs (Kütüphane / Twice / Yüklü / Yükle / Toplu
  yükle / Ayarlar), category sidebar with Asset Store subcategories, card and list views, colored
  placeholders, detail panel with version picker.
### Added
- One category tree for everyone (Asset Store categories + subcategories), filterable by both.
- Versions of the same asset live under one package; the default install is the version marked
  *recommended*, else the newest one not marked *broken*.
- Per-package notes and per-version note + status (recommended / broken), visible to the team and
  to Claude.
- Twice tab for the studio's own assets; *deprecated* flag (shown dimmed, never re-proposed by bulk
  upload).
- Same asset under different names on different machines: uploads are matched against the library
  (Asset Store id, name key, similarity, aliases, then Claude on the server) and land as a new
  version of the existing package; admins can merge duplicates.
- Uploading an existing version asks before overwriting.
- Plain asset folders (not `.unitypackage`) can be uploaded; they are packed with stable guids.
- No AI key ever reaches the editor: identification runs on twicehub (Claude via workload identity
  federation).

## [1.9.1] - 2026-10-09
### Changed
- **Twice Package Hub**: the hub address is fixed to `https://hub.twiceapps.co` (no address field)
  and the manual token paste is gone — a machine connects only through *Twicehub ile bağlan* +
  approval in the panel.

## [1.9.0] - 2026-10-09
### Added
- **Twice Package Hub** (`Twice → Twice Package Hub`, editor-only assembly
  `TwiceSDK.PackageManager.Editor`): the team's `.unitypackage` library hosted on twicehub instead
  of GitHub — browse, import any version with dependencies, update, remove by recorded guids,
  publish from project folders (chunked, sha256-verified), and bulk-download + upload the whole
  Asset Store library of the signed-in Unity account. Admin-only: a machine must be approved in the
  panel ("Twicehub ile bağlan") before anything is visible. No runtime or API change for games.
- **`Twice → Twice SDK Settings`** menu: selects the project's `TwiceSettings` asset (creating
  `Assets/Resources/TwiceSettings.asset` if missing) and shows it in the Inspector.

## [1.8.2] - 2026-10-07
### Fixed
- **Android push never registered a device.** `TwiceSDK.Push.Android` is referenced by nothing (its
  only entry point is a `RuntimeInitializeOnLoadMethod`), so the IL2CPP linker removed the whole
  assembly — and Firebase with it — from Android player builds: no FCM token was ever sent, in any
  game (every registered device in the panel was iOS). The assembly is now marked
  `[assembly: AlwaysLinkAssembly]` and the bootstrap `[Preserve]`d. No API or setup change; rebuild
  the Android player to pick it up.

## [1.8.1] - 2026-10-04
### Changed
- **Wallet currencies are defined by the game.** `TwiceWallet.Register` takes an optional
  `displayName` and `decimals`; every sync reports the registered currencies (`currencies` query
  parameter on `GET /sdk/wallet/grants`), and the panel builds its currency list from them. Nothing
  has to be defined in the panel any more.

## [1.8.0] - 2026-10-04
### Added
- **Wallet** (`TwiceSDK.Wallet.TwiceWallet`): lets the Twice panel give or take a player's in-game
  currency and shows balances in the panel. The game stays the owner of the balance: register each
  currency once with a getter and an apply callback —
  `TwiceWallet.Register("coin", () => Coins, delta => { AddCoins(delta); return true; })`.
  The SDK pulls the grants queued for the player (`GET /sdk/wallet/grants`) shortly after the first
  `Register`, on every resume (at most once a minute) and on `TwiceWallet.Sync()`, applies them
  through the callback and acknowledges them as analytics events (`wallet_grant_applied` /
  `wallet_grant_rejected`, so acks ride the offline-safe queue). Applied grant ids are remembered in
  PlayerPrefs (`twice_wallet_done`) — a grant is never applied twice. Balances are reported as a
  `wallet_balance` event when they changed (`twice_wallet_last`). `OnGrantApplied` event for UI.
- Nothing happens until the first `Register` call; no new settings toggle.

## [1.7.0] - 2026-09-24
### Added
- Analytics: events logged before init are buffered and replayed; an open session left by a killed
  process is closed on the next launch (`session_end` with `recovered: true`); `session_heartbeat`
  every 2 minutes while in the foreground.

## [1.6.0] - 2026-09-03
### Added
- **A/B experiments** on top of Remote Config. The config fetch now identifies the player
  (`X-User-Id`, plus `X-First-Open` = unix time of the first launch, stamped once), so the backend
  can layer the running experiment's variant values over the base config. The response may carry
  an `experiment` block (`{ id, variant, rev, source }` or `null`); it is cached next to the config.
- `TwiceRemoteConfig.Experiment` / `ExperimentId` / `Variant` and the `OnExperimentChanged` event.
- The SDK stamps `ab_group` (`"experiment:variant"`), `experiment_id` and `variant_id` as user
  properties on every analytics event — restored from cache at boot, so `app_open` /
  `session_start` carry them on later launches — and logs an `experiment_assigned` event
  (`experiment_id`, `variant`, `prev_variant`, `source`) whenever the assignment changes.
- `TwiceAnalytics.RemoveUserProperty(key)`.

### Changed
- Config responses without an `experiment` key (backend without experiments, or no user id) behave
  exactly as before; nothing changes for games that never start an experiment.

## [1.5.0] - 2026-06-28
### Added
- **Subscription lifecycle** helpers: `TwiceAnalytics.TrialStarted(productId, productName?, currency?)`,
  `SubscriptionRenewed(productId, price, currency, productName?)`, and
  `SubscriptionCancelled(productId, productName?)`. They are sent as `purchase` events carrying a
  `tx_type` param (`trial` / `renewal` / `cancellation`). **Trials and cancellations carry no
  revenue** — the dashboard counts only `purchase` and `renewal` toward revenue, so a free trial no
  longer looks like a paid sale. Plain `Purchase(...)` is unchanged (implicit `tx_type=purchase`).

## [1.4.0] - 2026-06-27
### Added
- **Typed events** (`TwiceAnalytics.DebugEvent` / `WarningEvent` / `ErrorEvent`): tag an event with a
  category the backend dashboard filters and splits by. `ErrorEvent` has an overload that takes a
  caught `Exception` and folds its message / type / stack trace into the params. New explicit-type
  overload `LogEvent(name, type, params)` for advanced use. Valid types: `debug`, `warning`, `error`,
  `purchase`, `ad`, `general` (default).
- The `purchase` presets and the `AdWatched` / `AdRevenue` presets now auto-tag their events as
  `purchase` / `ad` so they're categorised in the dashboard with no extra code.

### Changed
- The event wire format gains an optional per-event `type` field (omitted for general events; the
  backend then derives the category from the event name, so existing data is categorised too).
- Offline queue file format gained a `type` column (6 fields/line). Older 5-/4-field queues still
  load (their events get an empty type). No action needed.

## [1.3.0] - 2026-06-21
### Added
- **Players module** (`TwiceSDK.Players.TwicePlayers`): the public home for player identity & profile,
  separate from analytics. Exposes `UserId`, `DisplayName`, and `SetDisplayName(name)`.
- **Player display name** (`TwicePlayers.SetDisplayName(name)`): set a friendly name for the current
  player from client code. It is persisted locally and rides on the next event batch's envelope
  (`display_name`) — no separate endpoint. The backend stores it per uid (`profiles.json`) and it is
  shown in the Players panel and overlaid on leaderboard entries (kept in sync everywhere). Admins
  can also set/clear it manually from the player detail page. Pass null/empty to clear.

### Changed
- Player identity moved out of `TwiceAnalytics` to keep that class analytics-only: use
  `TwicePlayers.UserId` (was `TwiceAnalytics.UserId`). `TwiceLeaderboards` now reads it from there.
  The hidden analytics engine still carries the id/name internally (the id stamps every event and the
  name rides the envelope).

## [1.2.0] - 2026-06-19
### Added
- **Stable per-device identity** (`TwiceSettings.useDeviceIdentifier`, default on): the analytics
  user id now derives from `SystemInfo.deviceUniqueIdentifier` — on iOS the vendor **IDFV** (not the
  advertising IDFA). A reinstall keeps the same player, and on iOS the same user is recognised across
  all of the studio's games on that device. WebGL / unsupported platforms (and when the toggle is
  off) fall back to the previous random GUID stored in PlayerPrefs.

### Notes
- This changes the user id for existing installs once (device id instead of the old random GUID), so
  those players appear as new one time.
- Android cross-game recognition is not guaranteed (the device id is scoped per app-signing key);
  reinstall-dedup works on both iOS and Android.
- A device identifier is personal data under KVKK/GDPR — disclose it in the app's privacy text.

## [1.1.0] - 2026-06-19
### Added
- **Leaderboards** (`TwiceSDK.Leaderboards.TwiceLeaderboards`): `Submit`, `GetTop`, `GetEntryCount`,
  `GetMyRank`, and the archived-period variants `GetTopBeforeReset` / `GetMyRankBeforeReset`.
- **Ad revenue** (`TwiceAnalytics.AdRevenue`): impression-level revenue with network / placement /
  format, for the Monetization dashboard. Added `TwiceAnalytics.UserId` accessor.
- **Initialization gate** (`TwiceSettings.initialization`, `InitializationMode`): `RequireBootstrap`
  makes the SDK initialize **only** when a `TwiceBootstrap` (the TwiceSDK prefab) calls
  `Twice.Initialize()`. In that mode the boot-time auto-inits do nothing — no runner, no
  `session_start`, no version check / remote config. `Auto` (default) preserves the existing
  prefab-less auto-init behaviour.
- **Per-module toggles** (`TwiceSettings`): `enableAnalytics`, `enableRemoteConfig`,
  `enableVersionCheck`, `enableLeaderboards`. A disabled module never initializes / makes no
  network calls.
- **Scene-presence notice**: entering Play mode with no `TwiceBootstrap` in the scene logs a
  coloured console line (Editor / development builds), adapted to the chosen init mode.

### Changed
- `Twice.Initialize()` is now the single init authority: it **configures** analytics and remote
  config from the settings asset (not just flush/fetch) before running them, so `RequireBootstrap`
  works end-to-end. Each ordered step is skipped when its module toggle is off. Re-configuring an
  already-started module stays idempotent.
- **Editable content auto-installs to `Assets/TwiceSDK/` — no "Import Sample" step.** The bootstrap
  prefab (with the per-game VersionChecker prompt) and the Examples / QuickStart demos moved out of
  the immutable package into a hidden `Distributables~` folder; the `samples` manifest entries were
  removed. An editor installer copies the content to `Assets/TwiceSDK/` (Prefabs / Examples /
  QuickStart) on load, once per package version. Copy is non-destructive (existing files / your edits
  are never overwritten) and metas are copied so GUIDs and scene references stay stable.

## [1.0.0] - 2026-06-18
### Added
- **Analytics** (`TwiceSDK.Analytics.TwiceAnalytics`): batched event ingest with offline
  persistence and exponential-backoff retry, per-event `event_id` (GUID) for idempotent
  at-least-once delivery, auto session tracking (`session_start`/`session_end`), automatic
  sandbox/production tagging (Editor/Dev/TestFlight → sandbox), and preset events
  (level lifecycle, tutorial, screen_view, purchase, ad_watched, reward_claimed).
  Each event envelope also carries the platform build number (from the Version Checker).
- **Version Checker** (`TwiceSDK.VersionCheck.TwiceVersionChecker`): `Check(cb)` asks the backend
  whether the running build is behind the configured latest (→ `Optional`) or minimum (→ `Forced`)
  version and returns the decision + `StoreUrl` (the prompt UI is the game's job). Owns build-number
  resolution — iOS `CFBundleVersion` / Android `versionCode` — so store/TestFlight builds are
  distinguished (e.g. `1.0 (1)` vs `1.0 (2)`).
- **Remote Config** (`TwiceSDK.RemoteConfig.TwiceRemoteConfig`): pulls `GET {base}/sdk/config`,
  caches it (offline + instant next launch), bumps a `version`, and exposes typed getters
  (`GetBool/Int/Long/Float/Double/String`), `GetRawJson` and `GetJson<T>`, plus `OnUpdated`.
- **Bootstrap** (`TwiceSDK.TwiceBootstrap` + `Twice.Initialize()`): drag the `TwiceSDK` prefab into
  your first / preloader scene — one object, nothing else to wire. `Twice.Initialize()` runs the
  modules **in order, one after the previous finishes**: 1) version check (→ reveals the child
  update prompt when needed), 2) analytics (flush session_start), 3) remote config fetch. Singleton;
  survives scene loads. (Boot-time network calls of analytics/remote config are deferred to this
  ordered sequence; cached remote config is still available offline immediately.)
- **Version prompt** (`TwiceSDK.VersionCheck.TwiceUpdatePrompt`): display-only component on a child
  Canvas of the `Twice` prefab — full-screen, input-blocking, and fully restylable per game. Starts
  hidden; `Show()` reveals it and wires the Update button to the store (iOS App ID → `itms-apps://`,
  Android bundle id → `market://`). Only an Update button is required in the prefab.
- **Editor platform override** (`TwiceSettings`): Editor-only setting to report iOS/Android instead of
  "Editor", so version discovery + the update prompt can be tested in Play mode without a device build.
- **`TwiceSDK.Twice`** facade with `Twice.Initialize()` — optional explicit SDK entry point for future
  module wiring.
- **Settings** (`TwiceSDK.TwiceSettings`) ScriptableObject (`Create → Twice → SDK Settings`),
  auto-loaded from `Resources/TwiceSettings`. Editor auto-creates an empty one on import
  (paste your X-App-Key in the Inspector).
- JSON handled by Newtonsoft.Json (`com.unity.nuget.newtonsoft-json`, auto-installed as a
  package dependency). Editor debugger window (`Twice → Analytics Debugger`). Quick Start sample.
