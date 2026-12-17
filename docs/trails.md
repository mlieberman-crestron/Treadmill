# Trails

The app's trails live in `RouteLibrary` (`Assets/Scripts/Core/Routes/RouteProfile.cs`).
The start menu's `<` and `>` buttons step through `RouteLibrary.Ids`.

| Id | Trail | Kind | Look |
| --- | --- | --- | --- |
| `eagle-ridge` | Eagle Ridge Summit | invented | Alpine |
| `kalalau` | Kalalau Trail, Ke'e Beach to Hanakapi'ai (Kaua'i) | real map data | Tropical coast |

## Real trails

A real trail is three things taken from open data, sampled every 5 m along the path:

1. **The line on the map** (`RouteMap.X`, `Z`): from OpenStreetMap, read through the
   Overture Maps files on Amazon S3.
2. **The height of the path** (`ElevationM`): from the AWS Terrain Tiles (USGS 3DEP in
   the United States), smoothed, because a path cut into a cliff reads very noisily
   from a 10 m height grid.
3. **The shape of the land to each side** (`RouteMap.CrossM`): the same height data,
   read at 15, 35, 60 and 90 m left and right of the path. The app builds its land
   from these, so the cliffs, gulches, valley floor and shoreline are the real ones.

The treadmill cannot tilt downhill, so descents are walked at 0 %. To keep them from being a dull flat walk, every descent of 120 m or more becomes interval training (`PacePlan`): push the pace for about 120 m, recover for about 80 m, and again. The last 150 m of a route is always a cool-down.

### Adding one

The scripts are in `tools/trails/` (Python 3 with `pyarrow`, `fsspec`, `aiohttp`,
`numpy`, `pillow`):

1. `find_map_files.py`: finds which Overture file holds the trail's area (edit the box).
2. `get_trail_lines.py`: pulls the path lines in that box.
3. `kalalau_import.py`: turns one line into the C# data file. Copy it for the new
   trail and change the name, the start and end points, and any hand-made ending.
4. Add the route to `RouteLibrary` with its named stretches and pace bands, pick its
   look (`RouteTheme`), and add a test like `KalalauTests`.
5. Render pictures with the "Trail preview" workflow before building for the iPad.

### Credits

- Trail lines: (c) OpenStreetMap contributors, Open Database Licence, via Overture Maps.
- Heights: Terrain Tiles on AWS (Mapzen), from USGS 3DEP, SRTM and other public sources.

## Planned

| Trail | Where | Length | Look | Work |
| --- | --- | --- | --- | --- |
| Mt. Kearsarge (Winslow Trail up, Barlow Trail down) | New Hampshire | about 2.8 mi loop, 1,100 ft | Reuses Alpine: spruce forest, granite ledges, fire tower on top | Small: import, granite summit and tower |
| Hemlock Falls loop | South Mountain Reservation, New Jersey | about 2 mi, gentle | Eastern woodland: hemlock and oak, stone bridges, a 25 ft waterfall | Small to medium: import, waterfall, stone bridge |
| Cinque Terre, Monterosso to Vernazza | Liguria, Italy | about 2 mi, 600 ft, many steps | Mediterranean coast: terraced vineyards, stone walls, coloured villages, sea | Large: new look (reuses the sea from Kalalau) |

All three are in OpenStreetMap (checked 2026-12-16), so no GPS track needs buying.
