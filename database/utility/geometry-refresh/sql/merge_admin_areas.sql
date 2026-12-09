-- Municipalities / Regional Districts / Electoral Areas / Islands Trust. Run by refresh.sh.
MERGE INTO dss_organization AS tgt
USING (
SELECT
	concat('LGS_LAA_', lgl_admin_area_id::text) AS organization_cd,
	admin_area_name AS organization_nm,
	replace(replace(replace(replace(replace(replace(replace(replace(replace(replace(row_to_json(
		row(lgl_admin_area_id, admin_area_abbreviation, admin_area_boundary_type, admin_area_type, admin_area_group_name, when_updated, oic_mo_number, oic_mo_year, affected_admin_area_abrvn, fme_feature_type))::text,
		'"f1":','"lgl_admin_area_id":'),'f2','admin_area_abbreviation'),'f3','admin_area_boundary_type'),'f4','admin_area_type'),'f5','admin_area_group_name'),'f6','when_updated'),'f7','oic_mo_number'),'f8','oic_mo_year'),'f9','affected_admin_area_abrvn'),'f10','fme_feature_type')::jsonb
	AS source_attributes_json,
	wkb_geometry AS area_geometry
FROM "WHSE_LEGAL_ADMIN_BOUNDARIES".abms_lgl_admin_areas_svw
WHERE admin_area_type in ('Regional District','Electoral Area','Local Trust Area','Municipality','Self-governing First Nations Area')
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
  false,
  false,
  false,
  false,
  src.organization_cd,
  src.organization_nm,
  src.source_attributes_json::jsonb,
  src.area_geometry::geometry,
  (select o.organization_id from dss_organization as o where UPPER(o.organization_cd)='LGNONE'));
