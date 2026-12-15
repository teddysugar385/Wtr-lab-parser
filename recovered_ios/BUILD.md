# Building the iOS-adapted Exuvia.dll

This build was produced WITHOUT the real game assemblies (they are not
redistributable). Instead, compile-time **stub assemblies** for
`Assembly-CSharp`, `TeamCherry.TK2D`, `TeamCherry.Localization` and
`BepInEx` were generated mechanically from the metadata of the ORIGINAL
`Exuvia.dll` (its TypeRef/MemberRef tables record the exact game API
surface the mod uses, with exact signatures). The compiled plugin
references those assemblies by simple name only and resolves against the
REAL assemblies on the device.

The delivered `Exuvia.dll` was verified against the original:

- identical assembly reference set (20 assemblies);
- every one of the original's 1317 unique member references present with
  the same declaring type, name and signature;
- all 104 original types present; additions are exactly the iOS patch
  (`Plugin.Mobile`, `T2D.OwnForced`, `HotReload` polling);
- `BepInPlugin("sova.exuvia", "Exuvia", "1.1.3")` unchanged.

## Reproducing the build

1. .NET SDK 8 (`dotnet --version` >= 8), Python 3 with `dnfile` + `dncil`.
2. Reference assemblies for everything except the three game DLLs and
   BepInEx: Unity 2021.3+ modules, `0Harmony.dll`, `Newtonsoft.Json.dll`
   (the set the original Exuvia.dll names in its metadata).
3. Generate the stubs (reads `extracted/Exuvia.dll`):

       python3 scripts/gen_stubs.py      # writes exuvia_work/stubs/gen/

   Manual corrections live in `exuvia_work/stubs/overrides.json`
   (enum kinds, inheritance edges such as MenuButton -> MenuSelectable
   -> Selectable, tk2d component bases, `params` arrays, param names).

4. Build the four stubs, then the plugin:

       dotnet build stubs/<Name>/<Name>.csproj -c Release   (x4)
       dotnet build build_ios/Exuvia.csproj -c Release

5. Verify (optional but recommended):

       python3 scripts/verify_build.py

If you prefer, you can also compile against the real assemblies from
your own game/IPA: replace the four stub references in
`build_ios/Exuvia.csproj` with `<app>/Data/Managed/...dll` hints and
drop the `BepInEx` stub. The source needs no changes either way.
