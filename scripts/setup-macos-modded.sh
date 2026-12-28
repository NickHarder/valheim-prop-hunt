#!/usr/bin/env bash
set -euo pipefail

# Non-destructive macOS BepInEx + Jotunn 2.30.3 + ValheimPropHunt staging script.
# SAFETY INVARIANT: Never writes, modifies, symlinks into, or chmods ANY file inside
# the vanilla Steam Valheim.app bundle. Everything is staged under .valheim-macos-profile/.

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "${SCRIPT_DIR}/.." && pwd)"

VALHEIM_APP_PATH="${VALHEIM_APP_PATH:-${HOME}/Library/Application Support/Steam/steamapps/common/Valheim/Valheim.app}"
PROFILE_DIR="${PROFILE_DIR:-${REPO_ROOT}/.valheim-macos-profile}"
JOTUNN_CACHE_DLL="${JOTUNN_CACHE_DLL:-/tmp/valheim-prophunt-packages/jotunnlib/2.30.3/lib/net462/Jotunn.dll}"
STEAM_APP_ID="896660"

REFRESH=0
OFFLINE=0

usage() {
  cat <<'EOF'
Usage: scripts/setup-macos-modded.sh [--refresh] [--offline] [-h|--help]

Stages a 100% non-destructive macOS modded Valheim profile inside:
  <repo>/.valheim-macos-profile/

Options:
  --refresh   Re-sync overlay binary/Info.plist and re-stage plugins/archives.
  --offline   Skip network downloads; use only local caches and fallback DLLs.
  -h, --help  Show this help message.

Environment overrides:
  VALHEIM_APP_PATH  Path to vanilla Steam Valheim.app (read-only source)
  PROFILE_DIR       Destination staging directory (default: <repo>/.valheim-macos-profile)
  JOTUNN_CACHE_DLL  Local fallback path for Jotunn.dll (2.30.3)
EOF
}

while [[ $# -gt 0 ]]; do
  case "$1" in
    --refresh|--force)
      REFRESH=1
      shift
      ;;
    --offline)
      OFFLINE=1
      shift
      ;;
    -h|--help)
      usage
      exit 0
      ;;
    *)
      echo "[setup] Unknown option: $1" >&2
      usage >&2
      exit 2
      ;;
  esac
done

log() {
  printf '[setup] %s\n' "$*"
}

warn() {
  printf '[setup][WARN] %s\n' "$*" >&2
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

get_binary_archs() {
  local bin="$1"
  if [[ ! -f "$bin" ]]; then
    printf 'missing'
    return 0
  fi
  if command -v lipo >/dev/null 2>&1; then
    local archs
    archs="$(lipo -archs "$bin" 2>/dev/null || true)"
    if [[ -n "$archs" ]]; then
      printf '%s' "$archs"
      return 0
    fi
  fi
  file -b "$bin" 2>/dev/null || printf 'unknown'
}

file_size_bytes() {
  local f="$1"
  if [[ ! -f "$f" ]]; then
    printf '0'
    return 0
  fi
  stat -f '%z' "$f" 2>/dev/null || wc -c < "$f" | tr -d '[:space:]'
}

sha256_file() {
  local f="$1"
  if [[ ! -f "$f" ]]; then
    printf ''
    return 0
  fi
  shasum -a 256 "$f" | awk '{print $1}'
}

sha256_short() {
  local h
  h="$(sha256_file "$1")"
  if [[ -z "$h" ]]; then
    printf 'none'
  else
    printf '%s' "${h:0:12}"
  fi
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

extract_bepinex_archive() {
  local zip_path="$1"
  local tmp_dir
  tmp_dir="$(mktemp -d "${PROFILE_DIR}/cache/.extract.XXXXXX")"

  if ! unzip -oq "$zip_path" -d "$tmp_dir"; then
    rm -rf "$tmp_dir"
    return 1
  fi

  local src_root="$tmp_dir"
  if [[ -d "${tmp_dir}/BepInExPack_Valheim" ]]; then
    src_root="${tmp_dir}/BepInExPack_Valheim"
  fi

  # Copy BepInEx core/patchers/config without clobbering staged ValheimPropHunt or Jotunn plugins.
  if [[ -d "${src_root}/BepInEx" ]]; then
    mkdir -p "${PROFILE_DIR}/BepInEx"
    local sub
    for sub in core patchers monomod cache; do
      if [[ -d "${src_root}/BepInEx/${sub}" ]]; then
        mkdir -p "${PROFILE_DIR}/BepInEx/${sub}"
        cp -R "${src_root}/BepInEx/${sub}/." "${PROFILE_DIR}/BepInEx/${sub}/"
      fi
    done
    if [[ -d "${src_root}/BepInEx/config" ]]; then
      mkdir -p "${PROFILE_DIR}/BepInEx/config"
      local cfg
      for cfg in "${src_root}/BepInEx/config"/*; do
        [[ -e "$cfg" ]] || continue
        local base
        base="$(basename "$cfg")"
        if [[ ! -e "${PROFILE_DIR}/BepInEx/config/${base}" ]]; then
          cp -R "$cfg" "${PROFILE_DIR}/BepInEx/config/${base}"
        fi
      done
    fi
  fi

  # Copy unstripped_corlib and doorstop_libs if present.
  local dir_name
  for dir_name in unstripped_corlib doorstop_libs; do
    if [[ -d "${src_root}/${dir_name}" ]]; then
      mkdir -p "${PROFILE_DIR}/${dir_name}"
      cp -R "${src_root}/${dir_name}/." "${PROFILE_DIR}/${dir_name}/"
    fi
  done

  # Copy root-level Doorstop files (e.g., libdoorstop.dylib, doorstop_config.ini, .doorstop_version).
  local f
  for f in "${src_root}"/libdoorstop*.dylib "${src_root}"/doorstop_config.ini "${src_root}"/.doorstop_version; do
    [[ -f "$f" ]] || continue
    cp -f "$f" "${PROFILE_DIR}/$(basename "$f")"
  done

  rm -rf "$tmp_dir"
}

# Extract ONLY libdoorstop*.dylib and doorstop_libs/ from the generic macOS BepInEx zip so
# denikson-BepInExPack_Valheim's Valheim-tuned BepInEx/core/* and doorstop_config.ini are NEVER clobbered.
extract_macos_doorstop_only() {
  local zip_path="$1"
  local tmp_dir
  tmp_dir="$(mktemp -d "${PROFILE_DIR}/cache/.extract-doorstop.XXXXXX")"

  if ! unzip -oq "$zip_path" -d "$tmp_dir"; then
    rm -rf "$tmp_dir"
    return 1
  fi

  local copied=0
  local dl_dir
  while IFS= read -r dl_dir; do
    [[ -d "$dl_dir" ]] || continue
    mkdir -p "${PROFILE_DIR}/doorstop_libs"
    cp -R "${dl_dir}/." "${PROFILE_DIR}/doorstop_libs/"
    copied=1
  done < <(find "$tmp_dir" -maxdepth 3 -type d -name 'doorstop_libs' 2>/dev/null)

  local dylib
  while IFS= read -r dylib; do
    [[ -f "$dylib" ]] || continue
    case "$dylib" in
      */doorstop_libs/*)
        # Already copied above into ${PROFILE_DIR}/doorstop_libs/
        continue
        ;;
      *)
        cp -f "$dylib" "${PROFILE_DIR}/$(basename "$dylib")"
        copied=1
        ;;
    esac
  done < <(find "$tmp_dir" -maxdepth 3 -type f -name 'libdoorstop*.dylib' 2>/dev/null)

  rm -rf "$tmp_dir"
  if [[ "$copied" -eq 0 ]]; then
    warn "No libdoorstop*.dylib or doorstop_libs/ found inside ${zip_path}"
    return 1
  fi
  return 0
}

# 1. Create profile directory tree inside repo (never inside Valheim.app).
mkdir -p \
  "${PROFILE_DIR}/BepInEx/plugins/ValheimPropHunt" \
  "${PROFILE_DIR}/BepInEx/plugins/Jotunn" \
  "${PROFILE_DIR}/BepInEx/config" \
  "${PROFILE_DIR}/cache"

# Always write steam_appid.txt in the profile working directory.
printf '%s\n' "${STEAM_APP_ID}" > "${PROFILE_DIR}/steam_appid.txt"

# 2. Build non-destructive overlay app bundle (.valheim-macos-profile/ValheimModded.app)
#    with Steam Update Drift Protection + Apple Silicon ad-hoc re-signing.
OVERLAY_APP="${PROFILE_DIR}/ValheimModded.app"
OVERLAY_CONTENTS="${OVERLAY_APP}/Contents"
OVERLAY_BIN="${OVERLAY_CONTENTS}/MacOS/Valheim"
OVERLAY_PLIST="${OVERLAY_CONTENTS}/Info.plist"
OVERLAY_SRC_STAMP="${OVERLAY_CONTENTS}/MacOS/.valheim_source.sha256"
OVERLAY_STATUS="SKIPPED (vanilla Valheim.app not accessible)"

if [[ -d "${VALHEIM_APP_PATH}/Contents" && -r "${VALHEIM_APP_PATH}/Contents" ]]; then
  log "Staging non-destructive overlay bundle at ${OVERLAY_APP} (read-only source: ${VALHEIM_APP_PATH})"
  mkdir -p "${OVERLAY_CONTENTS}/MacOS"

  # Symlink large read-only subdirectories inside Contents/ (Resources, Frameworks, PlugIns, MonoBleedingEdge, etc.).
  for entry in "${VALHEIM_APP_PATH}/Contents"/*; do
    [[ -e "$entry" ]] || continue
    name="$(basename "$entry")"
    case "$name" in
      Info.plist|MacOS|_CodeSignature|CodeResources)
        continue
        ;;
      *)
        if [[ -e "${OVERLAY_CONTENTS}/${name}" && ! -L "${OVERLAY_CONTENTS}/${name}" ]]; then
          rm -rf "${OVERLAY_CONTENTS}/${name}"
        fi
        ln -sfn "$entry" "${OVERLAY_CONTENTS}/${name}"
        ;;
    esac
  done

  SRC_BIN="${VALHEIM_APP_PATH}/Contents/MacOS/Valheim"
  SRC_PLIST="${VALHEIM_APP_PATH}/Contents/Info.plist"

  NEED_OVERLAY_SYNC=0
  SYNC_REASON=""

  if [[ "$REFRESH" -eq 1 ]]; then
    NEED_OVERLAY_SYNC=1
    SYNC_REASON="--refresh requested"
  elif [[ ! -x "${OVERLAY_BIN}" || ! -f "${OVERLAY_PLIST}" ]]; then
    NEED_OVERLAY_SYNC=1
    SYNC_REASON="initial overlay staging"
  elif [[ -f "${SRC_BIN}" || -f "${SRC_PLIST}" ]]; then
    src_bin_hash="$(sha256_file "${SRC_BIN}")"
    src_plist_hash="$(sha256_file "${SRC_PLIST}")"
    dst_plist_hash="$(sha256_file "${OVERLAY_PLIST}")"
    if [[ -f "${OVERLAY_SRC_STAMP}" ]]; then
      staged_bin_src_hash="$(tr -d '[:space:]' < "${OVERLAY_SRC_STAMP}")"
    else
      staged_bin_src_hash="$(sha256_file "${OVERLAY_BIN}")"
      # Missing stamp means pre-hardening overlay without guaranteed ad-hoc codesign.
      NEED_OVERLAY_SYNC=1
      SYNC_REASON="upgrading overlay with ad-hoc signature & SHA-256 stamp"
    fi

    if [[ -n "${src_bin_hash}" && "${src_bin_hash}" != "${staged_bin_src_hash}" ]]; then
      NEED_OVERLAY_SYNC=1
      SYNC_REASON="Steam update drift detected in Contents/MacOS/Valheim"
    elif [[ -n "${src_plist_hash}" && "${src_plist_hash}" != "${dst_plist_hash}" ]]; then
      NEED_OVERLAY_SYNC=1
      SYNC_REASON="Steam update drift detected in Contents/Info.plist"
    fi
  fi

  if [[ "$NEED_OVERLAY_SYNC" -eq 1 ]]; then
    log "Syncing overlay binary & Info.plist (${SYNC_REASON})..."
    if [[ -f "${SRC_BIN}" ]]; then
      # Copy and ad-hoc sign outside ValheimModded.app so macOS codesign signs ONLY the
      # standalone Mach-O binary rather than the enclosing .app bundle (which contains
      # steam_appid.txt / symlinked Frameworks). Then remove old binary + move into place
      # so Apple Silicon kernel cdhash cache gets a fresh inode and never SIGKILLs.
      tmp_bin="${PROFILE_DIR}/cache/.valheim_bin.tmp"
      rm -f "${tmp_bin}"
      cp -f "${SRC_BIN}" "${tmp_bin}"
      chmod +x "${tmp_bin}"
      if command -v codesign >/dev/null 2>&1; then
        codesign --force --sign - "${tmp_bin}"
      else
        warn "codesign not available; skipping ad-hoc signature for ${OVERLAY_BIN}"
      fi
      rm -f "${OVERLAY_BIN}"
      mv -f "${tmp_bin}" "${OVERLAY_BIN}"
      sha256_file "${SRC_BIN}" > "${OVERLAY_SRC_STAMP}"
    fi
    if [[ -f "${SRC_PLIST}" ]]; then
      cp -f "${SRC_PLIST}" "${OVERLAY_PLIST}"
    fi
  fi

  # Also place steam_appid.txt beside the copied binary for SteamAPI discovery.
  printf '%s\n' "${STEAM_APP_ID}" > "${OVERLAY_CONTENTS}/MacOS/steam_appid.txt"

  OVERLAY_STATUS="READY ($(get_binary_archs "${OVERLAY_BIN}"))"
else
  warn "Vanilla Valheim.app not readable at '${VALHEIM_APP_PATH}' (normal inside a restricted sandbox). Skipping overlay bundle creation."
fi

# 3. Stage BepInExPack_Valheim (Thunderstore) + macOS Doorstop dylib (GitHub BepInEx macOS universal fallback).
PRELOADER_DLL="${PROFILE_DIR}/BepInEx/core/BepInEx.Preloader.dll"
BEPINEX_CACHE_ZIP="${PROFILE_DIR}/cache/BepInExPack_Valheim.zip"
MACOS_BEPINEX_CACHE_ZIP="${PROFILE_DIR}/cache/BepInEx_macos_universal.zip"
BEPINEX_NOTE=""

if [[ ! -f "${PRELOADER_DLL}" || "$REFRESH" -eq 1 ]]; then
  if [[ ! -f "${BEPINEX_CACHE_ZIP}" && "$OFFLINE" -eq 0 ]]; then
    log "Checking Thunderstore for latest denikson-BepInExPack_Valheim..."
    ts_json=""
    if ts_json="$(curl -fsSL --connect-timeout 6 --max-time 20 \
      "https://thunderstore.io/api/experimental/package/denikson/BepInExPack_Valheim/" 2>/dev/null)"; then
      download_url="$(python3 -c 'import json,sys; d=json.load(sys.stdin); print(d.get("latest",{}).get("download_url",""))' <<< "$ts_json" 2>/dev/null || true)"
      if [[ -n "$download_url" ]]; then
        log "Downloading BepInExPack_Valheim from ${download_url}"
        tmp_zip="${BEPINEX_CACHE_ZIP}.part"
        if curl -fsSL --connect-timeout 8 --max-time 90 -o "$tmp_zip" "$download_url" 2>/dev/null; then
          mv -f "$tmp_zip" "${BEPINEX_CACHE_ZIP}"
        else
          rm -f "$tmp_zip"
          warn "Download of BepInExPack_Valheim failed; continuing without aborting staging."
        fi
      else
        warn "Could not resolve download_url from Thunderstore API response."
      fi
    else
      warn "Offline/network unavailable: could not reach Thunderstore for denikson-BepInExPack_Valheim."
      BEPINEX_NOTE="Run scripts/setup-macos-modded.sh online (or place BepInExPack_Valheim.zip in ${PROFILE_DIR}/cache/)"
    fi
  fi

  if [[ -f "${BEPINEX_CACHE_ZIP}" ]]; then
    log "Extracting ${BEPINEX_CACHE_ZIP} into ${PROFILE_DIR}"
    extract_bepinex_archive "${BEPINEX_CACHE_ZIP}"
  fi
fi

# Thunderstore denikson-BepInExPack_Valheim ships Windows/Linux Doorstop binaries and typically omits
# macOS libdoorstop.dylib. If no macOS dylib is present yet (or refreshing with cached macOS zip),
# fetch official BepInEx macOS universal zip and extract ONLY libdoorstop*.dylib + doorstop_libs/.
DOORSTOP_DYLIB="$(find_doorstop_dylib || true)"
if [[ -z "${DOORSTOP_DYLIB}" || ( "$REFRESH" -eq 1 && -f "${MACOS_BEPINEX_CACHE_ZIP}" ) ]]; then
  if [[ ! -f "${MACOS_BEPINEX_CACHE_ZIP}" && "$OFFLINE" -eq 0 ]]; then
    log "No macOS libdoorstop*.dylib in BepInExPack_Valheim; checking BepInEx GitHub releases for macOS universal build..."
    gh_json=""
    if gh_json="$(curl -fsSL --connect-timeout 6 --max-time 20 \
      -H "Accept: application/vnd.github+json" \
      "https://api.github.com/repos/BepInEx/BepInEx/releases/latest" 2>/dev/null)"; then
      macos_url="$(python3 -c '
import json, re, sys
data = json.load(sys.stdin)
assets = data.get("assets", [])
for pat in (r"BepInEx_macos_universal_.*\.zip$", r"BepInEx_macos_x64_.*\.zip$", r"BepInEx_unix_.*\.zip$"):
    for a in assets:
        name = a.get("name", "")
        if re.search(pat, name):
            print(a.get("browser_download_url", ""))
            sys.exit(0)
' <<< "$gh_json" 2>/dev/null || true)"
      if [[ -n "$macos_url" ]]; then
        log "Downloading macOS BepInEx Doorstop archive from ${macos_url}"
        tmp_zip="${MACOS_BEPINEX_CACHE_ZIP}.part"
        if curl -fsSL --connect-timeout 8 --max-time 90 -o "$tmp_zip" "$macos_url" 2>/dev/null; then
          mv -f "$tmp_zip" "${MACOS_BEPINEX_CACHE_ZIP}"
        else
          rm -f "$tmp_zip"
          warn "Download of macOS BepInEx archive failed; continuing."
        fi
      fi
    else
      warn "Offline/network unavailable: could not fetch BepInEx macOS Doorstop dylib from GitHub."
    fi
  fi

  if [[ -f "${MACOS_BEPINEX_CACHE_ZIP}" ]]; then
    log "Extracting ONLY libdoorstop*.dylib and doorstop_libs/ from ${MACOS_BEPINEX_CACHE_ZIP}"
    extract_macos_doorstop_only "${MACOS_BEPINEX_CACHE_ZIP}"
  fi
fi

DOORSTOP_DYLIB="$(find_doorstop_dylib || true)"

# 4. Stage Jotunn 2.30.3 (Thunderstore cache/download -> immediate local fallback).
JOTUNN_DEST="${PROFILE_DIR}/BepInEx/plugins/Jotunn/Jotunn.dll"
JOTUNN_TS_ZIP="${PROFILE_DIR}/cache/ValheimModding-Jotunn-2.30.3.zip"
JOTUNN_SOURCE="existing"

if [[ ! -f "${JOTUNN_DEST}" || "$REFRESH" -eq 1 ]]; then
  if [[ ! -f "${JOTUNN_TS_ZIP}" && "$OFFLINE" -eq 0 && ! -f "${JOTUNN_CACHE_DLL}" ]]; then
    log "Attempting to download ValheimModding-Jotunn-2.30.3 from Thunderstore..."
    tmp_zip="${JOTUNN_TS_ZIP}.part"
    if curl -fsSL --connect-timeout 6 --max-time 45 -o "$tmp_zip" \
      "https://thunderstore.io/package/download/ValheimModding/Jotunn/2.30.3/" 2>/dev/null; then
      mv -f "$tmp_zip" "${JOTUNN_TS_ZIP}"
    else
      rm -f "$tmp_zip"
    fi
  fi

  if [[ -f "${JOTUNN_TS_ZIP}" ]]; then
    log "Extracting Jotunn 2.30.3 from ${JOTUNN_TS_ZIP}"
    tmp_j="$(mktemp -d "${PROFILE_DIR}/cache/.jotunn.XXXXXX")"
    unzip -oq "${JOTUNN_TS_ZIP}" -d "$tmp_j"
    found_j="$(find "$tmp_j" -type f -name 'Jotunn.dll' | head -n 1 || true)"
    if [[ -n "$found_j" ]]; then
      cp -f "$found_j" "${JOTUNN_DEST}"
      JOTUNN_SOURCE="Thunderstore cache (${JOTUNN_TS_ZIP})"
    fi
    rm -rf "$tmp_j"
  fi

  if [[ ! -f "${JOTUNN_DEST}" || "$JOTUNN_SOURCE" == "existing" ]]; then
    local_jotunn_candidates=(
      "${JOTUNN_CACHE_DLL}"
      "${REPO_ROOT}/.nuget/packages/jotunnlib/2.30.3/lib/net462/Jotunn.dll"
      "${HOME}/.nuget/packages/jotunnlib/2.30.3/lib/net462/Jotunn.dll"
    )
    for cand in "${local_jotunn_candidates[@]}"; do
      if [[ -f "$cand" ]]; then
        cp -f "$cand" "${JOTUNN_DEST}"
        JOTUNN_SOURCE="local cache (${cand})"
        break
      fi
    done
  fi
fi

# 5. Stage ValheimPropHunt.dll: dynamically compare mtime of Release DLL vs newest dist/ValheimPropHunt-*.zip
#    and always stage whichever is NEWER (eliminating stale-zip priority bugs).
MOD_DEST="${PROFILE_DIR}/BepInEx/plugins/ValheimPropHunt/ValheimPropHunt.dll"
MOD_SOURCE=""
MOD_ZIP="$(find_newest_dist_zip)"
MOD_BIN="${REPO_ROOT}/src/ValheimPropHunt/bin/Release/net48/ValheimPropHunt.dll"

if [[ -f "${MOD_BIN}" && -n "${MOD_ZIP}" && -f "${MOD_ZIP}" ]]; then
  if is_file_newer "${MOD_BIN}" "${MOD_ZIP}"; then
    cp -f "${MOD_BIN}" "${MOD_DEST}"
    MOD_SOURCE="build (${MOD_BIN}, newer than $(basename "${MOD_ZIP}"))"
  else
    unzip -o -j -q "${MOD_ZIP}" "plugins/ValheimPropHunt/ValheimPropHunt.dll" -d "${PROFILE_DIR}/BepInEx/plugins/ValheimPropHunt"
    MOD_SOURCE="archive (${MOD_ZIP})"
  fi
elif [[ -f "${MOD_BIN}" ]]; then
  cp -f "${MOD_BIN}" "${MOD_DEST}"
  MOD_SOURCE="build (${MOD_BIN})"
elif [[ -n "${MOD_ZIP}" && -f "${MOD_ZIP}" ]]; then
  unzip -o -j -q "${MOD_ZIP}" "plugins/ValheimPropHunt/ValheimPropHunt.dll" -d "${PROFILE_DIR}/BepInEx/plugins/ValheimPropHunt"
  MOD_SOURCE="archive (${MOD_ZIP})"
else
  warn "ValheimPropHunt.dll not found in dist/ or Release output. Build the mod first with: dotnet build -c Release"
fi

# 6. Strip quarantine / extended attributes across the entire staged profile AFTER all downloads & extractions.
#    Uses -s so symlinks into vanilla Valheim.app are NEVER followed or modified.
if command -v xattr >/dev/null 2>&1; then
  xattr -crs "${PROFILE_DIR}" 2>/dev/null || true
fi

# 7. Print crisp staging status summary.
echo ""
echo "========================================================================"
echo " Valheim Prop Hunt — macOS Non-Destructive Modded Profile Summary"
echo "========================================================================"
echo " Profile directory : ${PROFILE_DIR}"
echo " Vanilla source    : ${VALHEIM_APP_PATH} (UNMODIFIED / READ-ONLY)"
echo " Overlay bundle    : ${OVERLAY_STATUS}"
echo " steam_appid.txt   : $(cat "${PROFILE_DIR}/steam_appid.txt" 2>/dev/null || echo 'MISSING')"

if [[ -f "${PRELOADER_DLL}" ]]; then
  echo " BepInEx core      : READY (${PRELOADER_DLL}, $(file_size_bytes "${PRELOADER_DLL}") bytes)"
else
  echo " BepInEx core      : MISSING (${PRELOADER_DLL})"
fi

if [[ -n "${DOORSTOP_DYLIB}" && -f "${DOORSTOP_DYLIB}" ]]; then
  echo " Doorstop dylib    : READY (${DOORSTOP_DYLIB}) [archs: $(get_binary_archs "${DOORSTOP_DYLIB}")]"
else
  echo " Doorstop dylib    : MISSING (no libdoorstop*.dylib staged yet)"
fi

if [[ -f "${JOTUNN_DEST}" ]]; then
  echo " Jotunn 2.30.3     : READY (${JOTUNN_DEST}, $(file_size_bytes "${JOTUNN_DEST}") bytes, via ${JOTUNN_SOURCE})"
else
  echo " Jotunn 2.30.3     : MISSING"
fi

if [[ -f "${MOD_DEST}" ]]; then
  echo " ValheimPropHunt   : READY (${MOD_DEST}, $(file_size_bytes "${MOD_DEST}") bytes, sha256:$(sha256_short "${MOD_DEST}"), via ${MOD_SOURCE})"
else
  echo " ValheimPropHunt   : MISSING"
fi

if [[ ! -f "${PRELOADER_DLL}" || -z "${DOORSTOP_DYLIB}" ]]; then
  echo "------------------------------------------------------------------------"
  echo " ACTION NEEDED (for first live launch):"
  echo "   Re-run with internet access to fetch BepInExPack_Valheim + macOS Doorstop:"
  echo "     bash scripts/setup-macos-modded.sh --refresh"
  echo "   Or place cached archives in ${PROFILE_DIR}/cache/:"
  echo "     - BepInExPack_Valheim.zip"
  echo "     - BepInEx_macos_universal.zip (from github.com/BepInEx/BepInEx/releases)"
  if [[ -n "${BEPINEX_NOTE}" ]]; then
    echo "   Note: ${BEPINEX_NOTE}"
  fi
fi
echo "========================================================================"
