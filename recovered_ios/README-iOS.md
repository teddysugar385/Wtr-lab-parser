# Exuvia 1.1.3 for iOS (BepInEx 5) - build r10

In-game skin switcher for Silksong, adapted for iOS BepInEx loaders.
This build is the recovered Exuvia source, recompiled with the iOS
compatibility patch on top of the mobile unlock.

## What r10 changes (this build)

r10 keeps the r9 fix (below) and tightens the r8 safety sweep:

- the sweep runs **ten times a second** instead of four, so a collection the
  game creates or resets for an attack gets the skin back within ~0.1 s;
- the cached collection list is refreshed every 0.25 s (was 0.5 s);
- a picture that already failed to decode no longer keeps the pass pending
  (before, such a picture made the mod re-run a full pass every 0.35 s
  forever).

## What r9 fixed (previous build)

The r8 build broke the skin completely: Hornet showed her normal look
even with a skin enabled, and the log had no `Exuvia: <atlas> ...` or
`Exuvia: применено ...` lines at all.

Cause: an editing slip in r8 left a stray, unconditional block in
`Engine.GetTexture` right after the `StartLoad` check (`{ later = true;
return texture2D; }`). Every lookup therefore returned "not ready yet"
before reaching `DecodeSync`, so no skin picture was ever decoded or
applied. r9 removed that block (and a dead duplicate `if (fast)` next to
it); the texture lookup is back to the r7 flow with the r8 `fast` branch
in front.

The r8 safety sweep stays: walking the cached collection list where the
last sweep stopped, using **only pictures already in memory** (no disk
access, no decoding). It puts the skin back on any collection that
appeared or was reset while playing (basic attack, crest swaps, weapon
atlases). The log shows it as:

    Exuvia: скин возвращён на место: текстур N, M мс

All r7 fixes stay (paced decode stream, no picture work at scene load,
queued menu texture swaps, no slow previews on iPhone, 2048 px texture
cap, background folder polling).

## What r8 fixed (previous build)

Hornet dropped back to her vanilla look for the duration of a basic
attack and was skinned again the moment it ended (crest and weapon swaps
behave the same way).

Cause: on iPhone the loader gives no hook points for Unity's own setters,
so the mod never learns about a `Material` the game touches by itself. The
game creates sprite collections lazily while you play — your log shows them
arriving one at a time (`Tools Cln`, `Hornet Cloakless Cln`,
`Hornet CrestWeapon Scythe/Dagger/Drill Lance/Shaman … Cln`). Each new
collection is vanilla, and nothing asked the mod to revisit it, so those
frames rendered vanilla until some unrelated event ran an apply pass.

r8 adds a cheap paced sweep: four times a second, 2 ms budget, walking the
cached collection list where the last sweep stopped, and using **only
pictures already in memory** — no disk access, no decoding. A collection
that appeared or was reset gets the skin within a fraction of a second.
The log shows it as:

    Exuvia: скин возвращён на место: текстур N, M мс

All r7 fixes stay (paced decode stream, no picture work at scene load,
queued menu texture swaps, no slow previews on iPhone, 2048 px texture cap,
background folder polling).

## What r7 fixed (previous build)

r6 made skin pictures decode with Unity's native decoder, but still one
whole 4096x4096 atlas per frame on the main thread, and the per-scene
texture sweep decoded every menu/UI texture inline right after each scene
load. On an iPhone that is a chain of 0.3-1 s frozen frames back to back,
so the app still looked frozen at open and the skin still seemed never to
load.

r7 changes:

1. **One paced picture stream.** Every heavy main-thread decode (skin
   atlases, T2D images, menu/UI swaps) goes through one gate (`MobileUtil`):
   after one picture the mod stays quiet for ~0.35 s and lets the game run
   frames in between. The skins screen still shows «Loading textures X/Y».
2. **Scene loads do no picture work on mobile.** They only request the
   work; the paced per-frame ticks apply textures as they become ready.
3. **Menu/UI texture folder (`Texture2D`) swaps are queued.** The scene
   sweep never calls `LoadImage` inline anymore; queued swaps decode one
   at a time with the same pause.
4. **No slow preview decode on iPhone.** Skins without an icon simply show
   no preview on mobile; the Hornet thumbnail generator (the mod's own
   pure-C# PNG decoder, ~50x slower without a JIT) no longer runs there.
5. **4x less memory for skin atlases.** Customizer atlases larger than
   2048 px are scaled down on the GPU when they are uploaded (atlases use
   normalised UVs, so every sprite maps identically). A 4096x4096 atlas
   drops from 64 MB to 16 MB; a ~1.1 GB skin becomes ~0.3 GB. The
   video-memory reserve for recently disabled skins is 0 on mobile.
6. **Hot-reload polling runs in the background.** No more folder scans on
   the main thread every 3 s.

Log lines that identify r7 on a device:

    Exuvia [mobile]: build r7 — startup freeze fix. ...
    Exuvia [mobile]: watching the Skins folder every 5 s in the background ...
    Exuvia: <atlas name> 2048x2048, <N> ms (в главном потоке)   <- capped size
    (skins screen) «Loading textures X/Y» ...                   <- progress

If it still freezes, send `LogOutput.log` from game start to the first
minute. The per-picture "(в главном потоке)" lines show how long one
decode takes on your device, and `Exuvia [mobile]: tick part ...` lines
name any subsystem that throws.

## What r6 fixed (previous build)

**r6 fixed the two things reported in r5: the app freezing at open
(and needing the mod deleted to start), and the skin never actually
loading. Both had the same true root cause, proven from the r4 log.**

## What was actually wrong (root causes, from your logs)

Your r4 log proved that the mod's UI was working the whole time: the
pause-menu button was added, the skins screen was built, the pack was
found and enabled, and the skin's textures WERE being applied - one menu
texture after 4 ms, and the big character atlases were decoded one after
another in the background. Two numbers in that log explain everything:

    Knight\atlas1.png 4096x4096, decoded in background 63714 ms   <- 63 seconds
    scene Abyss_05 load: skins took 30085 ms                        <- 30 seconds

1. **Why the skin "never loaded": the decoder is ~50x too slow on
   iPhone.** The iOS mod loader runs plugins through the Mono
   interpreter (no JIT is allowed on iOS). Exuvia decodes skin pictures
   with its own pure-C# PNG decoder in background threads - fast on a
   PC with a JIT, but interpreted on iPhone it needed ~2-4 microseconds
   per pixel: 5.7 s for a 1024x2048 atlas, 64 s for a 4096x4096 one,
   ~3 minutes for the whole skin. The skin WAS loading - it just was
   not done before you gave up.

2. **Why the app froze at startup in r5: the skin stayed enabled.**
   Once you enabled the pack, that state persisted. From then on, every
   scene load ran Engine.Apply(unlimited) -> Engine.WaitAll(), which
   BLOCKS the main thread up to 30 s per scene waiting for those slow
   background decodes (that is the 30085 ms line above; T2D waits up to
   10 s more). At app open the game loads several scenes back to back -
   over a minute of blocked main thread, so the app looked dead and iOS
   killed it. r4/r5 had the same blocking; you just never reached it
   before, because on fresh installs no skin was enabled yet.

## What r6 changes

1. **Skins are decoded by Unity's own native decoder now.** The mod
   already had that path (it is what "BackgroundDecode = off" uses on
   PC): Texture2D.LoadImage, which decodes natively and needs no JIT.
   On iPhone the mod now uses exactly that path - a 4096x4096 atlas
   takes ~0.3-0.8 s instead of 30-60 s. The whole skin appears within
   seconds instead of minutes. Work is capped at roughly one picture
   per frame, so the game stays responsive (expect a few seconds of
   mild choppiness while a skin's pictures decode - spread over
   individual frames, never one long freeze).

2. **Scene loads never wait on the main thread anymore.** On iPhone
   the scene-load budget is a few milliseconds instead of unlimited:
   no more 30 s Engine.WaitAll block, no 10 s T2D wait. Pictures apply
   as they become ready.

3. **You can see it working.** While textures are being readied, the
   skins screen info line shows a live progress: «Loading
   textures X/Y»/«Загружаю текстуры X/Y».

4. The black box is gone (removed in r5; leftover boxes from r4 could
   never survive an app restart anyway - they were leaked in-memory
   objects, and the startup sweep still removes them just in case).

## What is inside

    BepInEx/plugins/Exuvia.dll   the mod itself
    README-iOS.md                this file
    IOS-PATCH.md                 exact list of iOS changes and why

## Install

1. Replace the old Exuvia.dll (delete the old one first - do not keep
   two copies):

       <app container>/Documents/BepInEx/plugins/Exuvia.dll

2. Start the game. `LogOutput.log` must show the r10 marker:

       Exuvia [mobile]: build r10 — fixes the r8 regression ...

   If you still see "build r9" or "build r8" (or older), the old DLL is
   still installed.

## What to expect on the first r10 launch

- The app opens normally even though your skin is still enabled from
  before (its state persists in the config).
- The game stays interactive while the skin's pictures decode natively in
  the background of the paced ticks; the skin fills in within a short
  while instead of freezing the app.
- If you enable another skin from pause menu -> «Skins», watch the
  info line: «Loading textures X/Y» counts up, then the skin pops in.
- Pause menu -> «Skins» (between Options and Save & Quit), or main menu ->
  «Skins» (above Quit). Tap a pack row to enable/disable it, Back to
  return, drag the list to scroll.

## If anything still looks wrong

Send the `LogOutput.log` from game start to the first minute. The lines
that matter now:

    Exuvia [mobile]: build r10 — ...                       (build marker)
    Exuvia: <atlas name> 2048x2048, <N> ms (в главном потоке) (each skin picture, ~100-800 ms)
    Exuvia: применено N, возвращено M, расшифровано PNG K ...   (per apply pass)
    Exuvia: скин возвращён на место: текстур N, M мс             (r8/r9 safety sweep)

A per-picture time in the thousands of ms would name the next bottleneck
- that is the number to look at.

## Skins

Skins live in `<app container>/Documents/BepInEx/Skins` (the mod logs
the exact folder at startup; the folder is watched every 5 s in the
background, so you can drop packs in while the game runs). Customizer
packs go in `Documents/Mods/Customizer`. The skins screen is a native
game-styled screen: tap a pack to enable it, tap Back to return, drag the
list up/down to scroll.
