-- Patch the geometry of individual jurisdictions in dss_organization from GeoJSON-sequence features
-- staged by patch.sh in $WORK_DIR/patch_features.jsonl (patch.sh runs psql from that folder) (one {"source":..., "feature":...} object per line,
-- already reprojected to EPSG:4326). Everything runs in one transaction that is rolled back
-- unless patch.sh was given --apply and nothing blocks the run.
--
-- psql variables (set by patch.sh from --kind):
--   code_prefix       organization_cd prefix, e.g. LGS_LAA_
--   id_prop           feature property holding the id that follows the prefix, e.g. ADMINISTRATIVE_AREA_ID
--   id_pad            zero-pad width of that id in organization_cd (0 = none)
--   name_prop         feature property holding the jurisdiction name (fallback match key, and name for new rows)
--   name_with_id      1 = new row names are '<name> - <id>' (treaty lands)
--   new_is_active, new_is_straa_exempt, managing_cd   defaults for rows inserted with --insert-new
--   insert_new        1 = insert features that do not match an existing organization
--   apply             1 = commit, 0 = roll back (dry run)
--   overlap_m2        overlap with a neighbouring jurisdiction above this area is reported
\set ON_ERROR_STOP on
\pset null '(null)'

BEGIN;

CREATE TEMP TABLE patch_raw (line text) ON COMMIT DROP;
\copy patch_raw (line) from 'patch_features.jsonl' with (format csv, quote E'\x01', delimiter E'\x02')

-- 1. Parse features: lower-case property names, force 2D multipolygon, repair invalid geometry
CREATE TEMP TABLE patch_feature ON COMMIT DROP AS
SELECT
  row_number() OVER () AS seq,
  d.doc->>'source' AS source_file,
  (SELECT coalesce(jsonb_object_agg(lower(p.k), p.v) FILTER (WHERE p.v <> 'null'::jsonb), '{}'::jsonb)
     FROM jsonb_each(d.doc->'feature'->'properties') AS p(k, v)) AS props,
  g.geom_raw
FROM (SELECT line::jsonb AS doc FROM patch_raw) AS d
CROSS JOIN LATERAL (
  SELECT CASE WHEN d.doc->'feature'->'geometry' = 'null'::jsonb THEN NULL
         ELSE ST_Multi(ST_Force2D(ST_SetSRID(ST_GeomFromGeoJSON((d.doc->'feature'->'geometry')::text), 4326))) END AS geom_raw
) AS g;

ALTER TABLE patch_feature ADD COLUMN geom geometry, ADD COLUMN was_invalid boolean;
UPDATE patch_feature SET
  was_invalid = NOT ST_IsValid(geom_raw),
  geom = CASE WHEN ST_IsValid(geom_raw) THEN geom_raw
         ELSE ST_Multi(ST_CollectionExtract(ST_MakeValid(geom_raw), 3)) END
WHERE geom_raw IS NOT NULL;

-- 2. Work out which organization each feature targets: by id property, else by exact (case-insensitive) name
CREATE TEMP TABLE patch_target ON COMMIT DROP AS
SELECT
  f.*,
  f.props->>lower(:'id_prop') AS feature_id,
  CASE WHEN f.props->>lower(:'id_prop') IS NOT NULL THEN
    concat(:'code_prefix', lpad(f.props->>lower(:'id_prop'), greatest(:id_pad, length(f.props->>lower(:'id_prop'))), '0'))
  END AS cd_by_id,
  n.match_count AS name_matches,
  n.match_cd AS cd_by_name
FROM patch_feature AS f
CROSS JOIN LATERAL (
  SELECT count(*) AS match_count, min(o.organization_cd) AS match_cd
  FROM dss_organization AS o
  WHERE left(o.organization_cd, length(:'code_prefix')) = :'code_prefix'
    AND lower(btrim(o.organization_nm)) = lower(btrim(f.props->>lower(:'name_prop')))
) AS n;

CREATE TEMP TABLE patch_resolved ON COMMIT DROP AS
SELECT t.*,
  CASE
    WHEN t.cd_by_id IS NOT NULL THEN t.cd_by_id
    WHEN t.name_matches = 1 THEN t.cd_by_name
  END AS org_cd,
  CASE
    WHEN t.cd_by_id IS NOT NULL THEN 'id'
    WHEN t.name_matches = 1 THEN 'name'
  END AS matched_by
FROM patch_target AS t;

-- 3. One row per target organization; several features for the same organization are only accepted when identical
CREATE TEMP TABLE patch_final ON COMMIT DROP AS
SELECT DISTINCT ON (x.org_cd)
  x.org_cd, x.matched_by, x.feature_id,
  string_agg(x.source_file, ' + ') OVER (PARTITION BY x.org_cd) AS source_files,
  x.props, x.geom, x.was_invalid,
  bool_and(ST_Equals(x.geom, x.first_geom)) OVER (PARTITION BY x.org_cd) AS copies_agree,
  count(*) OVER (PARTITION BY x.org_cd) AS feature_count
FROM (
  SELECT r.*, first_value(r.geom) OVER (PARTITION BY r.org_cd ORDER BY r.seq) AS first_geom
  FROM patch_resolved AS r
  WHERE r.org_cd IS NOT NULL AND r.geom IS NOT NULL
) AS x
ORDER BY x.org_cd, x.seq;

ALTER TABLE patch_final ADD COLUMN organization_id bigint, ADD COLUMN old_nm text, ADD COLUMN old_geom geometry, ADD COLUMN status text;
UPDATE patch_final AS p SET
  organization_id = o.organization_id,
  old_nm = o.organization_nm,
  old_geom = ST_SetSRID(o.area_geometry, 4326)
FROM dss_organization AS o
WHERE o.organization_cd = p.org_cd;
UPDATE patch_final SET status = CASE
  WHEN NOT copies_agree THEN 'CONFLICT'
  WHEN organization_id IS NULL THEN 'NEW'
  WHEN old_geom IS NOT NULL AND ST_Equals(old_geom, geom) THEN 'UNCHANGED'
  ELSE 'UPDATE' END;

-- 4. Features that cannot be applied
CREATE TEMP TABLE patch_problem ON COMMIT DROP AS
SELECT r.source_file, coalesce(r.props->>lower(:'name_prop'), '(no name)') AS feature_name,
  CASE
    WHEN r.geom IS NULL THEN 'NO GEOMETRY'
    WHEN r.name_matches > 1 THEN 'AMBIGUOUS: name matches ' || r.name_matches || ' organizations and no ' || :'id_prop' || ' present'
    ELSE 'UNRESOLVED: no ' || :'id_prop' || ' and no organization with that name'
  END AS problem
FROM patch_resolved AS r
WHERE r.geom IS NULL OR r.org_cd IS NULL;

-- 5. Apply (rolled back at the end unless --apply)
UPDATE dss_organization AS o SET area_geometry = p.geom
FROM patch_final AS p
WHERE p.status = 'UPDATE' AND o.organization_cd = p.org_cd;

INSERT INTO dss_organization (
  organization_type, is_active, is_straa_exempt, is_str_prohibited, is_principal_residence_required,
  is_business_licence_required, organization_cd, organization_nm, source_attributes_json, area_geometry,
  managing_organization_id)
SELECT
  'LGSub', :new_is_active, :new_is_straa_exempt, false, false, false,
  p.org_cd,
  CASE WHEN :name_with_id = 1 THEN concat(p.props->>lower(:'name_prop'), ' - ', substr(p.org_cd, length(:'code_prefix') + 1))
       ELSE p.props->>lower(:'name_prop') END,
  p.props - 'shape_length' - 'shape_area' - 'objectid',
  p.geom,
  (SELECT m.organization_id FROM dss_organization AS m WHERE UPPER(m.organization_cd) = UPPER(:'managing_cd'))
FROM patch_final AS p
WHERE p.status = 'NEW' AND :insert_new = 1;

-- 6. Report
\echo
\echo '=== Features and what will happen to them ==='
SELECT
  p.org_cd AS organization_cd,
  coalesce(p.old_nm, p.props->>lower(:'name_prop')) AS organization,
  p.status,
  p.matched_by,
  p.feature_count AS features,
  CASE WHEN p.was_invalid THEN 'repaired' ELSE 'ok' END AS geometry,
  round((ST_Area(p.old_geom::geography) / 1e6)::numeric, 3) AS old_km2,
  round((ST_Area(p.geom::geography) / 1e6)::numeric, 3) AS new_km2,
  round(ST_Area(ST_Difference(p.geom, p.old_geom)::geography)::numeric) AS added_m2,
  round(ST_Area(ST_Difference(p.old_geom, p.geom)::geography)::numeric) AS removed_m2,
  p.source_files
FROM patch_final AS p
ORDER BY p.org_cd;

\echo
\echo '=== Features that cannot be applied ==='
SELECT * FROM patch_problem;
SELECT org_cd AS organization_cd, 'CONFLICT: ' || feature_count || ' features target this organization and their geometries differ' AS problem, source_files
FROM patch_final WHERE status = 'CONFLICT';

\echo
\echo '=== Overlap with other jurisdictions after the patch (regional districts excluded; check for unintended changes to neighbours) ==='
SELECT p.org_cd AS patched, o.organization_cd AS overlaps_with, o.organization_nm AS overlapping_name,
  round(ST_Area(ST_Intersection(ST_MakeValid(p.geom), ST_MakeValid(ST_SetSRID(o.area_geometry, 4326)))::geography)::numeric) AS overlap_m2
FROM patch_final AS p
JOIN dss_organization AS o
  ON o.organization_type = 'LGSub'
 AND o.organization_cd <> p.org_cd
 AND o.area_geometry && p.geom
 AND coalesce(o.source_attributes_json->>'admin_area_type', '') <> 'Regional District'
WHERE p.status IN ('UPDATE', 'UNCHANGED', 'NEW')
  AND ST_Area(ST_Intersection(ST_MakeValid(p.geom), ST_MakeValid(ST_SetSRID(o.area_geometry, 4326)))::geography) > :overlap_m2
ORDER BY 1, 2;

-- 7. Decide
SELECT (
  (SELECT count(*) FROM patch_problem)
  + (SELECT count(*) FROM patch_final WHERE status = 'CONFLICT')
  + (SELECT count(*) FROM patch_final WHERE status = 'NEW' AND :insert_new = 0)
) > 0 AS has_blockers \gset

\echo
\if :apply
  \if :has_blockers
    \echo 'NOT APPLIED: resolve the problems above (use --insert-new to add features with no matching organization). Rolling back.'
    DO $$ BEGIN RAISE EXCEPTION 'Patch blocked; nothing was changed'; END $$;
  \else
    COMMIT;
    \echo 'APPLIED: changes committed.'
  \endif
\else
  ROLLBACK;
  \if :has_blockers
    \echo 'DRY RUN (rolled back). The problems above would block --apply.'
  \else
    \echo 'DRY RUN (rolled back). Re-run with --apply to commit these changes.'
  \endif
\endif
