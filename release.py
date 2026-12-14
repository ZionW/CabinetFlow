from pathlib import Path
import os
import re
import subprocess
import xml.etree.ElementTree as ET
from zipfile import ZipFile, ZIP_DEFLATED

root = Path(__file__).resolve().parent
os.chdir(root)
subprocess.run(["python3", "build-studio.py"], check=True)
subprocess.run(["dotnet", "run", "--project", "tests/PlannerTests.csproj", "-c", "Release",
                "-p:NuGetAudit=false", "-p:UseSharedCompilation=false"], check=True)
version = ET.parse("src/CabinetFlow.csproj").findtext(".//Version")
target = Path(f"CFStudio-{version}.zip")
stage = target.with_suffix(".zip.partial")
files = ["Studio.md", "load-studio.py", "CreateDemo.py", "build-studio.py", "release.py",
         "dist/CFStudio.rhp", "dist/CFStudio-Sample.ifc", "dist/CFStudio-Models.3dm",
         "dist/Studio-Schedule.csv", "tests/Program.cs", "tests/PlannerTests.csproj"]
for pattern in ["src/*.cs", "src/*.csproj", "dist/Wardrobe-*.csv"]:
    files.extend(root_path.as_posix() for root_path in Path(".").glob(pattern))
with ZipFile(stage, "w", ZIP_DEFLATED) as archive:
    for path in files:
        archive.write(path)
with ZipFile(stage) as archive:
    if archive.testzip() or set(archive.namelist()) != set(files):
        raise RuntimeError("壓縮包驗證失敗")
stage.replace(target)
releases = []
for path in root.glob("*.zip"):
    match = re.fullmatch(r"(?:CFStudio|CabinetFlow)-(\d+\.\d+\.\d+)\.zip", path.name)
    if match and not path.is_symlink():
        releases.append((tuple(map(int, match[1].split("."))), path))
ordered = sorted(releases, reverse=True)
for _, path in ordered[:1]:
    with ZipFile(path) as archive:
        if archive.testzip():
            raise RuntimeError(f"{path.name} 損壞，停止清理")
for _, path in ordered[1:]:
    path.unlink()
print([p.name for _, p in ordered[:1]])
