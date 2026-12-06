# ADEdit

A save editor for **Azure Dreams** (PlayStation, North American `SLUS-00614`, European `SLES-01219` and Japanese `SLPM-86047`), as a plugin for the
[MemcardRex](https://github.com/JukePlz/memcardrex) memory card manager. Runs on Windows and Linux.

![The Player & Safe tab on Windows](assets/screenshots/windows_safe.png)

> **Back up your memory card before editing.** ADEdit only changes the values you edit and recalculates the save's
> checksum, but a backup costs nothing.

## What it edits

- **Player:** name, gold, tower trips and highest floor reached. The memory card title
  is updated to match, like the game does. The current floor and whether the game was saved in town or in the tower
  are shown.
- **Koh's inventory:** add, remove, replace and reorder items, set a weapon's or shield's bonus (+N or -N), a coin's gold value or a spell
  ball's uses, and mark items cursed or unidentified.
- **Safe:** every unlocked slot (10, 30 or 60, depending on Koh's house), with the same controls. Drag an item onto
  the list to insert it.
- **Item picker:** every item in the game, grouped by kind, each with its icon. "Icon Only" switches to a compact
  grid of icons, with the item's name when you hover one.
- **Monster Hut:** every unlocked slot. Edit a monster's name, level, HP, MP, ATK, DEF, luck, spells and
  talents. With "Stats defined by level" on (the default), changing the level updates the stats, EXP and spells the
  way levelling in the game does. Turn a slot into an egg of any species, a new level-1 monster of any species (as if
  its egg had just hatched), or empty it, and drag slots to reorder the hut.
- **Buildings:** a map of the town. Click a lot to choose what stands on it, upgrade or downgrade Koh's house (and
  its monster hut), the fountain, the hospital, the temple and the race circuit, and drag a large building onto
  another large lot to swap them.
- **Records:** minigame records and wins / losses against Ghosh.
- **Monster Book:** seen / obtained for every entry.

Everything else in the save is left exactly as it was.

## Installing

1. Download the zip for your system from the [Releases](../../releases) page: `windows` for MemcardRex on
   Windows, `linux` for the Linux (GTK) build of MemcardRex.
2. Unzip `ADEdit.dll` into the `Plugins` folder next to the MemcardRex program.
3. Start MemcardRex.

## Using it

1. Open your memory card in MemcardRex (a card file from your emulator, or a card read with a card reader).
2. Right-click the Azure Dreams save → **Edit with plugin** → **ADEdit**.
3. Make your changes and press **OK**. **Cancel** closes the editor without changing anything. A dot in a list marks
   the slots you changed.
4. Save the memory card in MemcardRex.

The plugin's options (MemcardRex's plugin configuration button, next to About) hold two settings.

**Enable experimental features** is off by default and shows features that are still being tested. Keep a backup
of your card when you use them. For now these cover story events: they show how far a girlfriend's quest has got
in the save and let you set it to any point along either of its paths, and they can mark the game as beaten or not.
Only Cherrl's quest is supported so far.

**Use game icons** (off by default) shows icons you made from your own copy of the game instead of the plugin's
drawings: put PNG files with the expected names in `Plugins\ADEdit\Icons`, next to `ADEdit.dll` (the options show
the path, and **Open folder** opens it). Any icon without a file keeps the plugin's own. The plugin doesn't include any game art.
[IconReplacements.md](docs/IconReplacements.md) lists every file name and the size each one is drawn at.

The settings are kept in `settings.ini` in the same `ADEdit` folder next to `ADEdit.dll`.

## Limitations

- Japanese saves: monster and player names take up to 4 characters from the game's rename screen (kana, kanji,
  letters and symbols), and item and monster species names are shown in English.
- In a save made inside the tower, the inventory and the monsters Koh carries are read only: the game restores them
  from its own copy when the save is loaded.
- A monster's species can't be changed directly while keeping its level and stats. Replace it with a new level-1
  monster of the species you want (or an egg), then raise its level.

## Screenshots

| | |
|---|---|
| ![Monster Hut](assets/screenshots/windows_hut.png) | ![Icon-only item picker](assets/screenshots/windows_safe_icons.png) |
| Monster Hut | Icon-only item picker |
| ![Buildings](assets/screenshots/windows_buildings.png) | ![Monster Book](assets/screenshots/windows_book.png) |
| Buildings | Monster Book |
| ![Records](assets/screenshots/windows_records.png) | |
| Records | |

## Licence

ADEdit is free software: you can redistribute it and/or modify it under the terms of the GNU General Public License
as published by the Free Software Foundation, either version 3 of the License, or (at your option) any later version.
It is distributed in the hope that it will be useful, but WITHOUT ANY WARRANTY; without even the implied warranty of
MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See [LICENSE](LICENSE) for the full text.

## Disclaimer

Azure Dreams is © Konami. All credit for the game goes to Konami and its developers. ADEdit is an unofficial fan
project, not affiliated with or endorsed by Konami. This repository contains no game resources (graphics, sound,
text or data files) and no game code: it only reads and writes save files you made yourself.
