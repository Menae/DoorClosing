"""Verify, zip and retain the newest exhibition build for its platform."""
import argparse
import importlib.util
import json
import re
import shutil
import stat
import sys
import zipfile
from pathlib import Path


ROOT = Path(__file__).resolve().parents[2]
BUILDS = ROOT / "artifacts" / "builds"
WINDOWS_LAUNCHER = "Start-Exhibition.bat"
MAC_LAUNCHER = "Start-Exhibition.command"
module_spec = importlib.util.spec_from_file_location("mac_package", ROOT / "tools" / "package-mac-playtest.py")
mac_package = importlib.util.module_from_spec(module_spec)
sys.dont_write_bytecode = True
module_spec.loader.exec_module(mac_package)


def stage_distribution_files(payload, launcher):
    shutil.copy2(ROOT / "docs" / "EXHIBITION_README.txt", payload / "README.txt")
    source = ROOT / "docs" / "exhibition" / launcher
    if launcher == WINDOWS_LAUNCHER:
        (payload / launcher).write_bytes(source.read_text(encoding="ascii").replace("\n", "\r\n").encode("ascii"))
    else:
        (payload / launcher).write_bytes(source.read_text(encoding="ascii").encode("ascii"))
    licenses = payload / "licenses"
    licenses.mkdir(exist_ok=True)
    for path in sorted((ROOT / "docs" / "licenses").glob("*.txt")):
        shutil.copy2(path, licenses / path.name)


def stage_share_files(payload):
    shutil.copy2(ROOT / "docs" / "SHARE_README.txt", payload / "遊び方.txt")
    shutil.copytree(ROOT / "docs" / "licenses", payload / "licenses", dirs_exist_ok=True)


def package_windows(payload, output, share=False):
    checks = mac_package.check_product_data(payload / "Homecoming_Data")
    mac_package.require((payload / "Homecoming.exe").is_file(), "Missing Windows Player")
    with zipfile.ZipFile(output, "x", zipfile.ZIP_DEFLATED, compresslevel=6) as archive:
        for path in sorted(payload.rglob("*")):
            rel = path.relative_to(payload.parent)
            if path.is_file() and not any(part.endswith("_DoNotShip") for part in rel.parts):
                archive.write(path, rel.as_posix())
    mac_package.verify_zip(output)
    with zipfile.ZipFile(output) as archive:
        if share:
            files = archive.namelist()
            mac_package.require(all(path.startswith("Homecoming/") for path in files), "Invalid share ZIP root")
            mac_package.require(not any(Path(path).name in {WINDOWS_LAUNCHER, MAC_LAUNCHER, "README.txt"}
                                        for path in files), "Booth files in share ZIP")
            mac_package.require(archive.read("Homecoming/遊び方.txt").startswith(b"\xef\xbb\xbf"),
                                "Share instructions require UTF-8 BOM")
            for source in (ROOT / "docs" / "licenses").iterdir():
                if source.is_file():
                    archive.getinfo("Homecoming/licenses/" + source.name)
            return {**mac_package.zip_evidence(output), **checks}
        archive.getinfo(payload.name + "/" + WINDOWS_LAUNCHER)
    return {**mac_package.zip_evidence(output), **checks, "launcher": WINDOWS_LAUNCHER}


def package_mac(payload, output):
    result = mac_package.package(payload, output, executable_files=(MAC_LAUNCHER,))
    with zipfile.ZipFile(output) as archive:
        entry = archive.getinfo("Homecoming-Mac/" + MAC_LAUNCHER)
        mode = entry.external_attr >> 16
        mac_package.require(entry.create_system == 3 and stat.S_ISREG(mode) and mode & 0o111 == 0o111,
                            "ZIP launcher executable permissions missing")
        mac_package.require(archive.read(entry).startswith(b"#!/bin/bash\n"), "Invalid Mac launcher header")
    return {**result, "launcher": MAC_LAUNCHER, "launcher_mode": oct(mode & 0o777)}


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("platform", choices=["win", "mac", "share-win"])
    parser.add_argument("build", type=Path)
    args = parser.parse_args()
    build = args.build.resolve(strict=True)
    parent = BUILDS.resolve(strict=True)
    share = args.platform == "share-win"
    prefix = "share-win" if share else f"exhibition-{args.platform}"
    pattern = re.compile(rf"{prefix}-\d{{8}}-\d{{6}}-\d{{3}}")
    mac_package.require(build.parent == parent and pattern.fullmatch(build.name), "Unexpected exhibition build directory")
    report = json.loads((build / "build.json").read_text(encoding="utf-8"))
    mac_package.require(report["status"] == "Succeeded" and report["exhibition"] and not report["development"]
                        and report["platform"] == ("win" if share else args.platform), "Expected a successful release build")

    mac = args.platform == "mac"
    if share:
        output = build / "Homecoming-Share-Windows.zip"
        payload = build / "Homecoming"
        stage_share_files(payload)
        result = package_windows(payload, output, share=True)
    else:
        output = build / ("Homecoming-Exhibition-Mac.zip" if mac else "Homecoming-Exhibition-Windows.zip")
        payload = build if mac else build / "Homecoming-Windows"
        stage_distribution_files(payload, MAC_LAUNCHER if mac else WINDOWS_LAUNCHER)
        result = (package_mac if mac else package_windows)(payload, output)
    mac_package.write_result(output, result)

    for old in parent.iterdir():
        if old.name < build.name and pattern.fullmatch(old.name) and old.is_dir():
            mac_package.require(old.resolve(strict=True) == old, f"Refusing to remove linked directory: {old}")
            shutil.rmtree(old)


if __name__ == "__main__":
    main()
