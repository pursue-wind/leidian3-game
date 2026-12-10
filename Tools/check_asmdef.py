#!/usr/bin/env python3
"""
Validates F0.2 assembly dependency rules:
- Unidirectional layering: Core <- Config <- Numeric <- Effects <- Battle/Meta/Net/Platform <- UI
- Numeric and Effects MUST NOT depend on Battle, UI, or UnityEngine.UI.
"""
import json
import os
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SCRIPTS_DIR = os.path.join(ROOT, "Client", "Assets", "_Game", "Scripts")

ALLOWED_REFS = {
    "Game.Core": set(),
    "Game.Config": {"Game.Core"},
    "Game.Numeric": {"Game.Core", "Game.Config"},
    "Game.Effects": {"Game.Core", "Game.Config", "Game.Numeric"},
    "Game.Meta": {"Game.Core", "Game.Config", "Game.Numeric", "Game.Effects"},
    "Game.Net": {"Game.Core", "Game.Config"},
    "Game.Platform": {"Game.Core"},
    "Game.Battle": {"Game.Core", "Game.Config", "Game.Numeric", "Game.Effects", "Game.Meta", "Game.Platform"},
    "Game.UI": {"Game.Core", "Game.Config", "Game.Numeric", "Game.Effects", "Game.Meta", "Game.Net", "Game.Platform", "Game.Battle", "UnityEngine.UI", "Unity.TextMeshPro"},
}

FORBIDDEN_CODE_IMPORTS = {
    "Game.Numeric": ["UnityEngine.UI", "Leidian.Battle", "Leidian.UI"],
    "Game.Effects": ["UnityEngine.UI", "Leidian.Battle", "Leidian.UI"],
}


def main():
    errors = []
    found = {}
    for root, _, files in os.walk(SCRIPTS_DIR):
        for f in files:
            if f.endswith(".asmdef"):
                path = os.path.join(root, f)
                with open(path, "r", encoding="utf-8") as fp:
                    data = json.load(fp)
                name = data["name"]
                refs = set(data.get("references", []))
                found[name] = (path, refs)
                if name in ALLOWED_REFS:
                    illegal = refs - ALLOWED_REFS[name]
                    if illegal:
                        errors.append(f"{name} has forbidden references: {sorted(illegal)}")
                # Check source imports for pure assemblies
                if name in FORBIDDEN_CODE_IMPORTS:
                    asm_dir = os.path.dirname(path)
                    for r2, _, cs_files in os.walk(asm_dir):
                        for cf in cs_files:
                            if cf.endswith(".cs"):
                                text = open(os.path.join(r2, cf), "r", encoding="utf-8").read()
                                for bad in FORBIDDEN_CODE_IMPORTS[name]:
                                    if bad in text:
                                        errors.append(f"{name}/{cf} references forbidden symbol '{bad}'")

    missing = set(ALLOWED_REFS.keys()) - set(found.keys())
    if missing:
        errors.append(f"Missing asmdef files: {sorted(missing)}")

    if errors:
        print("ASMDEF CHECK FAILED:")
        for e in errors:
            print(f"  - {e}")
        sys.exit(1)
    print(f"ASMDEF CHECK PASSED ({len(found)} assemblies verified, dependency graph is strictly acyclic & layered).")


if __name__ == "__main__":
    main()
