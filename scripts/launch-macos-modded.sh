#!/usr/bin/env bash
set -euo pipefail

# Non-destructive macOS launcher for Valheim + BepInEx + Jotunn 2.30.3 + ValheimPropHunt.
# Launches .valheim-macos-profile/ValheimModded.app while leaving Steam's Valheim.app 100% vanilla.

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "${SCRIPT_DIR}/.." && pwd)"

VALHEIM_APP_PATH="${VALHEIM_APP_PATH:-${HOME}/Library/Application Support/Steam/steamapps/common/Valheim/Valheim.app}"
PROFILE_DIR="${PROFILE_DIR:-${REPO_ROOT}/.valheim-macos-profile}"
STEAM_APP_ID="896660"

DRY_RUN=0
AUDIT_CHECKLIST=0
REFRESH=0
BUILD_FIRST=0
ARCH_OVERRIDE="auto"
EXTRA_ARGS=()

usage() {
  cat <<'EOF'
Usage: scripts/launch-macos-modded.sh [options] [-- <extra Valheim/Unity args>]

Launches the staged non-destructive macOS Valheim Prop Hunt profile from:
  <repo>/.valheim-macos-profile/

Options:
  --build            Build Release, package Thunderstore zip, and refresh profile before launching.
  --refresh          Run scripts/setup-macos-modded.sh --refresh before launching.
  --dry-run          Print resolved env vars, launch command, and file checks without starting Unity.
  --audit-checklist  Print the in-game QA & feel-tuning checklist across all 5 arenas and exit.
  --arch <mode>      Architecture override: auto (default), native, x86_64, or arm64.
  -h, --help         Show this help message.

Examples:
  bash scripts/launch-macos-modded.sh --dry-run
  bash scripts/launch-macos-modded.sh --audit-checklist
  bash scripts/launch-macos-modded.sh --build -- -windowed -screen-width 1600 -screen-height 900
  bash scripts/launch-macos-modded.sh --refresh -- -windowed -screen-width 1600 -screen-height 900
EOF
}

print_audit_checklist() {
  cat <<'EOF'
========================================================================
 Valheim Prop Hunt — macOS In-Game Audit & Feel-Tuning Checklist
========================================================================
Log file to tail in a second terminal:
  tail -f .valheim-macos-profile/BepInEx/LogOutput.log

0. Startup & Mod Verification
   [ ] Confirm BepInEx loads Jotunn 2.30.3 and ValheimPropHunt with ZERO Harmony/Cecil errors.
   [ ] Enter a local world (Crossplay disabled) as host.
   [ ] Press [F4] to open the Prop Hunt in-game Menu and verify arena selector, mode buttons,
       and keybind hints render cleanly and release cursor focus on close.

1. Live Prefab & Arena Audit (/ph audit)
   [ ] Run: /ph audit
   [ ] Verify all 45 whitelist props resolve cleanly in live ZNetScene (0 missing).
   [ ] Verify all 5 built-in arenas pass prefab validation:
       1. TavernCourtyard
       2. BlackForestOutpost
       3. VikingMeadhall
       4. MountainKeep
       5. DvergrDockyard
   [ ] Verify VFX prefabs (vfx_odin_despawn, vfx_SawDust) resolve cleanly.

2. Hider Practice & Clutch Abilities across all 5 Arenas
   For each arena:
     /ph practice hider TavernCourtyard
     /ph practice hider BlackForestOutpost
     /ph practice hider VikingMeadhall
     /ph practice hider MountainKeep
     /ph practice hider DvergrDockyard
   [ ] Copy Small, Medium, and Large props with [G]; verify smooth camera zoom & pivot height.
   [ ] Test stair climbing & doorways as Small props; verify no snagging or clipping.
   [ ] Test [Q] / [E] (+/-15 deg, Shift for smooth) rotation and [F] grounded position lock.
   [ ] Press [X] (Decoy Drop): verify a static prop clone spawns, [X] does NOT trigger /sit,
       and HUD shows decoy charge / cooldown feedback.
   [ ] Press [C] (Smoke Puff): verify dual vfx_odin_despawn puff spawns + 1.5s speed burst feels snappy.
   [ ] Press [T] (Taunt): verify 3D spatial taunt plays + brief heal/speed pulse.
   [ ] Press [F3] (Scoreboard) & [F4] (Menu); run /ph stop and confirm exact return to pre-match
       position, HP/stamina/eitr, and zero lingering sky-arena ZDOs.

3. Seeker Practice, Decoy Baiting & Audio Rolloff across all 5 Arenas
   For each arena:
     /ph practice seeker TavernCourtyard
     /ph practice seeker BlackForestOutpost
     /ph practice seeker VikingMeadhall
     /ph practice seeker MountainKeep
     /ph practice seeker DvergrDockyard
   [ ] Confirm Seeker blindfold countdown, weapons, and movement speed feel responsive.
   [ ] Listen to spatial taunt audio at ~5m, ~15m, ~30m, ~45m (custom rolloff curve: crisp nearby,
       directional mid-range, fades cleanly by 48m).
   [ ] Swing at a wrong prop: verify once-per-swing 5 HP whiff penalty (never multi-procs per swing).
   [ ] Hunt and destroy all 6 practice decoys; verify hit feedback, particles, and round completion.

4. Custom Player-Base Sky Arena Capture (/ph capture)
   [ ] Stand inside a built Valheim base on normal ground (below Y = 5600m).
   [ ] Run: /ph capture MyCustomBase 28
   [ ] Verify .blueprint is saved under BepInEx/config/ValheimPropHunt/Arenas/MyCustomBase.blueprint.
   [ ] Run: /ph arenas  (confirm MyCustomBase appears in the arena list).
   [ ] Run: /ph practice hider MyCustomBase
   [ ] Walk courtyard ground (confirm solid stone_floor_2x2 baseplate under former dirt gaps) and
       perimeter walls (confirm gap-free 8m anti-escape stone enclosure & >=12m spawn separation).
   [ ] Run: /ph stop  (confirm clean teardown and untouched original base on the ground).

5. Party Loop, Overdrive & Safety Checks (2+ Players or Host Smoke)
   [ ] Verify last 30s Overdrive triggers faster 10s taunts, Seeker speed bonus, and zero-stamina swings.
   [ ] Verify Hider [X] clone decoy baits Seeker ("BAITED BY DECOY!" + whiff penalty + sawdust VFX).
   [ ] Verify end-of-round Party Superlatives (Hidden in Plain Sight, Boldest Taunter,
       Furniture Destroyer, Master Trickster) and Map Vote ballot (3 maps + Random).
   [ ] Confirm normal Steam Valheim.app remains 100% vanilla and character save is never corrupted.
========================================================================
EOF
}

while [[ $# -gt 0 ]]; do
  case "$1" in
    --build)
      BUILD_FIRST=1
      shift
      ;;
    --refresh)
      REFRESH=1
      shift
      ;;
    --dry-run)
      DRY_RUN=1
      shift
      ;;
    --audit-checklist)
      AUDIT_CHECKLIST=1
      shift
      ;;
    --arch)
      if [[ $# -lt 2 ]]; then
        echo "[launch] --arch requires a value (auto|native|x86_64|arm64)" >&2
        exit 2
      fi
      ARCH_OVERRIDE="$2"
      shift 2
      ;;
    --)
      shift
      EXTRA_ARGS+=("$@")
      break
      ;;
    -h|--help)
      usage
      exit 0
      ;;
    *)
      EXTRA_ARGS+=("$1")
      shift
      ;;
  esac
done

if [[ "$AUDIT_CHECKLIST" -eq 1 ]]; then
  print_audit_checklist
  exit 0
fi

sha256_file() {
  local f="$1"
  if [[ ! -f "$f" ]]; then
    printf ''
    return 0
  fi
  shasum -a 256 "$f" | awk '{print $1}'
}

find_doorstop_dylib() {
  local candidates=(
    "${PROFILE_DIR}/libdoorstop.dylib"
    "${PROFILE_DIR}/doorstop_libs/libdoorstop.dylib"
    "${PROFILE_DIR}/doorstop_libs/libdoorstop_x64.dylib"
    "${PROFILE_DIR}/doorstop_libs/libdoorstop_arm64.dylib"
    "${PROFILE_DIR}/doorstop_libs/libdoorstop_universal.dylib"
  )
  local c
  for c in "${candidates[@]}"; do
    if [[ -f "$c" ]]; then
      printf '%s\n' "$c"
      return 0
    fi
  done
  local found
  found="$(find "${PROFILE_DIR}" -maxdepth 3 -type f -name 'libdoorstop*.dylib' 2>/dev/null | head -n 1 || true)"
  if [[ -n "$found" ]]; then
    printf '%s\n' "$found"
    return 0
  fi
  return 1
}

detect_archs() {
  local bin="$1"
  if [[ ! -f "$bin" ]]; then
    printf ''
    return 0
  fi
  if command -v lipo >/dev/null 2>&1; then
    local out
    out="$(lipo -archs "$bin" 2>/dev/null || true)"
    if [[ -n "$out" ]]; then
      printf '%s' "$out"
      return 0
    fi
  fi
  file -b "$bin" 2>/dev/null || true
}

# Optional one-command build + package + refresh flow.
SETUP_DONE=0
if [[ "$BUILD_FIRST" -eq 1 ]]; then
  echo "[launch] --build requested: building Release, packaging Thunderstore zip, and refreshing profile..."
  dotnet build "${REPO_ROOT}/ValheimPropHunt.sln" -c Release
  python3 "${SCRIPT_DIR}/package-thunderstore.py"
  bash "${SCRIPT_DIR}/setup-macos-modded.sh" --refresh
  SETUP_DONE=1
fi

# Ensure setup has run (or refresh explicitly requested, or Steam update drift detected).
OVERLAY_CONTENTS="${PROFILE_DIR}/ValheimModded.app/Contents"
OVERLAY_BIN="${OVERLAY_CONTENTS}/MacOS/Valheim"
OVERLAY_PLIST="${OVERLAY_CONTENTS}/Info.plist"
OVERLAY_SRC_STAMP="${OVERLAY_CONTENTS}/MacOS/.valheim_source.sha256"
PRELOADER_DLL="${PROFILE_DIR}/BepInEx/core/BepInEx.Preloader.dll"
JOTUNN_DLL="${PROFILE_DIR}/BepInEx/plugins/Jotunn/Jotunn.dll"
MOD_DLL="${PROFILE_DIR}/BepInEx/plugins/ValheimPropHunt/ValheimPropHunt.dll"
LOG_FILE="${PROFILE_DIR}/BepInEx/LogOutput.log"

NEED_SETUP=0
DRIFT_DETECTED=0

if [[ "$SETUP_DONE" -eq 0 ]]; then
  if [[ "$REFRESH" -eq 1 ]]; then
    NEED_SETUP=1
  elif [[ ! -d "${PROFILE_DIR}" || ! -f "${MOD_DLL}" || ! -f "${JOTUNN_DLL}" || ! -f "${PROFILE_DIR}/steam_appid.txt" ]]; then
    NEED_SETUP=1
  elif [[ -d "${VALHEIM_APP_PATH}/Contents" && -r "${VALHEIM_APP_PATH}/Contents" ]]; then
    SRC_BIN="${VALHEIM_APP_PATH}/Contents/MacOS/Valheim"
    SRC_PLIST="${VALHEIM_APP_PATH}/Contents/Info.plist"

    if [[ ! -x "${OVERLAY_BIN}" || ! -f "${OVERLAY_PLIST}" || ! -f "${OVERLAY_SRC_STAMP}" ]]; then
      NEED_SETUP=1
      DRIFT_DETECTED=1
    else
      src_bin_hash="$(sha256_file "${SRC_BIN}")"
      staged_bin_src_hash="$(tr -d '[:space:]' < "${OVERLAY_SRC_STAMP}")"
      src_plist_hash="$(sha256_file "${SRC_PLIST}")"
      dst_plist_hash="$(sha256_file "${OVERLAY_PLIST}")"

      if [[ ( -n "${src_bin_hash}" && "${src_bin_hash}" != "${staged_bin_src_hash}" ) || ( -n "${src_plist_hash}" && "${src_plist_hash}" != "${dst_plist_hash}" ) ]]; then
        echo "[launch] Steam update drift detected in Valheim.app — re-syncing overlay binary, Info.plist, and ad-hoc signature..."
        NEED_SETUP=1
        DRIFT_DETECTED=1
      fi
    fi
  fi
fi

if [[ "$NEED_SETUP" -eq 1 ]]; then
  if [[ "$REFRESH" -eq 1 ]]; then
    bash "${SCRIPT_DIR}/setup-macos-modded.sh" --refresh
  else
    bash "${SCRIPT_DIR}/setup-macos-modded.sh"
  fi
fi

DOORSTOP_DYLIB="$(find_doorstop_dylib || true)"
if [[ -n "${DOORSTOP_DYLIB}" ]]; then
  DOORSTOP_DIR="$(dirname "${DOORSTOP_DYLIB}")"
  DOORSTOP_ARCHS="$(detect_archs "${DOORSTOP_DYLIB}")"
else
  DOORSTOP_DYLIB="${PROFILE_DIR}/libdoorstop.dylib"
  DOORSTOP_DIR="${PROFILE_DIR}"
  DOORSTOP_ARCHS="missing"
fi

# Determine execution architecture wrapper based on libdoorstop.dylib architectures.
HOST_ARCH="$(uname -m)"
LAUNCH_PREFIX=()
EFFECTIVE_ARCH_MODE="${HOST_ARCH}"
ARCH_REASON=""

case "${ARCH_OVERRIDE}" in
  native)
    EFFECTIVE_ARCH_MODE="${HOST_ARCH}"
    ARCH_REASON="explicit --arch native (host=${HOST_ARCH})"
    ;;
  x86_64)
    LAUNCH_PREFIX=(arch -x86_64)
    EFFECTIVE_ARCH_MODE="x86_64"
    ARCH_REASON="explicit --arch x86_64 (Rosetta 2)"
    ;;
  arm64)
    LAUNCH_PREFIX=(arch -arm64)
    EFFECTIVE_ARCH_MODE="arm64"
    ARCH_REASON="explicit --arch arm64"
    ;;
  auto)
    if [[ "${DOORSTOP_ARCHS}" == *"arm64"* ]]; then
      EFFECTIVE_ARCH_MODE="${HOST_ARCH}"
      ARCH_REASON="doorstop supports arm64 (${DOORSTOP_ARCHS}) -> native execution"
    elif [[ "${DOORSTOP_ARCHS}" == *"x86_64"* ]]; then
      LAUNCH_PREFIX=(arch -x86_64)
      EFFECTIVE_ARCH_MODE="x86_64"
      ARCH_REASON="doorstop is x86_64-only (${DOORSTOP_ARCHS}) -> wrapping with arch -x86_64 (Rosetta 2)"
    else
      EFFECTIVE_ARCH_MODE="${HOST_ARCH}"
      ARCH_REASON="doorstop dylib not yet staged -> defaulting to native (${HOST_ARCH}); will auto-detect once fetched"
    fi
    ;;
  *)
    echo "[launch] Invalid --arch value '${ARCH_OVERRIDE}'. Use auto, native, x86_64, or arm64." >&2
    exit 2
    ;;
esac

# Doorstop 3 + Doorstop 4 compatible environment variables.
CORLIB_OVERRIDE_DIR=""
if [[ -d "${PROFILE_DIR}/unstripped_corlib" ]]; then
  CORLIB_OVERRIDE_DIR="${PROFILE_DIR}/unstripped_corlib"
fi

export DOORSTOP_ENABLE="TRUE"
export DOORSTOP_ENABLED="1"
export DOORSTOP_INVOKE_DLL_PATH="${PRELOADER_DLL}"
export DOORSTOP_TARGET_ASSEMBLY="${PRELOADER_DLL}"
export DOORSTOP_CORLIB_OVERRIDE_PATH="${CORLIB_OVERRIDE_DIR}"
export DOORSTOP_MONO_DLL_SEARCH_PATH_OVERRIDE="${CORLIB_OVERRIDE_DIR}"
export DYLD_INSERT_LIBRARIES="${DOORSTOP_DYLIB}"
export DYLD_LIBRARY_PATH="${DOORSTOP_DIR}${DYLD_LIBRARY_PATH:+:${DYLD_LIBRARY_PATH}}"
export SteamAppId="${STEAM_APP_ID}"

# Note: /usr/bin/arch is a SIP-protected platform binary, so macOS dyld strips
# exported DYLD_* variables before arch execs the target binary unless passed via -e.
CMD=()
if [[ ${#LAUNCH_PREFIX[@]} -gt 0 ]]; then
  CMD+=("${LAUNCH_PREFIX[@]}" -e "DYLD_LIBRARY_PATH=${DYLD_LIBRARY_PATH}" -e "DYLD_INSERT_LIBRARIES=${DYLD_INSERT_LIBRARIES}")
fi
CMD+=("${OVERLAY_BIN}")
if [[ ${#EXTRA_ARGS[@]} -gt 0 ]]; then
  CMD+=("${EXTRA_ARGS[@]}")
fi

print_status_line() {
  local label="$1"
  local path="$2"
  if [[ -f "$path" ]]; then
    printf '  [OK]      %-24s %s\n' "${label}" "${path}"
  else
    printf '  [PENDING] %-24s %s\n' "${label}" "${path}"
  fi
}

if [[ "$DRY_RUN" -eq 1 ]]; then
  echo "========================================================================"
  echo " Valheim Prop Hunt — macOS Launch Dry-Run"
  echo "========================================================================"
  echo "Working directory : ${PROFILE_DIR}"
  echo "Host architecture : ${HOST_ARCH}"
  echo "Doorstop archs    : ${DOORSTOP_ARCHS}"
  echo "Arch decision     : ${ARCH_REASON}"
  echo "LogOutput.log     : ${LOG_FILE}"
  echo ""
  echo "Resolved Environment Variables (Doorstop 3 & Doorstop 4):"
  echo "  DOORSTOP_ENABLE=${DOORSTOP_ENABLE}"
  echo "  DOORSTOP_ENABLED=${DOORSTOP_ENABLED}"
  echo "  DOORSTOP_INVOKE_DLL_PATH=${DOORSTOP_INVOKE_DLL_PATH}"
  echo "  DOORSTOP_TARGET_ASSEMBLY=${DOORSTOP_TARGET_ASSEMBLY}"
  echo "  DOORSTOP_CORLIB_OVERRIDE_PATH=${DOORSTOP_CORLIB_OVERRIDE_PATH}"
  echo "  DOORSTOP_MONO_DLL_SEARCH_PATH_OVERRIDE=${DOORSTOP_MONO_DLL_SEARCH_PATH_OVERRIDE}"
  echo "  DYLD_INSERT_LIBRARIES=${DYLD_INSERT_LIBRARIES}"
  echo "  DYLD_LIBRARY_PATH=${DYLD_LIBRARY_PATH}"
  echo "  SteamAppId=${SteamAppId}"
  echo ""
  echo "Resolved Launch Command:"
  printf '  '
  printf '%q ' "${CMD[@]}"
  printf '\n\n'
  echo "Staged File Verification:"
  print_status_line "Overlay Valheim bin" "${OVERLAY_BIN}"
  print_status_line "steam_appid.txt" "${PROFILE_DIR}/steam_appid.txt"
  print_status_line "BepInEx.Preloader.dll" "${PRELOADER_DLL}"
  print_status_line "Doorstop dylib" "${DOORSTOP_DYLIB}"
  print_status_line "Jotunn.dll (2.30.3)" "${JOTUNN_DLL}"
  print_status_line "ValheimPropHunt.dll" "${MOD_DLL}"
  echo ""
  echo "Tip: On Apple Silicon, if BepInEx 5 loads without Harmony patching plugins,"
  echo "     retry under Rosetta 2 via: bash scripts/launch-macos-modded.sh --arch x86_64"
  echo "========================================================================"
  exit 0
fi

# Live launch preflight checks (not run in --dry-run).
if ! pgrep -xq "steam_osx" 2>/dev/null && ! pgrep -f "Steam.app/Contents/MacOS/steam_osx" >/dev/null 2>&1; then
  echo "[launch][WARN] Steam (steam_osx / Steam.app) does not appear to be running." >&2
  echo "[launch][WARN] If Steam is not running, SteamAPI_RestartAppIfNecessary will launch vanilla Valheim instead of the modded overlay." >&2
  echo "[launch][WARN] Start Steam first (e.g. 'open -a Steam') before launching." >&2
fi

if [[ "${HOST_ARCH}" == "arm64" && "${EFFECTIVE_ARCH_MODE}" == "x86_64" ]]; then
  if ! pgrep -q oahd 2>/dev/null && [[ ! -f "/Library/Apple/usr/libexec/oah/libRosettaRuntime" ]]; then
    echo "[launch][WARN] x86_64 execution selected on Apple Silicon (arm64), but Rosetta 2 does not appear to be installed." >&2
    echo "[launch][WARN] Install Rosetta 2 with: softwareupdate --install-rosetta" >&2
  fi
fi

MISSING=0
for req in "${OVERLAY_BIN}" "${PRELOADER_DLL}" "${DOORSTOP_DYLIB}" "${JOTUNN_DLL}" "${MOD_DLL}"; do
  if [[ ! -f "$req" ]]; then
    echo "[launch][ERROR] Required file missing: ${req}" >&2
    MISSING=1
  fi
done
if [[ "$MISSING" -ne 0 ]]; then
  echo "[launch] Run 'bash scripts/setup-macos-modded.sh --refresh' with network access to complete staging." >&2
  exit 1
fi

echo "[launch] Starting non-destructive modded Valheim from ${PROFILE_DIR}"
echo "[launch] Arch decision : ${ARCH_REASON}"
echo "[launch] BepInEx log   : ${LOG_FILE}"
echo "[launch] Tail command  : tail -f \"${LOG_FILE}\""

cd "${PROFILE_DIR}"
exec "${CMD[@]}"
