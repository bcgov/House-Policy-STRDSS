-- =============================================================================
-- LG and Platform Actions Report Queries
-- =============================================================================
-- Contains three reporting queries:
--   1. LG Actions Query (Monthly)
--   2. Platform Actions Query (Monthly)
--   3. Consolidated Counts by Year
--
-- Data sources:
--   - Notices ('Notice of Takedown') and takedown requests ('Takedown Request')
--     come from dss_email_message across all three queries so manual and
--     unreported-listing emails are included consistently.
--   - Platform takedown counts come from dss_upload_delivery / dss_upload_line,
--     with effective takedown reason preferring dss_rental_listing_action
--     (PlatformTakedown), then dss_rental_listing.takedown_reason, then the
--     upload line reason column.
--
-- Monthly parameter (Queries 1 and 2):
--   Set report_param.report_date to the first day of the month AFTER the
--   reporting period. Defaults to DATE_TRUNC('month', CURRENT_DATE)::date
--   (reports the previous calendar month). To report a specific month,
--   override with an explicit date literal, e.g. DATE '2026-12-01' reports
--   November 2026 ([2026-11-01, 2026-12-01)).
-- =============================================================================


-- =============================================================================
-- 1. LG Actions Query (Monthly)
-- =============================================================================
-- Counts 'Notice of Takedown' and 'Takedown Request' emails recorded in
-- dss_email_message for the reporting month, grouped by local government
-- (resolved via COALESCE(requesting_organization_id,
-- initiating_user.represented_by_organization_id), defaulting to 'Unknown').

WITH report_param AS (
    -- Override with e.g. DATE '2026-12-01' to report November 2026
    SELECT DATE_TRUNC('month', CURRENT_DATE)::date AS report_date
),
report_range AS (
    SELECT
        report_param.report_date - INTERVAL '1 month' AS range_start,
        report_param.report_date AS range_end
    FROM report_param
)
SELECT
    TO_CHAR(rr.range_start, 'YYYY-MM') AS reporting_month,
    COALESCE(org.organization_nm, 'Unknown') AS local_government_name,
    COUNT(*) FILTER (WHERE dem.email_message_type = 'Notice of Takedown') AS notice_count,
    COUNT(*) FILTER (WHERE dem.email_message_type = 'Takedown Request') AS request_count
FROM dss_email_message dem
CROSS JOIN report_range rr
LEFT JOIN dss_user_identity dui
    ON dem.initiating_user_identity_id = dui.user_identity_id
LEFT JOIN dss_organization org
    ON org.organization_id = COALESCE(dem.requesting_organization_id, dui.represented_by_organization_id)
WHERE dem.email_message_type IN ('Notice of Takedown', 'Takedown Request')
  AND dem.message_delivery_dtm >= rr.range_start
  AND dem.message_delivery_dtm < rr.range_end
GROUP BY rr.range_start, org.organization_nm
ORDER BY local_government_name;


-- =============================================================================
-- 2. Platform Actions Query (Monthly)
-- =============================================================================
-- One row per active platform and report period with activity in the reporting
-- month. Notices ('Notice of Takedown') and takedown requests ('Takedown Request')
-- come from dss_email_message filtered by message_delivery_dtm in
-- [range_start, range_end) (so manual/unreported-listing emails are included);
-- takedowns come from dss_upload_delivery / dss_upload_line filtered by
-- upload_date in the submission month [report_date, report_date + 1 month) and
-- grouped by report_period_ym so uploads for the reporting month and any earlier
-- report periods submitted during that month appear on their own reporting_month
-- rows. Effective takedown reason prefers dss_rental_listing_action
-- (PlatformTakedown), then dss_rental_listing.takedown_reason, then the upload
-- line reason column.

WITH report_param AS (
    -- Override with e.g. DATE '2026-12-01' to report November 2026
    SELECT DATE_TRUNC('month', CURRENT_DATE)::date AS report_date
),
report_range AS (
    SELECT
        report_param.report_date - INTERVAL '1 month' AS range_start,
        report_param.report_date AS range_end,
        report_param.report_date AS upload_range_start,
        report_param.report_date + INTERVAL '1 month' AS upload_range_end
    FROM report_param
)
SELECT
    TO_CHAR(m.report_month, 'YYYY-MM') AS reporting_month,
    plat.platform_name,
    plat.platform_code,
    COALESCE(nr.notice_count, 0) AS notice_count,
    COALESCE(nr.request_count, 0) AS request_count,
    COALESCE(tc.total_takedowns, 0) AS total_takedowns,
    COALESCE(tc.unique_listings, 0) AS unique_listings,
    COALESCE(tc.lg_request_takedowns, 0) AS lg_request_takedowns,
    COALESCE(tc.invalid_registration_takedowns, 0) AS invalid_registration_takedowns,
    COALESCE(tc.other_takedowns, 0) AS other_takedowns
FROM (
    SELECT DISTINCT DATE_TRUNC('month', dem.message_delivery_dtm)::date AS report_month
    FROM dss_email_message dem
    CROSS JOIN report_range rng
    WHERE dem.email_message_type IN ('Notice of Takedown', 'Takedown Request')
      AND dem.involved_in_organization_id IS NOT NULL
      AND dem.message_delivery_dtm >= rng.range_start
      AND dem.message_delivery_dtm < rng.range_end
    UNION
    SELECT DISTINCT dud.report_period_ym AS report_month
    FROM dss_upload_delivery dud
    CROSS JOIN report_range rng
    WHERE dud.upload_delivery_type = 'Takedown Data'
      AND dud.report_period_ym IS NOT NULL
      AND dud.upload_date >= rng.upload_range_start
      AND dud.upload_date < rng.upload_range_end
) m
CROSS JOIN (
    SELECT
        org.organization_id,
        org.organization_nm AS platform_name,
        org.organization_cd AS platform_code
    FROM dss_organization org
    WHERE org.organization_type = 'Platform'
      AND org.is_active IS TRUE
) plat
LEFT JOIN (
    SELECT
        DATE_TRUNC('month', dem.message_delivery_dtm)::date AS report_month,
        dem.involved_in_organization_id AS organization_id,
        COUNT(*) FILTER (WHERE dem.email_message_type = 'Notice of Takedown') AS notice_count,
        COUNT(*) FILTER (WHERE dem.email_message_type = 'Takedown Request') AS request_count
    FROM dss_email_message dem
    CROSS JOIN report_range rng
    WHERE dem.email_message_type IN ('Notice of Takedown', 'Takedown Request')
      AND dem.involved_in_organization_id IS NOT NULL
      AND dem.message_delivery_dtm >= rng.range_start
      AND dem.message_delivery_dtm < rng.range_end
    GROUP BY
        DATE_TRUNC('month', dem.message_delivery_dtm)::date,
        dem.involved_in_organization_id
) nr
    ON nr.report_month = m.report_month
   AND nr.organization_id = plat.organization_id
LEFT JOIN (
    SELECT
        dud.report_period_ym AS report_month,
        dud.providing_organization_id AS organization_id,
        COUNT(*) AS total_takedowns,
        COUNT(DISTINCT (dul.source_organization_cd, dul.source_record_no)) AS unique_listings,
        SUM(CASE WHEN LOWER(REPLACE(reason.effective_reason, ' ', '')) = 'lgrequest' THEN 1 ELSE 0 END) AS lg_request_takedowns,
        SUM(CASE WHEN LOWER(REPLACE(reason.effective_reason, ' ', '')) = 'invalidregistration' THEN 1 ELSE 0 END) AS invalid_registration_takedowns,
        SUM(CASE WHEN LOWER(REPLACE(COALESCE(reason.effective_reason, ''), ' ', '')) NOT IN ('lgrequest', 'invalidregistration') THEN 1 ELSE 0 END) AS other_takedowns
    FROM dss_upload_delivery dud
    INNER JOIN dss_upload_line dul
        ON dul.including_upload_delivery_id = dud.upload_delivery_id
    LEFT JOIN dss_organization line_org
        ON UPPER(line_org.organization_cd) = UPPER(dul.source_organization_cd)
    LEFT JOIN LATERAL (
        SELECT drl.rental_listing_id, drl.takedown_reason
        FROM dss_rental_listing drl
        WHERE drl.offering_organization_id = line_org.organization_id
          AND drl.platform_listing_no = dul.source_record_no
          AND drl.including_rental_listing_report_id IS NULL
        ORDER BY (drl.takedown_reason IS NULL), drl.rental_listing_id DESC
        LIMIT 1
    ) drl ON TRUE
    LEFT JOIN LATERAL (
        SELECT drla.takedown_reason
        FROM dss_rental_listing_action drla
        WHERE drla.rental_listing_id = drl.rental_listing_id
          AND drla.listing_action_type = 'PlatformTakedown'
        ORDER BY
            (COALESCE(BTRIM(drla.takedown_reason), '') = ''),
            drla.action_dtm DESC,
            drla.rental_listing_action_id DESC
        LIMIT 1
    ) td_action ON TRUE
    LEFT JOIN LATERAL (
        SELECT CASE
            WHEN COALESCE(BTRIM(td_action.takedown_reason), '') <> '' THEN BTRIM(td_action.takedown_reason)
            WHEN COALESCE(BTRIM(drl.takedown_reason), '') <> '' THEN BTRIM(drl.takedown_reason)
            WHEN reason_pos.pos IS NULL THEN NULL
            ELSE NULLIF(BTRIM(TRIM(BOTH '"' FROM split_part(
                replace(replace(dul.source_line_txt, E'\r', ''), E'\n', ''),
                ',',
                reason_pos.pos
            ))), '')
        END AS effective_reason
        FROM (
            SELECT array_position(
                ARRAY(
                    SELECT lower(trim(both '"' FROM trim(h)))
                    FROM unnest(string_to_array(replace(replace(dud.source_header_txt, E'\r', ''), E'\n', ''), ',')) AS h
                ),
                'reason'
            ) AS pos
        ) reason_pos
    ) reason ON TRUE
    CROSS JOIN report_range rng
    WHERE dud.upload_delivery_type = 'Takedown Data'
      AND dud.report_period_ym IS NOT NULL
      AND dul.is_processed IS TRUE
      AND COALESCE(dul.is_validation_failure, FALSE) IS FALSE
      AND COALESCE(dul.is_system_failure, FALSE) IS FALSE
      AND dud.upload_date >= rng.upload_range_start
      AND dud.upload_date < rng.upload_range_end
      AND drl.rental_listing_id IS NOT NULL
    GROUP BY dud.report_period_ym, dud.providing_organization_id
) tc
    ON tc.report_month = m.report_month
   AND tc.organization_id = plat.organization_id
WHERE COALESCE(nr.notice_count, 0) > 0
   OR COALESCE(nr.request_count, 0) > 0
   OR COALESCE(tc.total_takedowns, 0) > 0
ORDER BY m.report_month, plat.platform_name;


-- =============================================================================
-- 3. Consolidated Counts by Year
-- =============================================================================
-- One row per year in params.report_years with all active platforms and months
-- rolled together. Set report_years, range_start, and range_end (exclusive).
-- Example: report_years 2024..2026 uses range_start = '2024-01-01' and
-- range_end = '2027-01-01'.

WITH params AS (
    SELECT
        ARRAY[2024, 2025, 2026] AS report_years,
        DATE '2024-01-01' AS range_start,
        DATE '2027-01-01' AS range_end
),
years AS (
    SELECT unnest(report_years) AS reporting_year
    FROM params
),
notices AS (
    SELECT
        EXTRACT(YEAR FROM dem.message_delivery_dtm)::int AS reporting_year,
        COUNT(*) FILTER (WHERE dem.email_message_type = 'Notice of Takedown') AS notice_count,
        COUNT(*) FILTER (WHERE dem.email_message_type = 'Takedown Request') AS request_count
    FROM dss_email_message dem
    INNER JOIN dss_organization org
        ON org.organization_id = dem.involved_in_organization_id
    CROSS JOIN params
    WHERE dem.email_message_type IN ('Notice of Takedown', 'Takedown Request')
      AND org.organization_type = 'Platform'
      AND org.is_active IS TRUE
      AND dem.message_delivery_dtm >= params.range_start
      AND dem.message_delivery_dtm < params.range_end
    GROUP BY EXTRACT(YEAR FROM dem.message_delivery_dtm)::int
),
takedowns AS (
    SELECT
        EXTRACT(YEAR FROM dud.report_period_ym)::int AS reporting_year,
        COUNT(*) AS total_takedowns,
        COUNT(DISTINCT (dul.source_organization_cd, dul.source_record_no)) AS unique_listings,
        SUM(CASE WHEN LOWER(REPLACE(reason.effective_reason, ' ', '')) = 'lgrequest' THEN 1 ELSE 0 END) AS lg_request_takedowns,
        SUM(CASE WHEN LOWER(REPLACE(reason.effective_reason, ' ', '')) = 'invalidregistration' THEN 1 ELSE 0 END) AS invalid_registration_takedowns,
        SUM(CASE WHEN LOWER(REPLACE(COALESCE(reason.effective_reason, ''), ' ', '')) NOT IN ('lgrequest', 'invalidregistration') THEN 1 ELSE 0 END) AS other_takedowns
    FROM dss_upload_delivery dud
    INNER JOIN dss_organization plat
        ON plat.organization_id = dud.providing_organization_id
       AND plat.organization_type = 'Platform'
       AND plat.is_active IS TRUE
    INNER JOIN dss_upload_line dul
        ON dul.including_upload_delivery_id = dud.upload_delivery_id
    LEFT JOIN dss_organization line_org
        ON UPPER(line_org.organization_cd) = UPPER(dul.source_organization_cd)
    LEFT JOIN LATERAL (
        SELECT drl.rental_listing_id, drl.takedown_reason
        FROM dss_rental_listing drl
        WHERE drl.offering_organization_id = line_org.organization_id
          AND drl.platform_listing_no = dul.source_record_no
          AND drl.including_rental_listing_report_id IS NULL
        ORDER BY (drl.takedown_reason IS NULL), drl.rental_listing_id DESC
        LIMIT 1
    ) drl ON TRUE
    LEFT JOIN LATERAL (
        SELECT drla.takedown_reason
        FROM dss_rental_listing_action drla
        WHERE drla.rental_listing_id = drl.rental_listing_id
          AND drla.listing_action_type = 'PlatformTakedown'
        ORDER BY
            (COALESCE(BTRIM(drla.takedown_reason), '') = ''),
            drla.action_dtm DESC,
            drla.rental_listing_action_id DESC
        LIMIT 1
    ) td_action ON TRUE
    LEFT JOIN LATERAL (
        SELECT CASE
            WHEN COALESCE(BTRIM(td_action.takedown_reason), '') <> '' THEN BTRIM(td_action.takedown_reason)
            WHEN COALESCE(BTRIM(drl.takedown_reason), '') <> '' THEN BTRIM(drl.takedown_reason)
            WHEN reason_pos.pos IS NULL THEN NULL
            ELSE NULLIF(BTRIM(TRIM(BOTH '"' FROM split_part(
                replace(replace(dul.source_line_txt, E'\r', ''), E'\n', ''),
                ',',
                reason_pos.pos
            ))), '')
        END AS effective_reason
        FROM (
            SELECT array_position(
                ARRAY(
                    SELECT lower(trim(both '"' FROM trim(h)))
                    FROM unnest(string_to_array(replace(replace(dud.source_header_txt, E'\r', ''), E'\n', ''), ',')) AS h
                ),
                'reason'
            ) AS pos
        ) reason_pos
    ) reason ON TRUE
    CROSS JOIN params
    WHERE dud.upload_delivery_type = 'Takedown Data'
      AND dud.report_period_ym IS NOT NULL
      AND dul.is_processed IS TRUE
      AND COALESCE(dul.is_validation_failure, FALSE) IS FALSE
      AND COALESCE(dul.is_system_failure, FALSE) IS FALSE
      AND dud.report_period_ym >= params.range_start
      AND dud.report_period_ym < params.range_end
      AND drl.rental_listing_id IS NOT NULL
    GROUP BY 1
)
SELECT
    years.reporting_year,
    COALESCE(notices.notice_count, 0) AS notice_count,
    COALESCE(notices.request_count, 0) AS request_count,
    COALESCE(takedowns.total_takedowns, 0) AS total_takedowns,
    COALESCE(takedowns.unique_listings, 0) AS unique_listings,
    COALESCE(takedowns.lg_request_takedowns, 0) AS lg_request_takedowns,
    COALESCE(takedowns.invalid_registration_takedowns, 0) AS invalid_registration_takedowns,
    COALESCE(takedowns.other_takedowns, 0) AS other_takedowns
FROM years
LEFT JOIN notices
    ON notices.reporting_year = years.reporting_year
LEFT JOIN takedowns
    ON takedowns.reporting_year = years.reporting_year
ORDER BY years.reporting_year;
