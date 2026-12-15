# Building the iOS-adapted Exuvia.dll

This project builds `Exuvia.dll` from source on GitHub Actions, with **no
game assemblies needed on your machine**. The workflow is
`.github/workflows/build.yml`; every push to `main` builds the DLL and
attaches it to the release `v1.1.3-ios-r10`.

## How it builds without the game's DLLs

`Assembly-CSharp.dll`, `TeamCherry.TK2D.dll` and
`TeamCherry.Localization.dll` are not redistributable and are not in this
repository. Instead the build re-creates **compile-time stub assemblies**
for them, generated mechanically from the metadata of the original
`Exuvia.dll` (v1.1.3, downloaded from Thunderstore at build time — only its
TypeRef/MemberRef tables are read, nothing from it is redistributed).

`tools/StubGen` reads the original assembly and writes, into `build/stubs/`:

- one project per referenced game assembly, with every type the mod touches
  and every member signature it calls;
- `build/GameStubs.props`, which `build/Exuvia.csproj` imports.

The compiled plugin references those stubs by simple name only and binds
to the real assemblies on the device, exactly like the original.

Other reference assemblies the build fetches:

| Assembly | Source |
|---|---|
| UnityEngine modules | NuGet `UnityEngine.Modules` 2021.3.33 (reference only) |
| UnityEngine.UI | NuGet `Unity3D.UnityEngine.UI` 2018.3.5.1 (reference only) |
| BepInEx 5.4.23.2 | `build/stubs-src/BepInEx` (hand-written stub, real API shapes and version) |
| 0Harmony 2.9.0 (HarmonyX) | `build/stubs-src/0Harmony` (hand-written stub) |
| Newtonsoft.Json 13 | `build/stubs-src/Newtonsoft.Json` (hand-written stub) |

The workflow fails the build if the produced `Exuvia.dll` does not carry
the r7 log marker or if its assembly reference versions drift from the
original's (`0Harmony 2.9.0.0`, `BepInEx 5.4.23.2`,
`Newtonsoft.Json 13.0.0.0`, `UnityEngine.UI 1.0.0.0`).

## Reproducing the build

1. .NET SDK 8 (`dotnet --version` >= 8), or just push to `main`.
2. Put the original `Exuvia.dll` at `build/orig/Exuvia.orig.dll` and the
   Unity reference DLLs at `build/refs/` (the workflow does this
   automatically; see its "Fetch …" step for the exact URLs).
3. Generate the stubs, then build:

       dotnet run --project tools/StubGen/StubGen.csproj -c Release -- \
           build/orig/Exuvia.orig.dll build/stubs build/GameStubs.props
       dotnet build build/Exuvia.csproj -c Release

   The result is `out/Exuvia.dll`.

If you prefer, you can compile against the real assemblies from your own
game/IPA: drop them in `build/refs/` in place of the stubs. The plugin
source needs no changes either way (`recovered_ios/Exuvia/*.cs` is the
source the build compiles).

## Local desktop project

`recovered_ios/Exuvia.csproj` is the author's original project file. It
expects a Windows Silksong install with BepInEx (`GameDir`). It is kept for
reference; the CI uses `build/Exuvia.csproj` instead.
