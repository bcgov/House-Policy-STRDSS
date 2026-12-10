/* STR DSS dss_readonly - Step 2: assign permissions to the role
 *
 * Run as the application user (strdss<env>), connected to the application database,
 * after 01_create_role.sql. Run it as the user that owns the tables, so the default
 * privileges below apply to tables that user creates in future migrations.
 *
 * This script does NOT grant CONNECT on the database, because the application user
 * is not assumed to have that right. CONNECT is granted to PUBLIC by default, so
 * dss_readonly can normally connect already. The check at the end of this script
 * warns if it cannot. In that case a database administrator must run
 * 99_optional_grant_connect.sql.
 *
 * Scope: the public schema only.
 *
 * Safe to run more than once. Re-run it after adding a new table owned by someone
 * other than the application user, or after adding or renaming a routine.
 */

-- Schema access (no CREATE)
GRANT USAGE ON SCHEMA public TO dss_readonly;
REVOKE CREATE ON SCHEMA public FROM dss_readonly;

-- SELECT on all existing tables and views, and nothing else
REVOKE INSERT, UPDATE, DELETE, TRUNCATE, REFERENCES, TRIGGER
	ON ALL TABLES IN SCHEMA public FROM dss_readonly;
GRANT SELECT ON ALL TABLES IN SCHEMA public TO dss_readonly;

-- SELECT on tables and views created in future by the user running this script
ALTER DEFAULT PRIVILEGES IN SCHEMA public GRANT SELECT ON TABLES TO dss_readonly;

-- Block routines that modify data.
-- Routines that do not exist in this database are skipped.
-- Functions are executable by PUBLIC by default, so PUBLIC must be revoked too.
-- Trigger functions are not listed because they cannot be called directly.
DO $$
DECLARE
	r record;
BEGIN
	FOR r IN
		SELECT p.oid::regprocedure AS sig
		FROM pg_proc p
		JOIN pg_namespace n ON n.oid = p.pronamespace
		WHERE n.nspname = 'public'
		  AND p.proname IN (
			'dss_process_biz_lic_table_delete',
			'dss_process_biz_lic_table_insert',
			'dss_process_biz_lic_table_update',
			'dss_upsert_rental_listing_summary',
			'dss_refresh_rental_listing_summary',
			'dss_refresh_rental_listing_summary_report_period',
			'dss_rental_listing_summary_set_last_action',
			'dss_rental_listing_summary_set_primary_host')
	LOOP
		EXECUTE format('REVOKE EXECUTE ON ROUTINE %s FROM PUBLIC, dss_readonly', r.sig);
		RAISE NOTICE 'Blocked: %', r.sig;
	END LOOP;
END $$;

-- Allow routines that only read data
DO $$
DECLARE
	r record;
BEGIN
	FOR r IN
		SELECT p.oid::regprocedure AS sig
		FROM pg_proc p
		JOIN pg_namespace n ON n.oid = p.pronamespace
		WHERE n.nspname = 'public'
		  AND p.proname IN (
			'dss_containing_organization_id',
			'dss_rental_listing_summary_rows')
	LOOP
		EXECUTE format('GRANT EXECUTE ON ROUTINE %s TO dss_readonly', r.sig);
		RAISE NOTICE 'Allowed: %', r.sig;
	END LOOP;
END $$;

-- Warn if dss_readonly cannot connect to this database
DO $$
BEGIN
	IF NOT has_database_privilege('dss_readonly', current_database(), 'CONNECT') THEN
		RAISE WARNING 'dss_readonly cannot CONNECT to database %. Ask a database administrator to run 99_optional_grant_connect.sql.', current_database();
	ELSE
		RAISE NOTICE 'dss_readonly can CONNECT to database %', current_database();
	END IF;
END $$;
