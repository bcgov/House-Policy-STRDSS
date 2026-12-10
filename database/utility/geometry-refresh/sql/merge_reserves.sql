-- First Nations Reserve Lands. Run by refresh.sh with: psql -v al_table=<staging table name in public schema>
MERGE INTO dss_organization AS tgt
USING (
SELECT
	concat('LGS_IR_',LPAD(alcode::text,5,'0')) AS organization_cd,
	name1 AS organization_nm,
	replace(replace(replace(replace(replace(row_to_json(row(alcode, creationdate, revisiondate, altype, webreference))::text,'f1','alcode'),'f2','creationdate'),'f3','revisiondate'),'f4','altype'),'f5','webreference')::jsonb AS source_attributes_json,
	wkb_geometry AS area_geometry
FROM public.:"al_table"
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
  true,
  true,
  false,
  false,
  false,
  src.organization_cd,
  src.organization_nm,
  src.source_attributes_json::jsonb,
  src.area_geometry::geometry,
  (select o.organization_id from dss_organization as o where o.organization_cd='LGXFN_RESERVE'));
