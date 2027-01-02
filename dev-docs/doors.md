# Door Generation

`[DoorGen` places the world's doors. It finds most of them by scanning the map for door frames, and places the rest from
data. The stock `Data/Decoration` files carry no doors, so `[Decorate` places none.

## How it works

For each map, `[DoorGen`:

1. **Scans** the map's `scan` areas for door frames. A west frame with an east frame two tiles east gets one door
   between them; three tiles east, a double door. North and south frames work the same way along y. Frames match within
   1 Z. The door goes at the lower frame's Z. It is the door `DoorFramePattern` lists for that exact pair of wall tiles
   (rattan doors between rattan walls, gates between fences), and a `DarkWoodDoor` for every other pair.
2. **Drops** scanned doors inside an `exclude` rectangle and scanned doors where an override door stands (same x, y,
   less than 16 Z apart). A double door with an excluded half is dropped whole; when one half is under an override, the
   other half is kept as a single door.
3. **Adds** the override doors from `doors`.
4. **Places** the result. A door standing exactly where a planned door belongs (an open door counts at its closed
   position) with the same type and facing is kept. Any other door at that spot (same x, y, less than 16 Z apart) is
   replaced, so a spot keeps one door. A scanned door only ever replaces a `DarkWoodDoor`, and is not placed where it
   does not fit (`CanFit`) or where an earlier planned door stands: the scan finds many doorways more than once.
5. **Removes** the door a scan placed at an excluded spot.

Running `[DoorGen` again changes nothing unless the data or the map changed.

Override doors link to an adjacent unlinked door of the same type at the same Z, so a pair of override doors opens
together. Scanned double doors link to each other, unless one already links to some other door.

## Data: `Data/Doors/*.json`

Each file names the maps it applies to in `maps`; the file name is only a label. In the stock data `britannia.json`
applies to both Trammel and Felucca, and `felucca.json`, `trammel.json`, `ilshenar.json` and `malas.json` apply to one
map each. `maps` is required; every other list is optional. Everything the files say about a map is merged before
planning, so an override in `trammel.json` also stops the `britannia.json` scan from placing a door at that spot on
Trammel.

```json
{
  "maps": ["Trammel", "Felucca"],
  "scan": [{"x1": 250, "y1": 750, "x2": 775, "y2": 1330}],
  "exclude": [{"x1": 1343, "y1": 1743, "x2": 1345, "y2": 1744}],
  "doors": [
    {
      "type": "SecretStoneDoor3",
      "props": {"Facing": "WestCW", "Hue": 1109},
      "at": [[5687, 319, 0]]
    }
  ]
}
```

| Field | Meaning |
|---|---|
| `maps` | Names of the maps the file applies to, at least one. |
| `scan` | Rectangles the frame scan covers. `x2`, `y2` are exclusive. |
| `exclude` | Rectangles where the scan places nothing. `x2`, `y2` are exclusive. |
| `doors[].type` | A door type listed in `DoorGraphics`. |
| `doors[].props.Facing` | A `DoorFacing` name the type has graphics for. Default `WestCW`. |
| `doors[].props.Hue` | Default 0: the door's own hue. |
| `doors[].at` | `[x, y, z]` points on the map, three whole numbers each; one door at each. |

The files are read with `JsonConfig`, so `//` and `/* */` comments are allowed, and a rectangle may take any
`Rectangle2D` form, such as `[x, y, w, h]` or `{"x": 0, "y": 0, "w": 10, "h": 10}`; the stock files use
`x1`/`y1`/`x2`/`y2`.

A file that fails to load (bad JSON, missing or unknown map, unknown type or facing, malformed rectangle or point) stops
`[DoorGen` before it places anything, and the message names the file and the record.

Tokuno and Ter Mur have no scan areas yet.

## Custom maps

The stock data only makes sense on the stock maps. Before planning a map, `[DoorGen` checks how many of its override
doors stand next to a wall. If fewer than half do, the map is not the one the data was made for: `[DoorGen` says so and
skips it. A map with fewer than 10 override doors is not checked.

## Fixing a door

- **Missing, wrong type, wrong facing or wrong Z** (a frame that sits off the ground, a door the scan cannot recognize):
  add an override to `doors`. It replaces whatever the scan would put there.
- **A door where there should be none:** add a one-tile `exclude` rectangle, `[x, y, 1, 1]`.

Then run `[DoorGen` again: only the changed spots change.

A pair of wall tiles that holds the same door everywhere can go in `DoorFramePattern` instead of one override per door.
A pattern applies to the scan areas of every map, so check `[DoorGen report` on all of them before adding one: it should
save far more overrides than the exclusions and overrides it needs elsewhere.

## `[DoorGen report`

Plans without placing anything and writes `Logs/doorgen-report.txt`, one line per door:

```
Trammel 5687 319 0 SecretStoneDoor3 WestCW override place
Trammel 1320 1620 0 DarkWoodDoor WestCW scan excluded
```

`map x y z type facing source reason`, where source is `scan` or `override` and reason is:

| Reason | Meaning |
|---|---|
| `place` | The door would be placed, or already stands there. |
| `no-room` | A scanned door that does not fit: most frame pairs are plain walls or windows. |
| `excluded` | A scanned door inside an `exclude` rectangle. |
| `override` | A scanned door an override door replaces. |
| `redundant-override` | An override for the door the scan would place anyway; it can be deleted from the data. |

The caller also gets the counts.

## Cost

The scan reads static tiles one tile at a time over nearly all land, and every map block it touches stays in the tile
cache. It is meant to run once, when the world is built.
