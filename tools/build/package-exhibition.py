"""Verify, zip and retain the newest exhibition build for its platform."""
import argparse
import importlib.util
import json
import re
import shutil
import sys
import zipfile
from pathlib import Path


ROOT = Path(__file__).resolve().parents[2]
BUILDS = ROOT / "artifacts" / "builds"
module_spec = importlib.util.spec_from_file_location("mac_package", ROOT / "tools" / "package-mac-playtest.py")
mac_package = importlib.util.module_from_spec(module_spec)
sys.dont_write_bytecode = True
module_spec.loader.exec_module(mac_package)


def stage_readme(payload):
    shutil.copy2(ROOT / "docs" / "EXHIBITION_README.txt", payload / "README.txt")
    licenses = payload / "licenses"
    licenses.mkdir(exist_ok=True)
    for path in sorted((ROOT / "docs" / "licenses").glob("*.txt")):
        shutil.copy2(path, licenses / path.name)


def package_windows(payload, output):
    checks = mac_package.check_product_data(payload / "Homecoming_Data")
    mac_package.require((payload / "Homecoming.exe").is_file(), "Missing Windows Player")
    with zipfile.ZipFile(output, "x", zipfile.ZIP_DEFLATED, compresslevel=6) as archive:
        for path in sorted(payload.rglob("*")):
            rel = path.relative_to(payload.parent)
            if path.is_file() and not any(part.endswith("_DoNotShip") for part in rel.parts):
                archive.write(path, rel.as_posix())
    mac_package.verify_zip(output)
    return {**mac_package.zip_evidence(output), **checks}


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("platform", choices=["win", "mac"])
    parser.add_argument("build", type=Path)
    args = parser.parse_args()
    build = args.build.resolve(strict=True)
    parent = BUILDS.resolve(strict=True)
    pattern = re.compile(rf"exhibition-{args.platform}-\d{{8}}-\d{{6}}-\d{{3}}")
    mac_package.require(build.parent == parent and pattern.fullmatch(build.name), "Unexpected exhibition build directory")
    report = json.loads((build / "build.json").read_text(encoding="utf-8"))
    mac_package.require(report["status"] == "Succeeded" and report["exhibition"] and not report["development"]
                        and report["platform"] == args.platform, "Expected a successful exhibition release build")

    mac = args.platform == "mac"
    output = build / ("Homecoming-Exhibition-Mac.zip" if mac else "Homecoming-Exhibition-Windows.zip")
    payload = build if mac else build / "Homecoming-Windows"
    stage_readme(payload)
    result = (mac_package.package if mac else package_windows)(payload, output)
    mac_package.write_result(output, result)

    for old in parent.iterdir():
        if old.name < build.name and pattern.fullmatch(old.name) and old.is_dir():
            mac_package.require(old.resolve(strict=True) == old, f"Refusing to remove linked directory: {old}")
            shutil.rmtree(old)


if __name__ == "__main__":
    main()
