/* STR DSS Sprint November 2026 - DSS-1375 dss_containing_organization_id uses area_weight
 *
 * Returns the active organization whose area_geometry contains p_point.
 * When several overlap, the highest area_weight wins; ties go to the smallest area,
 * then to the lowest organization_id so the result is always a single, repeatable row.
 *
 * Changes from the Sprint 19 version:
 *  - area_weight is ranked before area.
 *  - ORDER BY ... LIMIT 1 replaces the NOT EXISTS self-join. The old version returned more
 *    than one row (and failed with "more than one row returned by a subquery used as an
 *    expression") when two overlapping polygons had exactly the same area.
 *  - STABLE instead of IMMUTABLE, because the result depends on table contents.
 *
 * Requires STR_DSS_Incremental_DB_DDL_Sprint_November_2026_Area_Weight.sql (adds area_weight).
 * Safe inside a transaction and safe to re-run. Existing grants are kept.
 * Run on its own as the application role:
 *   psql -U strdssdev -d strdssdev -f STR_DSS_Functions_Sprint_November_2026_Area_Weight.sql
 *
 * Unqualified names resolve through search_path. Do not schema-qualify them.
 */

SET search_path TO dss, public;

CREATE OR REPLACE FUNCTION dss_containing_organization_id(p_point geometry)
	RETURNS bigint
	LANGUAGE sql
	STABLE STRICT
RETURN (
	SELECT o.organization_id
	FROM dss_organization o
	WHERE o.is_active
	  AND ST_Intersects(p_point, o.area_geometry)
	ORDER BY o.area_weight DESC,
	         ST_Area(o.area_geometry) ASC,
	         o.organization_id ASC
	LIMIT 1
);

ALTER FUNCTION dss_containing_organization_id(geometry) OWNER TO CURRENT_USER;
