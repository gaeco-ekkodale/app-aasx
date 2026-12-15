# Interfaces

## REST API

Base `/api`, JWT bearer of the gaeco Keycloak with audience `app-aasx`. `/health` and `/hubs/progress`
are anonymous; Swagger at `/swagger` in Development.

| Method | Route | Result |
| --- | --- | --- |
| GET | `/setup` | the chosen and the assigned use cases, `caughtUp`, the requirements (use case, model, AAS write, element read) and what the user lacks |
| GET | `/buildings` | IBPDI buildings (and IfcBuildings no IBPDI building points at), those with a model first |
| GET | `/buildings/{id}/tree` | storeys → spaces → elements with `hasAas`, `aasNodeIds` |
| GET | `/buildings/{id}/aas` | elements with AAS, with storey, space and the AAS ids |
| GET | `/elements/search?buildingId=&q=&limit=` | elements that accept an AAS, by name, class or GlobalId |
| POST | `/elements/{id}/aasx` | multipart field `file` → `{status: created\|updated\|linked\|unchanged\|restored, …}`; 400 invalid `.aasx`, 404 unknown element, 422 no AAS allowed, 502 BaSyx, 503 Kafka |
| GET | `/elements/{id}/aas?lang=` | the links of the element with nameplate, documents, `available`, `removalPending`, BaSyx Web UI link |
| DELETE | `/elements/{id}/aas/{aasNodeId}` | `{status: removed, nodeDeleted, basyxAction: pending\|none}` |
| GET | `/aas/{aasNodeId}` | one AAS node with live nameplate and documents |
| GET | `/aas/{aasNodeId}/files/{*path}` | streams an attachment from BaSyx |

`GET /elements/{id}/aas` simplifies the Digital Nameplate (IDTA 02006) to label/value rows and the
Handover Documentation (IDTA 02004) to documents with files; languages by `CheckIn__Languages`
(`de,en`) or `?lang=`. List items are addressed by index
(`Documents[0].DocumentVersions[0].DigitalFiles[0]`). BaSyx unreachable → the link is listed with
`available: false`.

`/hubs/progress` (SignalR) sends `ProgressChanged` with the streams `usecases`, `graph`, `ontology` and
`access` on connect and on each change, at most every 500 ms.

## Writes

Inbox `ekkodale.gaeco.graph.inbox.app-aasx` (`Gaeco.Graph.Contracts`): each check-in and each removal is
one change batch (`Mode: Changes`) in one Kafka transaction (transactional id `app-aasx.checkin`), the
node before the relation, `BatchCompleted` last, with the use case of the request as `UseCaseId` and the
user's `sub` as `Actor`. A batch counts as done once its `BatchApplied` is in the graph projection; a
rejection shows in the Event Router plugin, not in the app.

## Reads

| Topic | Package (consumer group) | Use |
| --- | --- | --- |
| `ekkodale.gaeco.core-use-case.public.usecases` | `Gaeco.UseCase.Projection` (`app-aasx.usecase`) | names of the assigned use cases |
| `ekkodale.gaeco.graph.public.<useCaseId>.current` | `Gaeco.Graph.Projection` (`app-aasx.graph`) | buildings, IFC structure, elements and AAS links of the assigned use cases |
| `ekkodale.gaeco.core-ontology.public.ontologies` | `Gaeco.Ontology.Projection` (`app-aasx.ontology`) | the classes an AAS may be linked to |
| `ekkodale.gaeco.core-access.public.*` | `Gaeco.Access.Projection` (`app-aasx.access`) | rights of the user and of the use case |

The use cases are the ones assigned to `app-aasx` in Platform Config (the broker shows only their
topics). A later assignment is read within 30 s; a withdrawn one, or one whose topic is gone, is hidden
at once, its rows stay until it is assigned again or deleted. Every endpoint works in the use case named
by `?useCase=<id>`, or in the only assigned one: a use case not chosen or not assigned answers 409, none
assigned 503. Check-in and removal check right before sending that the use case is still assigned.

Platform identifiers the server relies on (configurable under `Graph__*`, defaults in
`Server/Domain/Graph/GraphVocabulary.cs`): the IBPDI building `https://ibpdi.org/ontology/2.0/Building`,
the IFC 4.3 classes and properties of buildingSMART, the link building → IfcBuilding
`http://gaeco.example.org/links#BuildingHasIfcBuilding`, the spatial structure
`https://gaeco.ekkodale.com/ontology/aggregates` and the containment
`https://gaeco.ekkodale.com/ontology/containsElement`.

## Rights

- The token must name `app-aasx` in `aud`. Reads need its role `user` or `admin`; check-in and removal
  need `admin`.
- Check-in and removal also need Write on `mont:AASResource` with every AAS property in the use case for
  one of the user's groups (`groups` claim, through the access projection). The router only checks the
  use case, so the server checks the user (403 with a German detail otherwise).

## BaSyx access

BaSyx and its Web UI use the gaeco Keycloak; access follows the roles of `app-aasx`:

| Role of `app-aasx` | BaSyx |
| --- | --- |
| none / no token | only `/description`, everything else 403 |
| `user` | read everything |
| `admin` | everything (upload, change, delete) |

| Client | Type | Used by | Created by |
| --- | --- | --- | --- |
| `app-aasx` | confidential | server (Kafka, BaSyx deletions), plugin tokens of app and viewer | the platform, from the labels |
| `app-aasx-basyx-ui` | public, authorization code + PKCE, audience mapper `app-aasx` | BaSyx Web UI | `tools/setup_keycloak.py` |
| `app-aasx-mcp` | confidential, redirect `<MCP URL>/auth/callback`, audience mapper `app-aasx` | both aas-mcp-servers | `tools/setup_keycloak.py` |

- `aasx-basyx` runs with OIDC + ABAC (inline compose configs `basyx-trustlist`, `basyx-access-rules`):
  tokens from the issuer `https://KEYCLOAK_SERVER_HOSTNAME/realms/KEYCLOAK_REALM` with audience
  `app-aasx` and its roles at `/resource_access/app-aasx/roles`.
- The server and the aas-mcp-servers forward the user's token; neither has BaSyx credentials of its
  own. Only the deletion after a removal uses the service account of `app-aasx`, which
  `setup_keycloak.py` gives the role `admin`.
- Labels cannot declare a public client or redirect URIs, so the two side clients come from the script.
