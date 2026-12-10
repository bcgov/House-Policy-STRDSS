/* STR DSS dss_readonly - Step 1: create the read-only group role
 *
 * Run as the application user (strdss<env>), connected to the application database.
 * The application user needs the CREATEROLE attribute. Check with:
 *   SELECT rolcreaterole FROM pg_roles WHERE rolname = current_user;
 * If it is false, ask a database administrator to run this script instead, then
 * have them run: GRANT dss_readonly TO strdss<env> WITH ADMIN OPTION;
 * so that the application user can assign members.
 *
 * The role is NOLOGIN. It is a group role. Users get access by being granted this role
 * (see 03_grant_role_to_user_example.sql).
 *
 * Safe to run more than once.
 */

DO $$
BEGIN
	IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'dss_readonly') THEN
		CREATE ROLE dss_readonly NOLOGIN;
		RAISE NOTICE 'Created role dss_readonly';
	ELSE
		RAISE NOTICE 'Role dss_readonly already exists - no change';
	END IF;
END $$;

COMMENT ON ROLE dss_readonly IS
	'Read-only access: SELECT on all tables and views in the public schema, and EXECUTE on routines that do not modify data.';
