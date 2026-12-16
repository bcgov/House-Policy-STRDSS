/* STR DSS Sprint November 2026 Area Weight Data Seeding - DSS-1375 RDN Electoral Area B (Gabriola, Mudge, Link and De Courcy) - mixed jurisdictional information (PR, BL) under one Shape File
 *
 * RDN Electoral Area B lies entirely inside the Gabriola Island Local Trust Area, but it is the smaller
 * polygon, so it always won. Giving it a lower weight than the default 0 lets the Local Trust Area win
 * where both contain a point.
 *
 * 1. Set area_weight to -10 on LGS_LAA_318 (RDN Electoral Area B).
 * 2. Re-assign the addresses currently assigned to LGS_LAA_318, using dss_containing_organization_id.
 *    An address is left alone when the function returns no organization.
 *
 * Other organizations that overlap an Islands Trust Local Trust Area (Salt Spring, Gambier, Lasqueti) are not changed here.
 *
 * Requires STR_DSS_Incremental_DB_DDL_Sprint_November_2026_Area_Weight.sql and
 * STR_DSS_Functions_Sprint_November_2026_Area_Weight.sql.
 * Safe inside a transaction and safe to re-run. It changes nothing when LGS_LAA_318 does not exist
 * (for example before the jurisdiction geometry has been loaded) - run it again after the geometry is loaded.
 * It does not mark listings as transferred and does not re-link business licences.
 *
 * Unqualified names resolve through search_path. Do not schema-qualify them.
 */
SET search_path TO dss, public;

UPDATE dss_organization
SET area_weight = -10
WHERE organization_cd = 'LGS_LAA_318'
  AND organization_type = 'LGSub'
  AND area_weight IS DISTINCT FROM -10;

UPDATE dss_physical_address AS a
SET containing_organization_id = n.new_organization_id
FROM (
	SELECT pa.physical_address_id,
	       dss_containing_organization_id(pa.location_geometry) AS new_organization_id
	FROM dss_physical_address pa
	JOIN dss_organization o
	  ON o.organization_id = pa.containing_organization_id
	 AND o.organization_cd = 'LGS_LAA_318'
	 AND o.organization_type = 'LGSub'
	WHERE pa.location_geometry IS NOT NULL
) AS n
WHERE a.physical_address_id = n.physical_address_id
  AND n.new_organization_id IS NOT NULL
  AND n.new_organization_id IS DISTINCT FROM a.containing_organization_id;
