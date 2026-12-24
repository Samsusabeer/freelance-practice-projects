
from pathlib import Path
import sys


def resource_root():

    if getattr(sys, "frozen", False):

        bundle = getattr(sys, "_MEIPASS", None)

        if bundle:
            return Path(bundle)

        return Path(sys.executable).resolve().parent

    return Path(__file__).resolve().parent.parent


def resource_file(*parts):

    path = resource_root().joinpath(*parts)

    if not path.is_file():
        raise FileNotFoundError(
            f"Application resource missing: {path}"
        )

    return path
