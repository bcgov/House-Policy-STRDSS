/* STR DSS Sprint November_2026 - Rental listing summary functions (DSS-1408)
 *
 * Updates dss_rental_listing_summary_rows and dss_rental_listing_summary_set_last_action
 * so dss_rental_listing_summary.last_action_nm stores action_short_nm instead of
 * action_long_nm.
 *
 * Safe inside a transaction and safe to re-run.
 * Run on its own as the application role:
 *   psql -U strdssdev -d strdssdev -f STR_DSS_Functions_Sprint_November_2026.sql
 *
 * Unqualified names resolve through search_path. Do not schema-qualify them.
 */

SET search_path TO dss, public;

COMMENT ON COLUMN dss_rental_listing_summary.last_action_nm IS
	'action_short_nm of the latest dss_rental_listing_action, ordered by action_dtm DESC, rental_listing_action_id DESC. Null when the listing has no action.';

CREATE OR REPLACE FUNCTION dss_rental_listing_summary_rows(p_rental_listing_id bigint)
RETURNS TABLE (
	rental_listing_id bigint,
	last_action_nm varchar(200),
	last_action_dtm timestamptz,
	last_rental_listing_action_id bigint,
	latest_report_period_ym date,
	primary_host_full_nm varchar(320),
	business_licence_digits text,
	effective_host_nm varchar(320),
	bc_registry_no varchar(50),
	match_address_txt varchar(250),
	match_unit_no varchar(100),
	listing_business_licence_no varchar(320),
	upd_dtm timestamptz
)
LANGUAGE sql
STABLE
SET search_path TO dss, public
AS $$
	SELECT
		drl.rental_listing_id,
		la.action_short_nm,
		la.action_dtm,
		la.rental_listing_action_id,
		lrp.latest_report_period_ym,
		host.primary_host_full_nm,
		NULLIF(regexp_replace(NULLIF(btrim(drl.business_licence_no), ''), '[^0-9]', '', 'g'), ''),
		NULLIF(btrim(drl.effective_host_nm), ''),
		CASE
			WHEN upper(btrim(drl.bc_registry_no)) ~ '^(H|PL|PM|ST)[0-9]{9}$'
			THEN upper(btrim(drl.bc_registry_no))
			ELSE NULL
		END,
		NULLIF(btrim(dpa.match_address_txt), ''),
		NULLIF(btrim(dpa.unit_no), ''),
		NULLIF(btrim(drl.business_licence_no), ''),
		now()
	FROM dss_rental_listing drl
	LEFT JOIN dss_physical_address dpa
		ON dpa.physical_address_id = drl.locating_physical_address_id
	LEFT JOIN LATERAL (
		SELECT a.rental_listing_action_id, a.action_short_nm, a.action_dtm
		FROM dss_rental_listing_action a
		WHERE a.rental_listing_id = drl.rental_listing_id
		ORDER BY a.action_dtm DESC, a.rental_listing_action_id DESC
		LIMIT 1
	) la ON TRUE
	LEFT JOIN LATERAL (
		SELECT NULLIF(btrim(c.full_nm), '') AS primary_host_full_nm
		FROM dss_rental_listing_contact c
		WHERE c.contacted_through_rental_listing_id = drl.rental_listing_id
		  AND c.is_property_owner
		ORDER BY c.rental_listing_contact_id
		LIMIT 1
	) host ON TRUE
	LEFT JOIN (
		SELECT
			snap.offering_organization_id,
			snap.platform_listing_no,
			max(drlr.report_period_ym) AS latest_report_period_ym
		FROM dss_rental_listing snap
		JOIN dss_rental_listing_report drlr
			ON drlr.rental_listing_report_id = snap.including_rental_listing_report_id
		WHERE snap.including_rental_listing_report_id IS NOT NULL
		  AND snap.offering_organization_id IS NOT NULL
		  AND snap.platform_listing_no IS NOT NULL
		  AND (
			p_rental_listing_id IS NULL
			OR (snap.offering_organization_id, snap.platform_listing_no) IN (
				SELECT one.offering_organization_id, one.platform_listing_no
				FROM dss_rental_listing one
				WHERE one.rental_listing_id = p_rental_listing_id
			)
		  )
		GROUP BY snap.offering_organization_id, snap.platform_listing_no
	) lrp
		ON lrp.offering_organization_id = drl.offering_organization_id
	   AND lrp.platform_listing_no = drl.platform_listing_no
	WHERE drl.including_rental_listing_report_id IS NULL
	  AND (p_rental_listing_id IS NULL OR drl.rental_listing_id = p_rental_listing_id);
$$;

CREATE OR REPLACE FUNCTION dss_rental_listing_summary_set_last_action(p_rental_listing_id bigint)
RETURNS void
LANGUAGE plpgsql
SET search_path TO dss, public
AS $$
BEGIN
	UPDATE dss_rental_listing_summary s
	SET last_rental_listing_action_id = la.rental_listing_action_id,
		last_action_nm = la.action_short_nm,
		last_action_dtm = la.action_dtm,
		upd_dtm = now()
	FROM (
		SELECT a.rental_listing_action_id, a.action_short_nm, a.action_dtm
		FROM dss_rental_listing_action a
		WHERE a.rental_listing_id = p_rental_listing_id
		ORDER BY a.action_dtm DESC, a.rental_listing_action_id DESC
		LIMIT 1
	) la
	WHERE s.rental_listing_id = p_rental_listing_id;

	IF NOT FOUND THEN
		UPDATE dss_rental_listing_summary
		SET last_rental_listing_action_id = NULL,
			last_action_nm = NULL,
			last_action_dtm = NULL,
			upd_dtm = now()
		WHERE rental_listing_id = p_rental_listing_id;
	END IF;
END;
$$;

ALTER FUNCTION dss_rental_listing_summary_rows(bigint) OWNER TO CURRENT_USER;
ALTER FUNCTION dss_rental_listing_summary_set_last_action(bigint) OWNER TO CURRENT_USER;
