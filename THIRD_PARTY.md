# Third-party components

| Component | License | How it gets into the project |
|---|---|---|
| [truckermudgeon/maps](https://github.com/truckermudgeon/maps): game file parser, generator, route planning | GPL-3.0 | `setup.ps1` downloads a fixed version to `third_party\maps` and applies our changes from `patches\maps-etsnavi.patch` (the `packages/clis/etsnavi-router` router, CityHash 1.0 in TypeScript, game coordinates) |
| [RenCloud/scs-sdk-plugin](https://github.com/RenCloud/scs-sdk-plugin): telemetry plugin `scs-telemetry.dll` and `SCSSdkClient.dll` | MIT | `setup.ps1` downloads release V.1.12.1 to `third_party\scs-sdk-plugin` |
| [@wasm-audio-decoders/ogg-vorbis](https://www.npmjs.com/package/@wasm-audio-decoders/ogg-vorbis): decoding TomTom voices | MIT | `npm install` in `src\tools\voice` |
| .NET Compact Framework 3.5 (Microsoft): reference libraries for compiling | Microsoft | not distributed; `setup.ps1` copies them from your device to `ref\cf35` |

## Content that is not in the repository

- **ETS2 map data** (© SCS Software): `prepare-data.ps1` builds it from your copy of the game into `data\`.
- **Voice recordings** (AutoMapa, TomTom, © their makers): you unpack them from your own files ([voices](docs/en/voices.md)).
- **Navigation device software** (Windows CE, the maker's shell): nothing from the devices is copied into the repository.

All ETSNavi code is available under GPL-3.0 (file `LICENSE`).
