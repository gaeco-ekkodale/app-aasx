# Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
#
# This file is part of the gaeco platform system.
#
# Use of this file is governed by the terms of the license
# in LICENSE.md at the root of this repository.
# Unauthorized copying, modification, distribution, or use of this file,
# via any medium, is strictly prohibited except as expressly permitted
# under that license.

"""Sets up the two Keycloak clients of the AASX side services in a realm. Idempotent.

Run: python -I tools/setup_keycloak.py [options]   (stdlib only)

The platform creates the client app-aasx from the labels of the package (roles user and admin;
the group Admin gets both). BaSyx accepts tokens with the audience app-aasx: "user" reads, "admin"
may do everything. The labels cannot declare the clients of the side services (a public client, and
redirect URIs of the MCP servers), so this script creates them:
- app-aasx-basyx-ui   public client of the BaSyx Web UI: authorization code flow with PKCE (S256) and an
                  audience mapper for app-aasx, so BaSyx can tell "no role" (403) from "no token".
- app-aasx-mcp        confidential client (standard flow) the aas-mcp-servers sign their MCP clients in
                  with (FastMCP OIDCProxy, redirect <MCP URL>/auth/callback), with an audience mapper
                  for app-aasx: the user's token is forwarded to BaSyx, so the user's own role counts.
Which users hold the roles of app-aasx is decided in gaeco's access management, not here. Only the
service account of app-aasx gets the role admin: the AASX server deletes a removed AAS in BaSyx after
the router has applied the removal, outside any user request.

Local defaults: Keycloak http://localhost:9345, admin/admin, realm gaeco, BaSyx UI
http://localhost:3011, aas-mcp http://localhost:8095 and :8096 and the MCP secret of
_docker/.env.example. For another environment pass --keycloak, --admin-password, --ui-url,
--mcp-url and the secret of the deployment.
"""
import argparse
import json
import os
import urllib.error
import urllib.parse
import urllib.request


def parse_args():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--keycloak", default=os.environ.get("KEYCLOAK_URL", "http://localhost:9345"), help="Keycloak base URL")
    p.add_argument("--realm", default=os.environ.get("KEYCLOAK_REALM", "gaeco"))
    p.add_argument("--admin-user", default=os.environ.get("KEYCLOAK_ADMIN", "admin"), help="admin of the master realm")
    p.add_argument("--admin-password", default=os.environ.get("KEYCLOAK_ADMIN_PASSWORD", "admin"))
    p.add_argument("--ui-url", action="append", help="BaSyx Web UI origin, repeatable (default http://localhost:3011)")
    p.add_argument("--app-client", default="app-aasx", help="client of the AASX app, created by the platform")
    p.add_argument("--ui-client", default="app-aasx-basyx-ui")
    p.add_argument("--mcp-client", default="app-aasx-mcp")
    p.add_argument("--mcp-secret", default=os.environ.get("AASX_MCP_CLIENT_SECRET", "aasx-mcp-local-secret"))
    p.add_argument("--mcp-url", action="append",
                   help="public URL of an aas-mcp-server instance, repeatable (default http://localhost:8095 and :8096)")
    args = p.parse_args()
    args.ui_url = [u.rstrip("/") for u in (args.ui_url or ["http://localhost:3011"])]
    args.mcp_url = [u.rstrip("/") for u in (args.mcp_url or ["http://localhost:8095", "http://localhost:8096"])]
    return args


class Keycloak:
    def __init__(self, base, realm, user, password):
        self.base, self.realm = base.rstrip("/"), realm
        form = urllib.parse.urlencode({"client_id": "admin-cli", "grant_type": "password",
                                       "username": user, "password": password}).encode()
        with urllib.request.urlopen(f"{self.base}/realms/master/protocol/openid-connect/token", form) as r:
            self.token = json.load(r)["access_token"]

    def call(self, method, path, body=None):
        data = json.dumps(body).encode() if body is not None else None
        req = urllib.request.Request(f"{self.base}/admin/realms/{self.realm}{path}", data, method=method,
                                     headers={"Authorization": f"Bearer {self.token}", "Content-Type": "application/json"})
        try:
            with urllib.request.urlopen(req) as r:
                raw = r.read()
                return json.loads(raw) if raw else None
        except urllib.error.HTTPError as e:
            raise SystemExit(f"{method} {path}: HTTP {e.code} {e.read().decode(errors='replace')[:300]}")

    def client(self, client_id):
        found = self.call("GET", f"/clients?clientId={urllib.parse.quote(client_id)}")
        return found[0] if found else None

    def upsert_client(self, rep):
        existing = self.client(rep["clientId"])
        if existing:
            self.call("PUT", f"/clients/{existing['id']}", {**existing, **rep})
            print(f"client {rep['clientId']}: updated")
        else:
            self.call("POST", "/clients", rep)
            print(f"client {rep['clientId']}: created")
        return self.client(rep["clientId"])

    def ensure_mapper(self, client, rep):
        mappers = self.call("GET", f"/clients/{client['id']}/protocol-mappers/models")
        existing = next((m for m in mappers if m["name"] == rep["name"]), None)
        if existing:
            self.call("PUT", f"/clients/{client['id']}/protocol-mappers/models/{existing['id']}", {**existing, **rep})
        else:
            self.call("POST", f"/clients/{client['id']}/protocol-mappers/models", rep)
        print(f"mapper {client['clientId']}/{rep['name']}: ok")

    def ensure_service_account_role(self, client, role_name):
        user = self.call("GET", f"/clients/{client['id']}/service-account-user")
        path = f"/users/{user['id']}/role-mappings/clients/{client['id']}"
        if not any(r["name"] == role_name for r in self.call("GET", path)):
            role = self.call("GET", f"/clients/{client['id']}/roles/{urllib.parse.quote(role_name)}")
            self.call("POST", path, [role])
        print(f"service account {client['clientId']}: role {role_name}")


def main():
    a = parse_args()
    kc = Keycloak(a.keycloak, a.realm, a.admin_user, a.admin_password)
    app = kc.client(a.app_client)
    if not app:
        raise SystemExit(f"client {a.app_client} is missing: install the AASX package first (the platform creates it).")
    kc.ensure_service_account_role(app, "admin")

    ui = kc.upsert_client({
        "clientId": a.ui_client, "name": "AASX BaSyx Web UI", "enabled": True, "protocol": "openid-connect",
        "description": "BaSyx Web UI of the AASX app (authorization code + PKCE).",
        "publicClient": True, "standardFlowEnabled": True, "implicitFlowEnabled": False,
        "directAccessGrantsEnabled": False, "serviceAccountsEnabled": False, "frontchannelLogout": True,
        "redirectUris": [f"{u}/*" for u in a.ui_url], "webOrigins": list(a.ui_url),
        "attributes": {"pkce.code.challenge.method": "S256", "post.logout.redirect.uris": "##".join(f"{u}/*" for u in a.ui_url)}})
    audience = {
        "name": f"audience {a.app_client}", "protocol": "openid-connect", "protocolMapper": "oidc-audience-mapper",
        "config": {"included.client.audience": a.app_client, "access.token.claim": "true", "id.token.claim": "false"}}
    kc.ensure_mapper(ui, audience)

    # Login client of the aas-mcp-servers, without service account: BaSyx gets the token of the
    # signed-in user. The MCP clients register at the servers themselves (DCR of the
    # OIDCProxy), so Keycloak only knows the servers' callbacks.
    mcp = kc.upsert_client({
        "clientId": a.mcp_client, "name": "AASX aas-mcp-server", "enabled": True, "protocol": "openid-connect",
        "description": "Sign-in of the SAP aas-mcp-server instances of the AASX app (FastMCP OIDCProxy).",
        "publicClient": False, "clientAuthenticatorType": "client-secret", "secret": a.mcp_secret,
        "standardFlowEnabled": True, "implicitFlowEnabled": False, "directAccessGrantsEnabled": False,
        "serviceAccountsEnabled": False, "frontchannelLogout": True,
        "redirectUris": [f"{u}/auth/callback" for u in a.mcp_url],
        "attributes": {"pkce.code.challenge.method": "S256"}})
    kc.ensure_mapper(mcp, audience)

    print("done")


if __name__ == "__main__":
    main()
