"""Export this wearable from its saved Blender source."""

from pathlib import Path
import sys


HERE = Path(__file__).resolve()
sys.path.insert(0, str(HERE.parents[2]))

from core.wearables import main


if __name__ == "__main__":
    main(HERE)
