# Exuvia 1.1.3 - mobile-unlocked patch

## What was patched

Exuvia (BepInEx plugin `sova.exuvia` v1.1.3 by Sova89) refuses to run on mobile
builds of the game. In `Exuvia.Plugin.Awake()` - the first code BepInEx calls
when the game boots - it runs this check:

```csharp
private static bool MobilePlatform()
{
    RuntimePlatform platform = Application.platform;
    if (!Application.isMobilePlatform && platform != RuntimePlatform.Android)
    {
        return platform == RuntimePlatform.IPhonePlayer;
    }
    return true;
}
```

and if it returns true, the plugin kills itself before binding any config or
installing any hooks:

```csharp
if (MobilePlatform())
{
    off = true;
    base.enabled = false;
    Log.LogWarning("Exuvia: this is a mobile build of the game. Exuvia is made for the PC version only and stays off. / ...");
    return;
}
```

## The patch

- `Exuvia.dll`: the IL body of `Exuvia.Plugin::MobilePlatform()` was replaced
  with `ldc.i4.0; ret` (`return false;`). This is a surgical in-place edit:
  23 bytes inside that single method body (file offsets 0xB0D8-0xB0F0).
  The method header, metadata tables, RVAs and every other byte of the
  assembly are untouched, and the guard in `Awake()` is never taken.
- Source tree: the check block and the `MobilePlatform()` method were removed
  from `Exuvia/Plugin.cs` (marked with a `[patch]` comment).

Result: the plugin now fully initializes on Android/iOS builds - config,
hooks, engines, skin installer, hot reload and menus all start normally.

## Notes for mobile use

- The menu hotkey (Backslash, config `Keys > Menu`) is PC-only. Open the
  skins window through the "Skins" entry the mod adds to the pause/main menu
  (config `General > MenuButtons`, enabled by default).
- Plugin identity is unchanged (`sova.exuvia` 1.1.3), so an existing
  `BepInEx/config/sova.exuvia.cfg` keeps working.
- The author shipped this check deliberately ("made for the PC version only"),
  so expect zero mobile testing upstream. If anything misbehaves on a phone,
  this patch is the first suspect.
