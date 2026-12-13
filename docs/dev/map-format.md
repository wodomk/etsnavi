# ETSNavi map format (`map\europe.bin`)

A little-endian binary file, built on the PC by `src/tools/mkmap` from the output of the truckermudgeon/maps parser and read by the device (`src/device/etsnavi/MapStore.cs`).

Coordinates: game metres, `x` = game X (east), `y` = minus game Z (north). The telemetry server sends the position the same way.

## Header

| type | field |
|---|---|
| char[4] | `ETNM` |
| u16 | version = 1 |
| u16 | tile size in metres (2048) |
| u32 | tile count N |
| N × 12 B | index sorted by (tx, ty): `i16 tx, i16 ty, u32 offset, u32 length` |

Tile (tx, ty) covers x in [tx·T, (tx+1)·T) and y in [ty·T, (ty+1)·T).

## Tile

```
u16 lineCount
  line: u8 class, u8 flags, u16 n, n × (i16 dx, i16 dy)   // relative to (tx·T, ty·T), metres
u16 labelCount
  label: u8 kind, u8 rank, i16 dx, i16 dy, u8 utf8Length, UTF-8 bytes
```

A line belongs to the tile that holds its first point. Lines are cut into pieces shorter than a tile, so drawing only needs the visible tiles plus a margin of one.

Line classes: 1 motorway, 2 dual carriageway, 3 local road, 4 junction/prefab, 5 ferry, 6 rail/tram.

Line flags: 1 filled area, 2 hole in an area.

Label kinds: 0 city, 1 company, 2 fuel station, 3 parking, 4 service, 5 dealer, 6 garage, 7 weigh station, 8 recruitment agency, 9 viewpoint, 10 ferry/train, 11 other.
