# AASX

Attaches manufacturer Asset Administration Shells (`.aasx`) to building elements of the gaeco
graph. The user picks an element (building → storey → space → element) in the menu entry
**AAS Check-in**, uploads the `.aasx`; the server stores it in BaSyx and writes the link into the
graph (`mont:AASResource` —`mont:isAbout`→ element). The AAS content stays in BaSyx. The viewer
**AAS** shows it next to every app that selects an element.

## Installation

1. Install the package from the App Registry. The `-local` variant runs on a developer machine
   with published ports and working defaults.
2. The shared variables of the environment (`DOMAIN`, Keycloak, Kafka) come from the environment.
   The package asks for the secret of the Keycloak client of the aas-mcp-servers
   (`AASX_MCP_CLIENT_SECRET`); the database
   passwords are generated. Host names: `aasx.api.DOMAIN` (server), `aasx.basyx.DOMAIN` (BaSyx),
   `aasx.basyx-ui.DOMAIN` (BaSyx Web UI), `aas-mcp.DOMAIN` and `submodel-mcp.DOMAIN`
   (aas-mcp-servers).
3. The platform creates the client `app-aasx` from the labels and imports the model in `gaeco/`
   (`mont-aas.ttl`, `mont-aas.guideline`, declared under `packageFiles`). It needs the core model
   `mont` and the IFC ontology with its class hierarchy.
4. Create the clients of the side services: `tools/setup_keycloak.py`, see "Access to BaSyx".
5. An administrator assigns the app its use cases in PlatformConfig and grants their rights in the
   Access module; the app's view **Einrichtung** lists what is missing. Details:
   [docs/user/08-setting-it-up.md](https://github.com/gaeco-ekkodale/app-aasx/blob/main/docs/user/08-setting-it-up.md).

## Services

| Service | Purpose | Local port |
|---|---|---|
| `aasx-server` | REST API (.NET); reads the use case graph, writes into the inbox `ekkodale.gaeco.graph.inbox.app-aasx` | 5660 |
| `aasx-client` | App "AAS Check-in" (`app-aasx/AasxApp`) | 3160 |
| `aasx-viewer` | Viewer "AAS" (`app-aasx/AasViewer`), same image as `aasx-client` | 3161 |
| `aasx-postgres` | Database of the server, sessions of the aas-mcp-servers | 5496 |
| `aasx-basyx` | BaSyx Go AAS Environment 1.1.7 (repositories, registries, discovery) | 8082 |
| `aasx-basyx-db` | PostgreSQL of BaSyx | – |
| `aasx-basyx-config` | One-shot: BaSyx database schema | – |
| `aasx-basyx-keygen` | One-shot: generates the BaSyx RSA key (`JWS_PRIVATEKEYPATH`) into the volume | – |
| `aasx-basyx-ui` | BaSyx Web UI (read-only) | 3011 |
| `aasx-aas-mcp-aas-repo` | SAP aas-mcp-server, AAS repository, read-only, MCP at `/mcp`, Keycloak sign-in | 8095 |
| `aasx-aas-mcp-submodel-repo` | SAP aas-mcp-server, submodel repository, read-only, MCP at `/mcp`, Keycloak sign-in | 8096 |

Labels: `app.client: app-aasx` on the server and both frontends; the server declares Kafka, the inbox
and the role `admin`; `aasx-client` the menu entry, `aasx-viewer` the viewer (classifications of the
IFC classes and `mont#AASResource`, indicator `incoming:mont#isAbout`).

## BaSyx

- Inside the networks every service uses `http://aasx-basyx:8082`. BaSyx writes its external
  address into its registry descriptors: the address a browser uses (BaSyx Web UI),
  `https://aasx.basyx.DOMAIN`, locally `http://localhost:8082`.
- BaSyx and its Web UI are routed through Traefik (`aasx.basyx.DOMAIN`, `aasx.basyx-ui.DOMAIN`),
  so the "open in BaSyx" button of the AAS card works in every environment. BaSyx answers only
  requests with a token of the realm (see below); CORS allows the Web UI only. The local override
  publishes the ports instead and sets the local addresses.
- The RSA key is never committed nor packaged: `aasx-basyx-keygen` creates
  `${VOLUME_BASE_PATH}/aasx/basyx-keys/rsa-key.pem` on first start and keeps it.
- The Web UI's infrastructure (`basyx-infra.yml`) is an inline compose config.

## Access to BaSyx (Keycloak)

BaSyx and its Web UI use the gaeco Keycloak. Access follows access to the app, the roles of the
client `app-aasx`:

| Role of `app-aasx` | BaSyx |
|---|---|
| none / no token | only `/description`, everything else `403` |
| `user` | read everything (AAS, submodels, documents, registries) |
| `admin` | everything (upload, change, delete) |

- `aasx-basyx` runs with OIDC + ABAC. The trustlist and the rules are inline compose configs
  (`basyx-trustlist`, `basyx-access-rules`). Tokens must come from the issuer
  `https://KEYCLOAK_SERVER_HOSTNAME/realms/KEYCLOAK_REALM` (locally `http://`), name `app-aasx` as
  audience and carry its roles at `/resource_access/app-aasx/roles`. The containers reach Keycloak
  at `KEYCLOAK_URL`. Access control is always on (`ABAC_ENABLED=true`).
- `aasx-server` forwards the token of the signed-in user (the plugin token for `app-aasx`). Only the
  deletion of a removed AAS runs without a user: once the router has applied the removal batch, the
  server deletes shell and submodels with a token of its service account, which therefore holds the
  role `admin` of `app-aasx`. Until then the removal is pending, and a rejected batch leaves it
  pending; checking the same `.aasx` in again ends it.
- `aasx-basyx-ui` signs in with the public client `app-aasx-basyx-ui` (authorization code + PKCE).
  Without a token, BaSyx answers 403 and the UI shows "Authentication required" with a **Login**
  button. A user with a Keycloak session (e.g. signed in to gaeco) gets in with that click.
- Deep link to one AAS:
  `{BaSyx UI}/AASViewer?aas={BaSyx external URL}/shells/{base64url(aasId)}`.
- The labels cannot declare a public client or redirect URIs, so the clients of the side services
  come from `tools/setup_keycloak.py`: `app-aasx-basyx-ui` and `app-aasx-mcp`, both with an audience mapper
  for `app-aasx`. The script also gives the service account of `app-aasx` the role `admin`. It is idempotent and needs `app-aasx` to exist. Locally run
  `python -I tools/setup_keycloak.py`; for another environment pass `--keycloak`,
  `--admin-password`, `--ui-url` (`https://aasx.basyx-ui.DOMAIN`), `--mcp-url` (`https://aas-mcp.DOMAIN` and
  `https://submodel-mcp.DOMAIN`) and `--mcp-secret` (the value of `AASX_MCP_CLIENT_SECRET`).
- Upload by hand (testing), with a user token of `app-aasx` with role `admin`:
  `curl -H "Authorization: Bearer $TOKEN" -F "file=@my.aasx" http://localhost:8082/upload`;
  list with `curl -H "Authorization: Bearer $TOKEN" http://localhost:8082/shells`.

## aas-mcp-server

Built from `aas-mcp/Dockerfile`: SAP aas-mcp-server at a pinned commit (v0.5.0), the official IDTA
Part 2 v3.2 Read-profile specs (admin-shell-io/aas-specs-api v3.2.1, bundled into single files by
`bundle_spec.py`) intersected with the BaSyx Go v1.1.7 spec, curated by `aas-mcp/config.yaml`
(GET only). Config and specs are baked into the image.

Sign-in, like gaeco-mcp through the gaeco Keycloak:

- Without a token `/mcp` answers `401` with `WWW-Authenticate: Bearer resource_metadata=…`. An MCP
  client follows it, registers itself at the server (dynamic client registration) and signs the
  user in. Keycloak shows its login, or nothing if the user already has a session.
- Each server runs the OIDCProxy of FastMCP: towards the MCP client it is the OAuth server
  (`/.well-known/oauth-authorization-server`, `/register`, `/authorize`, `/token`), towards Keycloak
  it signs in with the confidential client `app-aasx-mcp` (redirect `<public URL>/auth/callback`).
  The public URL is `https://aas-mcp.DOMAIN` and `https://submodel-mcp.DOMAIN` (Traefik), locally
  `http://localhost:8095`/`8096`.
- The user's Keycloak token (audience `app-aasx`, mapper on `app-aasx-mcp`) goes to BaSyx unchanged
  (`BACKEND_AUTH_STRATEGY=forward`). Without a role of `app-aasx` the tools return errors.
- Client registrations and tokens are stored encrypted in `aasx-postgres` (table `kv_store`), so
  a restart does not sign anybody out.

Register in an MCP client, e.g. Claude Code (then sign in once via `/mcp`):

```bash
claude mcp add --transport http aas-repo http://localhost:8095/mcp
claude mcp add --transport http submodel-repo http://localhost:8096/mcp
```

For a claude.ai connector use the public URLs `https://aas-mcp.DOMAIN/mcp` and
`https://submodel-mcp.DOMAIN/mcp`.

## Local start

```bash
cp .env.example .env            # dev client app-aasx with the PluginHost's local secret
cp nuget.config.example nuget.config
docker compose --env-file .env up -d --build
```

The override publishes the ports on 127.0.0.1 and sets the `http://localhost` addresses. The compose
file passes `KEYCLOAK_CLIENT_ID` (`app-aasx`) and `KEYCLOAK_CLIENT_SECRET` into the server; the platform
host creates the client `app-aasx` with that secret (label `app.client.secret`).

Documentation: https://github.com/gaeco-ekkodale/app-aasx/tree/main/docs
