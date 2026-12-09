#!/usr/bin/env bash
# STR DSS jurisdiction geometry refresh (see Confluence "STR DSS Jurisdiction Geometry Refresh").
# For each dataset: ogr2ogr (GML -> .sql), psql (load staging table), psql (MERGE into dss_organization).
set -euo pipefail

DATA_DIR="${DATA_DIR:-/data}"
WORK_DIR="${WORK_DIR:-/work}"
SQL_DIR="$(dirname "$(readlink -f "$0")")/sql"
export PGCLIENTENCODING="${PGCLIENTENCODING:-UTF8}"

CONVERT_ONLY=0
NO_MERGE=0
STEPS=()

usage() {
  cat <<'EOF'
Usage: refresh.sh [options] <dataset>...

Datasets:
  reserves   First Nations Reserve Lands   (AL_TA_BC_2_<nnn>_eng.gml)
  treaty     Modern Treaty Lands           (FNT_TREATY_LAND_SP.gml)
  admin      Municipalities / Regional Districts / Electoral Areas / Islands Trust
                                           (ABMS_LGL_ADMIN_AREAS_SVW.gml)
  all        All of the above

Options:
  --convert-only   Only run ogr2ogr to produce the .sql files (no database connection needed)
  --no-merge       Load the staging tables but do not MERGE into dss_organization
  -h, --help       Show this help

GML files are searched for (case-insensitive) anywhere under $DATA_DIR (default /data), either loose
or inside .zip files (the GML is extracted automatically).
Generated .sql files are written to $WORK_DIR (default /work).
Database connection comes from PGHOST, PGPORT, PGDATABASE, PGUSER, PGPASSWORD.
EOF
}

while [[ $# -gt 0 ]]; do
  case "$1" in
    --convert-only) CONVERT_ONLY=1 ;;
    --no-merge) NO_MERGE=1 ;;
    -h|--help) usage; exit 0 ;;
    all) STEPS=(reserves treaty admin) ;;
    reserves|treaty|admin) STEPS+=("$1") ;;
    *) echo "Unknown argument: $1" >&2; usage >&2; exit 2 ;;
  esac
  shift
done

if [[ ${#STEPS[@]} -eq 0 ]]; then usage >&2; exit 2; fi

mkdir -p "$WORK_DIR"

log() { echo "[$(date +%H:%M:%S)] $*"; }
die() { echo "ERROR: $*" >&2; exit 1; }

# Downloads often arrive as .zip files. Extract the GML files we need from every .zip under $DATA_DIR
# into a scratch folder (removed on exit); find_gml searches it as well as $DATA_DIR.
UNZIP_DIR="$(mktemp -d "$WORK_DIR/unzipped.XXXXXX")"
trap 'rm -rf "$UNZIP_DIR"' EXIT

extract_zips() {
  local zip n=0 rc
  while IFS= read -r -d '' zip; do
    n=$((n + 1))
    mkdir -p "$UNZIP_DIR/$n"
    # -C: case-insensitive matching. Exit code 11 just means some pattern matched nothing in this zip
    # (each zip normally holds only one of the three datasets), so judge by what was extracted.
    rc=0
    unzip -qq -o -C "$zip" '*AL_TA_BC_2_*_eng.gml' '*FNT_TREATY_LAND_SP.gml' '*ABMS_LGL_ADMIN_AREAS_SVW.gml' \
      -d "$UNZIP_DIR/$n" 2>/dev/null || rc=$?
    [[ $rc -eq 0 || $rc -eq 11 ]] || die "Could not unzip $zip (unzip exit code $rc)"
    if [[ -n "$(find "$UNZIP_DIR/$n" -type f -print -quit)" ]]; then
      log "Extracted from $(basename "$zip"): $(find "$UNZIP_DIR/$n" -type f -printf '%f ' )"
    else
      log "No dataset GML found in $(basename "$zip"); skipped"
    fi
  done < <(find "$DATA_DIR" -type f -iname '*.zip' -print0 | sort -z)
}

# find_gml <name-pattern>: prints the matching file (loose or extracted from a zip);
# picks the highest version if several match
find_gml() {
  local matches
  # Sort by file name (version aware) so the version number decides, not the folder it was found in
  matches="$(find "$DATA_DIR" "$UNZIP_DIR" -type f -iname "$1" -printf '%f\t%p\n' \
    | sort -t "$(printf '\t')" -k1,1V -k2,2 | cut -f2-)"
  [[ -n "$matches" ]] || die "No file matching '$1' found under $DATA_DIR"
  if [[ "$(wc -l <<<"$matches")" -gt 1 ]]; then
    log "WARNING: several files match '$1'; using the last one:" >&2
    sed 's/^/    /' <<<"$matches" >&2
  fi
  tail -n 1 <<<"$matches"
}

psql_run() { psql -v ON_ERROR_STOP=1 -X -q "$@"; }

check_connection() {
  local v
  for v in PGHOST PGDATABASE PGUSER; do
    [[ -n "${!v:-}" ]] || die "$v is not set. Copy .env.example to .env and edit it (not needed with --convert-only)."
  done
  log "Checking database connection (${PGUSER:-?}@${PGHOST:-?}:${PGPORT:-5432}/${PGDATABASE:-?})"
  psql_run -tA -c "select 'connected to ' || current_database() || ', PostGIS ' || postgis_version()" \
    || die "Cannot connect, or PostGIS is not installed in the target database"
  psql_run -tA -c "select count(*) from dss_organization" >/dev/null \
    || die "dss_organization not found; is this a STR DSS database?"
}

# load_sql <file.sql>: load an ogr2ogr-generated file (drops and recreates its staging table)
load_sql() {
  log "Loading $1"
  psql_run -f "$1"
}

run_reserves() {
  local gml sql table
  gml="$(find_gml 'AL_TA_BC_2_*_eng.gml')"
  log "Reserve lands source: $gml"
  sql="$WORK_DIR/AL_TA_BC.sql"
  ogr2ogr "$sql" "$gml" -nlt GEOMETRY -a_srs EPSG:4326
  # Staging table is named after the file version, e.g. public.al_ta_bc_2_167_eng
  table="$(grep -m1 -oP '^CREATE TABLE "public"\."\K[^"]+' "$sql")" \
    || die "Could not determine staging table name from $sql"
  log "Staging table: public.$table"
  [[ $CONVERT_ONLY -eq 1 ]] && return
  load_sql "$sql"
  [[ $NO_MERGE -eq 1 ]] && return
  log "Merging reserve lands into dss_organization"
  psql_run -1 -v "al_table=$table" -f "$SQL_DIR/merge_reserves.sql"
}

# run_bcgw <label> <gml name> <staging table> <merge sql>
run_bcgw() {
  local label="$1" name="$2" table="$3" merge="$4" gml sql
  gml="$(find_gml "$name.gml")"
  log "$label source: $gml"
  sql="$WORK_DIR/$name.sql"
  ogr2ogr "$sql" "$gml" -nlt GEOMETRY
  grep -qF "\"WHSE_LEGAL_ADMIN_BOUNDARIES\".\"$table\"" "$sql" \
    || die "$sql does not create WHSE_LEGAL_ADMIN_BOUNDARIES.$table; check the layer name in the GML"
  [[ $CONVERT_ONLY -eq 1 ]] && return
  psql_run -c 'CREATE SCHEMA IF NOT EXISTS "WHSE_LEGAL_ADMIN_BOUNDARIES"'
  load_sql "$sql"
  [[ $NO_MERGE -eq 1 ]] && return
  log "Merging $label into dss_organization"
  psql_run -1 -f "$SQL_DIR/$merge"
}

extract_zips

# Fail early if any requested file is missing, before touching the database
for step in "${STEPS[@]}"; do
  case "$step" in
    reserves) find_gml 'AL_TA_BC_2_*_eng.gml' >/dev/null ;;
    treaty) find_gml 'FNT_TREATY_LAND_SP.gml' >/dev/null ;;
    admin) find_gml 'ABMS_LGL_ADMIN_AREAS_SVW.gml' >/dev/null ;;
  esac
done

[[ $CONVERT_ONLY -eq 1 ]] || check_connection

for step in "${STEPS[@]}"; do
  case "$step" in
    reserves) run_reserves ;;
    treaty) run_bcgw "Modern treaty lands" FNT_TREATY_LAND_SP fnt_treaty_land_sp merge_treaty_lands.sql ;;
    admin) run_bcgw "Administrative areas" ABMS_LGL_ADMIN_AREAS_SVW abms_lgl_admin_areas_svw merge_admin_areas.sql ;;
  esac
done

log "Done"
