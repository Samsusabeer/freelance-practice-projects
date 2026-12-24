
from contextlib import contextmanager
from pathlib import Path
import tempfile
import os


@contextmanager
def safe_export_path(destination):

    destination = Path(destination)

    if destination.exists():
        raise FileExistsError(
            f"Existing file protected: {destination}"
        )

    destination.parent.mkdir(
        parents=True, exist_ok=True
    )

    fd, name = tempfile.mkstemp(
        prefix=".smart_sales_",
        suffix=destination.suffix,
        dir=destination.parent
    )

    os.close(fd)

    temporary = Path(name)

    try:

        yield temporary

        if temporary.stat().st_size == 0:
            raise IOError("Export produced an empty file.")

        # Windows rename does not overwrite existing files.
        if os.name == "nt":
            os.rename(temporary, destination)
        else:
            os.link(temporary, destination)

    finally:

        temporary.unlink(missing_ok=True)
