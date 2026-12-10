/* STR DSS dss_readonly - Step 3: example of giving a user the dss_readonly role
 *
 * EXAMPLE ONLY. Copy this script, replace the user name and password, then run it.
 *
 * Run as the application user (strdss<env>) after 02_grant_permissions.sql.
 * Assigning the role needs ADMIN on dss_readonly. The user that created the role
 * has it automatically (PostgreSQL 16 and later).
 *
 * Nothing else needs to be granted to the user. CONNECT, schema access, table
 * SELECT and routine EXECUTE all come from the role.
 *
 * Unquoted names are folded to lowercase. Quote the name only if the existing user
 * has uppercase letters, e.g. "AHALDER_UAT".
 *
 * Safe to run more than once.
 */

-- 1. Create the user if it does not exist (skip if the user already exists)
DO $$
BEGIN
	IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'ahalder_uat') THEN
		CREATE ROLE ahalder_uat WITH LOGIN PASSWORD '<replace_with_password>';
	END IF;
END $$;

-- 2. Give the user the read-only role
GRANT dss_readonly TO ahalder_uat;

-- 3. Verify membership
SELECT r.rolname AS role_nm, m.rolname AS member_nm
FROM pg_auth_members am
JOIN pg_roles r ON r.oid = am.roleid
JOIN pg_roles m ON m.oid = am.member
WHERE r.rolname = 'dss_readonly'
ORDER BY m.rolname;

-- To remove access later:
-- REVOKE dss_readonly FROM ahalder_uat;
