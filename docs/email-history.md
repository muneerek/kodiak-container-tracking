# Email history

Open **Security → Email** as an administrator or employee with account-management access. The page shows outgoing delivery attempts only: recipient, account category, subject, date, Sent/Failed status and delivery result. Search by recipient, name or subject, filter by status, and browse 25 attempts per page. There is no inbox, compose or drafts feature.

Employee and consignee login deliveries share this history, including account creation, password resets and retries from their existing screens. Shipper accounts currently have no outgoing email workflow; this release does not add a new shipper email template. History starts when the feature is installed; historical attempts cannot be reconstructed from the old current-status record.

Each retry creates another row and retains the original failed attempt. Sent means SMTP acceptance, not confirmed inbox delivery. Disabled/unconfigured email and missing recipient addresses appear as failed attempts with the reason shown. Accounts saved without requesting email do not create history rows.

Resend is available for failed attempts while the same encrypted login credentials remain valid. It uses the current address saved on the account and current SMTP configuration, without resetting the password or creating another account. Already-sent, inactive, changed, expired and protected accounts remain subject to the existing account checks. Credentials expire after seven days. An active two-minute delivery lease prevents overlapping retries. A process interruption can leave acceptance unknown; after the lease expires the history reports failure and advises checking the recipient before retrying.

History stores delivery metadata, never email bodies or plaintext credentials. Successfully sent queued passwords are removed as before. Retain the existing email encryption key backups for unsent credentials.

Deploy the API/UI together and apply the **EmailDeliveryHistory** EF Core migration through the usual installer upgrade or database migration process. This change adds one table and indexes; it does not send old messages or change SMTP settings. Live SMTP delivery still requires a configured server.
