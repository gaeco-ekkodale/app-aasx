# AASX for developers

AASX is one gaeco app with the identity `app-aasx`: a .NET server, two frontends from one client image
(the app "AAS Check-in" and the viewer "AAS") and an Eclipse BaSyx AAS Environment, in one package. The
AAS content stays in BaSyx; the graph holds only the link to the element.

1. [Architecture](01-architecture.md): components, data flow, check-in, removal, aas-mcp-server, client
2. [Interfaces](02-interfaces.md): REST API, progress hub, inbox, topics read, rights, BaSyx access
3. [Data model](03-data-model.md): the link in the graph, the model files, the database tables
4. [Configuration](04-configuration.md): package variables and server settings
5. [Development](05-development.md): server and client alone, tests, test data, tools, troubleshooting
