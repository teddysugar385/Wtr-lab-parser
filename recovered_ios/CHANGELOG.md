# Changelog

## 1.1.3

- Particle textures of Stitchwork-format skins (the `Sprites\T2D\_standalone` folder: flames, sparks and similar effects) are now applied. Before, those particles stayed vanilla (reported with NightmareHornet).
- No micro-freeze when such a particle appears for the first time (for example on double jump): the image is decoded and compressed on a background thread.
- Faster scene loading with Stitchwork-format skins: image sizes are read in advance, in the background (a ~3 s stall on entering Lost Lace's arena was reported).
- Tools for skin authors: "Make a skin template" on the Skins screen dumps Hornet's frames from the game into `Skins\_Hornet template`, ready to repaint; files changed in `Skins` are re-applied in the game within a second (setting `General/HotReload`).

## 1.0.1

- All changes from the versions below (0.10.3–0.10.5).
- Better skin previews for Stitchwork-format skins: the standing Hornet frame (idle0000) is used; if a skin has no such sprite, Hornet is taken from its whole sheet. Old previews are rebuilt once.

## 0.10.5

- Stitchwork-format skins are now marked in the menu: "Made for Stitchwork, fully supported only there".

## 0.10.4

- Exuvia is PC only: on mobile builds of the game the mod now turns itself off.

## 0.10.3

- Stitchwork / Patchwork skins that ship whole sprite sheets (the `Spritesheets` folder) are now applied in full. Before, only the separate sprites from `Sprites` were used, so such a skin showed up on some moves only (reported with LadyHornet).
- Whole menu and UI textures from `Spritesheets\T2D` and cutscene videos from the `Videos` folder of such skins are applied too.

## 0.10.2

- The mod no longer starts any external program. Because of that, rar and 7z archives are not unpacked automatically any more: unpack them by hand and drop the folder into `Skins`, or use zip. Zip archives and folders work as before.

## 0.10.1

- New icon; the skins shown on it and their authors are credited in the README.
- No changes to the mod itself.

## 0.10.0

First public release (pre-release).

- "Skins" entry in the pause menu and the main menu; skins are switched without restarting the game.
- Reads Customizer-format skins (atlases, `Texture2D`, `Video` / `VideoClip`) and Patchwork / Stitchwork-format skins (sprites, T2D images, texts, sounds, scene recolor, crest and scene conditions).
- Skins are installed by dropping a zip, rar, 7z or a folder into the `Skins` folder in the game folder.
- Skin previews next to the list.
- Images are decoded on background threads; recently disabled skins are kept in video memory within a budget that depends on the video card.
- Interface in English and Russian.
