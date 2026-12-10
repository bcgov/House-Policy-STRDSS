/* STR DSS dss_readonly - Optional: grant CONNECT on the database
 *
 * Run ONLY if 02_grant_permissions.sql warned that dss_readonly cannot CONNECT.
 * That happens only when CONNECT has been revoked from PUBLIC on this database.
 *
 * Must be run by a database administrator (postgres, or the database owner if it
 * is not the application user), connected to the application database.
 * The application user is not assumed to be allowed to run this.
 *
 * Safe to run more than once.
 */

DO $$
BEGIN
	EXECUTE format('GRANT CONNECT ON DATABASE %I TO dss_readonly', current_database());
END $$;
