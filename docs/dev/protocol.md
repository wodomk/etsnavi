# PC to device protocol

One TCP connection on port **47001**. The device connects to `ppp_peer`, the PC in the ActiveSync network. Messages are UTF-8 text lines with fields separated by `|`. Server: `src/pc/server/EtsServer.cs`, `src/pc/common/NavServer.cs`. Device: `src/device/etsnavi/State.cs`, `NetClient.cs`.

## PC to device

| Line | Meaning |
|---|---|
| `W\|ets2` | world (map); `sim` in the simulator |
| `L\|<code>` | interface language: `pl`, `en`, `de`, `es`, `fr`, `ru` |
| `T\|…` | telemetry about 20 times per second: speed, limit, gear, rpm, position (x, y in game metres, y = minus Z), heading, distance and time to the destination from the game, game clock, next manoeuvre, lanes |
| `R0\|…`, `R+\|…` | new route / more route points (1000 per line) |
| `R\|…` | the whole route at once (simulator) |
| `M\|…`, `P\|…` | road / label (simulator, without a map on the card) |
| `V\|a.b.c` | voice prompt: names of recordings to play in order |
| `VS\|…` | truck state (lights, brakes, fuel, damage and more) every 0.25 s |
| `KB\|…` | actions the player has keys bound for |
| `LC\|…`, `LT\|…`, `LF\|…` | destination picker answers: countries, cities of a country, companies in a city |
| `K` | keep-alive while the game is not running |
| `Q` | close the program (before copying a new version) |

## Device to PC

| Line | Meaning |
|---|---|
| `S\|fps\|ms\|state\|…` | drawing statistics every 2 s (quality level, map and screen time) |
| `E\|…` | an exception on the device, written to the PC log |
| `C\|action` | press a key in the game (e.g. `light`, `hblight`, `engine`, `flasher4way`) |
| `Q\|…` | destination list request (countries / cities / companies) |
| `D\|company\|city` | manually chosen destination (`D\|\|` cancels it) |

## Agent (port 47100)

`ceagent.exe` on the device connects to `ppp_peer:47100` and introduces itself with `HELLO <name> <path>`. The PC hub (`bin\ce.exe hub`, started by ETSNavi.exe) forwards commands from `bin\ce.exe` (127.0.0.1:47101) as frames `REQ <id> <command> <argument bytes> <data bytes>` followed by the data. The answer is `RES <id> <1|0> <bytes>` followed by the data. Details: `src/device/ceagent/ceagent.cs`, `src/tools/ce/ce.cs`.

## Languages

All texts the user sees come from `lang/app/<code>.txt` (PC program, server, simulator, agent hub) and `lang/device/<code>.txt` (device). The format is `key=text`, with `{0}` for inserted values and `\n` for a new line. Missing keys fall back to English, then Polish. The PC program passes its language to the other PC programs in the `ETSNAVI_LANG` environment variable and to the device with the `L|` line.
