# In-app notifications

The header bell is available to all signed-in users. It shows an unread badge and opens a paginated notification panel with unread filtering, refresh, mark-as-read and mark-all-read actions. Administrators, shippers and consignees can open the associated journey using their existing access rules. Employee accounts (UserType 4) can open journeys and use all operational modules.

## Events and recipients

- **Container registration:** active administrator and employee accounts linked to active employees receive a notification. This includes the creator if they are an internal user. Notifications are created whether registration is performed by an administrator or a shipper.
- **Tracking/status update:** active accounts for the registration's linked shipper and consignee receive a notification, including updates that put the shipment on hold. The registration's consignee snapshot is used, consistent with existing container access rules. Unrelated companies, inactive users and blacklisted company accounts receive nothing.

These are in-app notifications. Email settings and email delivery are separate. New accounts do not receive earlier events retroactively, and historical containers do not generate notifications during migration.

## Persistence and security

Migration `ApplicationNotifications` creates `ctracking."applicationNotification"`. Each recipient gets their own row with container reference, event key, title, message, creation time and optional read time. A unique recipient/event index prevents duplicates. Indexes support recipient paging and unread counts. Tracking notification keys use the container ID and version; registration keys use its generated code.

Notifications are queued before the container operation's unit of work saves, and committed in the same transaction. A rollback also rolls back the notifications. No external service is called by the notification writer.

All read operations derive the recipient from the authenticated application user ID. Other users' IDs are not accepted as query parameters. Marking another user's notification read returns 404. Read operations are idempotent; marking all read affects only the authenticated user's unread rows.

API routes:

- `GET /api/notifications?page=1&pageSize=10&unreadOnly=false`
- `GET /api/notifications/unread-count`
- `PUT /api/notifications/{id}/read`
- `PUT /api/notifications/read-all`

The UI refreshes every 30 seconds while the page is visible, when the window regains focus and when the panel opens. Successful container creation/tracking updates also trigger a local refresh. This implementation uses polling rather than WebSockets. A notification is marked read when clicked; opening the panel alone does not mark everything read.

## Deployment

Apply EF migrations with the updated API, deploy the rebuilt Vue assets and restart the API. The local development database has the new migration applied as part of this change. Existing installer executables need rebuilding to include the implementation.

Chat is a separate future feature. A container-linked conversation model can later support shipper/consignee-to-operations messaging without changing these notification ownership rules.

