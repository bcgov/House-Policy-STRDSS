/* STR DSS Sprint November 2026 Incremental DB Changes - DSS-1375 Add dss_organization.area_weight and spatial indexes
 *
 * DSS-1375: RDN Electoral Area B (Gabriola, Mudge, Link and De Courcy) - mixed jurisdictional
 * information (PR, BL) under one Shape File. Where jurisdiction shapes overlap, the containing
 * organization is not always the smallest polygon.
 *
 * 1. Adds dss_organization.area_weight so dss_containing_organization_id can pick an
 *    organization by weight first and by smallest area second.
 *    Higher weight wins. 0 is the default for every organization.
 *    ADD COLUMN ... DEFAULT 0 sets every existing row to 0 without rewriting the table or
 *    firing the audit trigger, so upd_dtm and upd_user_guid are not changed.
 * 2. Adds GiST indexes on the two geometry columns so ST_Intersects lookups (containing
 *    organization for a point, addresses inside a jurisdiction) no longer scan every row.
 *
 * Safe inside a transaction and safe to re-run.
 * Run on its own as the application role:
 *   psql -U strdssdev -d strdssdev -f STR_DSS_Incremental_DB_DDL_Sprint_November_2026_Area_Weight.sql
 *
 * Unqualified names resolve through search_path. Do not schema-qualify them.
 */

SET search_path TO dss, public;

ALTER TABLE dss_organization ADD COLUMN IF NOT EXISTS area_weight smallint NOT NULL DEFAULT 0;

COMMENT ON COLUMN dss_organization.area_weight IS
	'Weight used by dss_containing_organization_id when area_geometry polygons overlap. The highest weight wins; polygons with the same weight are ranked by smallest area. 0 is the default; use a positive value to override a smaller overlapping polygon and a negative value to rank below it.';

CREATE INDEX IF NOT EXISTS dss_organization_i3 ON dss_organization USING gist ( area_geometry );

CREATE INDEX IF NOT EXISTS dss_physical_address_i4 ON dss_physical_address USING gist ( location_geometry );
