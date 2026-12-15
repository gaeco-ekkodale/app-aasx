# Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
#
# This file is part of the gaeco platform system.
#
# Use of this file is governed by the terms of the license
# in LICENSE.md at the root of this repository.
# Unauthorized copying, modification, distribution, or use of this file,
# via any medium, is strictly prohibited except as expressly permitted
# under that license.

# SAP aas-mcp-server (https://github.com/SAP/aas-mcp-server), built from a pinned commit, with the
# curated config and the OpenAPI specs baked in - so the deployment package needs no bind mounts.
# One image, two containers: AAS_COMPONENT selects aas-repo or submodel-repo at runtime.
#
#   docker build -t aasx-aas-mcp:dev _docker/aas-mcp
#
# Bump the pins together and re-check config.yaml (operationIds, paths) after a bump.

# -- sources -----------------------------------------------------------------------------------
FROM python:3.15-slim AS sources

# SAP/aas-mcp-server v0.5.0
ARG AAS_MCP_REPO=https://github.com/SAP/aas-mcp-server.git
ARG AAS_MCP_COMMIT=ea0ea7ba9dd9cb8190dddf48990a7606d4fa1b70
# admin-shell-io/aas-specs-api v3.2.1 (IDTA Part 2 API, official OpenAPI)
ARG IDTA_SPECS_REPO=https://github.com/admin-shell-io/aas-specs-api.git
ARG IDTA_SPECS_COMMIT=4d460180f401fb1f6d2d14e353a1a1e09c6d648d
# eclipse-basyx/basyx-go-components v1.1.7 (= eclipsebasyx/aasenvironment-go:1.1.7)
ARG BASYX_GO_COMMIT=dceb1053bf9e2d3d293feed51b5d8564bbbf4f29
ARG BASYX_GO_SPEC_URL=https://raw.githubusercontent.com/eclipse-basyx/basyx-go-components/${BASYX_GO_COMMIT}/cmd/aasenvironmentservice/openapi.yaml

# hadolint ignore=DL3008
RUN apt-get update && apt-get install -y --no-install-recommends git ca-certificates curl \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /src
RUN git init -q aas-mcp-server && cd aas-mcp-server \
    && git fetch -q --depth 1 "${AAS_MCP_REPO}" "${AAS_MCP_COMMIT}" && git checkout -q FETCH_HEAD \
    && cd .. && git init -q aas-specs-api && cd aas-specs-api \
    && git fetch -q --depth 1 "${IDTA_SPECS_REPO}" "${IDTA_SPECS_COMMIT}" && git checkout -q FETCH_HEAD

RUN pip install --no-cache-dir "pyyaml>=6,<7"
COPY bundle_spec.py /tools/bundle_spec.py
RUN mkdir -p /out/specs \
    && python -I /tools/bundle_spec.py aas-specs-api/AssetAdministrationShellRepositoryServiceSpecification/V3.2_SSP-002.yaml \
         /out/specs/idta-aas-repository-v3.2-ssp002.yaml \
    && python -I /tools/bundle_spec.py aas-specs-api/SubmodelRepositoryServiceSpecification/V3.2_SSP-002.yaml \
         /out/specs/idta-submodel-repository-v3.2-ssp002.yaml \
    && curl -fsSL "${BASYX_GO_SPEC_URL}" -o /out/specs/basyx-go-aasenvironment-v1.1.7.yaml

# -- runtime (mirrors the upstream Dockerfile) --------------------------------------------------
FROM python:3.15-slim

WORKDIR /app

COPY --from=sources /src/aas-mcp-server/pyproject.toml /src/aas-mcp-server/README.md /app/
COPY --from=sources /src/aas-mcp-server/src /app/src
# Extra "postgresql": the OAuth session store (OAUTH_SESSION_STORE_URL=postgresql://...).
RUN pip install --no-cache-dir ".[postgresql]" \
    && groupadd --gid 1000 appuser \
    && useradd --uid 1000 --gid 1000 --no-create-home --shell /bin/false appuser

COPY --from=sources /out/specs /app/config/specs
COPY config.yaml /app/config/config.yaml

LABEL org.opencontainers.image.source="https://github.com/SAP/aas-mcp-server" \
      org.opencontainers.image.licenses="Apache-2.0" \
      org.opencontainers.image.description="SAP aas-mcp-server v0.5.0, read-only, curated for the gaeco AASX BaSyx environment"

USER appuser

ENV PYTHONUNBUFFERED=1 \
    CONFIG_PATH=/app/config/config.yaml \
    AAS_COMPONENT=aas-repo \
    MCP_TRANSPORT=streamable-http \
    MCP_HOST=0.0.0.0 \
    MCP_PORT=8000 \
    LOG_LEVEL=INFO

EXPOSE 8000

# AAS_BASE_URL must be set at runtime (http://aasx-basyx:8082 in the compose project).
CMD ["sh", "-c", "exec aas-mcp-server --component \"${AAS_COMPONENT}\" --base-url \"${AAS_BASE_URL}\" --config \"${CONFIG_PATH}\""]
