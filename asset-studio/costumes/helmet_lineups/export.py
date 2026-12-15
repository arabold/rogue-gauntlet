"""Stage and install the individually editable Ironward and Veilguard recipes."""

import argparse
import json
from pathlib import Path
import sys

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parents[1]))

from core import blender
from core.wearables import ROOT, link_shared_atlas


def main():
    manifests = {p.parent.name: p for p in sorted(HERE.glob("*/wearable.json"))}
    for manifest in list(manifests.values()):
        for variant in json.loads(manifest.read_text()).get("variants", {}):
            if variant in manifests:
                raise ValueError(f"Duplicate helmet recipe {variant}")
            manifests[variant] = manifest
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "recipe", choices=["all", "hoods", "metals", *manifests], help="Helmet recipe to export"
    )
    parser.add_argument("workdir", type=Path, help="Staging directory")
    parser.add_argument("--model", action="store_true", help="Rebuild editable sources in staging")
    parser.add_argument("--install", action="store_true", help="Install the game GLBs")
    args = parser.parse_args()
    workdir = args.workdir.resolve()
    keys = list(manifests) if args.recipe == "all" else [args.recipe]
    if args.recipe == "hoods":
        keys = [
            key
            for key, manifest in manifests.items()
            if manifest.parent.name in ("emberfall_hood", "tideveil_hood")
        ]

    if args.recipe == "metals":
        keys = [
            key
            for key, manifest in manifests.items()
            if key != manifest.parent.name and manifest.parent.name.startswith("ironward_")
        ]

    recipes = []
    for key in keys:
        manifest = manifests[key]
        recipe = json.loads(manifest.read_text())
        source = manifest.parent / recipe["source"]
        output = workdir / key
        output.mkdir(parents=True, exist_ok=True)
        recipes.append(
            {
                "key": key,
                "source": str(source),
                "output": str(output),
                "base": manifest.parent.name,
                "studio_only": recipe.get("studio_only", False),
                "swatch": recipe.get("variants", {}).get(key),
                "exports": {
                    name: str(Path(dest).with_name(key + ".glb")) if key != manifest.parent.name else dest
                    for name, dest in recipe["exports"].items()
                },
            }
        )
    blender.run({"recipes": recipes, "model": args.model}, workdir, script=HERE / "source.py")
    if args.install:
        for recipe in recipes:
            if recipe["studio_only"]:
                print(f"Studio only, skipped installation of {recipe['key']}")
                continue
            for name, destination in recipe["exports"].items():
                link_shared_atlas(Path(recipe["output"]) / name, ROOT / destination)
    print(workdir)


if __name__ == "__main__":
    main()
