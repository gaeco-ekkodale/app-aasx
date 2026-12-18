<div align="center">
  <img src="https://raw.githubusercontent.com/gaeco-ekkodale/.github/main/assets/gaeco_logo_horizontal_color.png" width="200" alt="gaeco logo">

  # app-aasx

  <em>Brings manufacturer Asset Administration Shells into the platform - an .aasx file is stored in BaSyx and linked to a building element of a use case.</em>

  [![License](https://img.shields.io/badge/license-fair--code-blue.svg)](LICENSE.md)
  [![Version](https://img.shields.io/github/v/release/gaeco-ekkodale/app-aasx)](../../releases)

  [gaeco-ekkodale Organization](https://github.com/gaeco-ekkodale) · [All Repos](https://github.com/orgs/gaeco-ekkodale/repositories)
</div>

---

gaeco (Graphs for Architecture, Engineering, Construction, Operations) is an event-driven microservice platform for BIM data management. It translates external building-industry standards (IFC, IBPDI, Brick Schema, ASHRAE 223 and others) into a shared, versioned classification and relationship model (Guideline + Ontology) and exposes consistent, graph-based building data (Instance) across use cases and departments — without forcing every consumer onto one rigid schema. Built for organizations managing building/portfolio data across disconnected departmental systems (construction, facilities management, leasing, accounting) that need automatic, reliable data propagation instead of manual, error-prone hand-offs.

> This project is licensed under the [Source Available](LICENSE.md). Source code is viewable and usable; commercial use is restricted.

---

## What it does

Manufacturers deliver their products' data as an Asset Administration Shell (AAS): a digital nameplate,
operating manuals, data sheets. AASX attaches such an AAS (`.aasx`) to an element of the building graph:
the door, the luminaire, the pump. The user picks the element in the app **AAS Check-in** and uploads
the file; the server stores the AAS in an Eclipse BaSyx AAS Environment and writes only the link into
the graph (a node `mont:AASResource` that `mont:isAbout` the element). The content is read live from
BaSyx: in the app, in the viewer **AAS** next to any app that selects an element, and by AI clients
through two bundled read-only SAP aas-mcp-servers.

## How it runs

AASX is an app of the gaeco platform. Start the platform first
([quick start](https://github.com/gaeco-ekkodale/gaeco)); the AppOrchestrator installs the package
in `_docker/` (manifest, compose file, env schema, model `gaeco/mont-aas.*`). What the package
contains and needs: [_docker/README.md](_docker/README.md).

## Develop locally

Requirements: Docker, .NET 10 SDK, Node 26, Python 3, a running local gaeco platform with the
PlatformConfig Server in local mode, and a GitHub token with `read:packages` for the `Gaeco.*` packages
(GitHub Packages of gaeco-ekkodale).

1. Copy `_docker/nuget.config.example` to `_docker/nuget.config` and paste the token (build secret of the
   server image).
2. Run `start.bat` in the repository root:

   | Command | What it does |
   | --- | --- |
   | `start.bat 1 [channel]` | starts the app from images, uploads the models |
   | `start.bat 2` | builds the images from local source, starts the app, uploads the models |
   | `start.bat 3` | builds the images, starts nothing |
   | `start.bat nobuild` | mode 1 with the tags in `_docker/.env` |
   | `start.bat models` | only uploads the models in `_docker/gaeco/` |
   | `start.bat demo` | runs the demo seed `_docker/demo/seed.py` once |

   `start.bat demo` takes the stack's values from the `.env` of the gaeco repository and the helper
   `gaeco_demo` from its `demodata/lib`: set `GAECO_EXT_DIR` to the gaeco repository (default `../gaeco`,
   then `../gaeco-ext`).

   The channel picks the images of mode 1: `1` latest-dev, `2` latest-test, `3` latest, `4` the tags in
   `_docker/.env`. Modes 1 and 2 offer a clean start, which deletes the app's data. A missing
   `_docker/.env` is created from `.env.example`.
3. Create the Keycloak clients of the BaSyx Web UI and the aas-mcp-servers once:
   `python -I tools/setup_keycloak.py`.

| Service | Local address |
| --- | --- |
| App in the PluginHost | http://localhost:5000/aasx |
| Server (`aasx-server`) | http://localhost:5660, Swagger `/swagger` in Development |
| App / Viewer remote | http://localhost:3160, http://localhost:3161 |
| BaSyx AAS Environment / Web UI | http://localhost:8082, http://localhost:3011 |
| aas-mcp-servers | http://localhost:8095/mcp, http://localhost:8096/mcp |

Tests: `dotnet test Server/Api.Tests`; in `Client/`: `npm run lint`, `npm test -- --run`, `npm run build`.
The client also runs without a server: `npm run dev:mock` in `Client/`.

## Documentation

- [docs/user/](docs/user/README.md): using the app, and what an administrator grants
  ([setting it up](docs/user/08-setting-it-up.md))
- [docs/developer/](docs/developer/README.md): [architecture](docs/developer/01-architecture.md),
  [interfaces](docs/developer/02-interfaces.md), [data model](docs/developer/03-data-model.md),
  [configuration](docs/developer/04-configuration.md), [development](docs/developer/05-development.md)
- Platform: [user guide](https://github.com/gaeco-ekkodale/gaeco/tree/main/docs/user),
  [writing an app](https://github.com/gaeco-ekkodale/gaeco/tree/main/docs/developer/modules)

## License

[Source Available](LICENSE.md). Security: [SECURITY.md](SECURITY.md).
