-- Read-only, invoker-security reporting procedure. Called only by the internal-user report API.
CREATE OR REPLACE PROCEDURE ctracking."containerReport"(
    IN p_kind text, IN p_filters jsonb, IN p_page integer, IN p_size integer,
    IN p_today date, INOUT p_result jsonb)
LANGUAGE plpgsql SECURITY INVOKER AS $report$
BEGIN
    IF p_kind NOT IN ('consignees','shippers','details','summary') OR p_page < 1 OR p_size < 1 OR p_size > 50001 THEN
        RAISE EXCEPTION 'Invalid report or pagination';
    END IF;
    WITH filtered AS MATERIALIZED (
        SELECT c.*, s."companyName" AS shipper, s."uniqueCode" AS shipper_code,
            COALESCE(d."companyName",'Not linked') AS consignee, COALESCE(d."uniqueCode",'-') AS consignee_code,
            op."name" AS origin, dp."name" AS destination,
            e."location", e."vesselName" AS vessel, e."eventAt" AS event_at,
            (SELECT count(*) FROM ctracking."containerAttachment" a WHERE a."containerRegistrationId"=c."id" AND NOT a."isDeleted") AS documents
        FROM ctracking."containerRegistration" c
        JOIN ctracking."shipperDetails" s ON s."shipperId"=c."shipperId"
        LEFT JOIN ctracking."consigneeDetails" d ON d."consigneeId"=c."consigneeId"
        JOIN ctracking."shippingPort" op ON op."portId"=c."originPortId"
        JOIN ctracking."shippingPort" dp ON dp."portId"=c."destinationPortId"
        LEFT JOIN LATERAL (SELECT t."location",t."vesselName",t."eventAt" FROM ctracking."containerTrackingEvent" t
            WHERE t."containerRegistrationId"=c."id" ORDER BY t."eventAt" DESC,t."id" DESC LIMIT 1) e ON true
        WHERE (p_filters->>'consigneeId' IS NULL OR c."consigneeId"=(p_filters->>'consigneeId')::int)
          AND (p_filters->>'shipperId' IS NULL OR c."shipperId"=(p_filters->>'shipperId')::int)
          AND (p_filters->>'originPortId' IS NULL OR c."originPortId"=(p_filters->>'originPortId')::int)
          AND (p_filters->>'destinationPortId' IS NULL OR c."destinationPortId"=(p_filters->>'destinationPortId')::int)
          AND (NULLIF(p_filters->>'containerType','') IS NULL OR c."containerType"=p_filters->>'containerType')
          AND (p_filters->>'trackingStatus' IS NULL OR c."trackingStatus"=(p_filters->>'trackingStatus')::int)
          AND (p_filters->>'registrationStatus' IS NULL OR c."status"=(p_filters->>'registrationStatus')::int)
          AND (p_filters->>'onHold' IS NULL OR c."isOnHold"=(p_filters->>'onHold')::boolean)
          AND (NULLIF(p_filters->>'search','') IS NULL OR strpos(lower(concat_ws(' ',c."code",c."containerNumber",c."cargo",c."reference",s."companyName",d."companyName",op."name",dp."name")),lower(p_filters->>'search'))>0)
          AND (p_filters->>'from' IS NULL OR (CASE p_filters->>'dateField' WHEN 'arrival' THEN c."expectedArrival" WHEN 'registered' THEN (c."createOn" AT TIME ZONE 'UTC')::date ELSE c."departure" END)>=(p_filters->>'from')::date)
          AND (p_filters->>'to' IS NULL OR (CASE p_filters->>'dateField' WHEN 'arrival' THEN c."expectedArrival" WHEN 'registered' THEN (c."createOn" AT TIME ZONE 'UTC')::date ELSE c."departure" END)<=(p_filters->>'to')::date)
    ), grouped AS (
        SELECT CASE p_kind WHEN 'consignees' THEN COALESCE("consigneeId",0)::text WHEN 'shippers' THEN "shipperId"::text ELSE "originPortId"||':'||"destinationPortId"||':'||"containerType" END AS key,
            CASE p_kind WHEN 'consignees' THEN consignee WHEN 'shippers' THEN shipper ELSE origin||' to '||destination END AS label,
            CASE p_kind WHEN 'consignees' THEN consignee_code WHEN 'shippers' THEN shipper_code ELSE "containerType" END AS code,
            CASE WHEN p_kind='summary' THEN origin ELSE NULL END AS origin,
            CASE WHEN p_kind='summary' THEN destination ELSE NULL END AS destination,
            count(*) AS total,
            count(*) FILTER(WHERE "status"=1 AND "trackingStatus"=3) AS "inTransit",
            count(*) FILTER(WHERE "status"=1 AND "trackingStatus"=6) AS delivered,
            count(*) FILTER(WHERE "status"=1 AND "isOnHold") AS "onHold",
            count(*) FILTER(WHERE "status"=1 AND "trackingStatus"<>6 AND "expectedArrival"<p_today) AS overdue,
            count(*) FILTER(WHERE "status"=2) AS cancelled,
            sum("weightKg") AS "weightKg",sum("packages") AS packages
        FROM filtered WHERE p_kind<>'details' GROUP BY 1,2,3,4,5
    ), report_rows AS (
        SELECT "code" AS sort_label,"id"::text AS sort_key,jsonb_build_object(
            'booking',"code",'container',COALESCE("containerNumber",'Pending allocation'),'type',"containerType",
            'shipper',shipper,'consignee',consignee,'origin',origin,'destination',destination,'cargo',"cargo",'reference',"reference",
            'departure',"departure",'expectedArrival',"expectedArrival",'trackingStatus',"trackingStatus",'registrationStatus',"status",'isOnHold',"isOnHold",
            'location',COALESCE(location,origin),'vessel',vessel,'lastEventAt',event_at,'registeredOn',"createOn",'documents',documents,
            'weightKg',"weightKg",'packages',packages) AS item FROM filtered WHERE p_kind='details'
        UNION ALL SELECT label,key,to_jsonb(grouped)-'key' FROM grouped
    ), paged AS (
        SELECT * FROM report_rows ORDER BY sort_label COLLATE "C",sort_key COLLATE "C" LIMIT p_size OFFSET ((p_page::bigint-1)*p_size)
    )
    SELECT jsonb_build_object(
        'items',COALESCE((SELECT jsonb_agg(item ORDER BY sort_label COLLATE "C",sort_key COLLATE "C") FROM paged),'[]'::jsonb),
        'totalCount',(SELECT count(*) FROM report_rows),
        'totals',(SELECT jsonb_build_object('total',count(*),'inTransit',count(*) FILTER(WHERE "status"=1 AND "trackingStatus"=3),
            'delivered',count(*) FILTER(WHERE "status"=1 AND "trackingStatus"=6),'onHold',count(*) FILTER(WHERE "status"=1 AND "isOnHold"),
            'overdue',count(*) FILTER(WHERE "status"=1 AND "trackingStatus"<>6 AND "expectedArrival"<p_today),'cancelled',count(*) FILTER(WHERE "status"=2),
            'weightKg',COALESCE(sum("weightKg"),0),'packages',COALESCE(sum("packages"),0)) FROM filtered)) INTO p_result;
END;
$report$;
