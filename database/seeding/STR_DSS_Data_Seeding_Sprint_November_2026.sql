/* STR DSS Sprint November_2026 Backfill Listing Action Short Labels - DSS-1408 Last Action shows the long label in listing and aggregated tables */

SET search_path TO dss, public;

UPDATE dss_rental_listing_action
SET action_short_nm = CASE
		WHEN listing_action_type = 'NonComplianceNotice' THEN 'Notice of Non-compliance'
		WHEN listing_action_type = 'TakedownRequest'     THEN 'Takedown Request'
		WHEN listing_action_type = 'ComplianceOrder'     THEN 'Compliance Order'
		WHEN listing_action_type = 'PlatformTakedown'
			AND takedown_reason = 'Invalid Registration' THEN 'Reg Check Failed'
		WHEN listing_action_type = 'PlatformTakedown'    THEN 'Takedown Reported'
		WHEN listing_action_type = 'LgTransfer'          THEN 'Transferred to Local Government'
		WHEN listing_action_type = 'NoticeOfTakedown'    THEN 'Notice of Takedown'
		WHEN listing_action_type = 'DelistingWarning'    THEN 'Delisting Warning'
		WHEN listing_action_type = 'DelistingRequest'    THEN 'Delisting Request'
	END,
	upd_dtm = now()
WHERE listing_action_type IN (
	'NonComplianceNotice',
	'TakedownRequest',
	'ComplianceOrder',
	'PlatformTakedown',
	'LgTransfer',
	'NoticeOfTakedown',
	'DelistingWarning',
	'DelistingRequest'
)
AND action_short_nm IS DISTINCT FROM (
	CASE
		WHEN listing_action_type = 'NonComplianceNotice' THEN 'Notice of Non-compliance'
		WHEN listing_action_type = 'TakedownRequest'     THEN 'Takedown Request'
		WHEN listing_action_type = 'ComplianceOrder'     THEN 'Compliance Order'
		WHEN listing_action_type = 'PlatformTakedown'
			AND takedown_reason = 'Invalid Registration' THEN 'Reg Check Failed'
		WHEN listing_action_type = 'PlatformTakedown'    THEN 'Takedown Reported'
		WHEN listing_action_type = 'LgTransfer'          THEN 'Transferred to Local Government'
		WHEN listing_action_type = 'NoticeOfTakedown'    THEN 'Notice of Takedown'
		WHEN listing_action_type = 'DelistingWarning'    THEN 'Delisting Warning'
		WHEN listing_action_type = 'DelistingRequest'    THEN 'Delisting Request'
	END
);

SELECT dss_refresh_rental_listing_summary();
