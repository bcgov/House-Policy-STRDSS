# Jurisdiction geometry refresh (Docker)

Runs the steps from the Confluence page
[STR DSS Jurisdiction Geometry Refresh](https://hous-hpb.atlassian.net/wiki/spaces/DSS/pages/171638798/STR+DSS+Jurisdiction+Geometry+Refresh)
inside a container, so `ogr2ogr` and `psql` do not need to be installed locally. Only Docker is required.

For each dataset it:

1. converts the GML to SQL with `ogr2ogr` (UTF-8, so no encoding checks are needed),
2. loads the SQL into a staging table with `psql` (`public.al_ta_bc_2_<nnn>_eng`, `WHSE_LEGAL_ADMIN_BOUNDARIES.fnt_treaty_land_sp`, `WHSE_LEGAL_ADMIN_BOUNDARIES.abms_lgl_admin_areas_svw`),
3. runs the page's `MERGE INTO dss_organization` (inserts new jurisdictions, updates changed ones).

Mountain Resort Areas are not covered; the page says there is no downloadable source for them yet.

## Setup

1. Put the downloaded files anywhere under `data/` (or point `GML_DIR` at another folder). Each file can be the loose `.gml` or the `.zip` it was downloaded as; zips are opened automatically (only the GML files below are extracted, to a temporary folder that is removed afterwards). File names are matched case-insensitively:

   | Dataset | File |
   |---|---|
   | First Nations Reserve Lands | `AL_TA_BC_2_<nnn>_eng.gml` (the version number is detected; if several are present the highest is used) |
   | Modern Treaty Lands | `FNT_TREATY_LAND_SP.gml` |
   | Municipalities / Regional Districts / Electoral Areas / Islands Trust | `ABMS_LGL_ADMIN_AREAS_SVW.gml` |

2. Copy `.env.example` to `.env` and set the database connection. Use `PGHOST=host.docker.internal` for a database published on your own machine. The user must be able to create tables in `public` and the `WHSE_LEGAL_ADMIN_BOUNDARIES` schema and write to `dss_organization` (the app user `strdss<env>`, as for migrations). The database needs PostGIS and the STR DSS schema.

## Run

From this folder:

```
docker compose run --rm refresh all                 # all three datasets
docker compose run --rm refresh reserves            # or: treaty, admin (any combination)
docker compose run --rm refresh --convert-only all  # only produce the .sql files in ./output, no database needed
docker compose run --rm refresh --no-merge all      # load staging tables, skip the MERGE (to inspect first)
```

The first run builds the image. Generated `.sql` files are left in `output/`.

### Input validation

Before anything is converted or loaded, every input file is checked with ogrinfo. If **any** file fails, the whole run is rejected and nothing is loaded:

- the extent computed from the features must be longitude/latitude degrees inside BC (a projected file such as BC Albers in metres is rejected);
- a declared CRS, if there is one, must be geographic, not projected;
- after conversion, the staging table must use SRID 4326 (so a file with no CRS, SRID 0, is rejected).

The reserve-lands file declares an FME-specific CRS name that GDAL does not recognise, so its CRS is assigned with -a_srs EPSG:4326 after the extent check confirms the coordinates are degrees. Tests: docker compose run --rm --entrypoint /app/tests/test_crs_validation.sh refresh (needs docker compose build after changes).

Re-running is safe: the staging tables are dropped and recreated, and the MERGE only changes rows whose name, attributes or geometry differ.

Staging tables are left in the database afterwards, as in the manual process. Each new reserve-land file version creates a new `public.al_ta_bc_2_<nnn>_eng` table, so drop old ones when no longer needed.

Per the Confluence page, test against DEV, TST and UAT before running against Production.

## Patching individual jurisdictions from .zip files

Use this when specific boundaries are amended (for example DSS-1344) and you have replacement geometry for just those areas, rather than a full download. The `.zip` files can contain a file geodatabase (`.gdb`), shapefile, GeoPackage, GeoJSON or GML, in any folder layout. A geodatabase zipped without its `.gdb` folder (files at the root of the zip) is also recognised. Coordinates are reprojected to EPSG:4326 automatically.

1. Put the `.zip` files in `patches/` (or point `PATCH_DIR` at another folder).
2. Dry run (the default). It prints a report and rolls everything back:

   ```
   docker compose run --rm patch
   ```

3. Check the report, then commit with `--apply`:

   ```
   docker compose run --rm patch --apply
   ```

All files in one run must be the same kind of jurisdiction. Choose it with `--kind`:

| `--kind` | Matches `organization_cd` | Name used when there is no id |
|---|---|---|
| `admin` (default) municipalities, electoral areas, etc. | `LGS_LAA_<ADMINISTRATIVE_AREA_ID>` | `ADMINISTRATIVE_AREA_NAME` |
| `reserves` | `LGS_IR_<ALCODE>` | `NAME1` |
| `treaty` | `LGS_FNTL_<TREATY_LAND_ID>` | `FIRST_NATION_NAME` |

Other options: name specific zips as arguments (otherwise every `.zip` under `patches/` is used), `--insert-new`, `--overlap-m2 <n>`.

How features are handled:

- A feature is matched to an organization by its id property. If the file has no id property (some amendment files do not), it is matched by exact, case-insensitive organization name.
- Only `area_geometry` is changed on existing organizations. Name, flags and attributes are left alone, so the jurisdiction is replaced in place and not deactivated.
- A feature that matches nothing is reported as `NEW`. With `--apply` it blocks the run unless you pass `--insert-new`, which inserts it the same way the full refresh does (inactive, managed by `LGNONE` or `LGXFN_RESERVE`). New rows then need their local government assignment, `local_government_type` and `economic_region_dsc` set separately.
- If the same jurisdiction appears in several files (for example the Comox files in DSS-1344), the copies are accepted only if their geometries are identical. Otherwise the run is blocked.
- Unresolved or ambiguous names, missing geometry and conflicting copies also block `--apply`. Nothing is committed unless the whole run is clean.
- The report shows old and new area, and the area added and removed, per jurisdiction. It also lists overlaps larger than `--overlap-m2` (default 1000 m²) between the patched areas and other jurisdictions, regional districts excluded, using the state after the patch. This is for checking that neighbours were not affected.

Patching does not reassign listings. If listings need new jurisdictions, re-run the geocoder or the existing `utility/Assign_LG_Subdivisions_to_Addesses.sql` afterwards.
