-- Modern Treaty Lands. Run by refresh.sh.
MERGE INTO dss_organization AS tgt
USING (
SELECT
	concat('LGS_FNTL_', treaty_land_id::text) AS organization_cd,
	concat(first_nation_name, ' - ', treaty_land_id::text) AS organization_nm,
	replace(replace(replace(replace(replace(replace(replace(replace(row_to_json(row(treaty_land_id, treaty, effective_date, land_type, chapter_reference, appendix_reference, comments, fme_feature_type))::text,'f1','treaty_land_id'),'f2','treaty'),'f3','effective_date'),'f4','land_type'),'f5','chapter_reference'),'f6','appendix_reference'),'f7','comments'),'f8','fme_feature_type')::jsonb AS source_attributes_json,
	wkb_geometry AS area_geometry
FROM "WHSE_LEGAL_ADMIN_BOUNDARIES".fnt_treaty_land_sp
) AS src
ON (tgt.organization_cd=src.organization_cd)
WHEN matched and (
  tgt.organization_nm!=src.organization_nm or
  coalesce(tgt.source_attributes_json::text,'')!=coalesce(src.source_attributes_json::text,'') or
  tgt.area_geometry IS NULL or
  NOT ST_Equals(tgt.area_geometry,src.area_geometry::geometry))
THEN UPDATE SET
  organization_nm=src.organization_nm,
  source_attributes_json=src.source_attributes_json::jsonb,
  area_geometry=src.area_geometry::geometry
WHEN NOT MATCHED
THEN INSERT (
  organization_type,
  is_active,
  is_straa_exempt,
  is_str_prohibited,
  is_principal_residence_required,
  is_business_licence_required,
  organization_cd,
  organization_nm,
  source_attributes_json,
  area_geometry,
  managing_organization_id)
VALUES (
  'LGSub',
  false,
  true,
  false,
  false,
  false,
  src.organization_cd,
  src.organization_nm,
  src.source_attributes_json::jsonb,
  src.area_geometry::geometry,
  (select o.organization_id from dss_organization as o where UPPER(o.organization_cd)='LGNONE'));
