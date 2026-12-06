# Icon replacements

With the option **Use game icons** on (the plugin's options, off by default), ADEdit draws PNG files from its
`Icons` folder instead of its own icons. The folder is `ADEdit\Icons` next to `ADEdit.dll` in MemcardRex's
`Plugins` folder; the options show the full path, and **Open folder** opens it (and creates it if needed).

ADEdit doesn't include any game art: the files are yours to make, for example from your own copy of the game.

## Rules

- File names are the ones below, with the exact upper and lower case letters.
- Any icon without a file, or whose file can't be read, is larger than 1 MB or larger than 512 × 512 pixels,
  keeps ADEdit's own icon.
- Icons are drawn at the size in the table, whatever the file's own size: 16 × 16 for items, elements and
  the small icons by the player fields, 32 × 32 for monster portraits. The "Icon Only" item picker
  shows item icons twice as large. A file of another size is scaled to fit and keeps its shape (centred). Pixel
  art stays sharp when the file's size is a whole multiple or fraction of the drawn size (8, 16, 32, 64 ... for
  16); other sizes are smoothed.
- The girlfriend and Beldo icons (experimental features) fill their buttons, scaled by the largest whole
  multiple of the file's size that fits.
- Town map files must have exactly the size given; any other size is ignored.
- One file covers every variant of an icon: all swords use `Sword.png`, all eggs `Egg.png`, and so on.

## Items, elements and other icons

| File | Size | Replaces |
|---|---|---|
| Herb.png | 16 × 16 | Herbs, Rope, Mallet |
| Fruit.png | 16 × 16 | Fruits |
| Seed.png | 16 × 16 | Seeds |
| SpellBall.png | 16 × 16 | Spell balls |
| Scroll.png | 16 × 16 | Scrolls |
| Crystal.png | 16 × 16 | Crystals |
| Bell.png | 16 × 16 | Bells |
| Glasses.png | 16 × 16 | Glasses, Eye Glasses |
| Loupe.png | 16 × 16 | Loupes |
| Sand.png | 16 × 16 | Sands |
| Gift.png | 16 × 16 | Cream, Hand Bag, Ring, Box |
| Roses.png | 16 × 16 | Roses |
| Duck.png | 16 × 16 | Duck |
| RedCollar.png | 16 × 16 | Red Collar |
| BlueCollar.png | 16 × 16 | Blue Collar |
| Meat.png | 16 × 16 | Meat |
| Balloon.png | 16 × 16 | Balloon, the tower's Oleem |
| KohsHead.png | 16 × 16 | Koh's Head (also by the player name) |
| GurusPot.png | 16 × 16 | Guru's Pot |
| Medal.png | 16 × 16 | W. Medal |
| Dumplings.png | 16 × 16 | Dumplings |
| MusicBox.png | 16 × 16 | Music Box |
| Cloth.png | 16 × 16 | Blue Cape, Chappie |
| CopperCoin.png | 16 × 16 | Copper coin (and the gold field up to 150 G) |
| SilverCoin.png | 16 × 16 | Silver coin (gold field 151-300 G) |
| GoldCoin.png | 16 × 16 | Gold coin (gold field above 300 G) |
| Sword.png | 16 × 16 | Swords 1-12 |
| Troll.png | 16 × 16 | Troll |
| Hammer.png | 16 × 16 | Hammer |
| BowGun.png | 16 × 16 | Bow Gun |
| Wand.png | 16 × 16 | Wands |
| Shield.png | 16 × 16 | Shields |
| Egg.png | 16 × 16 | Eggs (items and hut slots) |
| Monster.png | 16 × 16 | Carried monsters in the inventory |
| ElementFire.png | 16 × 16 | Fire element (spell picker, Monster box, Monster Book) |
| ElementWater.png | 16 × 16 | Water element |
| ElementWind.png | 16 × 16 | Wind element |
| ElementTri.png | 16 × 16 | Three elements: HiKewne, Dark Wave |
| Star.png | 16 × 16 | Monster Book: Complete book button (the save screen's star, unused in the retail game) |
| Girl_Nico.png | 16 × 16 | Events tab: Nico once wooed |
| Girl_Selfi.png | 16 × 16 | Events tab: Selfi once wooed |
| Girl_Fur.png | 16 × 16 | Events tab: Fur once wooed |
| Girl_Patty.png | 16 × 16 | Events tab: Patty once wooed |
| Girl_Vivian.png | 16 × 16 | Events tab: Vivian once wooed |
| Girl_Mia.png | 16 × 16 | Events tab: Mia once wooed |
| Girl_Cherrl.png | 16 × 16 | Events tab: Cherrl once wooed |
| Girl_NotWooed.png | 16 × 16 | Events tab: every girl not wooed yet and Beldo not defeated (the save screen's "?") |
| BeldoDefeated.png | 16 × 16 | Events tab: Beldo defeated |

## Monster portraits

Shown in the Monster Hut list for hatched monsters (eggs keep the egg icon). Without a portrait, a monster keeps
ADEdit's icon in its element's colour.

| File | Size | Species |
|---|---|---|
| Portrait_HiKewne.png | 32 × 32 | HiKewne |
| Portrait_Kewne.png | 32 × 32 | Kewne |
| Portrait_Dragon.png | 32 × 32 | Dragon |
| Portrait_Kid.png | 32 × 32 | Kid |
| Portrait_Ifrit.png | 32 × 32 | Ifrit |
| Portrait_Flame.png | 32 × 32 | Flame |
| Portrait_Grineut.png | 32 × 32 | Grineut |
| Portrait_Griffon.png | 32 × 32 | Griffon |
| Portrait_Saber.png | 32 × 32 | Saber |
| Portrait_Snowman.png | 32 × 32 | Snowman |
| Portrait_Ashra.png | 32 × 32 | Ashra |
| Portrait_Arachne.png | 32 × 32 | Arachne |
| Portrait_Battnel.png | 32 × 32 | Battnel |
| Portrait_Nyuel.png | 32 × 32 | Nyuel |
| Portrait_Death.png | 32 × 32 | Death |
| Portrait_Clown.png | 32 × 32 | Clown |
| Portrait_Univern.png | 32 × 32 | Univern |
| Portrait_Unicorn.png | 32 × 32 | Unicorn |
| Portrait_Metal.png | 32 × 32 | Metal |
| Portrait_Block.png | 32 × 32 | Block |
| Portrait_Pulunpa.png | 32 × 32 | Pulunpa |
| Portrait_Troll.png | 32 × 32 | Troll |
| Portrait_Noise.png | 32 × 32 | Noise |
| Portrait_UBoat.png | 32 × 32 | U-Boat |
| Portrait_Baloon.png | 32 × 32 | Baloon |
| Portrait_Dreamin.png | 32 × 32 | Dreamin |
| Portrait_Blume.png | 32 × 32 | Blume |
| Portrait_Volcano.png | 32 × 32 | Volcano |
| Portrait_Cyclone.png | 32 × 32 | Cyclone |
| Portrait_Manoeva.png | 32 × 32 | Manoeva |
| Portrait_Barong.png | 32 × 32 | Barong |
| Portrait_Picket.png | 32 × 32 | Picket |
| Portrait_Kraken.png | 32 × 32 | Kraken |
| Portrait_Weadog.png | 32 × 32 | Weadog |
| Portrait_Stealth.png | 32 × 32 | Stealth |
| Portrait_Viper.png | 32 × 32 | Viper |
| Portrait_Naplass.png | 32 × 32 | Naplass |
| Portrait_Zu.png | 32 × 32 | Zu |
| Portrait_Mandara.png | 32 × 32 | Mandara |
| Portrait_Killer.png | 32 × 32 | Killer |
| Portrait_Garuda.png | 32 × 32 | Garuda |
| Portrait_Glacier.png | 32 × 32 | Glacier |
| Portrait_Tyrant.png | 32 × 32 | Tyrant |
| Portrait_Golem.png | 32 × 32 | Golem |
| Portrait_Maximum.png | 32 × 32 | Maximum |

## Town map

`TownMap.png` replaces the drawn map on the Buildings tab. Each `Map_` file is drawn on the editable lots where
that building stands, instead of ADEdit's building icon.

| File | Size | Replaces |
|---|---|---|
| TownMap.png | 128 × 112, exactly | The whole town map |
| Map_RaceCircuitNotBuilt.png | 16 × 18, exactly | Race Circuit (Not Built) |
| Map_RaceCircuit.png | 16 × 18, exactly | Race Circuit (Built) |
| Map_Temple.png | 16 × 14, exactly | Temple |
| Map_TempleExpanded.png | 16 × 14, exactly | Temple (Expanded) |
| Map_KohsHouse1.png | 12 × 14, exactly | Koh's House (Stage 1) |
| Map_KohsHouse2.png | 12 × 14, exactly | Koh's House (Stage 2) |
| Map_KohsHouse3.png | 12 × 14, exactly | Koh's House (Stage 3) |
| Map_FountainNotBuilt.png | 18 × 18, exactly | Fountain (Not Built) |
| Map_Fountain.png | 18 × 18, exactly | Fountain |
| Map_Hospital.png | 12 × 8, exactly | Hospital |
| Map_HospitalExpanded.png | 12 × 8, exactly | Hospital (Expanded) |
| Map_Library.png | 12 × 8, exactly | Library |
| Map_Casino.png | 16 × 14, exactly | Casino |
| Map_Gym.png | 16 × 14, exactly | Gym |
| Map_Arcade.png | 16 × 14, exactly | Arcade |
| Map_Theater.png | 16 × 14, exactly | Theater |
| Map_BowlingAlley.png | 16 × 14, exactly | Bowling Alley |
| Map_EmptyLand4.png | 16 × 14, exactly | Empty Land (lot 4) |
| Map_EmptyLand5.png | 16 × 14, exactly | Empty Land (lot 5) |
| Map_EmptyLand7.png | 16 × 14, exactly | Empty Land (lot 7) |
| Map_EmptyLand18.png | 12 × 8, exactly | Empty Land (lot 18) |
| Map_EmptyLand28.png | 16 × 14, exactly | Empty Land (lot 28) |
| Map_EmptyLand31.png | 16 × 14, exactly | Empty Land (lot 31) |
