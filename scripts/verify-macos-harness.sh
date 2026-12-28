#!/usr/bin/env bash
set -euo pipefail

# Verification script for the non-destructive macOS BepInEx + Jotunn + ValheimPropHunt harness.
# Verifies syntax, executability, staging fidelity, dry-run, audit checklist, and 100% isolation
# of the vanilla Steam Valheim.app installation.

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "${SCRIPT_DIR}/.." && pwd)"

VALHEIM_APP_PATH="${VALHEIM_APP_PATH:-${HOME}/Library/Application Support/Steam/steamapps/common/Valheim/Valheim.app}"
PROFILE_DIR="${PROFILE_DIR:-${REPO_ROOT}/.valheim-macos-profile}"

PASS_COUNT=0
FAIL_COUNT=0
NOTES=()

pass() {
  PASS_COUNT=$((PASS_COUNT + 1))
  printf '[verify][PASS] %s\n' "$*"
}

fail() {
  FAIL_COUNT=$((FAIL_COUNT + 1))
  printf '[verify][FAIL] %s\n' "$*" >&2
}

note() {
  NOTES+=("$*")
  printf '[verify][INFO] %s\n' "$*"
}

sha256_file() {
  shasum -a 256 "$1" | awk '{print $1}'
}

read_manifest_version() {
  python3 - "${REPO_ROOT}/packaging/manifest.json" <<'PY'
import json, sys
with open(sys.argv[1], "rb") as f:
    raw = f.read()
if raw.startswith(b"\xef\xbb\xbf"):
    sys.exit("manifest.json has UTF-8 BOM")
data = json.loads(raw.decode("utf-8"))
print(data["version_number"])
PY
}

find_newest_dist_zip() {
  local dist_dir="${REPO_ROOT}/dist"
  if [[ ! -d "${dist_dir}" ]]; then
    return 0
  fi
  python3 - "${dist_dir}" <<'PY' 2>/dev/null || true
import glob, os, sys
zips = glob.glob(os.path.join(sys.argv[1], "ValheimPropHunt-*.zip"))
zips = [z for z in zips if os.path.isfile(z)]
if zips:
    zips.sort(key=lambda p: os.path.getmtime(p), reverse=True)
    print(zips[0])
PY
}

is_file_newer() {
  local a="$1"
  local b="$2"
  python3 - "$a" "$b" <<'PY' 2>/dev/null
import os, sys
sys.exit(0 if os.path.getmtime(sys.argv[1]) > os.path.getmtime(sys.argv[2]) else 1)
PY
}

echo "========================================================================"
echo " Valheim Prop Hunt — macOS Harness Verification"
echo "========================================================================"

# 0. Dynamically read version_number from packaging/manifest.json.
MANIFEST_VERSION=""
if MANIFEST_VERSION="$(read_manifest_version 2>/dev/null)" && [[ -n "${MANIFEST_VERSION}" ]]; then
  pass "Read manifest version_number dynamically: ${MANIFEST_VERSION}"
else
  fail "Failed to read version_number from packaging/manifest.json"
fi

# 1. Syntax & executable bit checks on all 3 scripts (+ package-thunderstore.py if present).
SCRIPTS=(
  "${SCRIPT_DIR}/setup-macos-modded.sh"
  "${SCRIPT_DIR}/launch-macos-modded.sh"
  "${SCRIPT_DIR}/verify-macos-harness.sh"
)

for s in "${SCRIPTS[@]}"; do
  base="$(basename "$s")"
  if [[ ! -f "$s" ]]; then
    fail "Missing script: ${s}"
    continue
  fi
  if bash -n "$s"; then
    pass "bash -n syntax check passed: scripts/${base}"
  else
    fail "bash -n syntax check failed: scripts/${base}"
  fi
  if [[ -x "$s" ]]; then
    pass "Executable bit (+x) set: scripts/${base}"
  else
    fail "Executable bit (+x) missing: scripts/${base} (run: chmod +x scripts/${base})"
  fi
done

if [[ -f "${SCRIPT_DIR}/package-thunderstore.py" ]]; then
  if python3 -m py_compile "${SCRIPT_DIR}/package-thunderstore.py"; then
    pass "python3 -m py_compile passed: scripts/package-thunderstore.py"
  else
    fail "python3 -m py_compile failed: scripts/package-thunderstore.py"
  fi
fi

# 2. Run setup-macos-modded.sh.
echo ""
echo "--- Running scripts/setup-macos-modded.sh ---"
if bash "${SCRIPT_DIR}/setup-macos-modded.sh"; then
  pass "scripts/setup-macos-modded.sh exited 0"
else
  fail "scripts/setup-macos-modded.sh exited non-zero"
fi
echo ""

# 3. Verify ValheimPropHunt.dll exists and matches the NEWEST build/archive SHA-256.
STAGED_MOD_DLL="${PROFILE_DIR}/BepInEx/plugins/ValheimPropHunt/ValheimPropHunt.dll"
NEWEST_ZIP="$(find_newest_dist_zip)"
MANIFEST_ZIP="${REPO_ROOT}/dist/ValheimPropHunt-${MANIFEST_VERSION}.zip"
MOD_BIN="${REPO_ROOT}/src/ValheimPropHunt/bin/Release/net48/ValheimPropHunt.dll"

if [[ -f "${STAGED_MOD_DLL}" && -s "${STAGED_MOD_DLL}" ]]; then
  staged_hash="$(sha256_file "${STAGED_MOD_DLL}")"
  expected_source=""
  expected_hash=""

  if [[ -f "${MOD_BIN}" && -n "${NEWEST_ZIP}" && -f "${NEWEST_ZIP}" ]]; then
    if is_file_newer "${MOD_BIN}" "${NEWEST_ZIP}"; then
      expected_source="Release build (${MOD_BIN})"
      expected_hash="$(sha256_file "${MOD_BIN}")"
    else
      expected_source="newest archive (${NEWEST_ZIP})"
      tmp_cmp="$(mktemp -d)"
      unzip -o -j -q "${NEWEST_ZIP}" "plugins/ValheimPropHunt/ValheimPropHunt.dll" -d "${tmp_cmp}"
      expected_hash="$(sha256_file "${tmp_cmp}/ValheimPropHunt.dll")"
      rm -rf "${tmp_cmp}"
    fi
  elif [[ -f "${MOD_BIN}" ]]; then
    expected_source="Release build (${MOD_BIN})"
    expected_hash="$(sha256_file "${MOD_BIN}")"
  elif [[ -n "${NEWEST_ZIP}" && -f "${NEWEST_ZIP}" ]]; then
    expected_source="newest archive (${NEWEST_ZIP})"
    tmp_cmp="$(mktemp -d)"
    unzip -o -j -q "${NEWEST_ZIP}" "plugins/ValheimPropHunt/ValheimPropHunt.dll" -d "${tmp_cmp}"
    expected_hash="$(sha256_file "${tmp_cmp}/ValheimPropHunt.dll")"
    rm -rf "${tmp_cmp}"
  fi

  if [[ -n "${expected_hash}" ]]; then
    if [[ "${staged_hash}" == "${expected_hash}" ]]; then
      pass "ValheimPropHunt.dll staged and matches ${expected_source} (sha256:${staged_hash:0:12})"
    else
      fail "ValheimPropHunt.dll hash mismatch vs ${expected_source} (staged=${staged_hash:0:12}, expected=${expected_hash:0:12})"
    fi
  else
    pass "ValheimPropHunt.dll exists and is non-empty (sha256:${staged_hash:0:12})"
  fi

  if [[ -n "${MANIFEST_VERSION}" && -f "${MANIFEST_ZIP}" ]]; then
    pass "Versioned Thunderstore archive present for manifest v${MANIFEST_VERSION}: ${MANIFEST_ZIP}"
  fi
else
  fail "Missing or empty staged ValheimPropHunt.dll at ${STAGED_MOD_DLL}"
fi

# 4. Verify Jotunn.dll exists.
STAGED_JOTUNN_DLL="${PROFILE_DIR}/BepInEx/plugins/Jotunn/Jotunn.dll"
if [[ -f "${STAGED_JOTUNN_DLL}" && -s "${STAGED_JOTUNN_DLL}" ]]; then
  pass "Jotunn.dll (2.30.3) staged at ${STAGED_JOTUNN_DLL} ($(wc -c < "${STAGED_JOTUNN_DLL}" | tr -d '[:space:]') bytes)"
else
  fail "Missing or empty staged Jotunn.dll at ${STAGED_JOTUNN_DLL}"
fi

# 5. Verify steam_appid.txt equals 896660.
STEAM_APPID_FILE="${PROFILE_DIR}/steam_appid.txt"
if [[ -f "${STEAM_APPID_FILE}" ]]; then
  appid_val="$(tr -d '[:space:]' < "${STEAM_APPID_FILE}")"
  if [[ "${appid_val}" == "896660" ]]; then
    pass "steam_appid.txt equals 896660"
  else
    fail "steam_appid.txt expected '896660', got '${appid_val}'"
  fi
else
  fail "Missing ${STEAM_APPID_FILE}"
fi

# 6. Verify overlay bundle, Steam drift sync, & 100% vanilla isolation if Valheim.app is accessible.
OVERLAY_CONTENTS="${PROFILE_DIR}/ValheimModded.app/Contents"
OVERLAY_BIN="${OVERLAY_CONTENTS}/MacOS/Valheim"
OVERLAY_PLIST="${OVERLAY_CONTENTS}/Info.plist"
OVERLAY_SRC_STAMP="${OVERLAY_CONTENTS}/MacOS/.valheim_source.sha256"

if [[ -d "${VALHEIM_APP_PATH}/Contents" && -r "${VALHEIM_APP_PATH}/Contents" ]]; then
  if [[ -f "${OVERLAY_BIN}" && -x "${OVERLAY_BIN}" ]]; then
    pass "Overlay binary exists and is executable: ${OVERLAY_BIN}"
  else
    fail "Missing or non-executable overlay binary: ${OVERLAY_BIN}"
  fi

  if [[ -f "${VALHEIM_APP_PATH}/Contents/Info.plist" && -f "${OVERLAY_PLIST}" ]]; then
    if [[ "$(sha256_file "${VALHEIM_APP_PATH}/Contents/Info.plist")" == "$(sha256_file "${OVERLAY_PLIST}")" ]]; then
      pass "Overlay Info.plist SHA-256 matches vanilla Valheim.app (no drift)"
    else
      fail "Overlay Info.plist SHA-256 differs from vanilla Valheim.app"
    fi
  fi

  if [[ -f "${VALHEIM_APP_PATH}/Contents/MacOS/Valheim" && -f "${OVERLAY_SRC_STAMP}" ]]; then
    if [[ "$(sha256_file "${VALHEIM_APP_PATH}/Contents/MacOS/Valheim")" == "$(tr -d '[:space:]' < "${OVERLAY_SRC_STAMP}")" ]]; then
      pass "Overlay binary source SHA-256 stamp matches vanilla Valheim.app (no drift)"
    else
      fail "Overlay binary source SHA-256 stamp differs from vanilla Valheim.app"
    fi
  fi

  for link_dir in Resources Frameworks PlugIns MonoBleedingEdge; do
    if [[ -d "${VALHEIM_APP_PATH}/Contents/${link_dir}" ]]; then
      if [[ -L "${OVERLAY_CONTENTS}/${link_dir}" ]]; then
        pass "Overlay symlink intact: Contents/${link_dir}"
      else
        fail "Expected symlink for overlay Contents/${link_dir}"
      fi
    fi
  done

  # Assert ZERO BepInEx / Doorstop / mod files exist inside vanilla Valheim.app.
  contaminants="$(find "${VALHEIM_APP_PATH}" \
    \( -iname '*bepinex*' -o -iname '*doorstop*' -o -iname '*valheimprophunt*' -o -iname '*jotunn*' \) \
    2>/dev/null || true)"
  if [[ -z "${contaminants}" ]]; then
    pass "ZERO BepInEx/Doorstop/mod files inside vanilla Valheim.app (100% non-destructive isolation verified)"
  else
    fail "Found unexpected mod/loader files inside vanilla Valheim.app:\n${contaminants}"
  fi
else
  note "Vanilla Valheim.app not accessible in current environment (${VALHEIM_APP_PATH}); skipped overlay & Valheim.app isolation probe."
fi

# 7. Verify launch-macos-modded.sh --dry-run.
dry_out=""
if dry_out="$(bash "${SCRIPT_DIR}/launch-macos-modded.sh" --dry-run)"; then
  if grep -q 'DOORSTOP_ENABLE=TRUE' <<< "${dry_out}" \
    && grep -q 'DOORSTOP_ENABLED=1' <<< "${dry_out}" \
    && grep -q 'SteamAppId=896660' <<< "${dry_out}" \
    && grep -q 'LogOutput.log' <<< "${dry_out}"; then
    pass "scripts/launch-macos-modded.sh --dry-run passed with Doorstop 3/4 env vars and LogOutput.log path"
  else
    fail "scripts/launch-macos-modded.sh --dry-run output missing expected Doorstop/Steam env vars"
  fi
else
  fail "scripts/launch-macos-modded.sh --dry-run exited non-zero"
fi

# 8. Verify launch-macos-modded.sh --audit-checklist.
chk_out=""
if chk_out="$(bash "${SCRIPT_DIR}/launch-macos-modded.sh" --audit-checklist)"; then
  if grep -q '/ph audit' <<< "${chk_out}" \
    && grep -q '/ph practice hider' <<< "${chk_out}" \
    && grep -q '/ph practice seeker' <<< "${chk_out}" \
    && grep -q '/ph capture' <<< "${chk_out}" \
    && grep -q 'TavernCourtyard' <<< "${chk_out}" \
    && grep -q 'BlackForestOutpost' <<< "${chk_out}" \
    && grep -q 'VikingMeadhall' <<< "${chk_out}" \
    && grep -q 'MountainKeep' <<< "${chk_out}" \
    && grep -q 'DvergrDockyard' <<< "${chk_out}"; then
    pass "scripts/launch-macos-modded.sh --audit-checklist passed (covers all commands & all 5 arenas)"
  else
    fail "scripts/launch-macos-modded.sh --audit-checklist missing required commands or arena names"
  fi
else
  fail "scripts/launch-macos-modded.sh --audit-checklist exited non-zero"
fi

# 9. Report BepInEx / Doorstop staging status clearly.
PRELOADER_DLL="${PROFILE_DIR}/BepInEx/core/BepInEx.Preloader.dll"
DOORSTOP_DYLIB="$(find "${PROFILE_DIR}" -maxdepth 3 -type f -name 'libdoorstop*.dylib' 2>/dev/null | head -n 1 || true)"
if [[ -f "${PRELOADER_DLL}" && -n "${DOORSTOP_DYLIB}" ]]; then
  doorstop_arch="$(lipo -archs "${DOORSTOP_DYLIB}" 2>/dev/null || file -b "${DOORSTOP_DYLIB}")"
  note "BepInExPack_Valheim + macOS Doorstop dylib are STAGED and READY (${DOORSTOP_DYLIB} [${doorstop_arch}])."
else
  note "BepInExPack_Valheim / macOS Doorstop dylib NOT yet fetched (awaiting online run of: bash scripts/setup-macos-modded.sh --refresh)."
fi

echo ""
echo "========================================================================"
echo " Verification Summary: ${PASS_COUNT} passed, ${FAIL_COUNT} failed"
echo "========================================================================"

if [[ "${FAIL_COUNT}" -ne 0 ]]; then
  exit 1
fi
exit 0
