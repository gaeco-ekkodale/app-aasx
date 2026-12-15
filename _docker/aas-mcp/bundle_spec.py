# Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
#
# This file is part of the gaeco platform system.
#
# Use of this file is governed by the terms of the license
# in LICENSE.md at the root of this repository.
# Unauthorized copying, modification, distribution, or use of this file,
# via any medium, is strictly prohibited except as expressly permitted
# under that license.

"""Bundles an OpenAPI document that $refs other files into one self-contained file.

The IDTA service specifications (admin-shell-io/aas-specs-api) reference their schemas in
../Part1-MetaModel-Schemas/openapi.yaml and ../Part2-API-Schemas/openapi.yaml. The SAP
aas-mcp-server only resolves local refs (#/components/...), so every external component is
copied into the bundle's own components and the ref rewritten to point there.

Usage: python bundle_spec.py <input.yaml> <output.yaml>
"""

import copy
import os
import sys

import yaml


class Bundler:
    def __init__(self, root_path):
        self.root_path = os.path.abspath(root_path)
        self.docs = {}
        self.root = self.load(self.root_path)
        self.components = self.root.setdefault("components", {})
        # (file, pointer) -> local ref of the imported copy
        self.imported = {}

    def load(self, path):
        if path not in self.docs:
            with open(path, encoding="utf-8") as f:
                self.docs[path] = yaml.safe_load(f)
        return self.docs[path]

    @staticmethod
    def resolve_pointer(doc, pointer):
        node = doc
        for part in [p for p in pointer.split("/") if p]:
            part = part.replace("~1", "/").replace("~0", "~")
            node = node[part]
        return node

    def local_name(self, kind, name, content, source):
        """A free name in components/<kind>; reuses an equal existing entry."""
        bucket = self.components.setdefault(kind, {})
        if name not in bucket:
            return name
        candidate = f"{name}_{os.path.basename(os.path.dirname(source)).split('-')[0]}"
        i = 2
        while candidate in bucket:
            candidate = f"{name}_{i}"
            i += 1
        return candidate

    def rewrite_ref(self, ref, current_file):
        file_part, _, pointer = ref.partition("#")
        target_file = (
            current_file if not file_part else os.path.normpath(os.path.join(os.path.dirname(current_file), file_part))
        )
        if target_file == self.root_path:
            return "#" + pointer
        key = (target_file, pointer)
        if key in self.imported:
            return self.imported[key]
        parts = [p for p in pointer.split("/") if p]
        doc = self.load(target_file)
        if len(parts) == 3 and parts[0] == "components":
            kind, name = parts[1], parts[2]
            content = copy.deepcopy(self.resolve_pointer(doc, pointer))
            local = self.local_name(kind, name, content, target_file)
            ref_local = f"#/components/{kind}/{local}"
            # Register before walking: the schemas are recursive (SubmodelElement <-> Entity).
            self.imported[key] = ref_local
            self.components[kind][local] = None
            self.components[kind][local] = self.walk(content, target_file)
            return ref_local
        raise ValueError(f"Unsupported external ref {ref} (only #/components/<kind>/<name>)")

    def walk(self, node, current_file):
        if isinstance(node, dict):
            out = {}
            for k, v in node.items():
                if k == "$ref" and isinstance(v, str):
                    out[k] = self.rewrite_ref(v, current_file)
                else:
                    out[k] = self.walk(v, current_file)
            return out
        if isinstance(node, list):
            return [self.walk(v, current_file) for v in node]
        return node

    def bundle(self):
        # Root-level refs that are local stay as they are; only the walk rewrites external ones.
        body = {k: v for k, v in self.root.items() if k != "components"}
        own_components = self.root.get("components", {})
        bundled = self.walk(body, self.root_path)
        for kind, entries in list(own_components.items()):
            for name, value in list((entries or {}).items()):
                if (self.root_path, f"/components/{kind}/{name}") in self.imported:
                    continue
                self.components[kind][name] = self.walk(value, self.root_path)
        bundled["components"] = self.components
        return bundled


def main():
    if len(sys.argv) != 3:
        sys.exit(__doc__)
    result = Bundler(sys.argv[1]).bundle()
    left = [r for r in _refs(result) if not r.startswith("#")]
    if left:
        sys.exit(f"external refs left: {left[:5]}")
    with open(sys.argv[2], "w", encoding="utf-8") as f:
        yaml.safe_dump(result, f, sort_keys=False, allow_unicode=True, width=1000)
    print(f"bundled {sys.argv[1]} -> {sys.argv[2]}: {len(result.get('paths', {}))} paths, "
          f"{sum(len(v) for v in result['components'].values())} components")


def _refs(node):
    if isinstance(node, dict):
        for k, v in node.items():
            if k == "$ref" and isinstance(v, str):
                yield v
            else:
                yield from _refs(v)
    elif isinstance(node, list):
        for v in node:
            yield from _refs(v)


if __name__ == "__main__":
    main()
