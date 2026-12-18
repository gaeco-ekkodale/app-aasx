# Development

Running the whole package with `start.bat` is in the [README](../../README.md#develop-locally).

## Server alone

```bash
# app database; Development expects localhost:5496 aasx/aasx/aasx
docker run -d --name aasx-dev-appdb -e POSTGRES_USER=aasx -e POSTGRES_PASSWORD=aasx -e POSTGRES_DB=aasx -p 5496:5432 postgres:18
cd Server/Api && dotnet run --launch-profile http        # http://localhost:5660, Swagger /swagger
```

`Server/Api/appsettings.Development.json` holds the dev client `app-aasx`, the broker `localhost:9092`
and Keycloak on `localhost:9345`. The client exists once a labelled container of the app has run
against the platform in local mode. Restore needs a NuGet source with the `Gaeco.*` packages
(`Server/NuGet.Config.example`).

New migration (in `Server/`):
`dotnet tool restore && dotnet ef migrations add <Name> -p Infrastructure -s Api -o Migrations`.

## Client alone

```bash
cd Client
npm ci
npm run dev:mock      # http://localhost:3160/aasx without server, viewer in a side bar
npm run dev           # against the server, .env from .env.example
```

In mock mode `src/mocks/mockApi.ts` answers the API with a mock building and `StandaloneApp` plays the
host; `?mockSetup=missing` shows the setup view.

## Tests and test data

| Level | Where | Run |
| --- | --- | --- |
| Server | `Server/Api.Tests` | `dotnet test Server/Api.Tests` |
| Client | `Client/src/**/*.test.ts(x)` | `npm test -- --run`, `npm run lint`, `npm run build` |

`testdata/aasx/` holds AAS V3.0 packages, each with its own AAS id:

| File | Content |
| --- | --- |
| `IDTA_02004-2-0_Example_HandoverDocumentation.aasx` | official IDTA example ([admin-shell-io/submodel-templates](https://github.com/admin-shell-io/submodel-templates), CC BY 4.0): Handover Documentation only, no nameplate |
| `synthetic_door_closer_TS4000.aasx` | fictitious: nameplate and handover documentation with one PDF |
| `synthetic_luminaire_LP625.aasx` | fictitious: like the door closer |

Regenerate the synthetic packages with `python tools/AasxSampleGenerator/make_sample_aasx.py`
(output deterministic); `--revision 2` keeps every id and changes only values, to test "update an
existing AAS". `_docker/demo/` holds the same three packages for the demo seed (`start.bat demo`, after
the core demo seed of the [gaeco](https://github.com/gaeco-ekkodale/gaeco) repository): it gives the
group Admin Write on `AAS Resource` in the use case `Demo` and checks the packages in at elements of the
demo building `Medical Clinic` (a door, a ceiling and a window of `Clinic_Architectural.ifc`).

## Tools

| Tool | Purpose |
| --- | --- |
| `tools/setup_keycloak.py` | creates `app-aasx-basyx-ui` and `app-aasx-mcp` and gives the service account of `app-aasx` the role `admin`; idempotent, needs `app-aasx`. Other environments: `--keycloak`, `--admin-password`, `--ui-url`, `--mcp-url`, `--mcp-secret` |
| `tools/MontAasGuideline` | writes `_docker/gaeco/mont-aas.guideline` (run in its folder) |
| `tools/AasxSampleGenerator` | the synthetic test packages |

`_docker/gaeco/mont-aas.ttl` is written by hand. A new model file goes under `packageFiles` in
`_docker/manifest.yaml`.

## Troubleshooting

- **Issuer vs. metadata URL**: the token issuer is `localhost:9345`, a container reaches Keycloak as
  `keycloak-server:8080`; configure both (`Keycloak__Authority`, `Keycloak__ServerUrl`).
- **NuGet restore in the image**: the server image restores with the build secret `nugetconfig`
  (`_docker/nuget.config`); the `Gaeco.*` packages need a source that has them.
- **Git Bash path conversion**: docker arguments with `/paths` need `MSYS_NO_PATHCONV=1`.
- **BaSyx upload content type**: `POST /upload` takes the multipart field `file` with
  `application/aasx+xml`; `application/asset-administration-shell-package+xml` gives 415. An existing
  shell is overwritten with its submodels. BaSyx rewrites File values
  (`/aasx/files/<random>/…`); attachments:
  `GET /submodels/{b64url(id)}/submodel-elements/{idShortPath}/attachment`, ids base64url without padding.
- **Upload by hand**, with a user token of `app-aasx` with role `admin`:
  `curl -H "Authorization: Bearer $TOKEN" -F "file=@my.aasx" http://localhost:8082/upload`.
