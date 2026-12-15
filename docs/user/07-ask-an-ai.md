# Ask an AI about AAS

An AI client connected to gaeco-mcp and the two aas-mcp-servers of the package can answer questions
such as "Which elements in building A have an AAS?" (gaeco-mcp: class `AAS Resource`, relation
`is about`) or "What maintenance information does the door closer in room 1.12 have?" (gaeco-mcp finds
the AAS id, the aas-mcp-servers read nameplate and documents from BaSyx). The aas-mcp-servers only read;
their addresses are `https://aas-mcp.DOMAIN/mcp` and `https://submodel-mcp.DOMAIN/mcp`, locally
`http://localhost:8095/mcp` and `http://localhost:8096/mcp`. The client signs the user in through the
gaeco Keycloak on first use.
