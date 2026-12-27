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
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "recipe", choices=["all", *manifests], help="Helmet recipe to export"
    )
    parser.add_argument("workdir", type=Path, help="Staging directory")
    parser.add_argument("--model", action="store_true", help="Rebuild editable sources in staging")
    parser.add_argument("--install", action="store_true", help="Install the game GLBs")
    args = parser.parse_args()
    workdir = args.workdir.resolve()
    keys = list(manifests) if args.recipe == "all" else [args.recipe]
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
                "studio_only": recipe.get("studio_only", False),
                "exports": recipe["exports"],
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
