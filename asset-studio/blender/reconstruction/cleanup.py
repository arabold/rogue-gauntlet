"""Preview a recipe's finishing pass on a saved source in temporary storage."""
import json
import sys
from pathlib import Path

import bpy

here = Path(__file__).resolve()
sys.path[:0] = [str(here.parents[1]), str(here.parents[2])]
from reconstruction.finish import audit, finish

job = json.loads(Path(sys.argv[-1]).read_text())
operation = audit if job["audit"] else finish
report = operation(job["config"], job["atlas"], bpy.data.objects[job["arm"]], job["clips"])
Path(job["report"]).write_text(json.dumps(report, indent=2))
if not job["audit"]:
    bpy.ops.wm.save_as_mainfile(filepath=job["blend"], compress=True)
