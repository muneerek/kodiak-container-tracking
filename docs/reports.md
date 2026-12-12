# Business reports

Reports are available to signed-in internal users (administrators and employees). Shipper and consignee logins cannot access the report screens, options or export API.

Open **Reports → Business reports** to use the four tabs:

- **Consignee-wise:** one row per consignee with registered containers. Unlinked registrations form a “Not linked” group.
- **Shipper-wise:** one row per shipper with registered containers.
- **Container details:** one row per registration including cargo, route, dates, latest location/vessel, weight, packages and document count. PDF export uses a readable shipment information page per container instead of squeezing every column into a table.
- **Container summary:** consolidated totals grouped by origin port, destination port and container type.

By default the reports include active registrations for all dates. Filters cover search, consignee, shipper, origin/destination, type, registration state, current milestone, hold state and date range. The date field can be Departure, Expected arrival or Registered (UTC). Open **Filter** to edit criteria in a popup. **Apply filters** generates the report with those criteria. **Clear filters** resets the popup to its defaults; Cancel discards changes. The main **Generate report** button refreshes the report using the applied criteria. Switching tabs preserves applied filters.

Operational totals exclude cancelled registrations. In-transit, on-hold and overdue counts can overlap. Overdue means an active, undelivered registration with an expected arrival before the report's UTC business date. Summary totals reflect every matching registration, not just the current page. Weight and package totals include whatever registration states the user selected.

## PostgreSQL procedure and pagination

EF migration `PaginatedReports` installs `ctracking."containerReport"`, a read-only `SECURITY INVOKER` procedure. Its source is `DataAccess/Persistence/Migrations/Sql/ContainerReports.sql`.

Parameters are report kind, JSON filter object, page, page size, UTC business date and an INOUT JSON result. The result contains `items`, `totalCount` and `totals`. Filtering, grouping, counting and pagination happen in PostgreSQL, with deterministic ordering. Data and totals are calculated in one statement. Report rows are not derived from an already-paginated container list.

API routes:

- `GET /api/reports/options`
- `GET /api/reports/{consignees|shippers|details|summary}?page=1&pageSize=25&...`
- `GET /api/reports/{kind}/export?...`

Normal pages allow up to 100 rows. Exports run one query over all matching report rows and support up to 50,000 rows; larger requests return an explicit error asking for narrower filters. PDF exports support up to 500 detailed containers or 10,000 grouped rows to keep browser memory and file sizes manageable. Excel and CSV can be used for larger datasets. No export silently truncates results.

Exports use applied filters and current server data at export time. They include every matching page, so changes made after the on-screen report was generated may be reflected in the export. The export includes its own generation time. Excel includes a Report information sheet with filters and totals. PDF includes filters, generation time, repeating page headers and page numbers. CSV has a standard header/data layout and protects spreadsheet formula-like text. Excel keeps measures as numeric values.

## Deploy and verify

Deploy the API and rebuilt Vue assets and apply EF database migrations. The installer applies migrations during database initialization; an existing deployment needs its normal migration/update step. No new report data tables are required.

Tests cover access checks, filter binding, export pagination, live PostgreSQL grouping/filtering/paging on a disposable database, Excel numeric round-trip, CSV escaping and multipage PDF text. PDF QA images were rendered and inspected for summary and detailed layouts. `KODIAK_TEST_POSTGRES` enables isolated PostgreSQL tests and needs CREATE DATABASE permission.
