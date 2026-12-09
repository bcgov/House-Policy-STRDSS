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

# --- Input validation -------------------------------------------------------------------------------
# The geometry is stored (and later compared against SRID 4326 points) without any reprojection, so every
# input must already be geographic longitude/latitude in BC. ogr2ogr -a_srs only relabels coordinates; it
# never transforms them, so a projected file (e.g. BC Albers, metres) would be silently stored as "WGS84".
# Any input that fails these checks rejects the whole run, before the database is touched.
BC_LON_MIN=-140; BC_LON_MAX=-113   # BC spans roughly -139.1 .. -114.0
BC_LAT_MIN=47;   BC_LAT_MAX=61     # BC spans roughly  48.3 ..  60.0

# validate_source_crs <gml>: prints one line per problem and returns 1 if any layer is unusable.
# Per layer: it must contain features; its declared CRS (if any) must be geographic, not projected; and
# the extent computed from the features must be degrees inside the BC bounding box.
validate_source_crs() {
  local gml="$1" info
  info="$(ogrinfo -so -al "$gml" 2>&1)" || { echo "cannot be read by ogrinfo: $info"; return 1; }
  awk -v lon_min="$BC_LON_MIN" -v lon_max="$BC_LON_MAX" -v lat_min="$BC_LAT_MIN" -v lat_max="$BC_LAT_MAX" '
    function finish() {
      if (layer == "") return
      layers_seen++
      if (count == "" || count + 0 == 0) { print "layer " layer ": has no features"; bad = 1 }
      if (!have_extent) { print "layer " layer ": no extent could be computed"; bad = 1 }
      else if (minx < lon_min || maxx > lon_max || miny < lat_min || maxy > lat_max) {
        printf "layer %s: extent (%s, %s) - (%s, %s) is outside the BC longitude/latitude range (%s..%s, %s..%s); the coordinates are not degrees or not in BC\n", layer, minx, miny, maxx, maxy, lon_min, lon_max, lat_min, lat_max
        bad = 1
      }
      if (srs != "unknown" && srs != "geographic") { print "layer " layer ": declared CRS is not geographic (" srs_text ")"; bad = 1 }
    }
    /^Layer name:/ { finish(); layer = $3; count = ""; have_extent = 0; srs = "unknown"; srs_text = ""; next }
    /^Feature Count:/ { count = $3; next }
    /^Extent:/ {
      line = $0; gsub(/[(),]/, " ", line); n = split(line, f, " ")
      minx = f[2] + 0; miny = f[3] + 0; maxx = f[5] + 0; maxy = f[6] + 0
      have_extent = (n >= 6); next
    }
    /^Layer SRS WKT:/ {
      getline first; srs_text = substr(first, 1, 60)
      if (first ~ /^\(unknown\)/) srs = "unknown"
      else if (first ~ /^(GEOGCRS|GEOGCS)\[/) srs = "geographic"
      else srs = "other"
      next
    }
    END { finish(); if (layers_seen == 0) { print "no layers found"; bad = 1 }; exit bad ? 1 : 0 }
  ' <<<"$info"
}

# validate_sql_srid <sql>: the generated staging table must use SRID 4326, the SRID the application
# passes to dss_containing_organization_id. Anything else (including 0 = no CRS) would fail or mismatch.
validate_sql_srid() {
  local sql="$1" srids
  srids="$(grep -oP "AddGeometryColumn\('[^']*','[^']*','[^']*',\K-?[0-9]+" "$sql" | sort -u | paste -sd, -)"
  if [[ "$srids" != "4326" ]]; then
    echo "geometry column SRID is '${srids:-none}', expected 4326"
    return 1
  fi
}

# --- Conversion -------------------------------------------------------------------------------------
declare -A STEP_SQL=() STEP_TABLE=() STEP_LABEL=() STEP_MERGE=()

convert_reserves() {
  local gml sql table
  gml="$(find_gml 'AL_TA_BC_2_*_eng.gml')"
  log "Reserve lands source: $gml"
  sql="$WORK_DIR/AL_TA_BC.sql"
  # The file declares an FME-specific CRS name (_LL-CSRS_0) that GDAL does not recognise, so the CRS has to
  # be assigned. validate_source_crs has already confirmed the coordinates really are lon/lat degrees in BC.
  ogr2ogr "$sql" "$gml" -nlt GEOMETRY -a_srs EPSG:4326
  # Staging table is named after the file version, e.g. public.al_ta_bc_2_167_eng
  table="$(grep -m1 -oP '^CREATE TABLE "public"\."\K[^"]+' "$sql")" \
    || die "Could not determine staging table name from $sql"
  log "Staging table: public.$table"
  STEP_SQL[reserves]="$sql"; STEP_TABLE[reserves]="$table"; STEP_LABEL[reserves]="reserve lands"
}

# convert_bcgw <step> <label> <gml name> <staging table> <merge sql>
convert_bcgw() {
  local step="$1" label="$2" name="$3" table="$4" merge="$5" gml sql
  gml="$(find_gml "$name.gml")"
  log "$label source: $gml"
  sql="$WORK_DIR/$name.sql"
  ogr2ogr "$sql" "$gml" -nlt GEOMETRY
  grep -qF "\"WHSE_LEGAL_ADMIN_BOUNDARIES\".\"$table\"" "$sql" \
    || die "$sql does not create WHSE_LEGAL_ADMIN_BOUNDARIES.$table; check the layer name in the GML"
  STEP_SQL[$step]="$sql"; STEP_TABLE[$step]="$table"; STEP_LABEL[$step]="$label"; STEP_MERGE[$step]="$merge"
}

# --- Load and merge ---------------------------------------------------------------------------------
# load_sql <file.sql>: load an ogr2ogr-generated file (drops and recreates its staging table)
load_sql() {
  log "Loading $1"
  psql_run -f "$1"
}

load_step() {
  local step="$1"
  case "$step" in
    reserves)
      load_sql "${STEP_SQL[$step]}"
      [[ $NO_MERGE -eq 1 ]] && return
      log "Merging ${STEP_LABEL[$step]} into dss_organization"
      psql_run -1 -v "al_table=${STEP_TABLE[$step]}" -f "$SQL_DIR/merge_reserves.sql"
      ;;
    *)
      psql_run -c 'CREATE SCHEMA IF NOT EXISTS "WHSE_LEGAL_ADMIN_BOUNDARIES"'
      load_sql "${STEP_SQL[$step]}"
      [[ $NO_MERGE -eq 1 ]] && return
      log "Merging ${STEP_LABEL[$step]} into dss_organization"
      psql_run -1 -f "$SQL_DIR/${STEP_MERGE[$step]}"
      ;;
  esac
}

extract_zips

# Fail early if any requested file is missing, before touching the database
declare -A STEP_GML=()
for step in "${STEPS[@]}"; do
  case "$step" in
    reserves) STEP_GML[$step]="$(find_gml 'AL_TA_BC_2_*_eng.gml')" ;;
    treaty) STEP_GML[$step]="$(find_gml 'FNT_TREATY_LAND_SP.gml')" ;;
    admin) STEP_GML[$step]="$(find_gml 'ABMS_LGL_ADMIN_AREAS_SVW.gml')" ;;
  esac
done

# Reject the whole run if ANY input has a CRS/coordinate problem (nothing is converted or loaded yet)
invalid=0
for step in "${STEPS[@]}"; do
  if ! problems="$(validate_source_crs "${STEP_GML[$step]}")"; then
    invalid=1
    echo "REJECTED ${STEP_GML[$step]}:" >&2
    sed 's/^/    /' <<<"$problems" >&2
  fi
done
[[ $invalid -eq 0 ]] || die "One or more input files failed CRS validation; the whole run was rejected and nothing was loaded."
log "Input CRS validation passed (geographic lon/lat within BC)"

# Convert everything first and check the result, so a bad file cannot leave a half-completed run
for step in "${STEPS[@]}"; do
  case "$step" in
    reserves) convert_reserves ;;
    treaty) convert_bcgw treaty "Modern treaty lands" FNT_TREATY_LAND_SP fnt_treaty_land_sp merge_treaty_lands.sql ;;
    admin) convert_bcgw admin "Administrative areas" ABMS_LGL_ADMIN_AREAS_SVW abms_lgl_admin_areas_svw merge_admin_areas.sql ;;
  esac
done
invalid=0
for step in "${STEPS[@]}"; do
  if ! problems="$(validate_sql_srid "${STEP_SQL[$step]}")"; then
    invalid=1
    echo "REJECTED ${STEP_SQL[$step]}: $problems" >&2
  fi
done
[[ $invalid -eq 0 ]] || die "One or more converted files do not use SRID 4326; the whole run was rejected and nothing was loaded."

if [[ $CONVERT_ONLY -eq 1 ]]; then log "Done (convert only)"; exit 0; fi

check_connection
for step in "${STEPS[@]}"; do load_step "$step"; done

log "Done"
