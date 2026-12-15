# Architecture

AASX is one gaeco app with the identity `app-aasx`: a .NET server, two frontends from one client image
(the app "AAS Check-in" and the viewer "AAS") and an Eclipse BaSyx AAS Environment, in one package.

- The AAS content stays in BaSyx; the graph holds only the link (aasId, globalAssetId, endpoint, a few
  identifying values).
- The server writes only into its inbox; the Event Router checks the rights of the use case and merges
  the change into the graph.
- Nameplate and documents are read live from BaSyx on every request, never copied.
- The app creates no use case and no rights; it shows the administrator what is missing
  (`GET /api/setup`, view "Einrichtung").

How an app reads and writes the graph in general:
[writing an app](https://github.com/gaeco-ekkodale/gaeco/tree/main/docs/developer/modules).

## Components

| Component | Path | Container | Local port |
| --- | --- | --- | --- |
| Server: .NET 10, FastEndpoints, EF Core, Confluent.Kafka, gaeco projection packages, AasCore.Aas3_0 | `Server/` | `aasx-server` | 5660 |
| App "AAS Check-in", module `AasxApp` (React, Vite, Module Federation, Tailwind) | `Client/` | `aasx-client` | 3160 |
| Viewer "AAS", module `AasViewer` (same image) | `Client/` | `aasx-viewer` | 3161 |
| App database, PostgreSQL 18 | – | `aasx-postgres` | 5496 |
| BaSyx Go AAS Environment 1.1.7 (repositories, registries, discovery) | – | `aasx-basyx` | 8082 |
| BaSyx database, schema (one-shot), RSA key (one-shot) | – | `aasx-basyx-db`, `aasx-basyx-config`, `aasx-basyx-keygen` | – |
| BaSyx Web UI `aas-gui`, read-only | – | `aasx-basyx-ui` | 3011 |
| SAP aas-mcp-server (AAS repository, submodel repository), read-only | `_docker/aas-mcp/` | `aasx-aas-mcp-aas-repo`, `aasx-aas-mcp-submodel-repo` | 8095, 8096 |

Server projects:

| Project | Content |
| --- | --- |
| `Api` | endpoints, graph writer, use case selection, rights, setup check, progress hub, `Program.cs` |
| `Domain` | `.aasx` reader, check-in planner, link removal, building tree, graph vocabulary, submodel simplification |
| `Infrastructure` | `AasxDbContext` with the projection tables and migrations, graph reader, AAS targets from the ontologies, BaSyx HTTP client |
| `Api.Tests` | xUnit tests, `TestData/` with two synthetic packages and the IDTA 02004 example |

## Data flow

```text
 PluginHost ──► aasx-client (AasxApp), aasx-viewer (AasViewer)
                  │ REST /api (plugin token, audience app-aasx)
                  ▼
                aasx-server ──► aasx-postgres (projections, check-in log)
                  │   ▲    └── REST, forwards the user's token ──► aasx-basyx ──► aasx-basyx-db
                  │   │ <useCaseId>.current, use cases,                ▲
                  │   │ ontologies, rights                             │ read-only, user token
                  ▼   │                                          aasx-aas-mcp-* ◄── AI client
                inbox.app-aasx ──► Event Router
```

1. The server reads the use cases, the state topics of the use cases assigned to it, the ontologies and
   the rights into its database (gaeco projection packages, event-driven, nothing polls while idle).
2. The app shows buildings, tree and search from the server; the user uploads a `.aasx` for an element.
3. The server reads the package, plans the check-in, uploads to BaSyx with the user's token if needed
   and writes a change batch into its inbox.
4. The Event Router merges it and publishes it on the state topic; the graph projection picks it up.
5. Reads of AAS content go client → server → BaSyx, live.

## Check-in

`Server/Domain/CheckIn/CheckInPlanner.cs` turns "this `.aasx` for this element" into a plan:

1. Read the package; only the first shell is used. The spec part is found via `_rels/.rels`
   (aasx-origin → aas-spec), else any `*.xml`/`*.json`; strict AasCore deserialization first, lenient
   parsing as fallback. `contentHash` = SHA-256 over the file.
2. Node known, same hash, link present, no other value changed → `unchanged`: no BaSyx call, no event.
3. Otherwise `GET /shells/{id}` in BaSyx: missing → upload, content differs → replace.
4. `NodeUpserted` only with changed values; `RelationUpserted` only if the link is missing.

| Case | Behaviour |
| --- | --- |
| First upload | `.aasx` → BaSyx, `NodeUpserted` + `RelationUpserted` (`created`) |
| Same content, link present | nothing (`unchanged`) |
| Same aasId, other content | replace in BaSyx, `NodeUpserted` with the changed values (`updated`) |
| Same AAS at another element | `RelationUpserted` only (`linked`) |
| Another AAS at the same element | like a first upload; the element has several `isAbout` relations |
| Element archived or withdrawn | nothing; the router hides the relation while the element is not active |

Which elements accept an AAS is the ontology's decision: the server takes the range of `mont:isAbout`
whose domain names `mont:AASResource`, with all subclasses, and rejects every other classification
(422). The Event Router does not check relations against the ontology, so the server does.

## Removal

`DELETE /api/elements/{id}/aas/{aasNodeId}` sends `RelationDeleted`; without other links also
`NodeDeleted`, and records a pending deletion of shell and submodels in BaSyx (table
`aas_basyx_deletion` with the batch id). `BasyxDeletionHandler` deletes them once the batch's
`BatchApplied` is in the graph projection, with the token of the app's service account, and only while
the AAS node is not active in any use case. A rejected removal stays pending (the app shows
`Entfernen ausstehend`); a check-in of the same AAS cancels it and sends node and link again
(`restored`). BaSyx is shared by all use cases, hidden ones included.

## aas-mcp-server

Built from `_docker/aas-mcp/Dockerfile`: the SAP aas-mcp-server at a pinned commit (v0.5.0), the IDTA
Part 2 v3.2 Read-profile specs (bundled by `bundle_spec.py`) intersected with the BaSyx Go 1.1.7 spec,
curated by `aas-mcp/config.yaml` (GET only). Two instances, `aas-repo` and `submodel-repo`, MCP at
`/mcp` (streamable HTTP). Each runs the OIDCProxy of FastMCP: towards the MCP client it is the OAuth
server (dynamic client registration), towards Keycloak it signs in with `app-aasx-mcp`. Registrations
and tokens are stored encrypted in `aasx-postgres` (`kv_store`).

## Client

One Module Federation remote (`assets/remoteEntry.js`) with two exposed modules; each container's
labels pick one.

| Module | Use |
| --- | --- |
| `./AasxApp` | building picker, search and tree with the filter `Alle` / `Mit AAS`, element with upload and AAS cards, the view "Einrichtung", progress snackbar |
| `./AasViewer` | the AAS of the selection in the viewer bar, read-only; an AAS node directly, any other node through its incoming `mont:isAbout` relations |

Both read the PluginHost props (`selection`, `select`, `FileViewer`, `showFile`, `viewers`)
defensively, so they also run in a host without viewer bar. The viewer's labels declare the IFC classes
and `mont#AASResource` and the indicator `incoming:mont#isAbout`, so the host can mark nodes with an AAS
without loading the viewer. Documents are fetched with the app's token and handed over as `blob:` URLs:
a PDF must start with `%PDF-` and is typed `application/pdf`, any other blob
`application/octet-stream`, so AAS content never renders in the host origin. Colours come from the host
(`--app-color-*`).
