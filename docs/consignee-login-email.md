# Consignee accounts and email setup

Email configuration is shared across the entire application. Employee and consignee login emails use the same database configuration through `IApplicationEmailSender`. This sender accepts a recipient, subject, plain text body and optional HTML body. Templates belong to the calling feature. `LoginEmailDelivery` manages encrypted queued credentials and delivery status for both types of login; the existing `consigneeLoginEmail` database name is retained for compatibility.

## Employee login details

Administrators can create an employee with a login, add a login to an existing employee, reset its password, and retry pending or failed delivery from the employee details screen. New employee logins are linked ApplicationUser records with UserType 4 (access to all operational modules). Existing administrator accounts retain their UserType and roles when their password is reset. Ordinary administrators cannot view or reset protected superadmin employee accounts. Employee users can change their own password from My account.

If the employee has no email address, its login is still saved with delivery Pending. Save an email address on the employee, reopen its login details and choose Resend email. Employee photos remain separate from login credentials. The employee screen reuses the existing encrypted login email storage, and the EmployeeUserTypeAndAccess migration upgrades existing type 0 employee logins to type 4 while preserving their passwords and pending email delivery.

Administrators can create a consignee with a login, or open an existing consignee and create its login. Accounts are stored in ApplicationUser with UserType 2 and a hashed password. The consignee email address receives the username, initial password, and application link when **Send login details by email** is selected.

Administrators can generate a new password when necessary. Passwords cannot be retrieved from the screen. Consignees can open their header profile icon and choose **Change password**. Changing or resetting a password invalidates existing sessions.

## Configure Gmail or company SMTP

Sign in as an administrator and open **Security → Settings → Email configuration**. Enable outgoing email, enter the server, port, security, username, password, sender and public application URL, then save. The **Use Gmail settings** button fills the Gmail host, port and security. Changes apply to the next delivery attempt without restarting IIS.

The new `ctracking."smtpEmailConfiguration"` table stores one active configuration. Its password is encrypted and is never returned by the API. Leave the password blank on an update to keep it, or select **Remove the saved SMTP password** to clear it. Updates use version checks to prevent one administrator overwriting another's changes.

Existing server configuration remains the fallback until settings are first saved in the database. The optional fallback format in `appsettings.Production.json` is:

```json
{
  "Smtp": {
    "Host": "smtp.gmail.com",
    "Port": 587,
    "Security": "StartTls",
    "UserName": "your-sending-account@gmail.com",
    "Password": "YOUR_GOOGLE_APP_PASSWORD",
    "FromAddress": "your-sending-account@gmail.com",
    "FromName": "Kodiak Operations",
    "ApplicationUrl": "https://tracking.your-company.com"
  }
}
```

For Gmail, use an app password for an account with two-step verification enabled, rather than the normal Gmail password. Availability depends on account policy. See [Google app passwords](https://support.google.com/accounts/answer/185833?hl=en) and [Google SMTP settings](https://developers.google.com/workspace/gmail/imap/imap-smtp).

For company SMTP, replace Host, UserName, Password and FromAddress with the values supplied by your mail administrator. Use `StartTls` for port 587, or `SslOnConnect` for port 465 when required by the server. An approved relay can leave UserName and Password blank if it authorizes the application server by IP. TLS certificate validation remains enabled.

ApplicationUrl must be the address recipients can reach, including the port if required. For server fallback configuration only, recycle the API IIS application pool after changing settings. Environment variables such as `Smtp__Host` and `Smtp__Password` can also supply fallback settings. Once database settings exist, they take priority, including when outgoing email is disabled.

Keep real SMTP credentials out of source control and shared installers. Restrict access to server configuration to the application identity and administrators. Configure credentials directly on the destination server.

## Verify delivery

Create a test consignee using an email inbox you control, select email delivery, and save. The screen reports whether SMTP accepted the email; also check the recipient inbox and spam folder. If sending fails, the company and login remain saved. Correct SMTP settings, reopen the consignee, and select **Resend email** under Login details. Resending reuses the encrypted queued credentials and does not reset the password or create another account. It uses the consignee's currently saved email address.

The `ctracking."consigneeLoginEmail"` table persists status and attempt timestamps:

- **Pending**: sending was not selected, email is not configured, or outgoing email is disabled.
- **Failed**: an attempted delivery was unsuccessful. Correct settings or connectivity, then resend.
- **Sent**: SMTP accepted the message. Queued credentials are then removed; inbox delivery is not guaranteed by SMTP acceptance.
- **Expired**: the account changed or the queued email is more than seven days old. Reset the password to prepare a new email.

Sending is manual; saving SMTP settings does not automatically resend pending messages. Existing accounts without a queued message require a password reset before their first email. A short delivery lease and version checks prevent overlapping resend attempts. If an API process stops during delivery, the message remains retryable after two minutes. An SMTP acceptance followed by a process failure before recording Sent can result in a duplicate on retry.

## Deployment and encryption keys

Apply the EF migration `SmtpSettingsAndLoginEmailDelivery` when deploying the updated API. The installer applies migrations during database initialization; an existing deployment requires its normal database update step. From the API solution directory with the intended server connection configured:

```powershell
dotnet ef database update --project src/Kodiak.ContainerTracking.DataAccess --startup-project src/Kodiak.ContainerTracking.Api --configuration Release
```

Encrypted settings and queued credentials use ASP.NET Data Protection. By default, the key folder is `EmailKeys` beside the configured Photos folder (for installer deployments, `Data/EmailKeys`). `EmailProtection:KeyPath` can override it. The API identity needs write access. Back up this folder with the database and preserve it during upgrades. Windows protects key files using machine-bound DPAPI; migrating to another machine requires entering the SMTP password again and resetting any unsent login passwords. On other operating systems, restrict key-folder permissions and provide the appropriate host-level key protection.

Automated tests use a fake mailer. Live delivery requires a configured sending account and a reachable SMTP server.

Consignee logos can be uploaded from the admin consignee screen or the consignee's own header profile. When available, the company logo also appears in the directory and header avatar.

