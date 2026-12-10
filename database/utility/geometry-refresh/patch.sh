#!/usr/bin/env bash
# Patch the geometry of individual jurisdictions in dss_organization from zipped geometry files
# (file geodatabase .gdb, shapefile, GeoPackage, GeoJSON or GML inside each .zip).
# Dry run by default: nothing is committed unless --apply is given.
set -euo pipefail

PATCH_DIR="${PATCH_DIR:-/patches}"
WORK_DIR="${WORK_DIR:-/work}"
SQL_DIR="$(dirname "$(readlink -f "$0")")/sql"
export PGCLIENTENCODING="${PGCLIENTENCODING:-UTF8}"

KIND=admin
APPLY=0
INSERT_NEW=0
OVERLAP_M2=1000
FILES=()

usage() {
  cat <<'EOF'
Usage: patch.sh [options] [zip-file ...]

Replaces the geometry of the jurisdictions found in the given .zip files. With no files named,
every .zip under $PATCH_DIR (default /patches) is used. All files in one run must be the same
kind of jurisdiction.

Options:
  --kind <kind>      What the features are (default: admin)
                       admin     municipalities, electoral areas, etc.  organization_cd LGS_LAA_<ADMINISTRATIVE_AREA_ID>
                       reserves  First Nations reserve lands             organization_cd LGS_IR_<ALCODE>
                       treaty    modern treaty lands                     organization_cd LGS_FNTL_<TREATY_LAND_ID>
  --apply            Commit the changes. Without it the run is rolled back after printing the report.
  --insert-new       Insert features that match no existing organization (otherwise they block --apply).
  --overlap-m2 <n>   Report overlaps with neighbouring jurisdictions larger than n square metres (default 1000)
  -h, --help         Show this help

Each feature is matched to an organization by its id property (see --kind), or, when the file has no
id property, by exact (case-insensitive) organization name. Only area_geometry is changed on existing rows.
EOF
}

while [[ $# -gt 0 ]]; do
  case "$1" in
    --kind) KIND="${2:?--kind needs a value}"; shift ;;
    --apply) APPLY=1 ;;
    --insert-new) INSERT_NEW=1 ;;
    --overlap-m2) OVERLAP_M2="${2:?--overlap-m2 needs a value}"; shift ;;
    -h|--help) usage; exit 0 ;;
    -*) echo "Unknown option: $1" >&2; usage >&2; exit 2 ;;
    *) FILES+=("$1") ;;
  esac
  shift
done

case "$KIND" in
  admin)    CODE_PREFIX=LGS_LAA_;  ID_PROP=ADMINISTRATIVE_AREA_ID; ID_PAD=0; NAME_PROP=ADMINISTRATIVE_AREA_NAME; NAME_WITH_ID=0; NEW_ACTIVE=false; NEW_EXEMPT=false; MANAGING_CD=LGNONE ;;
  reserves) CODE_PREFIX=LGS_IR_;   ID_PROP=ALCODE;                 ID_PAD=5; NAME_PROP=NAME1;                   NAME_WITH_ID=0; NEW_ACTIVE=true;  NEW_EXEMPT=true;  MANAGING_CD=LGXFN_RESERVE ;;
  treaty)   CODE_PREFIX=LGS_FNTL_; ID_PROP=TREATY_LAND_ID;         ID_PAD=0; NAME_PROP=FIRST_NATION_NAME;       NAME_WITH_ID=1; NEW_ACTIVE=false; NEW_EXEMPT=true;  MANAGING_CD=LGNONE ;;
  *) echo "Unknown --kind '$KIND' (expected admin, reserves or treaty)" >&2; exit 2 ;;
esac

log() { echo "[$(date +%H:%M:%S)] $*"; }
die() { echo "ERROR: $*" >&2; exit 1; }

for v in PGHOST PGDATABASE PGUSER; do
  [[ -n "${!v:-}" ]] || die "$v is not set. Copy .env.example to .env and edit it."
done

# Resolve the zip files to process
ZIPS=()
if [[ ${#FILES[@]} -gt 0 ]]; then
  for f in "${FILES[@]}"; do
    if [[ -f "$f" ]]; then ZIPS+=("$f")
    elif [[ -f "$PATCH_DIR/$f" ]]; then ZIPS+=("$PATCH_DIR/$f")
    else die "File not found: $f (looked in the current folder and $PATCH_DIR)"
    fi
  done
else
  while IFS= read -r -d '' f; do ZIPS+=("$f"); done < <(find "$PATCH_DIR" -type f -iname '*.zip' -print0 | sort -z)
fi
[[ ${#ZIPS[@]} -gt 0 ]] || die "No .zip files found under $PATCH_DIR"

mkdir -p "$WORK_DIR"
OUT="$WORK_DIR/patch_features.jsonl"
: > "$OUT"
TMP="$(mktemp -d)"
trap 'rm -rf "$TMP"' EXIT

json_escape() { local s="$1"; s="${s//\\/\\\\}"; s="${s//\"/\\\"}"; printf '%s' "$s"; }

total=0
n=0
for zip in "${ZIPS[@]}"; do
  n=$((n + 1))
  dest="$TMP/$n"
  mkdir -p "$dest"
  log "Reading $(basename "$zip")"
  unzip -q -o "$zip" -d "$dest" || die "Could not unzip $zip"

  # Datasets: *.gdb folders, shapefiles, GeoPackages, GeoJSON and GML files (any folder layout)
  datasets=()
  while IFS= read -r -d '' ds; do datasets+=("$ds"); done < <(
    find "$dest" \( -type d -iname '*.gdb' -prune -o -type f \( -iname '*.shp' -o -iname '*.gpkg' -o -iname '*.geojson' -o -iname '*.gml' \) \) -print0 \
      | sort -z)
  # A geodatabase zipped without its *.gdb folder (files at the zip root or in an arbitrarily named folder):
  # recognise it by its system catalog table and use the folder that holds it
  while IFS= read -r -d '' t; do
    d="$(dirname "$t")"
    [[ "${d,,}" == *.gdb ]] || datasets+=("$d")
  done < <(find "$dest" -type f -iname 'a00000001.gdbtable' -print0 | sort -z)

  found=0
  label="$(json_escape "$(basename "$zip")")"
  for ds in "${datasets[@]}"; do
    layers="$(ogrinfo -ro "$ds" 2>/dev/null | sed -nE 's/^(Layer: |[0-9]+: )(.*) \((.*)\)$/\2|\3/p' || true)"
    while IFS='|' read -r layer gtype; do
      [[ -n "$layer" && "$gtype" != "None" ]] || continue
      count_before=$(wc -l < "$OUT")
      ogr2ogr -f GeoJSONSeq /vsistdout/ "$ds" "$layer" -t_srs EPSG:4326 -mapFieldType DateTime=String </dev/null \
        | LBL="$label" awk '{ print "{\"source\":\"" ENVIRON["LBL"] "\",\"feature\":" $0 "}" }' >> "$OUT"
      added=$(( $(wc -l < "$OUT") - count_before ))
      log "    layer '$layer' ($gtype): $added feature(s)"
      total=$((total + added)); found=1
    done <<<"$layers"
  done
  [[ $found -eq 1 ]] || die "No readable geometry layer found in $zip"
done
[[ $total -gt 0 ]] || die "No features were read"
log "Staged $total feature(s) from ${#ZIPS[@]} file(s); kind=$KIND; $([[ $APPLY -eq 1 ]] && echo APPLY || echo 'dry run')"

# patch_geometry.sql loads patch_features.jsonl by relative path, so run from the work folder
cd "$WORK_DIR"
psql -X -q -v ON_ERROR_STOP=1 \
  -v "code_prefix=$CODE_PREFIX" -v "id_prop=$ID_PROP" -v "id_pad=$ID_PAD" \
  -v "name_prop=$NAME_PROP" -v "name_with_id=$NAME_WITH_ID" \
  -v "new_is_active=$NEW_ACTIVE" -v "new_is_straa_exempt=$NEW_EXEMPT" -v "managing_cd=$MANAGING_CD" \
  -v "insert_new=$INSERT_NEW" -v "apply=$APPLY" -v "overlap_m2=$OVERLAP_M2" \
  -f "$SQL_DIR/patch_geometry.sql"
