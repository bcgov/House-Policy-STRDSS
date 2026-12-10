#!/usr/bin/env bash
# Tests for the CRS/SRID checks in refresh.sh (no database needed; runs refresh.sh --convert-only).
#   docker compose run --rm --entrypoint /app/tests/test_crs_validation.sh refresh
# Fixtures (tests/fixtures/*) are tiny GML files:
#   good                 lon/lat reserve (FME "_LL-CSRS_0" CRS name, like the real NRCan file)
#   albers_undeclared    BC Albers metres, but with the same unrecognised CRS name -> must be rejected
#   albers_declared      BC Albers metres declared as EPSG:3005 (treaty dataset)       -> must be rejected
#   good_treaty_4326     lon/lat declared as EPSG:4326 (treaty dataset)
#   good_treaty_nocrs    lon/lat with no CRS at all (treaty dataset)                   -> SRID 0, must be rejected
set -uo pipefail

HERE="$(dirname "$(readlink -f "$0")")"
REFRESH="$(dirname "$HERE")/refresh.sh"
FIX="$HERE/fixtures"
TMP="$(mktemp -d)"
trap 'rm -rf "$TMP"' EXIT
fails=0

# run_case <name> <expected exit: pass|reject> <step> <fixture dir>...   (several dirs are merged into one data dir)
run_case() {
  local name="$1" expect="$2" step="$3" d rc; shift 3
  local data="$TMP/$name/data" work="$TMP/$name/work"
  mkdir -p "$data" "$work"
  for d in "$@"; do cp "$FIX/$d"/*.gml "$data/"; done
  DATA_DIR="$data" WORK_DIR="$work" "$REFRESH" --convert-only $step >"$TMP/$name/out.txt" 2>&1
  rc=$?
  if [[ "$expect" == pass && $rc -eq 0 ]] || [[ "$expect" == reject && $rc -ne 0 ]]; then
    echo "PASS  $name"
  else
    echo "FAIL  $name (expected $expect, exit code $rc)"; sed 's/^/      /' "$TMP/$name/out.txt"; fails=$((fails + 1))
  fi
}

assert_contains() { # <case> <file> <fixed string> <description>
  if grep -qF -- "$3" "$TMP/$1/$2"; then echo "PASS  $1: $4"; else echo "FAIL  $1: $4"; fails=$((fails + 1)); fi
}

# --- accepted inputs -------------------------------------------------------------------------------
run_case good_reserves pass reserves good
# Converted output has SRID 4326 and the known first vertex (-123.0, 49.0), i.e. coordinates are untouched degrees
assert_contains good_reserves work/AL_TA_BC.sql "',4326,'GEOMETRY'" "geometry column SRID is 4326"
assert_contains good_reserves work/AL_TA_BC.sql "E6100000" "EWKB carries SRID 4326"
assert_contains good_reserves work/AL_TA_BC.sql "0000000000C05EC00000000000804840" "first vertex is exactly (-123.0, 49.0)"
run_case good_treaty_4326 pass treaty good_treaty_4326

# --- rejected inputs -------------------------------------------------------------------------------
run_case albers_undeclared reject reserves albers_undeclared
assert_contains albers_undeclared out.txt "outside the BC longitude/latitude range" "reports the out-of-range extent"
run_case albers_declared reject treaty albers_declared
assert_contains albers_declared out.txt "declared CRS is not geographic" "reports the projected CRS"
run_case treaty_without_crs reject treaty good_treaty_nocrs
assert_contains treaty_without_crs out.txt "expected 4326" "reports the wrong SRID"

# One bad file rejects the whole run, even when the other dataset is fine, and nothing is converted
run_case mixed_run reject "reserves treaty" good albers_declared
assert_contains mixed_run out.txt "the whole run was rejected" "whole run rejected"
if [[ -z "$(find "$TMP/mixed_run/work" -name '*.sql' -print -quit)" ]]; then
  echo "PASS  mixed_run: no .sql produced for the good file"
else
  echo "FAIL  mixed_run: .sql files were produced before rejection"; fails=$((fails + 1))
fi

echo
if [[ $fails -eq 0 ]]; then echo "All CRS validation tests passed"; else echo "$fails test(s) failed"; exit 1; fi
