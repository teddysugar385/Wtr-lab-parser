# Exuvia

*An exuvia is the shed skin an insect leaves behind when it molts.*

A skin switcher for Hollow Knight: Silksong. Skins are turned on and off inside the game, from the pause menu or the main menu, with no restart.

It installs on its own: only BepInEx 5 is required. Customizer, CustomizerT2D, CustomizerCinematic, Patchwork and Stitchwork are not needed, and skins made for them are read directly.

Русское описание — ниже, после английского.

> Pre-release. Tested on one PC (Windows) with eight skins. See "What has been tested" for details.

## Features

- **A "Skins" entry in the game menus.** A screen in the game's own style: a list of skins, toggle with one press, works with keyboard, mouse and gamepad.
- **No restart.** A skin is applied and removed on the fly, including menus, inventory and HUD.
- **Two skin formats.**
  - Customizer format: sprite atlases (`Knight\atlas0.png` and so on), the `Texture2D` folder (menus, UI), the `Video` / `VideoClip` folders (video cutscenes).
  - Patchwork / Stitchwork format: individual sprites (`Sprites\...`), `Sprites\T2D` images, texts (`Text`), sounds (`Sounds`), scene recolor (`Recolor`), crest and scene conditions (`conditions.json`).
- **One folder for skins.** Drop a zip archive or a skin folder into `<game folder>\Skins` (rar and 7z archives have to be unpacked by hand first); the mod unpacks it when the game starts and when the Skins screen opens. Skins stay in `Skins`, one folder per skin; to remove a skin, delete its folder.
- **Previews.** A picture of the selected skin is shown next to the list: the icon from the archive, or Hornet in that skin if there is none.
- **For skin authors.** "Make a skin template" on the Skins screen dumps Hornet's frames from the game into `Skins\_Hornet template` as separate PNGs, ready to repaint. Changes to files in `Skins` show up in the game within a second, no restart.
- **No third-party code.** If a skin archive ships its author's DLL, the mod does not install it and says so in the skin's caption. If you need it, put it into `BepInEx\plugins` yourself.
- **No freezes.** Images are decoded on background threads. Recently disabled skins stay in video memory as a reserve, so turning one back on is almost instant.

## Installation

With a mod manager (r2modman, Gale, Thunderstore app): install Exuvia, BepInEx comes along as a dependency.

By hand:

1. Install the BepInEx pack for Silksong.
2. Put `Exuvia.dll` into `Hollow Knight Silksong\BepInEx\plugins\Exuvia\`.

Then start the game. A "Skins" entry appears in the main menu and in the pause menu.

Put new skins into the `Skins` folder (it appears in the game folder after the first launch). The unpacked archive is moved to `Skins\_installed` — it is not needed any more and can be deleted.

Skins already installed in `Hollow Knight Silksong_Data\Mods\Customizer\`, `Packs\<name>\Stitchwork` or `BepInEx\plugins\...\Stitchwork` are picked up as well — there is no need to move them.

### Other skin mods

- **Customizer** — disable it (`Customizer.dll`): it replaces the same atlases.
- **CustomizerT2D, CustomizerCinematic** — not needed. If they are installed, Exuvia steps aside: menus, UI and video cutscenes are left to them.
- **Patchwork, Stitchwork** — do not install together with Exuvia: both would replace the same sprites.

## Memory and low-end PCs

Skin images sit in video memory uncompressed. This comes from the skin formats themselves; it was the same with Customizer. A large skin with atlases and UI takes about 1.1 GB of video memory, a Stitchwork-format skin about 0.4 GB.

The reserve for recently disabled skins is chosen automatically:

| Video memory | Reserve |
|---|---|
| under 3 GB | none |
| 4 GB | about 0.8 GB |
| 6 GB | about 1.2 GB |
| 8 GB and more | 1.5 GB |

With no reserve, a skin is loaded again in the background each time it is enabled — a second or two, without freezes. The amount can be set by hand with `KeepRecentMB`.

## Settings

File `BepInEx\config\sova.exuvia.cfg` (or F1 with ConfigurationManager).

| Setting | Default | What it does |
|---|---|---|
| `Keys / Menu` | `\` | Opens the fallback window with the skin list |
| `General / Language` | `auto` | Language: `auto`, `ru`, `en` |
| `General / MenuButtons` | `true` | The "Skins" entry in the game menus |
| `General / ExclusiveOnConflict` | `true` | Enabling a skin disables skins that replace the same textures |
| `General / KeepRecentMB` | `-1` | Video memory reserve for recent skins, MB (`-1` = auto, `0` = none) |
| `General / MaxCacheMB` | `1500` | Memory limit for textures of enabled skins |
| `General / BackgroundDecode` | `true` | Decode images on background threads |
| `General / LogFrameLoad` | `false` | Log the mod's per-frame cost every 30 seconds |
| `General / HotReload` | `true` | Watch the `Skins` folder and re-apply a skin as soon as its files change |
| `Stitchwork / Images, Texts, Sounds, Recolor` | `true` | Parts of Stitchwork-format skins, individually |

## What has been tested

Tested in game: turning skins of both formats on and off from the menus, skin menus and UI (the `Texture2D` folder) without CustomizerT2D, installing from the `Skins` folder (zip), background loading, the reserve of recent skins, video cutscenes, previews.

Lightly tested or untested: texts, sounds and recolor (one skin only), archives with several skins inside, Linux and macOS.

## PC only

Exuvia is made for the official PC releases of the game. It turns itself off on mobile builds, and it is not meant to be used with unofficial ports or pirated copies of the game.

## Not supported

From Stitchwork's feature set, these are missing: the `area`, `act`, `boss`, `ability` conditions (treated as not met), whole-texture replacement for meshes, fonts, cursor, global recolor rules. Author tools are basic: a skin template (Hornet's frames dumped from the game) and live reload of skins; there is no editor. Skins in the Stitchwork format are made for Stitchwork and are fully supported only there; Exuvia marks them in the menu.

## Unofficial mod

Exuvia is an unofficial fan-made mod. It is not affiliated with or endorsed by Team Cherry, or by the authors of Patchwork, Stitchwork, Silksong Customizer and CustomizerT2D, and it contains no code from those mods.

If a skin looks wrong with Exuvia, report it to me, not to the skin's author or to the authors of Stitchwork: the problem is most likely in Exuvia.

If you hold the rights to something this mod uses or supports and you want it changed or removed, write to me on the page where you downloaded the mod and I will deal with it promptly. I do not want a legal dispute with anyone.

## Credits

Exuvia contains no code from these mods, but it reads the skin formats their authors designed and follows their replacement rules:

- [Patchwork](https://github.com/Ashiepaws/silksong-patchwork/) by Ashiepaws — the per-sprite skin format, texts, sounds.
- [Stitchwork](https://thunderstore.io/c/hollow-knight-silksong/p/SilksongSkinCreators/Stitchwork/) by FabulatorK and the skin creators — conditions, sets, recolor.
- Silksong Customizer by RatherChaoticDev — the atlas skin format.
- CustomizerT2D by Su4enka — the matching rule for menu and UI textures.
- Custom Knight for Hollow Knight — the idea of switching skins from the game menu.

The icon was made by Lev. It shows Hornet in community skins: VoidHornet by faarisaahmed, MaidHornet by Snek44, WispHornet by Me_and_me_also_me, and Flame by SH (uploaded to Nexus Mods by asdasdasdv). These skins belong to their authors.

All game assets belong to Team Cherry.

## License

MIT © 2026 Sova

---

# Exuvia — по-русски

*Экзувий — шкурка, которую насекомое сбрасывает при линьке.*

Переключатель скинов для Hollow Knight: Silksong. Скины включаются и выключаются прямо в игре, из меню паузы или главного меню, без перезапуска.

Мод ставится один: нужен только BepInEx 5. Customizer, CustomizerT2D, CustomizerCinematic, Patchwork и Stitchwork для него не требуются, а скины, сделанные под них, он читает сам.

> Предварительная версия. Проверялась на одном ПК (Windows) и восьми скинах. Что именно проверено, а что нет — в разделе «Что проверено».

## Что умеет

- **Пункт «Скины» в меню игры.** Экран в стиле самой игры: список скинов, включить или выключить по нажатию, работает с клавиатуры, мыши и геймпада.
- **Без перезапуска.** Скин надевается и снимается на лету, включая меню, инвентарь и HUD.
- **Два формата скинов.**
  - Формат Customizer: атласы спрайтов (`Knight\atlas0.png` и т. п.), папка `Texture2D` (меню, интерфейс), папки `Video` / `VideoClip` (видео-заставки).
  - Формат Patchwork / Stitchwork: отдельные спрайты (`Sprites\...`), картинки `Sprites\T2D`, тексты (`Text`), звуки (`Sounds`), перекраска сцен (`Recolor`), условия по кресту и сцене (`conditions.json`).
- **Одна папка для скинов.** Кладёте в `<папка игры>\Skins` zip-архив или папку со скином (rar и 7z сначала распакуйте сами) — мод сам разбирает его при запуске игры и при открытии экрана «Скины». Скины так и остаются в `Skins`, по папке на скин; чтобы удалить скин, удалите его папку.
- **Превью.** Рядом со списком видна картинка выбранного скина: значок из архива, а если его нет — Хорнет в этом скине.
- **Для авторов скинов.** Кнопка «Сделать заготовку скина» на экране скинов выгружает кадры Хорнет из игры в `Skins\_Hornet template` отдельными PNG — их остаётся перерисовать. Изменённые файлы в `Skins` появляются в игре через секунду, без перезапуска.
- **Без чужого кода.** Если в архиве скина лежит DLL автора, мод её не ставит и пишет об этом в подписи скина. Нужна — положите её в `BepInEx\plugins` сами.
- **Без замираний.** Картинки расшифровываются в фоновых потоках. Недавно выключенные скины остаются в видеопамяти про запас, поэтому повторное включение почти мгновенное.

## Установка

Через менеджер модов (r2modman, Gale, приложение Thunderstore): установите Exuvia, BepInEx поставится сам как зависимость.

Вручную:

1. Установите набор BepInEx для Silksong.
2. Положите `Exuvia.dll` в `Hollow Knight Silksong\BepInEx\plugins\Exuvia\`.

Затем запустите игру. В главном меню и в меню паузы появится пункт «Скины».

Новые скины кладите в папку `Skins` (она появится в папке игры после первого запуска). Разобранный архив переезжает в `Skins\_installed` — для работы он не нужен, его можно удалить.

Скины, которые уже стоят в `Hollow Knight Silksong_Data\Mods\Customizer\`, `Packs\<имя>\Stitchwork` или `BepInEx\plugins\...\Stitchwork`, мод тоже видит — переносить их не нужно.

### Совместимость с другими модами для скинов

- **Customizer** — выключите его (`Customizer.dll`): он подменяет те же атласы.
- **CustomizerT2D, CustomizerCinematic** — не нужны. Если они стоят, Exuvia не мешает: меню с интерфейсом и видео-заставки остаются за ними.
- **Patchwork, Stitchwork** — не ставьте вместе с Exuvia: оба будут подменять одни и те же спрайты.

## Память и слабые ПК

Картинки скинов лежат в видеопамяти несжатыми — так устроены сами форматы скинов, с Customizer было так же. Большой скин с атласами и интерфейсом занимает около 1,1 ГБ видеопамяти, скин формата Stitchwork — около 0,4 ГБ.

Запас под недавно выключенные скины мод подбирает сам:

| Видеопамять | Запас |
|---|---|
| меньше 3 ГБ | нет |
| 4 ГБ | около 0,8 ГБ |
| 6 ГБ | около 1,2 ГБ |
| 8 ГБ и больше | 1,5 ГБ |

Без запаса скин при каждом включении загружается заново в фоне — это секунда-две без замираний. Число можно задать вручную настройкой `KeepRecentMB`.

## Настройки

Файл `BepInEx\config\sova.exuvia.cfg` (или F1, если стоит ConfigurationManager).

| Настройка | По умолчанию | Что делает |
|---|---|---|
| `Keys / Menu` | `\` | Открыть запасное окно со списком скинов |
| `General / Language` | `auto` | Язык: `auto`, `ru`, `en` |
| `General / MenuButtons` | `true` | Пункт «Скины» в меню игры |
| `General / ExclusiveOnConflict` | `true` | Включение скина выключает скины, меняющие те же текстуры |
| `General / KeepRecentMB` | `-1` | Запас видеопамяти под недавние скины, МБ (`-1` — само, `0` — не держать) |
| `General / MaxCacheMB` | `1500` | Предел памяти под текстуры включённых скинов |
| `General / BackgroundDecode` | `true` | Расшифровка картинок в фоновых потоках |
| `General / LogFrameLoad` | `false` | Раз в 30 секунд писать в журнал нагрузку мода на кадр |
| `General / HotReload` | `true` | Следить за папкой `Skins` и сразу применять изменённые файлы скина |
| `Stitchwork / Images, Texts, Sounds, Recolor` | `true` | Части скинов формата Stitchwork по отдельности |

## Что проверено

Проверено в игре: включение и выключение скинов обоих форматов из меню, меню и интерфейс скинов (папка `Texture2D`) без CustomizerT2D, установка из папки `Skins` (zip), фоновая загрузка, запас недавних скинов, видео-заставки, превью.

Проверено мало или не проверено: тексты, звуки и перекраска (только на одном скине), сборники из нескольких скинов в одном архиве, Linux и macOS.

## Только для ПК

Exuvia сделан для официальных изданий игры на ПК. На мобильных сборках мод сам выключается; для неофициальных портов и пиратских копий игры он не предназначен.

## Чего мод не умеет

Из возможностей Stitchwork не сделаны: условия `area`, `act`, `boss`, `ability` (считаются невыполненными), замена целых текстур для мешей, шрифты, курсор, общие правила перекраски. Инструменты для авторов пока простые: заготовка скина (кадры Хорнет из игры) и подхват изменений на лету; редактора нет. Скины формата Stitchwork сделаны для Stitchwork и полностью поддерживаются только в нём; в меню Exuvia у них стоит такая пометка.

## Неофициальный мод

Exuvia — неофициальный фанатский мод. Он не связан с Team Cherry и с авторами Patchwork, Stitchwork, Silksong Customizer и CustomizerT2D, не одобрен ими и не содержит кода этих модов.

Если скин с Exuvia выглядит неправильно, пишите мне, а не автору скина и не авторам Stitchwork: скорее всего, дело в Exuvia.

Если вам принадлежат права на что-то, что этот мод использует или поддерживает, и вы хотите, чтобы это изменили или убрали, напишите мне на странице, где скачали мод, — я быстро этим займусь. Судиться я ни с кем не хочу.

## Благодарности

Exuvia не содержит кода этих модов, но читает форматы скинов, которые придумали их авторы, и повторяет их правила подмены:

- [Patchwork](https://github.com/Ashiepaws/silksong-patchwork/) — Ashiepaws. Формат скинов из отдельных спрайтов, тексты, звуки.
- [Stitchwork](https://thunderstore.io/c/hollow-knight-silksong/p/SilksongSkinCreators/Stitchwork/) — FabulatorK и авторы скинов. Условия, наборы, перекраска.
- Silksong Customizer — RatherChaoticDev. Формат скинов из атласов.
- CustomizerT2D — Su4enka. Правило сопоставления текстур меню и интерфейса.
- Custom Knight для Hollow Knight — идея переключать скины из меню игры.

Значок сделал Lev. На нём Хорнет в скинах сообщества: VoidHornet (автор faarisaahmed), MaidHornet (автор Snek44), WispHornet (автор Me_and_me_also_me) и Flame (автор SH, на Nexus Mods выложил asdasdasdv). Эти скины принадлежат их авторам.

Все игровые материалы принадлежат Team Cherry.

## Лицензия

MIT © 2026 Sova
