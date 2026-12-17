"""Reproducible entry point for the Volcano/Tornado resource art generator."""
from pathlib import Path
import subprocess

script = Path(__file__).with_suffix(".ps1")
subprocess.run(
    ["powershell", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", str(script)],
    check=True,
)

