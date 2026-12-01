"""Package a Unity macOS build and verify the universal Player and ZIP modes."""
import argparse
import hashlib
import json
import plistlib
import shutil
import stat
import struct
import zipfile
from pathlib import Path


def require(condition, message):
    if not condition:
        raise ValueError(message)


def architectures(data):
    formats = {
        b"\xca\xfe\xba\xbe": (">", 20),
        b"\xca\xfe\xba\xbf": (">", 32),
        b"\xbe\xba\xfe\xca": ("<", 20),
        b"\xbf\xba\xfe\xca": ("<", 32),
    }
    if data[:4] in formats:
        endian, size = formats[data[:4]]
        count = struct.unpack_from(endian + "I", data, 4)[0]
        # Java class files share the fat magic and cannot have a valid fat table here.
        if count < 1 or 8 + count * size > len(data):
            return set()
        return {struct.unpack_from(endian + "I", data, 8 + size * i)[0] for i in range(count)}
    if data[:4] in {b"\xce\xfa\xed\xfe", b"\xcf\xfa\xed\xfe"}:
        return {struct.unpack_from("<I", data, 4)[0]}
    if data[:4] in {b"\xfe\xed\xfa\xce", b"\xfe\xed\xfa\xcf"}:
        return {struct.unpack_from(">I", data, 4)[0]}
    return set()


def check_product_data(data):
    names = json.loads((data / "ScriptingAssemblies.json").read_text(encoding="utf-8"))["names"]
    managed = set(path.name for path in (data / "Managed").glob("*.dll"))
    all_names = set(names) | managed
    require("Assembly-CSharp.dll" in names and "Assembly-CSharp.dll" in managed, "Missing product assembly")
    require((data / "level0").is_file(), "Missing Homecoming scene")
    require(not any("Test" in name or "Editor" in name for name in all_names), "Editor or test assemblies included")
    require(not any("MCP" in name and name != "MCPForUnity.Runtime.dll" for name in all_names), "Editor MCP included")
    require(not any("PerformanceTest" in path.name for path in data.rglob("*")), "Test metadata included")
    product = (data / "Managed" / "Assembly-CSharp.dll").read_bytes()
    for name in (b"VisualBenchmark", b"TestSaveDirectory", b"IgnoreFocusForTests", b"ResetExhibitionSettingsForTests",
                 b"TestExhibitionSettingsDirectory"):
        require(name not in product, f"Editor entry included: {name.decode()}")
    return {"assembly_count": len(names), "product_assemblies": "pass",
            "mcp_runtime_helpers": "MCPForUnity.Runtime.dll" in all_names}


def verify_zip(output):
    with zipfile.ZipFile(output) as archive:
        require(archive.testzip() is None, "ZIP CRC check failed")


def zip_evidence(output):
    with output.open("rb") as stream:
        digest = hashlib.file_digest(stream, "sha256").hexdigest()
    return {"zip": str(output), "bytes": output.stat().st_size, "sha256": digest, "zip_crc": "pass"}


def package(build, output, executable_files=()):
    app = build / "Homecoming.app"
    report = json.loads((build / "build.json").read_text(encoding="utf-8"))
    require(report["status"] == "Succeeded" and not report["development"], "Expected a release build")
    plist = plistlib.loads((app / "Contents/Info.plist").read_bytes())
    executable = "Contents/MacOS/" + plist["CFBundleExecutable"]
    binaries = {}
    for file in sorted(app.rglob("*")):
        if not file.is_file():
            continue
        with file.open("rb") as stream:
            arch = architectures(stream.read(4096))
        if arch:
            require(arch == {0x01000007, 0x0100000C}, f"{file} is not universal: {arch}")
            binaries[file.relative_to(app).as_posix()] = ["x86_64", "arm64"]
    require(executable in binaries, "Missing universal app executable")
    require(any(Path(name).name == "UnityPlayer.dylib" for name in binaries), "Missing universal UnityPlayer.dylib")
    checks = check_product_data(app / "Contents/Resources/Data")
    require((build / "README.txt").is_file(), "Missing distribution README")

    output.parent.mkdir(parents=True, exist_ok=True)
    root = "Homecoming-Mac/"
    with zipfile.ZipFile(output, "x", zipfile.ZIP_DEFLATED, compresslevel=6) as archive:
        for source in sorted(build.rglob("*")):
            rel = source.relative_to(build)
            if rel.parts[0] not in {"Homecoming.app", "README.txt", "licenses", *executable_files}:
                continue
            directory = source.is_dir()
            entry = zipfile.ZipInfo.from_file(source, root + rel.as_posix())
            entry.create_system = 3
            native = rel.parts[0] == "Homecoming.app" and Path(*rel.parts[1:]).as_posix() in binaries
            executable_file = native or rel.as_posix() in executable_files
            mode = (stat.S_IFDIR | 0o755) if directory else (stat.S_IFREG | (0o755 if executable_file else 0o644))
            entry.external_attr = (mode << 16) | (0x10 if directory else 0)
            entry.compress_type = zipfile.ZIP_DEFLATED
            if directory:
                archive.writestr(entry, b"")
            else:
                with source.open("rb") as src, archive.open(entry, "w", force_zip64=True) as dst:
                    shutil.copyfileobj(src, dst, length=1024 * 1024)

    verify_zip(output)
    with zipfile.ZipFile(output) as archive:
        for native in binaries:
            entry = archive.getinfo(root + "Homecoming.app/" + native)
            require(entry.create_system == 3 and (entry.external_attr >> 16) & 0o111 == 0o111,
                    f"ZIP executable permissions missing: {native}")
        with archive.open(root + "Homecoming.app/" + executable) as stream:
            require(architectures(stream.read(4096)) == {0x01000007, 0x0100000C},
                    "ZIP executable is not universal")
    return {**zip_evidence(output), **checks, "minimum_macos": plist.get("LSMinimumSystemVersion"),
            "native_binaries": binaries, "posix_executable_modes": "pass",
            "mac_runtime_validation": "pending", "developer_id_notarization": "not performed"}


def write_result(output, result):
    report = json.dumps(result, ensure_ascii=False, indent=2)
    output.with_suffix(".validation.json").write_text(report + "\n", encoding="utf-8")
    print(report)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("build", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    write_result(args.output, package(args.build, args.output))
