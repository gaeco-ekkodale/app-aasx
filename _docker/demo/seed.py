# Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
#
# This file is part of the gaeco platform system.
#
# Use of this file is governed by the terms of the license
# in LICENSE.md at the root of this repository.
# Unauthorized copying, modification, distribution, or use of this file,
# via any medium, is strictly prohibited except as expressly permitted
# under that license.

"""Demo data of AASX: three asset administration shells checked in at elements of ekkodale Headquarter.

Runs through start.bat demo (or start-all.bat) after the core demo seed, see the developer docs
"Demo data of an app".

1. Gives the group Admin write rights on mont:AASResource in the demo use case (aasx-accessrights.json),
   unless it has them, and waits until AASX lets the admin check in.
2. Checks in each package of PACKAGES at the HQ element with its IFC GlobalId, unless the element already
   carries that AAS, and waits until the link is in the graph.

The packages hold fictitious data (synthetic_*) or the public IDTA example (CC BY 4.0).
"""
import json
import os
from pathlib import Path
from urllib.parse import quote, urlencode

os.environ.setdefault("KEYCLOAK_CLIENT_ID", "app-aasx")
import gaeco_demo as g  # noqa: E402

HERE = Path(__file__).resolve().parent
AASX = os.environ.get("AASX_URL", "http://aasx-server").rstrip("/")
BUILDING = "ekkodale Headquarter"

# (file, AAS id inside the file, IFC GlobalId of the HQ element, what the element is)
PACKAGES = [
    ("synthetic_door_closer_TS4000.aasx", "https://example.com/aas/gaeco-test/door-closer/TS4000/SN-DC-000123",
     "2q4nLJ1rb158REUD0Q0Dq7", "door"),
    ("synthetic_luminaire_LP625.aasx", "https://example.com/aas/gaeco-test/luminaire/LP625/SN-LU-004711",
     "2INBV3WN9AfByYpH9I8luh", "ceiling slab"),
    ("IDTA_02004-2-0_Example_HandoverDocumentation.aasx", "https://admin-shell.io/idta/aas/HandoverDocumentation/2/0",
     "3ZLJN37iz6fg7jhk10WbJ6", "window"),
]


def api(path, use_case, **query):
    return f"{AASX}/api/{path}?" + urlencode({"useCase": use_case, **query})


def wait_for_check_in(admin, use_case):
    """Waits until AASX knows the use case's rights and lets the admin check in."""
    def attempt():
        status, setup = g.call("GET", api("setup", use_case), admin.get())
        if status != 200:
            return "wait", f"GET /api/setup: HTTP {status} {g.short(setup)}"
        if setup["useCase"]["state"] != "ok":
            return "wait", f"use case state {setup['useCase']['state']}"
        if not setup["user"]["canCheckIn"]:
            return "wait", "; ".join(setup["user"]["missing"])
        return True

    g.wait_until("AASX to allow the check-in", attempt)


def find_element(admin, use_case, building, global_id):
    def attempt():
        status, hits = g.call("GET", api("elements/search", use_case, buildingId=building, q=global_id, limit=5),
                              admin.get())
        if status != 200:
            return "wait", f"GET /api/elements/search: HTTP {status} {g.short(hits)}"
        return next((h for h in hits if h.get("ifcGlobalId") == global_id), None) or ("wait", "not in AASX yet")

    return g.wait_until(f"the element {global_id}", attempt)


def linked_aas_ids(admin, use_case, element_id):
    status, view = g.call("GET", api(f"elements/{element_id}/aas", use_case), admin.get())
    if status != 200:
        raise SystemExit(f"ERROR: GET /api/elements/{element_id}/aas answered HTTP {status}: {g.short(view)}")
    return {link["aasId"] for link in view["links"] if not link.get("removalPending")}


def main():
    admin = g.Admin(["core-use-case", "core-access", "core-instance", "app-aasx"])
    use_case = g.use_case_id(admin)
    building = g.find_node(admin, use_case, BUILDING, "Building")
    g.wait_for_http("the AASX server", f"{AASX}/health")

    g.log(f"Rights of the group {g.ADMIN_GROUP} on AAS Resource:")
    g.import_rights(admin, use_case, json.loads((HERE / "aasx-accessrights.json").read_text(encoding="utf-8")))
    wait_for_check_in(admin, use_case)

    for file_name, aas_id, global_id, what in PACKAGES:
        element = find_element(admin, use_case, building["id"], global_id)
        label = f"{file_name} at the {what} '{element['name']}'"
        if aas_id in linked_aas_ids(admin, use_case, element["id"]):
            g.log(f"  {label}: there")
            continue
        status, result = g.send_files("POST", api(f"elements/{quote(element['id'], safe='')}/aasx", use_case),
                                      [("file", HERE / file_name)], admin.get())
        if status != 200:
            raise SystemExit(f"ERROR: the check-in of {file_name} failed with HTTP {status}: {g.short(result)}")
        g.wait_until(f"the link of {file_name} in the graph",
                     lambda: True if aas_id in linked_aas_ids(admin, use_case, element["id"]) else None)
        g.log(f"  {label}: {result['status']}")

    g.log(f"Demo data of AASX in '{g.USE_CASE}' for {building['name']}: {len(PACKAGES)} AAS.")


if __name__ == "__main__":
    main()
