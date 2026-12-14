# Route tests

`bin\RouteTest.exe` checks the navigation logic without the game. It starts the router, plans each test route and drives it in a simulation through the same code as the server: route tracking, manoeuvre texts and voice prompts. A route takes a few seconds.

```powershell
.\build.ps1 -NoDevice
bin\RouteTest.exe                      # every tests\routes\*.route
bin\RouteTest.exe tests\routes\bratislava.route
bin\RouteTest.exe bin\traces\trace_20261214_133128.csv
```

To watch a test route on the navigation device, close ETSNavi.exe (it keeps the game server on port 47001), connect the device and run `bin\RouteTest.exe --live tests\routes\wien-drive.route`. The device gets the route, position, manoeuvres and voice prompts in real time (`--speed 2` for twice as fast). Truck data such as fuel and the arrival time are not part of a recorded drive and are only approximate.

Options: `--lang <code>` (texts in the report), `--voice automapa|tomtom`, `--out <folder>` (default `out\routetest`). The exit code is the number of failed checks.

## Scenarios

A scenario is a text file in `tests\routes`:

```
# comment
start 22037 1362 90          # game x, game z, heading in degrees clockwise from north
dest posped bratislava Bratislava   # company token (or -), city token, city name
scale 18                     # game distance scale (game km per map km), for the texts and voice
speed 90                     # cruising speed in km/h (optional)
expect KL 24206 -14502       # manoeuvre type expected near this map point (x, y = -z)
expect none 1000 -2000 200   # no manoeuvre within 200 m of this point
trace traces\drive.csv       # optional: drive along a recorded trace instead of the planned route
```

Manoeuvre types: `L`, `R` turn, `SL`, `SR` slight turn or exit, `KL`, `KR` keep left or right, `O<n>` roundabout exit, `U` U-turn, `S` straight, `F` destination. The step list in the report gives the map position of every manoeuvre, so an `expect` line can be copied from there.

## Recorded drives

While a job is active the server writes a trace every second to `bin\traces\trace_<date>_<time>.csv` (the last 40 are kept): position, heading, speed, the game's route distance and scale, and what the navigation showed. A trace file can be run directly, or copied to `tests\routes\traces` and named in a scenario with `trace`, so a problem from a real drive becomes a test. In a trace run the report also shows `was:` where the navigation now says something different from what it said during the drive.

## Output

For each scenario, `out\routetest\<name>` contains:

- `report.txt`: checks, every route step (type, text, router direction, angle, lanes, position, voice prompts) and a timeline of what the screen showed and what the voice said;
- one card per manoeuvre (`001_1_3.png`, ...): the map around the manoeuvre in the driving direction, the route in blue, the point the distance is measured from (white dot) and the junction position given by the router (red circle);
- `_sheet.png`: all cards on one image.

`out\routetest\summary.txt` lists the result of every scenario.

## Checks

- every manoeuvre that is shown gets a voice prompt before the truck reaches it (a ferry has no recording, and a prompt chained with "then" counts);
- the side on the screen and the side in the voice prompt agree;
- the distance to a manoeuvre does not go up by more than 300 m (warning);
- every `expect` line.
