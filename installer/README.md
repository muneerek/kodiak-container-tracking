# Kodiak Windows Setup

This folder builds `output /Kodiak-Setup.exe`, a single executable containing the
published, self-contained .NET 10 API, compiled Vue website, and configuration
wizard. The target does not need Node.js, npm, the .NET SDK, or the source code.

Supported target: Windows x64 with Windows PowerShell 5.1, IIS, and PostgreSQL.
Run setup as administrator. Supports new installations, recovery of incomplete installations, and upgrades of completed installations.

## Build

Run from the repository root on the build machine (.NET 10 SDK and Node.js required):

```powershell
.\installer\Build-Installer.ps1
```

To include prerequisites for a machine that does not already have them:

```powershell
.\installer\Build-Installer.ps1 `
  -HostingBundlePath 'C:\Installers\dotnet-hosting-10.0-win.exe' `
  -PostgresInstallerPath 'C:\Installers\postgresql-windows-x64.exe'
```

Supply the official Microsoft .NET 10 Hosting Bundle and official EDB PostgreSQL
Windows x64 installer. The build and setup both verify their Authenticode
signatures; SHA-256 hashes are stored in the package and checked before use.
Neither prerequisite is downloaded or installed on the build machine.
The basic build excludes prerequisite installers; it works on a prepared machine.
IIS feature installation may still need Windows installation media or Windows
Update, even when vendor installers are bundled.

The API and the launcher each include their runtime. The Hosting Bundle is still
required to register the ASP.NET Core IIS module. Enable IIS before installing
the Hosting Bundle, or repair the bundle afterward.

The build runs frontend/backend tests unless `-SkipTests` is explicitly passed.
Each build gets an isolated folder beneath `artifacts`. It excludes development
configuration and uploaded data. Output is not signed: apply your organization's
code-signing certificate before distributing outside a test environment.

## Installation wizard

1. Choose a dedicated, empty local installation folder.
2. Check prerequisites. Setup first validates IIS and the hosting module. Existing
   ready components are reused without feature changes or an IIS restart. Only
   the missing web server/management module is enabled; the optional IIS console,
   default-document and static-content features are not required. A restart
   message identifies the specific required component that is pending. If PostgreSQL is missing, choose
   **Install PostgreSQL** to open the bundled official vendor installer. Its wizard
   asks for server settings and a PostgreSQL administrator password. Return to
   Kodiak and refresh detected servers afterward. Alternatively, leave automatic
   local PostgreSQL installation enabled: if no local installation is detected and
   the selected local port is not already serving a database, Kodiak installs it
   unattended using the database username, password and port from the wizard.
   The password is passed in an administrator-protected temporary option file,
   deleted after the prerequisite installer exits, rather than on its command line.
3. Select a detected local server or enter any remote hostname and port. Local
   discovery checks installation registry entries, PostgreSQL Windows services,
   their configured data-directory ports, and PostgreSQL's local port 5432
   handshake. When PostgreSQL is detected, install/download controls are hidden
   and automatic installation is disabled. It does not scan networks.
   Previously tested host/port pairs are remembered without passwords.
4. Enter database credentials and choose **Test and list databases**.
5. Choose a new database name, or uncheck **Create a new empty application database**
   and select an existing application database. Creating a new database requires
   CREATE DATABASE and CREATE ROLE rights. Setup generates a dedicated application
   login, grants it ownership of the new database, and saves only that login for
   runtime use. Existing-database mode uses the supplied credentials and requires
   migration/ownership permissions; prefer a dedicated application owner.
6. Choose **This PC only**, **Office network / IP address**, or **Public domain**.
   Office mode lists the server's local IPv4 addresses; public mode accepts a
   domain and an optional public IPv4 DNS target. Select the local binding IP,
   port and certificate. Use **Choose certificate** to select an installed
   certificate from Local Computer / Personal. Public mode requires HTTPS and a
   certificate matching the domain. Local/office HTTPS can create a self-signed
   certificate if left blank; the browser will need to trust it separately.
7. Set the initial superadmin username/password. Choose whether to seed countries
   and states/provinces. Required schema, timezones and bootstrap records are
   installed; no demo shipments or business partners are created.
8. Install. Setup tests both the website and an authenticated API route through
   IIS and creates an Open Kodiak desktop shortcut after successful checks.

The optional firewall checkbox creates a dedicated rule for the website port.
Office rules allow the local subnet on Domain/Private profiles; public rules
allow the selected port on all profiles. This-PC mode is bound only to loopback
and never opens a firewall rule. No PostgreSQL firewall port is opened.

For a public domain, point its DNS A record at the public IP and configure router
or cloud firewall forwarding to the server's selected HTTPS port. A router's
public IP is not added to the server's network interfaces or IIS binding. DNS,
NAT, CGNAT workarounds, certificate issuance/renewal and trust are configured
outside this installer. Local checks validate IIS, not end-to-end public access.

## Change access for an existing installation

Open the latest setup, select the existing Kodiak folder on Installation, then
configure Website and choose **Update existing website**. The IIS site name must
match the installed application. This adds the requested binding while retaining
existing Kodiak bindings, database, API/Vue files, and application pool. It does
not rerun migrations or bootstrap. Existing bindings on other websites are not
changed; a conflicting IP/port/host produces an error. Failed local health checks
remove only the newly added binding. Existing certificate changes should be
managed separately in IIS if the requested binding already uses another certificate.

## Installed layout

```text
<selected folder>/
  Api/                         API binaries and IIS web.config
    appsettings.Production.json protected runtime database/JWT settings
  Web/                         compiled Vue HTML/CSS/JavaScript/assets
  Data/
    Photos/                    user photos and company logos
    ContainerAttachments/      uploaded shipment documents
  setup.log                    progress messages, excluding credentials
  setup-state.json              recovery marker for incomplete installations
  installed.json                completed installation manifest
  Uninstall-Kodiak.ps1
```

The API serves `Web` and `/api` on the same IIS site; no Node.js server or
separate reverse proxy is needed. `/api` paths never fall back to the Vue HTML.
Only administrators, SYSTEM and the dedicated application-pool identity can read
the installation. The pool can write `Data`, but cannot change application
binaries or runtime configuration. Database passwords and JWT keys are protected
by Windows ACLs; they are not encrypted at rest. PostgreSQL administrator and
initial superadmin passwords are not saved in the installed configuration.

## Failures, recovery and uninstall

- A reboot requirement stops before application provisioning; rerun after reboot.
- Never delete a failed installation's configuration: it holds the generated
  application database login needed to resume setup.
- Rerun setup with the same destination and website name after an incomplete
  installation. Saved application credentials are reused. Existing completed
  installations and unrelated folders/IIS sites are not overwritten.
- If database provisioning succeeds but configuration cannot be saved (for
  example, disk failure), the new database/role may remain. No database is dropped
  automatically. A PostgreSQL administrator must recover or remove these manually.
- Successful migrations are not reversed on failure. Existing-database mode asks
  you to confirm that you have a backup before applying migrations.
- To stop serving the app, run `Uninstall-Kodiak.ps1` as administrator. It removes
  the matching IIS website/pool, its tracked firewall rules and desktop shortcut, preserving the database,
  application files, configuration, certificates and uploads.
- Back up PostgreSQL, `Data`, and protected runtime settings together.

Automatic database backups, completed-installation upgrades,
certificate renewal, Windows Apps registration and automatic
prerequisite downloads are outside this first release.

## Verification and release gate

```powershell
.\installer\tests\Test-SetupScripts.ps1
.\installer\tests\Test-IisPrerequisites.ps1
.\installer\tests\Test-WebsiteAccess.ps1
```

This parses scripts and tests validation without enabling IIS or installing
anything. Build output alone does not prove installation works on clean Windows.
Before shipping, exercise the complete wizard in a disposable Windows VM:

- prepared IIS/PostgreSQL machine and fresh machine without prerequisites;
- bundled vendor installers, reboot path and missing-prerequisite messages;
- local/remote PostgreSQL, invalid credentials/TLS and database-name conflicts;
- new DB, existing DB, seeded/unseeded geography, failed setup/retry;
- hostname/port/certificate conflicts and HTTPS browser trust;
- office IPv4 bindings, public DNS/NAT, scoped firewall rules and existing-site access updates;
- login, shipment creation, logo/file upload and document preview after install;
- uninstall preserves database and uploaded files and other IIS sites.


## Upgrade an existing installation (0.3.1)

Build the latest source with Build-Installer.ps1 and run the resulting setup as administrator.
Select **Upgrade** at the top. Only Upgrade and Progress pages are shown; install-only options are hidden. Choose the existing folder containing installed.json, optionally choose a local backup folder, and click **Upgrade Kodiak**. This action does not create a database, reset passwords, seed
geography, reinstall IIS/PostgreSQL, or change bindings and firewall rules.

PostgreSQL client tools pg_dump.exe and pg_restore.exe are required on the setup PC.
They are discovered under Program Files/PostgreSQL or PATH; an explicit pg_dump.exe
can be selected on Upgrade. Use tools matching the database server major version, or a
compatible newer version. A remote PostgreSQL server still requires local client tools.
Missing tools or database permissions stop the upgrade. Credentials are passed only to
the child process environment, never in command lines or progress logs.

The dedicated IIS site/pool is stopped. A custom-format database dump is made and its
table of contents checked by pg_restore. All installed files, including Data, settings,
photos, documents and email encryption keys, are copied and zipped with SHA-256 checks.
Every ZIP entry is verified before replacement begins. The ZIP lives in a private,
administrator-only sibling folder:

    <installation folder>.Backups/<timestamp-id>/Kodiak-backup.zip

Backups contain credentials and customer information. Keep that folder private. The
uncompressed snapshot and logs are retained beside the ZIP for recovery. Allow enough
space for the snapshot, ZIP and staged new application. Files in external custom storage
locations are not modified; back them up separately before upgrading. Upgrades refuse
storage/key paths inside Api or Web so user data cannot be deleted during replacement.

Only Api and Web are replaced, removing obsolete binaries and Vue assets. Data is never
removed or overwritten. Existing appsettings*.json values override new packaged defaults;
new default keys are added recursively. Production connection strings, JWT secrets and
storage paths are retained. Existing web.config is preserved, so custom IIS settings stay
intact; release-specific changes to existing config values require administrator review.

The new API then runs only its included EF Core migrations. These may add, alter or drop
tables, columns, constraints, indexes and schemas, and run migration data updates. Changes
must be explicitly authored as migrations in the release; setup does not infer schema
changes or generate migrations on customer databases. Migration history prevents repeated
execution and rejects databases with unknown/newer migrations. Upgrading never bootstraps
or resets existing users. A website/API health check must pass before success is recorded.
The prior running/stopped site state is restored after a successful upgrade.

### Recovery

A backup failure before replacement restarts the original application when it was running.
A replacement, migration or health-check failure keeps IIS stopped with app_offline.htm
and upgrade-state.json. Do not start the site with mismatched old files/new database.
Restore BOTH the database and application snapshot from the same ZIP. Do not rely on
reverse migrations to recover deleted data.

With the dedicated site and pool stopped, an administrator should extract the ZIP into a
private recovery directory, restore database.dump using pg_restore into an empty recovery
database with the correct application owner, and verify the restored data. Replace Api/Web
from Files, preserve Data, restore saved production settings, and point its connection
string to the verified recovery database if its name differs. Preserve existing PostgreSQL
roles/passwords (pg_dump backs up a database, not global server roles). Only after validating
that files and schema match should upgrade-state.json and app_offline.htm be removed and
IIS restarted. Keep the ZIP until the upgrade has been accepted by the customer. A failed
upgrade cannot be retried over its recovery marker until recovery is complete.


### Selecting the database during upgrade

Choosing an existing installation loads its saved production connection automatically.
The current server and database are summarized without displaying the password. The
saved connection is used by default. To change it, enable **Change database connection**,
edit the masked connection string (use **Show connection string** only when needed),
click **Test and list databases**, and select the existing Kodiak application database.
Setup validates migration compatibility before stopping IIS. Empty/new or incompatible
databases are not initialized by Upgrade; use Install to create a new workspace.

When the target connection changes, database.dump backs up the original installed
connection and target-database.dump backs up the selected connection. Both are included
with the original application files in the same ZIP. Only the selected database receives
migrations. The selected connection is written to the upgraded production settings;
original settings remain in the ZIP for recovery. Selecting a different database does
not copy/merge customer records or uploaded files between databases.

A custom backup destination must be a local folder outside the installation and package.
Each run creates an administrator-protected timestamped subfolder; existing contents
of the selected parent folder are retained. Leaving the backup field blank uses the
<installation folder>.Backups default. Choose Install at the top for the normal full
installation workflow, including database creation, IIS binding and initial administrator.
