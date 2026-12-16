"""Runs HST Imager's read-only "list" command and returns what it printed."""
import subprocess
import sys
from pathlib import Path


def app_folder():
    # When packaged with PyInstaller, the app's files are unpacked to sys._MEIPASS;
    # otherwise they are next to this file.
    return Path(getattr(sys, "_MEIPASS", Path(__file__).parent))


def exe_path():
    # HST Imager is expected in a tools/hst-imager folder next to the app.
    # While developing, the shared trials/tools folder is used instead.
    name = "hst.imager.exe" if sys.platform == "win32" else "hst.imager"
    for folder in (app_folder() / "tools" / "hst-imager", app_folder().parent / "tools" / "hst-imager"):
        if (folder / name).exists():
            return folder / name
    return app_folder() / "tools" / "hst-imager" / name


def list_disks():
    exe = exe_path()
    if not exe.exists():
        return f"HST Imager not found at {exe}\nSee trials/README.md for how to add it."
    try:
        result = subprocess.run([str(exe), "list"], cwd=exe.parent, capture_output=True,
                                text=True, encoding="utf-8", errors="replace", timeout=60,
                                creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0))
        return result.stdout + result.stderr
    except Exception as error:
        return f"Could not run HST Imager: {error}"
