# Exuvia 1.1.3 - iOS adaptation (source patch)

This tree is the recovered Exuvia 1.1.3 source with two patch layers:

1. **[mobile unlock]** (previous patch, `Plugin.cs`) - the author's mobile-build
   self-disable is removed. See the [mobile-unlocked] notes for details.
2. **[iOS adaptation]** (this patch) - the changes below make Exuvia behave
   correctly under an iOS BepInEx 5 loader whose Unity hook points are limited
   and whose writable storage is the app container, not the game bundle.

## Why each change was needed

Your iOS loader loads plugins fine but reports **no hook point** for
`Material.set_mainTexture`, `Material.SetTexture`, `SpriteRenderer.set_sprite`
and `UnityEngine.UI.Image.set_sprite`. Exuvia patches exactly those four
methods in two places (`T2D` own mode and `T2DEngine`). All patches are
wrapped in try/catch and both engines have hook-free sweep fallbacks, so the
mod does not crash - it just needs the fallbacks to actually engage.

iOS file layout: `Application.dataPath` is inside the read-only app bundle,
writable storage lives under `Application.persistentDataPath`
(`/var/mobile/Containers/Data/Application/<id>/Documents`).

## The changes

### Plugin.cs
- `Plugin.Mobile` static flag, set in `Awake()` (same detection the author
  used: `isMobilePlatform` / Android / IPhonePlayer). On mobile it also:
  - prints the diagnostic path block the iOS report asked for
    (dataPath, persistentDataPath, BepInEx root, game root, plugins);
  - sets `T2D.OwnForced = true` (see below).
- **Customizer pack folder**: on mobile, if `<dataPath>/Mods/Customizer` does
  not exist (read-only bundle), resolves to the first existing/creatable of
  `<persistentDataPath>/Mods/Customizer` then `<BepInEx plugins>/Customizer`.
  The chosen folder is logged. `<Skins folder>` remains a second pack source.
- **Skins folder**: game-root `Skins` is kept if writable; otherwise falls
  back to `<BepInEx root>/Skins`. A write-probe test decides.
- **Memory defaults for phones**: `MaxCacheMB` default 1500 -> 512 on mobile;
  `AutoSpareMb` returns 128 (was 512) when no VRAM is reported and caps the
  spare at 256 MB on mobile (was up to 1536 MB) - decoded-texture caches were
  sized for desktop GPUs and could trigger iOS jetsam kills.

### T2D.cs
- `T2D.OwnForced`: when on mobile, Exuvia never hooks CustomizerT2D (its own
  Unity hooks are dead on iOS anyway) and always uses its **own scan-based
  Texture2D engine** (`OwnScanTick` re-scans all loaded Texture2Ds every 3 s
  in 0.5 ms slices - no hook points needed). On PC behavior is unchanged.

### HotReload.cs
- On mobile, `FileSystemWatcher` (unreliable/unsupported on iOS Mono) is
  replaced with **3-second folder polling** (name/size/mtime snapshot,
  depth-capped, `_` folders ignored). If the watcher also fails on desktop,
  polling is used as fallback instead of disabling hot reload.

## r2 — fixes after a real-device failure report

Symptom on device (iOS BepInEx 5 loader, Silksong 1.0.29315): the plugin
loaded, found the Customizer pack ("скинов Customizer 1, включено 0"), but
no "Skins" menu entry ever appeared and the mod could not be used at all.
The loader accepted every Unity-engine patch silently (only warning
elsewhere), so no exception ever fired and every hook-based fallback gate
stayed closed. r2 changes:

1. `MenuHook.Ui()` — the game's `UIManager` was only looked up through the
   PC field name `_instance`; a miss returned null silently and killed the
   pause-menu button, the main-menu button, the floating fallback button
   AND `SkinScreen.Open` (all of them depend on `Ui()`). Now it tries, in
   order: field `_instance` → common alternate spellings → any static field
   of type UIManager → any static property of that type → throttled
   `FindObjectsByType(typeof(UIManager))` scene scan. On mobile it logs
   which strategy worked (`Exuvia [mobile]: UIManager singleton: ...`).
2. `MenuHook.Tick` — pause/main menu button injection was one-shot; the
   first attempt can run before the game has built the menu screens. Now
   retried every 5 s (quietly; diagnostics only on the first attempt)
   until it succeeds.
3. `MenuHook.DrawOverlay` — on mobile, even if the UIManager is never
   found, the floating "Skins" button is drawn whenever the game is paused
   (`Time.timeScale == 0`); it opens the IMGUI pack window, which needs no
   game types at all. Previously the button required a working `Ui()`.
4. On mobile the mod no longer even attempts Harmony patches of Unity
   engine functions (the loader logs "no hook point" warnings but does not
   throw, so the mod believed they were installed): `T2D.EnableOwn`
   (Material.mainTexture / Material.SetTexture / SpriteRenderer.sprite /
   Image.sprite), `T2DEngine.Patch` (SpriteRenderer.sprite, Image.sprite,
   OnDidApplyAnimationProperties), `VideoHook.Enable`
   (VideoPlayer.Prepare/Play; the game-side
   TeamCherry.Cinematics.GetAbsolutePath patch is kept - game code is
   hookable on iPhone), `SoundEngine.Patch`
   (AudioSource.PlayHelper/PlayOneShotHelper).
5. `SoundEngine` — new hook-free mobile sweep: every 0.75 s swap
   `AudioSource.clip` on live sources when the enabled pack ships a clip
   with the same name (one-shot calls passing a clip directly keep the
   vanilla sound - documented limitation).
6. `Plugin.Awake` — startup prints `Exuvia [mobile]: build r2` plus where
   to find the skins entry, so future logs identify the build.

## Not changed (verified already iOS-safe)
- `T2DEngine`: sprite polling fallback (every-frame Holder checks) runs
  whenever the set_sprite hooks don't fire - automatic.
- `Engine` / `SpriteEngine` / `RecolorEngine`: no Harmony hooks at all
  (reflection + polling architecture) - hook-point independent.
- `MenuHook`: pause-menu "Skins" entry + fallback on-screen button; the game
  UI button is touch-native. `SkinScreen` is a cloned game uGUI screen
  (touch-native, resolution-adaptive). IMGUI bits scale by Screen.height/1080.
- `ClickBlocker`: full-screen raycaster wall blocks game input (incl. touch)
  while the skins window is open.
- No native dependencies (no DllImport anywhere), no Steam API usage.

## Building (needs the game's managed DLLs from your IPA)

The game types (`Assembly-CSharp.dll`, `TeamCherry.TK2D.dll`,
`TeamCherry.Localization.dll`) are not redistributable, so the DLL must be
compiled against your own IPA's assemblies - see `BUILD.md`.

## Runtime log lines to look for on iOS

    Exuvia [mobile]: dataPath=..., persistentDataPath=...
    Exuvia [mobile]: BepInEx root=..., game root=..., plugins=...
    Exuvia [mobile]: build r2 — скины открываются кнопкой «Skins» ... (r2 marker)
    Exuvia [mobile]: Customizer pack folder: ... (exists: True/False)
    Exuvia [mobile]: UIManager singleton: static field _instance.   (r2: how the UI manager was found)
    Exuvia [mobile]: UIManager taken by scene scan (...)            (r2: fallback that engaged)
    Exuvia: скины лежат в <the resolved Skins folder>
    Exuvia 1.1.3: ... скинов Customizer N, включено M; Stitchwork-паков K ...
    Exuvia [mobile]: watching the Skins folder by polling every 3 s ...
    (own T2D mode) Exuvia: CustomizerT2D не найден — меню и интерфейс ... подменяю сам
    (or, if CustomizerT2D is still installed) Exuvia [mobile]: CustomizerT2D is installed, but its Unity hook points do not work ...
    (button added) Exuvia: в меню паузы добавлена кнопка «Skins» ...
    (fallback button) Exuvia: в меню паузы будет запасная кнопка «Скины» сверху экрана ...

On r2 the loader's own warnings of the form "A mod patched
UnityEngine.CoreModule|UnityEngine.Material|set_mainTexture ... no hook
point" should no longer name Exuvia at all (Exuvia does not attempt Unity
engine function patches on mobile any more).

## r3 — fixes after the second real-device report

Symptom on r2 (same device, same loader): the plugin loaded, found the pack,
reached the main menu - and STILL no Skins entry anywhere. The decisive clue
was what was missing from the log: r2 logs `Exuvia [mobile]: UIManager
singleton: ...` from the very first `MenuHook.Tick`, and the button work is
retried every 5 s. None of those lines ever appeared - although `Start()`
messages did (the "CustomizerT2D не найден" and "видео-заставки" lines come
from `Plugin.Start`).

Conclusion: **the iOS loader runs Awake/Start on plugin components but never
dispatches Update/LateUpdate/OnGUI to them.** Everything per-frame in r2 was
silently dead: the Skins menu buttons, the Ui() lookup itself, the own-mode
Texture2D scan, skins-folder hot reload, the sound sweep and all background
work queues - even a skin enabled by any other means would never have been
applied. (The `LocalisedString.ToString` "no hook point" warning in that log
turned out to come from the I18N mod, not from Exuvia.)

r3 changes:

1. **Heartbeat driver** - new `Exuvia/Heart.cs`. A plain MonoBehaviour on
   its own runtime GameObject (`Exuvia Heartbeat`, DontDestroyOnLoad) created
   at the end of `Plugin.Awake`. The engine dispatches it like any game
   object, and it runs the full per-frame pipeline that `Plugin.Update/
   LateUpdate/OnGUI` used to run (their bodies are now `UpdateBody/
   LateUpdateBody/OnGuiBody`). `SkinScreen` gets the heartbeat as its
   coroutine host. Layered backups:
   - a SynchronizationContext self-posting pump (main thread, no component
     dispatch needed; frame-guarded so it never double-runs),
   - a Harmony postfix on `UIManager.SetState` (a hookable Assembly-CSharp
     method - confirmed by the loader itself patching it for another mod) -
     pumps on every menu transition,
   - sceneLoaded is re-registered on the heartbeat so scene events survive
     even if the loader ever destroys the plugin object,
   - the plugin's own Update/OnGUI stay as the desktop driver when no
     heartbeat exists. All paths are frame-guarded - exactly one pump per
     frame no matter which drivers are alive.
2. **Always-visible floating Skins button (uGUI)** - `MenuHook.BuildFloatButton`.
   On mobile the game now always has an entry point: a small dark "Skins"
   button pinned to the top-right of the safe area on its own overlay Canvas
   (sorting order 30000), independent of UIManager, the game menus and IMGUI.
   It hides while the skins screen/window is open. Tapped during gameplay it
   auto-pauses the game first (reflective `UIManager.SetState` with the
   pause-named `GlobalEnums.UIState` value) and opens the skins screen a
   moment later; if auto-pause fails it shows "Pause first" for 2 s.
3. **Ui() lookup hardened further** - the scene scan now falls back from
   `FindObjectsByType` to `FindObjectsOfType` and finally to
   `Resources.FindObjectsOfTypeAll` (each guarded), preferring live
   instances, so older Unity player builds still find the UIManager.
4. `Menu.AnyOpen` static gate so the floating button hides while the legacy
   IMGUI window is open; `Menu.Shutdown` also closes the flag.

Log lines that identify r3 on a device:

    Exuvia [mobile]: build r3 — ... (r3 marker)
    Exuvia [mobile]: heartbeat started (the iOS loader does not call Update/OnGUI on plugins ...)
    Exuvia [mobile]: SynchronizationContext pump armed as backup driver.
    Exuvia [mobile]: menu-state pump armed (UIManager.SetState).
    Exuvia [mobile]: кнопка «Skins» справа сверху создана ...
    Exuvia [mobile]: UIManager singleton: ... / taken by scene scan ...
    Exuvia: в меню паузы добавлена кнопка «Skins» ...

If a device log shows the r3 marker but NOT "heartbeat started", the plugin
could not create its GameObject - send that log.

## r4 — fixes after the third real-device report ("still no floating UI, no Skins option")

The r3 log was decisive. The heartbeat WAS running - and dying at its
first statement, over and over:

    [Warning: Exuvia] Exuvia [mobile]: heartbeat update error: Invalid KeyCode enum.
    (repeated every frame, dozens of times per session)

`Plugin.UpdateBody()` began with `menuKey.Value.IsDown()` - BepInEx's
`KeyboardShortcut`, which reads `Input.GetKey(KeyCode.Backslash)`. The
iOS loader rewrites "key reads" to its own input bridge
("plugins/Exuvia.dll: adjusted for iPhone (... 2 key reads)"), and that
bridge rejects keyboard KeyCodes - there is no keyboard on an iPhone -
throwing "Invalid KeyCode enum" every frame. Because the throw happened
at the very top of the update, EVERYTHING after it never executed even
once: no `MenuHook.Tick` (so no pause-menu Skins button, and the r3
floating button was never kept alive), no `SkinScreen.Tick`, no engine
ticks, no hot reload. A second, independent bug in r3: the floating
button was built during plugin `Load`, where it NRE'd
("запасная кнопка «Skins» не создалась (Object reference not set to an
instance of an object.)") - and it had no `GraphicRaycaster`, so even a
successfully created button could never have received a tap.

r4 changes (all in `Exuvia/Plugin.cs`, `MenuHook.cs`, `SkinScreen.cs`,
`Menu.cs`, `Heart.cs`):

1. **No keyboard polling on touch** - the hotkey read is skipped on
   mobile and wrapped in a latch (`keyBroken`) everywhere else; the two
   `KeyCode.Escape` reads (Menu window close, skins-screen close) get
   the same treatment (`EscDown()` helpers). The legacy mouse-wheel read
   in the skins screen is guarded too.
2. **Per-subsystem isolation** - `UpdateBody` runs in guarded parts
   (menu / menu buttons / rescan timers / engines / sprites / misc);
   failures log `tick part '<name>' failed: <type>: <msg>` throttled,
   and every other part still runs.
3. **Floating button rebuilt** (`MenuHook.EnsureFloatButton`) - built
   lazily from the 0.5 s menu tick once the game is running (never at
   Load time), with `GraphicRaycaster` on the overlay canvas (taps!), a
   `Button` + `EventTrigger` (PointerClick) for the game's EventSystem,
   a manual per-frame tap hit-test as a fallback (`PumpFloatInput` ->
   `Input.touchCount`/`GetTouch(0)` with `GetMouseButtonDown(0)` backup,
   `RectTransformUtility.RectangleContainsScreenPoint`), step-tagged
   logging and 1 s retries. The label font falls back from Unity's
   builtin font to a font taken from the game's own menu `Text`s.
4. **Engine-native taps everywhere on mobile** (`MenuHook.WireTap`) -
   the cloned pause/main-menu Skins buttons, all six skins-list rows and
   the Back row get an `EventTrigger` PointerClick entry. This path
   needs NO Harmony patch (the loader may refuse `PauseMenuButton.
   OnSubmit`/`Selectable.OnMove`), it runs through the game's own
   EventSystem. Double-firing is debounced (`Submit`/`Back`/`FloatOpen`
   ignore re-entry within 0.3 s).
5. **Touch scrolling** - `SkinScreen.TouchScroll`: drag the list up or
   down ~90 px to scroll by one row; PC keeps the mouse wheel.
6. **Mobile open-fallback** - if the game-style skins screen cannot
   open, mobile no longer falls back to the invisible IMGUI window; it
   logs why (`SkinScreen.LastOpenFail`).
7. **Louder heartbeat errors** - the heartbeat catch now logs the
   exception type and the first stack frame, throttled.

Log lines that identify r4 on a device:

    Exuvia [mobile]: build r4 — root cause of r3 fixed: ...
    Exuvia [mobile]: floating «Skins» button created in the top-right corner ...
    (on failure instead:) Exuvia [mobile]: floating «Skins» button failed at step '<step>': <type>: <msg> - retrying every second.
    Exuvia [mobile]: floating button label font taken from the game's menu text.
    Exuvia [mobile]: tick part '<name>' failed: ...   (only if something still throws)
    heartbeat update error: <type>: <msg> @ <first frame>   (only if something still throws)

If a device log shows the r4 marker but NO floating-button line within a
few seconds, send that log - the step tag will name the exact Unity call
that failed.

## r5 — fixes after the third real-device report (the black box + still no pause Skins)

Symptom on r4: the mod loaded, the heartbeat ran, the pause-menu button
was "added" (once), the skins screen was built - but the user saw (a) a
black box stuck in the middle of the screen, and (b) still no Skins entry
when pausing in game.

Root causes found in the r4 device log:

- **The black box was r4's own floating button leaking.** Its builder
  (`EnsureFloatButton`) worked in small steps: canvas -> dark Image ->
  Button -> EventTrigger -> `AddComponent<Text>()`. On this iOS Unity
  runtime `AddComponent<Text>()` throws `NullReferenceException` (the
  builtin font the uGUI `Text` constructor needs is absent; every other
  component - Image, Button, EventTrigger - was created fine, and the
  game's own texts are cloned, never created). The catch block nulled
  the static references but never destroyed the half-built object, so
  the Image (black, 45% alpha, anchored at the canvas CENTER because
  `LayoutFloat` runs only in the never-reached last step) stayed on
  screen - and the 1 s retry loop manufactured a fresh one every
  second, forever. Fix: the whole floating-button subsystem is REMOVED
  (the user asked for exactly that), and a one-time sweep destroys any
  leftover "Exuvia Skins Button" canvas from a previous build in the
  same process. Entry points are the pause-menu and main-menu «Skins»
  buttons only.
- **The pause-menu button was added to the main-menu scene's UI and
  died with it.** The log showed exactly one "в меню паузы добавлена
  кнопка" line - from the Menu_title scene. Loading into the game
  replaces the UI; the re-add loop then had two failure modes, both
  silent after the first attempt: (a) `Ui()` happily returned a
  DESTROYED UIManager held by the game's `_instance` static field (a
  C#-alive wrapper around a dead object) - the singleton path never
  checks Unity liveness, so the scene-scan fallback never ran and
  `Tick`'s Unity-null gate killed the whole menu branch each time;
  (b) even with a live UIManager, `ui.pauseMenuScreen` can point at a
  different (stale) instance than the screen actually shown on pause.
  Fix, all in `MenuHook.cs` (+ small `SkinScreen.cs` alignment):
  1. `Ui()` now treats a destroyed singleton value as missing (falls
     through to the scene scan) and prefers an ACTIVE UIManager over
     an inactive one found via the singleton; `PickUi` skips destroyed
     wrappers too.
  2. `PauseScreen(ui, activeOnly)` resolver: the UIManager's
     `pauseMenuScreen` field first, then any live in-scene `MenuScreen`
     named like a pause menu that has a `MenuButtonList` (found by a
     2 s-throttled `Resources.FindObjectsOfTypeAll` scan, prefab assets
     excluded via `scene.IsValid()`). An ACTIVE screen always wins over
     an inactive field screen. Used by `AddToPause`, `PauseShown`, the
     skins screen build/open/back/recover paths.
  3. The pause button is re-asserted: re-added every 2 s whenever it is
     missing or destroyed (the game replaces UI between scenes); when
     the pause menu is observed OPENING, the button is verified - and
     if it is missing or lives in another (replaced) pause screen
     instance it is re-created in the active screen immediately, its
     GameObject is force-activated and the container's layout is force
     rebuilt (`LayoutRebuilder.ForceRebuildLayoutImmediate`).
  4. The main-menu button gets the same 2 s re-add treatment.
  5. No more silence: pause/main-button add failures are logged
     throttled (10 s) with exception type and message; every successful
     add is logged with a description (sibling index, position, active
     state); the first two adds dump the resulting pause-menu tree so
     the next device log is conclusive by itself.

Log lines that identify r5 on a device:

    Exuvia [mobile]: build r5 — root causes of r3/r4 fixed. ...
    Exuvia [mobile]: «Skins» button added to the pause menu (#N, menu open/closed, ...) - at sibling ... under ..., pos=..., active=..., interactable=...
    Exuvia [mobile]: pause menu open - «Skins» button at sibling ... (verified, first 4 pause opens)
    Exuvia [mobile]: removed N leftover black box(es) of the r4 floating button.   (only if r4 leaked in the same process)
    (only on failure:) Exuvia [mobile]: pause-menu «Skins» button add failed: <type>: <msg> - retrying every 2 s.

The r4 line `floating «Skins» button failed at step 'label' ...` can no
longer appear (the subsystem is gone). If the pause menu on screen still
shows no Skins entry while the log says "added ... active=True", send
that log plus a screenshot - the dump will then contain the exact
hierarchy the game is rendering.


## r6 — fixes after the fourth real-device report ("app freezes at open; the skin never loads")

Symptom on r5: the app could not be opened at all with the mod installed
(it had to be deleted to start the game). And the user clarified what
"it did not work" had meant all along: the skins menu was fine — the
SKIN itself never showed up in game.

The r4 device log contained both root causes with numbers attached:

1. **Background PNG decode is ~50x slower on iPhone (the skin "never
   loads").** The iOS loader runs plugin assemblies through the Mono
   interpreter (no JIT on iOS). Exuvia's own pure-C# PNG decoder
   (Png.Decode: inflate + per-byte unfilter loops) measured ~2-4 us
   per pixel on device:

       Compass Icon Cln\atlas0.png   128x256,      75 ms   (0.23 us/px)
       Hornet_Needolin_Windy\atlas0.png 1024x2048,  5686 ms   (2.7 us/px)
       Knight\atlas1.png          4096x4096, 63714 ms   (3.8 us/px)
       whole enabled skin: ~183 s of background decode

   A skin WAS applying (menu texture swapped in 4 ms; the atlases were
   arriving one per minute) — far too slowly to be seen.
   Fix: on iPhone, force the engine to its existing native decode path
   (Engine.Background = false, T2D.Fast = false). That is the exact mode
   desktop already uses when BackgroundDecode = off: GetTexture ->
   DecodeSync -> Texture2D.LoadImage (Unity's native PNG decoder, an
   ordinary engine call - allowed on iPhone, only HOOKING engine
   functions is restricted). Decode cost drops to ~0.3-0.8 s per
   4096x4096 atlas; per-frame budgeting (Engine.Tick 12 ms, one picture
   per frame overshoot) spreads the work across frames so the game
   never stalls in one long block.
2. **Scene-load waits froze the app at open (the r5 regression
   report).** With a skin now enabled (persisted from the r4 session),
   every scene load ran Engine.Apply(double.MaxValue) ->
   Engine.WaitAll(): a main-thread block of up to 30 s per scene
   (device log: "scene Abyss_05 skins took 30085 ms"; the wait even
   logs "decoding takes longer than 30 s - opening the scene without
   waiting"), plus T2DEngine.Tick(MaxValue) -> WaitDecodes() with its
   own 10 s cap. At app open several scenes load back to back ->
   minutes of blocked main thread -> iOS kills the app; the only way
   in was deleting the mod.
   Fix: Plugin.OnSceneLoaded uses an 8 ms budget on iPhone for
   Engine.Apply / SpriteEngine.Tick / T2DEngine.Tick (desktop keeps
   double.MaxValue), Engine.Apply never enters WaitAll on iPhone
   (defense in depth), T2DEngine.Tick never enters WaitDecodes on
   iPhone. Textures apply when ready through the per-frame tick loop,
   exactly what the mod's "apply when ready" design intends.
3. **Visible progress.** Engine now counts wanted/ready textures per
   apply pass (Ctx.Want/Have -> Engine.WantTotal/WantHave, counted in
   Process); Menu.Progress renders «Loading textures X/Y» in the
   skins screen info line while Engine.Pending, so the decode burst is
   visible instead of looking dead.

Log lines that identify r6 on a device:

    Exuvia [mobile]: build r6 — the two real blockers found in your log. ...
    Exuvia [mobile]: background picture decode is switched to Unity's native decoder on iPhone ...
    Exuvia: Knight\atlas1.png 4096x4096, N ms (in the main thread)   <- N ~ 300-800 is healthy
    (skins screen, while decoding) «Loading textures 3/15»…
    Exuvia: applied N, returned M, decoded PNG K, waiting yes/no, N ms

The r4/r5 lines "decoded in background N ms" are gone on iPhone (no
background decode jobs are queued there any more). If a device shows
build r6 but a scene still blocks for seconds, send the log section
around the block — the per-picture "(in the main thread)" times will
name the culprit.

## r7 — fixes after the r6 freeze report ("still lags and freezes at open")

Symptom on r6: the app still lagged and froze at open, so the game could
not be entered and the skin still looked like it never loaded.

Root causes in the r6 code:

1. **One full native decode per frame, back to back.** `Engine.Tick` ran
   `Apply` on every frame while `Pending` was true; each pass decoded the
   next 4096x4096 atlas synchronously (`Texture2D.LoadImage`, 0.3-0.8 s
   each on device), then the following frame decoded the next one. A
   ~15-picture skin was 10-20 seconds of consecutive frozen frames.
2. **Scene loads still decoded.** `Plugin.OnSceneLoaded` called
   `Engine.Apply(8 ms)` / `T2DEngine.Tick(8 ms)`; the first texture of a
   pass always decodes before the budget flag is set, so every scene load
   added another full decode. The menu/UI sweep (`T2D.OwnScanTick` /
   `Rescan` -> `ScanAll`) also called `OldSwap` -> `LoadImage` inline for
   every matching `Texture2D` at once, with no budget at all.
3. **Previews used the pure-C# decoder.** `Preview` -> `Thumb.Make` ran
   `Png.Decode` on a 4096x4096 atlas on a background thread (~50x slower
   under the Mono interpreter) just to draw a thumbnail.
4. **Memory.** A large Customizer skin sits uncompressed in memory
   (~1.1 GB), plus the mobile default kept a 128-256 MB reserve for
   disabled skins; on a phone this is a jetsam-kill risk.
5. **Hot-reload folder polling** ran a full directory snapshot on the
   main thread every 3 s.

r7 changes:

- New `MobileUtil.cs`: `Due()`/`Paid()` pace gate for all heavy
  main-thread decodes (skin atlases, T2D images, menu/UI swaps) — one
  picture, then a 0.35 s quiet gap; `Cap()` scales any texture larger
  than 2048 px down on the GPU before upload (normalised UVs keep sprites
  identical; 4096² 64 MB -> 2048² 16 MB) and returns the original on any
  error.
- `Engine`: `DecodeSync` caps textures and pays the pace gate; `GetTexture`
  refuses to decode until `MobileUtil.Due()`; `Process`/`Pass` stop
  walking materials as soon as the pass is over budget; `Tick` does not
  re-run `Apply` every frame while `Pending`.
- `Plugin.OnSceneLoaded`: on mobile it only requests work (`Engine.Request`,
  `SpriteEngine.Request`, `T2DEngine.OnSceneLoaded`, text/sound/recolor
  requests) — zero picture decoding at scene load. Desktop keeps the old
  synchronous path.
- `T2D`: mobile `ScanAll` schedules the snapshot for the sliced
  `OwnScanTick` (8 s between snapshots on mobile); menu/UI swaps are put
  in a `pendingSwaps` queue and decoded one at a time in `Tick` through
  the pace gate (`ProcessPending`), never inline in the scan. The queue
  is dropped when the pack list is rebuilt and entries are only applied
  while the texture is still the wanted one.
- `T2DEngine`: sync image decode waits for the pace gate and pays the gate
  (T2D images are not resized — their rects use the image's own size); the
  scene slice on mobile is 100 objects.
- `Preview`: on mobile, no Hornet thumbnail generation (icons still load
  natively); avoids burning a core with the interpreter-slow decoder.
- `HotReload`: polling snapshot is built on a background thread every 5 s
  on mobile; the main thread only compares the finished string.
- `Plugin.AutoSpareMb`: mobile reserve is 0 (no disabled-skin VRAM kept);
  desktop unchanged.
- `MenuHook`: UIManager / pause-screen scans throttled to 5 s on mobile.

Log lines that identify r7 on a device:

    Exuvia [mobile]: build r7 — startup freeze fix. ...
    Exuvia [mobile]: watching the Skins folder every 5 s in the background ...
    Exuvia: <atlas> 2048x2048, N ms (в главном потоке)   (capped)
    (skins screen) «Loading textures X/Y» ...           (progress)

Note: fixed by the `Cap()` step, the game texture a skin atlas replaces
is uploaded at up to 2048 px on mobile — the sprites stay correctly
mapped (Customizer atlases use normalised UVs), just at lower resolution
on the phone.

## r8 — fixes after the "Hornet turns vanilla during a basic attack" report

Symptom on r7: the skin works, but a basic attack shows Hornet in the
vanilla skin for the duration of the attack and the skin returns when the
attack ends.

Root cause: on iPhone there are no hook points for Unity's own setters, so
`T2D.EnableOwn` / `T2DEngine.Patch` skip their Harmony patches entirely and
`Engine` (tk2d atlases) was never hook-based at all. Everything therefore
depends on *apply passes*, and a pass only ran when something requested one
(`Engine.Request` — startup, scene load, enabling a skin, hot reload).
The game builds sprite collections lazily while playing; the r7 log shows
them arriving one by one (`Tools Cln`, `Hornet Cloakless Cln`,
`Hornet CrestWeapon Scythe/Dagger/Drill Lance/Shaman … Cln`). Every such
collection (and every material the game resets to vanilla, e.g. when an
attack swaps in its own collection) stayed vanilla until an unrelated pass
happened to run — which is exactly "vanilla during the attack, skinned
again after it".

r8 changes (all in `Engine.cs`):

- `Pass` is split; the collection walk moved to `ProcessCollection`.
- `Collections()` caches `Resources.FindObjectsOfTypeAll<tk2dSpriteCollectionData>()`
  for 0.5 s, so the sweep never does a scene query per frame.
- New safety sweep: `Engine.Tick` runs `ApplySweep()` whenever no full pass
  is due, at most every 0.25 s, with a 2 ms budget, resuming at `sweepAt`
  (so large scenes are covered over several sweeps). It only *re-applies*
  pictures that are already in the cache — `GetTexture` short-circuits in
  `fast` mode and never reads a file, decodes or allocates; a picture that
  is not in memory yet just marks the pass pending for the paced apply.
- The sweep retargets materials the game reset: `Process`/`Put` already key
  on the material instance and re-apply when `material.mainTexture` is no
  longer ours; on mobile `Put` now always re-checks the live value.
- Log line (throttled to once per 5 s):
  `Exuvia: скин возвращён на место: текстур N, M мс`.

Cost on device: a dictionary lookup per material of the collections visited
in a 2 ms slice, four times a second — no disk I/O, no decoding, no
allocations beyond the reused cursors.

Log lines that identify r8 on a device:

    Exuvia [mobile]: build r8 — skin drops out mid-action fix. ...
    Exuvia: скин возвращён на место: текстур N, M мс

## r9 — fixes the r8 regression ("the skin does nothing, normal Hornet shown")

Symptom on r8: the skin was enabled and the skins menu worked, but the
game always showed the normal Hornet look. The r8 device log contained
no `Exuvia: <atlas> ...` / `Exuvia: применено ...` lines at all (only
the menu/UI texture lines), i.e. `Engine` never decoded or applied a
single skin picture.

Root cause: an editing slip while adding the r8 `fast` branch to
`Engine.GetTexture` left a stray, unconditional block right after the
`StartLoad` check:

    (... StartLoad(...)))
    {
        later = true;
        return texture2D;
    }
    {
        later = true;
        return texture2D;   // <- stray block: always "not ready yet"
    }
    if (ctx.OutOfBudget) ...

Every lookup returned `later = true` before reaching `DecodeSync`, so no
picture was ever decoded (and no `применено`/`расшифровано` line ever
printed). A dead duplicate `if (fast)` block below the cache lookup was
left by the same edit.

r9 changes (`Engine.cs`): both stray blocks are removed; `GetTexture`
is back to the r7 flow with the single r8 `fast` branch in front. The r8
safety sweep is unchanged and still memory-only: four times a second,
2 ms budget, cached collection list, no disk access or decoding.

Log lines that identify r9 on a device:

    Exuvia [mobile]: build r9 — fixes the r8 regression ...
    Exuvia: <atlas> 2048x2048, N ms (в главном потоке)   (decoding is back)
    Exuvia: применено N, возвращено M, расшифровано PNG K ...
    Exuvia: скин возвращён на место: текстур N, M мс

## r10 — tighter sweep after r9

r10 carries the r9 fix (the stray block is gone) and tunes the r8
safety sweep:

- `SweepEvery` 0.25 s -> 0.1 s: a collection the game creates or resets
  for an attack gets the skin back within ~0.1 s instead of ~0.25 s.
- `ListEvery` 0.5 s -> 0.25 s: the cached collection list is refreshed
  more often, so a new collection is noticed sooner.
- `GetTexture` in `fast` mode now returns immediately for a cache entry
  that already `Failed`: before, such a picture set `ctx.Pending` on
  every sweep, which made the mod run a full paced pass every 0.35 s
  forever.

Cost on device is unchanged in order: a few dictionary lookups per
collection inside a 2 ms budget, ten times a second (at most 20 ms/s),
no disk I/O, no decoding, no texture allocations.

Log lines that identify r10 on a device:

    Exuvia [mobile]: build r10 — fixes the r8 regression ...
    Exuvia: скин возвращён на место: текстур N, M мс   (sweep re-applies)
