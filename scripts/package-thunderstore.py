#!/usr/bin/env python3
"""Build and verify the Thunderstore release archive for ValheimPropHunt.

Validates:
- packaging/manifest.json (no UTF-8 BOM, valid JSON, name == ValheimPropHunt,
  non-empty version_number, description <= 250 chars)
- Optional 4-way version parity across Plugin.cs, ValheimPropHunt.csproj,
  packaging/manifest.json, and packaging/thunderstore.toml (--verify-versions)
- packaging/icon.png is a valid 256x256 PNG
- README.md exists and is non-empty
- CHANGELOG.md exists and is non-empty
- src/ValheimPropHunt/bin/Release/net48/ValheimPropHunt.dll exists and is non-empty

Outputs:
- dist/ValheimPropHunt-<version>.zip (strictly POSIX forward-slash entry paths)
- dist/ValheimPropHunt-<version>.zip.sha256

Re-opens the created archive to assert exact entry set, POSIX paths, and exact
SHA-256 parity with every source input (including ValheimPropHunt.dll).
"""

from __future__ import annotations

import argparse
import hashlib
import json
import os
import re
import struct
import sys
import zipfile
from pathlib import Path


EXPECTED_NAME = "ValheimPropHunt"
MAX_DESCRIPTION_LEN = 250
PNG_SIGNATURE = b"\x89PNG\r\n\x1a\n"


def sha256_bytes(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def sha256_file(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(1024 * 1024), b""):
            h.update(chunk)
    return h.hexdigest()


def load_and_validate_manifest(manifest_path: Path) -> dict:
    if not manifest_path.is_file():
        raise FileNotFoundError(f"Missing manifest: {manifest_path}")

    raw = manifest_path.read_bytes()
    if raw.startswith(b"\xef\xbb\xbf"):
        raise ValueError(f"{manifest_path} must NOT start with a UTF-8 BOM")

    try:
        manifest = json.loads(raw.decode("utf-8"))
    except (UnicodeDecodeError, json.JSONDecodeError) as exc:
        raise ValueError(f"Invalid UTF-8/JSON in {manifest_path}: {exc}") from exc

    if not isinstance(manifest, dict):
        raise ValueError(f"{manifest_path} root must be a JSON object")

    name = manifest.get("name")
    if name != EXPECTED_NAME:
        raise ValueError(f"manifest.json 'name' must be '{EXPECTED_NAME}', got '{name}'")

    version = manifest.get("version_number")
    if not isinstance(version, str) or not version.strip():
        raise ValueError("manifest.json 'version_number' must be a non-empty string")
    if not re.match(r"^\d+\.\d+\.\d+(?:[-+][0-9A-Za-z.-]+)?$", version):
        raise ValueError(f"manifest.json 'version_number' is not valid SemVer: '{version}'")

    description = manifest.get("description")
    if not isinstance(description, str) or not description.strip():
        raise ValueError("manifest.json 'description' must be a non-empty string")
    if len(description) > MAX_DESCRIPTION_LEN:
        raise ValueError(
            f"manifest.json 'description' exceeds {MAX_DESCRIPTION_LEN} chars ({len(description)})"
        )

    return manifest


def verify_four_way_versions(repo_root: Path, manifest_version: str) -> None:
    plugin_path = repo_root / "src" / "ValheimPropHunt" / "Plugin.cs"
    csproj_path = repo_root / "src" / "ValheimPropHunt" / "ValheimPropHunt.csproj"
    toml_path = repo_root / "packaging" / "thunderstore.toml"

    plugin_src = plugin_path.read_text(encoding="utf-8")
    m_plugin = re.search(r'(?:PluginVersion|Version)\s*=\s*"([^"]+)"', plugin_src)
    if not m_plugin:
        raise ValueError(f"Could not locate version constant in {plugin_path}")
    plugin_ver = m_plugin.group(1)

    csproj_src = csproj_path.read_text(encoding="utf-8")
    m_csproj = re.search(r"<Version>([^<]+)</Version>", csproj_src)
    if not m_csproj:
        raise ValueError(f"Could not locate <Version> in {csproj_path}")
    csproj_ver = m_csproj.group(1).strip()

    toml_src = toml_path.read_text(encoding="utf-8")
    m_toml = re.search(r'versionNumber\s*=\s*"([^"]+)"', toml_src)
    if not m_toml:
        raise ValueError(f"Could not locate versionNumber in {toml_path}")
    toml_ver = m_toml.group(1)

    if not (plugin_ver == csproj_ver == manifest_version == toml_ver):
        raise ValueError(
            "4-way version mismatch: "
            f"Plugin.cs={plugin_ver}, csproj={csproj_ver}, "
            f"manifest.json={manifest_version}, thunderstore.toml={toml_ver}"
        )


def validate_icon_png(icon_path: Path) -> None:
    if not icon_path.is_file():
        raise FileNotFoundError(f"Missing icon: {icon_path}")

    png = icon_path.read_bytes()
    if len(png) < 24 or png[:8] != PNG_SIGNATURE or png[12:16] != b"IHDR":
        raise ValueError(f"{icon_path} is not a valid PNG image")

    width, height = struct.unpack(">II", png[16:24])
    if (width, height) != (256, 256):
        raise ValueError(f"{icon_path} must be 256x256 PNG, got {width}x{height}")


def validate_non_empty_file(path: Path, label: str) -> None:
    if not path.is_file():
        raise FileNotFoundError(f"Missing {label}: {path}")
    if path.stat().st_size == 0:
        raise ValueError(f"{label} is empty: {path}")


def package_thunderstore(
    repo_root: Path,
    dll_path: Path | None = None,
    verify_versions: bool = False,
) -> tuple[Path, Path]:
    manifest_path = repo_root / "packaging" / "manifest.json"
    icon_path = repo_root / "packaging" / "icon.png"
    readme_path = repo_root / "README.md"
    changelog_path = repo_root / "CHANGELOG.md"
    if dll_path is None:
        dll_path = (
            repo_root
            / "src"
            / "ValheimPropHunt"
            / "bin"
            / "Release"
            / "net48"
            / "ValheimPropHunt.dll"
        )

    manifest = load_and_validate_manifest(manifest_path)
    version = manifest["version_number"]

    if verify_versions:
        verify_four_way_versions(repo_root, version)

    validate_icon_png(icon_path)
    validate_non_empty_file(readme_path, "README.md")
    validate_non_empty_file(changelog_path, "CHANGELOG.md")
    validate_non_empty_file(dll_path, "Release ValheimPropHunt.dll")

    dist_dir = repo_root / "dist"
    dist_dir.mkdir(parents=True, exist_ok=True)

    zip_name = f"{EXPECTED_NAME}-{version}.zip"
    zip_path = dist_dir / zip_name
    tmp_zip_path = dist_dir / f".{zip_name}.tmp"
    sha_path = dist_dir / f"{zip_name}.sha256"

    entries: list[tuple[Path, str]] = [
        (manifest_path, "manifest.json"),
        (icon_path, "icon.png"),
        (readme_path, "README.md"),
        (changelog_path, "CHANGELOG.md"),
        (dll_path, "plugins/ValheimPropHunt/ValheimPropHunt.dll"),
    ]

    expected_hashes: dict[str, str] = {}
    for src, arc in entries:
        if "\\" in arc or arc.startswith("/"):
            raise ValueError(f"Archive path must be relative POSIX forward-slash: '{arc}'")
        expected_hashes[arc] = sha256_file(src)

    try:
        with zipfile.ZipFile(tmp_zip_path, "w", compression=zipfile.ZIP_DEFLATED) as zf:
            for src, arc in entries:
                zf.write(src, arcname=arc)
        os.replace(tmp_zip_path, zip_path)
    except Exception:
        if tmp_zip_path.exists():
            tmp_zip_path.unlink()
        raise

    zip_sha256 = sha256_file(zip_path)
    sha_path.write_text(f"{zip_sha256}  {zip_name}\n", encoding="utf-8")

    # Re-open the archive and verify every entry, POSIX paths, and SHA-256 parity.
    with zipfile.ZipFile(zip_path, "r") as zf:
        bad_member = zf.testzip()
        if bad_member is not None:
            raise ValueError(f"Corrupt CRC in archive member: {bad_member}")

        names = zf.namelist()
        expected_names = [arc for _, arc in entries]
        if sorted(names) != sorted(expected_names):
            raise ValueError(
                f"Archive entry mismatch. Expected {sorted(expected_names)}, got {sorted(names)}"
            )

        for name in names:
            if "\\" in name or name.startswith("/"):
                raise ValueError(f"Non-POSIX path inside archive: '{name}'")
            archived_hash = sha256_bytes(zf.read(name))
            if archived_hash != expected_hashes[name]:
                raise ValueError(
                    f"SHA-256 mismatch for '{name}': "
                    f"archived={archived_hash}, source={expected_hashes[name]}"
                )

    recorded_line = sha_path.read_text(encoding="utf-8").strip()
    expected_line = f"{zip_sha256}  {zip_name}"
    if recorded_line != expected_line:
        raise ValueError(
            f"SHA-256 sidecar verification failed: '{recorded_line}' != '{expected_line}'"
        )

    dll_hash = expected_hashes["plugins/ValheimPropHunt/ValheimPropHunt.dll"]
    print(f"[package] Built & verified : {zip_path}")
    print(f"[package] SHA-256 sidecar  : {sha_path}")
    print(f"[package] Version          : {version}" + (" (4-way parity verified)" if verify_versions else ""))
    print(f"[package] Zip SHA-256      : {zip_sha256}")
    print(f"[package] DLL SHA-256      : {dll_hash} (exact parity verified)")
    return zip_path, sha_path


def parse_args(argv: list[str] | None = None) -> argparse.Namespace:
    default_root = Path(__file__).resolve().parent.parent
    parser = argparse.ArgumentParser(
        description="Build and verify the ValheimPropHunt Thunderstore zip archive."
    )
    parser.add_argument(
        "--repo-root",
        type=Path,
        default=default_root,
        help=f"Repository root directory (default: {default_root})",
    )
    parser.add_argument(
        "--dll",
        type=Path,
        default=None,
        help="Optional override path to ValheimPropHunt.dll",
    )
    parser.add_argument(
        "--verify-versions",
        action="store_true",
        help="Assert 4-way version parity across Plugin.cs, csproj, manifest.json, and thunderstore.toml",
    )
    return parser.parse_args(argv)


def main(argv: list[str] | None = None) -> int:
    args = parse_args(argv)
    try:
        package_thunderstore(
            repo_root=args.repo_root.resolve(),
            dll_path=args.dll.resolve() if args.dll else None,
            verify_versions=args.verify_versions,
        )
    except Exception as exc:
        print(f"[package][ERROR] {exc}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
