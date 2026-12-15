/* Sprint November 2026 Master Database Migration Script
 *
 * Run as the application database user (not postgres) so new objects inherit correct ownership:
 *   psql -U strdssdev -d strdssdev -f STR_DSS_Migration_Sprint_November_2026.sql
 *
 * From psql interactively (must use / rather than \ in paths):
 *   \i '<folder>/STR_DSS_Migration_Sprint_November_2026.sql'
 *
 * DBeaver: connect as strdssdev, then run the individual SQL files listed in database/README.md
 */
\conninfo
\encoding UTF8
\set VERBOSITY terse
\set ECHO none
\set QUIET on
\set AUTOCOMMIT off
START TRANSACTION;
SET search_path TO dss,public; /*schema name dss ignored if it does not exist*/
SELECT current_schema() as dflt_schema
\gset
select exists(
select 1 from information_schema.tables where table_name like 'dss%')
as db_has_dss_tab
\gset
select exists(
select 1 from information_schema.tables where table_name='dss_rental_listing_action' and table_schema=:'dflt_schema')
and exists(
select 1 from information_schema.tables where table_name='dss_rental_listing_summary' and table_schema=:'dflt_schema')
and exists(
select 1 from information_schema.columns where table_name='dss_business_licence' and column_name='mailing_province_cd' and character_maximum_length=50 and table_schema=:'dflt_schema')
as db_has_s22_chg
\gset
select exists(
select 1 from information_schema.routines
where routine_name='dss_rental_listing_summary_set_last_action'
  and routine_definition like '%action_short_nm%'
  and routine_schema=:'dflt_schema')
and exists(
select 1 from information_schema.routines
where routine_name='dss_rental_listing_summary_rows'
  and routine_definition like '%action_short_nm%'
  and routine_schema=:'dflt_schema')
as db_has_nov_2026_fn
\gset
select exists(
select 1 from information_schema.columns
where table_name='dss_organization' and column_name='area_weight' and table_schema=:'dflt_schema')
and exists(
select 1 from pg_proc p join pg_namespace n on n.oid=p.pronamespace
where p.proname='dss_containing_organization_id'
  and n.nspname=:'dflt_schema'
  and pg_get_functiondef(p.oid) like '%area_weight%')
and exists(
select 1 from pg_indexes where tablename='dss_organization' and indexname='dss_organization_i3' and schemaname=:'dflt_schema')
and exists(
select 1 from pg_indexes where tablename='dss_physical_address' and indexname='dss_physical_address_i4' and schemaname=:'dflt_schema')
as db_has_nov_2026_area_weight
\gset
\if :db_has_s22_chg
	select not exists(
		select 1
		from dss_rental_listing_action
		where listing_action_type in (
			'NonComplianceNotice',
			'TakedownRequest',
			'ComplianceOrder',
			'PlatformTakedown',
			'LgTransfer',
			'NoticeOfTakedown',
			'DelistingWarning',
			'DelistingRequest'
		)
		and action_short_nm is distinct from (
			case
				when listing_action_type = 'NonComplianceNotice' then 'Notice of Non-compliance'
				when listing_action_type = 'TakedownRequest'     then 'Takedown Request'
				when listing_action_type = 'ComplianceOrder'     then 'Compliance Order'
				when listing_action_type = 'PlatformTakedown'
					and takedown_reason = 'Invalid Registration' then 'Reg Check Failed'
				when listing_action_type = 'PlatformTakedown'    then 'Takedown Reported'
				when listing_action_type = 'LgTransfer'          then 'Transferred to Local Government'
				when listing_action_type = 'NoticeOfTakedown'    then 'Notice of Takedown'
				when listing_action_type = 'DelistingWarning'    then 'Delisting Warning'
				when listing_action_type = 'DelistingRequest'    then 'Delisting Request'
			end
		)
	)
	and not exists(
		select 1
		from dss_rental_listing_summary s
		join dss_rental_listing_action a
			on a.rental_listing_action_id = s.last_rental_listing_action_id
		where s.last_action_nm is distinct from a.action_short_nm
	)
	as db_has_nov_2026_data
	\gset
	\if :db_has_nov_2026_fn
		\if :db_has_nov_2026_data
			\if :db_has_nov_2026_area_weight
				/* area_weight exists, so it is safe to reference it here */
				select not exists(
					select 1
					from dss_organization
					where organization_cd = 'LGS_LAA_318'
					  and organization_type = 'LGSub'
					  and area_weight is distinct from -10
				)
				and not exists(
					select 1
					from dss_physical_address pa
					join dss_organization o
					  on o.organization_id = pa.containing_organization_id
					 and o.organization_cd = 'LGS_LAA_318'
					 and o.organization_type = 'LGSub'
					where pa.location_geometry is not null
					  and dss_containing_organization_id(pa.location_geometry) is not null
					  and dss_containing_organization_id(pa.location_geometry) <> pa.containing_organization_id
				)
				as db_has_nov_2026_area_weight_data
				\gset
				\if :db_has_nov_2026_area_weight_data
					\echo 'Sprint November 2026 migration appears complete - Exiting without changes'
				\else
					\echo 'Sprint November 2026 area weight structure present - Applying DSS-1375 area weight data'
					\echo 'Calling STR_DSS_Data_Seeding_Sprint_November_2026_Area_Weight.sql'
					\ir '../seeding/STR_DSS_Data_Seeding_Sprint_November_2026_Area_Weight.sql'
				\endif
			\else
				\echo 'Sprint November 2026 listing action changes present - Applying DSS-1375 area weight changes'
				\echo 'Calling STR_DSS_Incremental_DB_DDL_Sprint_November_2026_Area_Weight.sql'
				\ir '../ddl/STR_DSS_Incremental_DB_DDL_Sprint_November_2026_Area_Weight.sql'
				\echo 'Calling STR_DSS_Functions_Sprint_November_2026_Area_Weight.sql'
				\ir '../ddl/STR_DSS_Functions_Sprint_November_2026_Area_Weight.sql'
				\echo 'Calling STR_DSS_Data_Seeding_Sprint_November_2026_Area_Weight.sql'
				\ir '../seeding/STR_DSS_Data_Seeding_Sprint_November_2026_Area_Weight.sql'
			\endif
		\else
			\echo 'Sprint November 2026 functions present - Applying listing action short label backfill'
			\echo 'Calling STR_DSS_Data_Seeding_Sprint_November_2026.sql'
			\ir '../seeding/STR_DSS_Data_Seeding_Sprint_November_2026.sql'
			\echo 'Calling STR_DSS_Incremental_DB_DDL_Sprint_November_2026_Area_Weight.sql'
			\ir '../ddl/STR_DSS_Incremental_DB_DDL_Sprint_November_2026_Area_Weight.sql'
			\echo 'Calling STR_DSS_Functions_Sprint_November_2026_Area_Weight.sql'
			\ir '../ddl/STR_DSS_Functions_Sprint_November_2026_Area_Weight.sql'
			\echo 'Calling STR_DSS_Data_Seeding_Sprint_November_2026_Area_Weight.sql'
			\ir '../seeding/STR_DSS_Data_Seeding_Sprint_November_2026_Area_Weight.sql'
		\endif
	\else
		\echo 'Sprint 22 migration appears complete - Beginning upgrade to Sprint November 2026'
		\echo 'Calling STR_DSS_Functions_Sprint_November_2026.sql'
		\ir '../ddl/STR_DSS_Functions_Sprint_November_2026.sql'
		\echo 'Calling STR_DSS_Data_Seeding_Sprint_November_2026.sql'
		\ir '../seeding/STR_DSS_Data_Seeding_Sprint_November_2026.sql'
		\echo 'Calling STR_DSS_Incremental_DB_DDL_Sprint_November_2026_Area_Weight.sql'
		\ir '../ddl/STR_DSS_Incremental_DB_DDL_Sprint_November_2026_Area_Weight.sql'
		\echo 'Calling STR_DSS_Functions_Sprint_November_2026_Area_Weight.sql'
		\ir '../ddl/STR_DSS_Functions_Sprint_November_2026_Area_Weight.sql'
		\echo 'Calling STR_DSS_Data_Seeding_Sprint_November_2026_Area_Weight.sql'
		\ir '../seeding/STR_DSS_Data_Seeding_Sprint_November_2026_Area_Weight.sql'
	\endif
\elif :db_has_dss_tab
	\echo 'Database migration state is unknown - Try an earlier release - Exiting without changes'
\else
	\echo 'Database has no DSS tables - Beginning complete build to Sprint November 2026'
	\echo 'Calling STR_DSS_Physical_DB_DDL_Sprint_22.sql'
	\ir '../ddl/STR_DSS_Physical_DB_DDL_Sprint_22.sql'
	\echo 'Calling STR_DSS_Data_Seeding_Sprint_21.sql'
	\ir '../seeding/STR_DSS_Data_Seeding_Sprint_21.sql'
	\echo 'Calling STR_DSS_Data_Seeding_Sprint_22.sql'
	\ir '../seeding/STR_DSS_Data_Seeding_Sprint_22.sql'
	\echo 'Calling Backfill_Listing_Actions_Sprint_22.sql'
	\ir '../utility/Backfill_Listing_Actions_Sprint_22.sql'
	\echo 'Calling STR_DSS_Incremental_DB_DDL_Sprint_22_Listing_Summary.sql'
	\ir '../ddl/STR_DSS_Incremental_DB_DDL_Sprint_22_Listing_Summary.sql'
	\echo 'Calling STR_DSS_Functions_Sprint_November_2026.sql'
	\ir '../ddl/STR_DSS_Functions_Sprint_November_2026.sql'
	\echo 'Calling STR_DSS_Data_Seeding_Sprint_November_2026.sql'
	\ir '../seeding/STR_DSS_Data_Seeding_Sprint_November_2026.sql'
	\echo 'Calling STR_DSS_Incremental_DB_DDL_Sprint_November_2026_Area_Weight.sql'
	\ir '../ddl/STR_DSS_Incremental_DB_DDL_Sprint_November_2026_Area_Weight.sql'
	\echo 'Calling STR_DSS_Functions_Sprint_November_2026_Area_Weight.sql'
	\ir '../ddl/STR_DSS_Functions_Sprint_November_2026_Area_Weight.sql'
	\echo 'Calling STR_DSS_Data_Seeding_Sprint_November_2026_Area_Weight.sql'
	\ir '../seeding/STR_DSS_Data_Seeding_Sprint_November_2026_Area_Weight.sql'
	\echo 'Users, platforms, and their contacts must be added in the application'
\endif
\if :ERROR
	/*commit cannot succeed because transaction was aborted due to an error*/
	\echo 'Undoing transaction'
	ROLLBACK;
\else
	\echo 'Committing transaction'
	COMMIT;
\endif
\echo done!
