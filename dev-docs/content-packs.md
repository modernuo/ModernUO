# Content Packs

The base world — the regions, Go locations and other stock content every shard starts with — ships as **content
packs**: folders under `Distribution/Data/ContentPacks/`. Boot reads the selection on every start. Content that is
the same in every era lives in the `base` pack; content that differs by map version or theme lives in its own pack, so
choosing an era never means copying the whole world.

Code: `Projects/Server/ContentPacks/` (`ContentPack`, `ContentPacks`, `ContentPackSelection`).

## Layout

```
Distribution/Data/ContentPacks/
  <pack>/
    pack.json
    regions/*.json         region definitions (see regions.md)
    locations/<map>.json   Go menu for a map: felucca, trammel, ilshenar, malas, tokuno, termur
```

A folder without `pack.json` is ignored. Every file other than `pack.json` is optional.

### `pack.json`

```json
{
  "name": "base",
  "title": "Base World",
  "description": "Regions and Go locations shared by every era"
}
```

| Field | Meaning |
|---|---|
| `name` | Must equal the folder name. |
| `title`, `description` | Shown to admins. |
| `minExpansion`, `maxExpansion` | Optional, inclusive; default `None` and `EJ`. Decide only whether the pack is **selected by default** for the shard's expansion. A selected pack loads regardless of expansion; records inside it still honor their own `MinExpansion`/`MaxExpansion`. |

## Selection: `Configuration/content-packs.json`

```json
{
  "packs": { "base": true },
  "generatedWith": null
}
```

Read by `ContentPacks.Configure` (`[CallPriority(1)]`), ahead of default-priority `Configure` methods and before
regions and the world load (see `server-lifecycle.md`). Boot never writes the file.

- **No file** (first boot, or a shard upgrading from before content packs): every pack takes its default, in memory.
- **A pack on disk that the file does not name** (added by a later ModernUO version): its default, in memory.
- **A name in the file with no pack on disk**: ignored, and left in the file.
- **No packs installed** (a custom shard that deleted them): normal. No regions or Go locations load from packs.
- **`generatedWith`**: the packs the world was populated with. The file and `generatedWith` will be written by the
  world-building gump, coming with doors.
- A malformed `content-packs.json` or `pack.json` stops startup with the file's path in the error; a selection is
  never silently reset.
- Boot logs a warning when region or Go location files remain in the old `Data/Regions`, `Data/Locations` or
  `Data/regions.json` locations, since they no longer load, and one Debug line with the selected packs.

Regions and Go locations follow the selection on every boot; placed content (doors, decoration, spawners) does not. On
a shard without `content-packs.json`, a later ModernUO version that adds or changes a pack's default changes the
loaded regions with it.

## API

| Member | Use |
|---|---|
| `ContentPacks.Selected` | Selected pack names: `base` first, then ordinal by name. Before `Configure` runs (tests, tools), the defaults for `Core.Expansion`. |
| `ContentPacks.IsSelected(name)` | Whether a pack is selected. |
| `ContentPacks.GetFiles(relativePath)` | That file from each selected pack that has it, in pack order. |
| `ContentPacks.GetFiles(folder, pattern)` | Matching files from that folder of each selected pack: pack order, then ordinal file name. |
| `ContentPacks.RootDirectory` | `Data/ContentPacks` under the server's base directory. |

## Loaders

- **Regions**: `RegionJsonSerializer.LoadRegions` reads `regions/*.json` from every selected pack. Parents resolve
  across all files, so a pack's region may name a parent from another pack.
- **Go locations**: `GoLocations` merges `locations/<map>.json` from every selected pack. Categories with the same name
  merge; locations append in pack order.
