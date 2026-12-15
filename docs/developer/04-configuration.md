# Configuration

Package variables, described in `_docker/.env.schema.yaml` (the AppOrchestrator asks for them):

| Variable | Meaning |
| --- | --- |
| `DOMAIN` | domain of the environment; host names `aasx.api.DOMAIN`, `aasx.basyx.DOMAIN`, `aasx.basyx-ui.DOMAIN`, `aas-mcp.DOMAIN`, `submodel-mcp.DOMAIN` |
| `KAFKA_ADDRESS`, `KEYCLOAK_URL`, `KEYCLOAK_SERVER_HOSTNAME`, `KEYCLOAK_REALM` | the platform: broker and Keycloak inside the Docker network, the issuer of the user tokens |
| `KEYCLOAK_CLIENT_SECRET` | secret of `app-aasx`, generated; the platform creates the client with it (label `app.client.secret`) |
| `AASX_MCP_CLIENT_SECRET` | secret of the Keycloak client `app-aasx-mcp` of the aas-mcp-servers |
| `AASX_POSTGRES_PASSWORD`, `BASYX_POSTGRES_PASSWORD` | database passwords, generated |
| `AASX_MOUNT_ROUTE` | route of the menu entry (default `/aasx`) |
| `IMAGE_BASE_PATH`, `AASX_SERVER_TAG`, `AASX_CLIENT_TAG`, `AASX_MCP_TAG` | images |

Server settings (environment, `__` for nesting):

| Key | Meaning |
| --- | --- |
| `KEYCLOAK_CLIENT_ID`, `KEYCLOAK_CLIENT_SECRET` | the client `app-aasx`: Kafka login and the audience every plugin token must name |
| `Kafka__Address`, `Kafka__TokenEndpoint` | broker and the token endpoint of the Kafka login (SASL/OAUTHBEARER, scope `kafka`) |
| `Keycloak__ServerUrl`, `Keycloak__Realm`, `Keycloak__Authority` | where metadata and keys come from, and the issuer the tokens carry; kept apart because containers reach Keycloak under another address than the browser |
| `Database__Host`, `__Port`, `__Name`, `__User`, `__Password` | PostgreSQL of the app |
| `Basyx__BaseUrl`, `Basyx__ExternalUrl`, `Basyx__UiUrl` | BaSyx in the network, its browser address and the Web UI (the "open in BaSyx" link) |
| `CheckIn__MaxFileBytes`, `CheckIn__Languages` | largest `.aasx` (200 MB), preferred languages (`de,en`) |
| `Graph__*` | class and relation IRIs, defaults in `Server/Domain/Graph/GraphVocabulary.cs` |

Consumer groups and the transactional id are fixed: `app-aasx.usecase`, `app-aasx.graph`,
`app-aasx.ontology`, `app-aasx.access`, `app-aasx.checkin`.
