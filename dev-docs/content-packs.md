# Content Packs

The base world — the regions, Go locations and other stock content every shard starts with — ships as **content
packs**: folders under `Distribution/Data/ContentPacks/`. A shard selects packs once, at first boot. Content that is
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

Resolved by `ContentPacks.ConfigurePrompts` (`[CallPriority(1)]`), right after `ServerConfiguration.ConfigurePrompts`
(priority 0) sets the expansion — before `Configure`, before regions load, before the world loads (see
`server-lifecycle.md`).

- **No file** (first boot, or a shard upgrading from before content packs): written with each pack's default.
- **A pack on disk that the file does not name** (added by a later ModernUO version): added with its default and
  written back.
- **A name in the file with no pack on disk**: kept in the file, not selected, and logged as a warning.
- **`generatedWith`**: the packs the world was populated with. When set and different from the selection, boot logs
  a warning: regions and Go locations follow the selection on every boot, but placed content (decoration, spawners)
  does not.
- A malformed `content-packs.json` or `pack.json` stops startup with the file's path in the error; a selection is
  never silently reset.

Changing the selection on a live shard is not supported: the world was built for the packs it was built with.

## API

| Member | Use |
|---|---|
| `ContentPacks.Selected` | Selected pack names: `base` first, then ordinal by name. Before `ConfigurePrompts` runs (tests, tools), the defaults for `Core.Expansion`. |
| `ContentPacks.IsSelected(name)` | Whether a pack is selected. |
| `ContentPacks.GetFiles(relativePath)` | That file from each selected pack that has it, in pack order. |
| `ContentPacks.GetFiles(folder, pattern)` | Matching files from that folder of each selected pack: pack order, then ordinal file name. |
| `ContentPacks.RootDirectory` | `Data/ContentPacks` under the server's base directory. |

## Loaders

- **Regions**: `RegionJsonSerializer.LoadRegions` reads `regions/*.json` from every selected pack. Parents resolve
  across all files, so a pack's region may name a parent from another pack.
- **Go locations**: `GoLocations` merges `locations/<map>.json` from every selected pack. Categories with the same name
  merge; locations append in pack order.
