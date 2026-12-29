"""Build and verify exactly the files distributed in a Windows release."""
import argparse
import hashlib
import json
import os
import re
import subprocess
import tempfile
import tomllib
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
OUTPUT = ROOT / "dist"
EXE = ROOT / "outputs/xiaoba/desktop/XiaobaDesktop.exe"
NATIVE = ROOT / "work/xiaoba/native"


def sha(data):
    return hashlib.sha256(data).hexdigest()


def check_native(sprite, metadata, installer):
    """Validate the v2 atlas and its importer without needing a codec on the runner."""
    digest = re.findall(r"(?m)^\$spriteHash = '([0-9A-F]{64})'$", installer)
    if digest != [sha(sprite).upper()]:
        raise SystemExit("Installer checksum does not match native artwork")
    if (len(sprite) < 30 or sprite[:4] != b"RIFF" or sprite[8:12] != b"WEBP"
            or int.from_bytes(sprite[4:8], "little") + 8 != len(sprite)):
        raise SystemExit("Invalid WebP header or file length")
    if sprite[12:16] == b"VP8L" and sprite[20] == 0x2f:
        packed = int.from_bytes(sprite[21:25], "little")
        size = ((packed & 0x3fff) + 1, ((packed >> 14) & 0x3fff) + 1)
    elif sprite[12:16] == b"VP8X" and not sprite[20] & 2:
        size = tuple(int.from_bytes(sprite[i:i+3], "little") + 1 for i in (24, 27))
    else:
        raise SystemExit("Expected a lossless or extended static WebP")
    if size != (1536, 2288):
        raise SystemExit(f"Unexpected native sheet size {size}")
    meta = json.loads(metadata)
    layout = dict(columns=8, rows=11, cellWidth=192, cellHeight=208, lookDirectionCount=16,
                  neutralLookFrame=dict(rowIndex=0, columnIndex=0))
    directions = [dict(degrees=i * 22.5, rowIndex=9 + i // 8, columnIndex=i % 8) for i in range(16)]
    if (not isinstance(meta, dict) or meta.get("id") != "xiaoba" or meta.get("spriteVersionNumber") != 2
            or meta.get("spritesheetPath") != "spritesheet.webp"
            or meta.get("spritesheetLayout") != layout or meta.get("lookDirections") != directions):
        raise SystemExit("Invalid v2 pet layout or gaze direction mapping")


def smoke_test(archive, version):
    """Exercise the actual ZIP after comparing every member to the allowlist."""
    with tempfile.TemporaryDirectory(prefix="xiaoba-release-") as folder:
        root = Path(folder)
        archive.extractall(root)
        home = root / "isolated home"
        env = dict(os.environ, CODEX_HOME=str(home))
        reported = subprocess.check_output([str(root / "Windows/XiaobaDesktop.exe"), "--version"],
                                           cwd=root, env=env, timeout=10, encoding="utf-8").strip()
        if reported != version:
            raise SystemExit("Packaged binary version mismatch")
        subprocess.run(["powershell.exe", "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass",
                        "-File", str(root / "Codex/安装小巴.ps1")], check=True, cwd=root, env=env,
                       timeout=30, stdout=subprocess.DEVNULL)
        config = tomllib.loads((home / "config.toml").read_text(encoding="utf-8-sig"))["desktop"]
        if config.get("selected-avatar-id") != "xiaoba" or config.get("avatar-overlay-pet-visible") is not True:
            raise SystemExit("Packaged installer did not select the pet")
        for name in ("pet.json", "spritesheet.webp"):
            if (home / "pets/xiaoba" / name).read_bytes() != archive.read("Codex/xiaoba/native/" + name):
                raise SystemExit(f"Installer did not preserve {name}")


def assembly_value(source, name, default=None):
    """Only a missing attribute may use the default. Malformed declarations must fail."""
    prefix = rf'(?m)^\s*\[\s*assembly\s*:\s*{name}(?:Attribute)?\b'
    declarations = re.findall(prefix + r'(.*)$', source)
    if not declarations and default is not None:
        return default
    value = len(declarations) == 1 and re.fullmatch(r'\s*\(\s*"([^"]*)"\s*\)\s*\]\s*', declarations[0])
    if not value:
        raise SystemExit(f"Expected one literal {name} declaration")
    return value[1]


def release_version(source, tag):
    """Keep the CLR version numeric while matching the full public version exactly."""
    numeric = assembly_value(source, "AssemblyVersion")
    if not re.fullmatch(r'(?:(?:0|[1-9][0-9]*)\.){3}0', numeric):
        raise SystemExit("Expected AssemblyVersion X.Y.Z.0")
    if assembly_value(source, "AssemblyFileVersion") != numeric:
        raise SystemExit("FileVersion mismatch")
    base = numeric.removesuffix(".0")
    version = assembly_value(source, "AssemblyInformationalVersion", default=base)
    if not re.fullmatch(re.escape(base) + r'(?:-preview\.[1-9][0-9]*)?', version):
        raise SystemExit(f"Expected AssemblyInformationalVersion {base} or {base}-preview.N")
    if tag is not None and tag != "v" + version:
        raise SystemExit(f"Tag {tag} != assembly v{version}")
    return version


def package(tag):
    source = (ROOT / "desktop/Program.cs").read_text(encoding="utf-8-sig")
    version = release_version(source, tag)
    notes = (ROOT / "CHANGELOG.md").read_text(encoding="utf-8")
    if not notes.startswith("## v" + version + "\n"):
        raise SystemExit("Add release notes for the assembly version first")
    sprite = (NATIVE / "spritesheet.webp").read_bytes()
    metadata = (NATIVE / "pet.json").read_bytes()
    installer = ROOT / "work/安装小巴.ps1"
    check_native(sprite, metadata, installer.read_text(encoding="utf-8-sig"))
    subprocess.run(["powershell.exe", "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass",
                    "-File", str(ROOT / "desktop/build.ps1")], check=True, cwd=ROOT, timeout=90)
    # Never scan the project or the sender's profile for content to include.
    payload = {
        "Windows/XiaobaDesktop.exe": EXE.read_bytes(),
        "Windows/README.md": (ROOT / "desktop/README.md").read_bytes(),
        "Windows/Transfer-Xiaoba.ps1": (ROOT / "desktop/Transfer-Xiaoba.ps1").read_bytes(),
        "Codex/xiaoba/native/spritesheet.webp": sprite,
        "Codex/xiaoba/native/pet.json": metadata,
        "Codex/安装小巴.ps1": installer.read_bytes(),
        "Codex/Update-XiaobaConfig.ps1": (ROOT / "work/Update-XiaobaConfig.ps1").read_bytes(),
        "README.txt": (ROOT / "work/quickstart.txt").read_text(encoding="utf-8").encode("utf-8-sig"),
        "CHANGELOG.md": notes.encode("utf-8")
    }
    manifest = {"version": version, "sha256": {name: sha(data) for name, data in payload.items()}}
    payload["manifest.json"] = json.dumps(manifest, indent=2).encode()
    OUTPUT.mkdir(exist_ok=True)
    name = f"Xiaoba-v{version}-Windows-Codex.zip"
    destination = OUTPUT / name
    with tempfile.TemporaryDirectory(dir=OUTPUT) as staging:
        tmp = Path(staging) / name
        with zipfile.ZipFile(tmp, "w", zipfile.ZIP_DEFLATED) as archive:
            for key, data in payload.items():
                archive.writestr(key, data)
        with zipfile.ZipFile(tmp) as archive:
            if archive.testzip() or archive.namelist() != list(payload):
                raise SystemExit("Unexpected archive contents or CRC")
            if any(archive.read(key) != data for key, data in payload.items()):
                raise SystemExit("Packaged data differs from build")
            smoke_test(archive, version)
        tmp.replace(destination)
    (OUTPUT / (name + ".sha256")).write_text(sha(destination.read_bytes())+"  "+name+"\n",
                                             encoding="ascii", newline="\n")
    url = f"https://github.com/cwrt310/xiaoba-desktop-pet/releases/download/v{version}/{name}"
    links = f"**[下载小巴 v{version}（Windows ZIP）]({url})** · [SHA-256 校验文件]({url}.sha256)\n\n"
    (OUTPUT / "release-notes.md").write_text(links + notes.split("\n## ", 1)[0], encoding="utf-8")
    print(destination)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--tag", help="Require the exact tag vX.Y.Z or vX.Y.Z-preview.N")
    package(parser.parse_args().tag)
