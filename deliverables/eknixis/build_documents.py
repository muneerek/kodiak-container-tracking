from docx import Document
from docx.shared import Inches, Pt, RGBColor
from docx.oxml import OxmlElement
from docx.oxml.ns import qn
from pathlib import Path

OUT=Path(__file__).parent
def new(title,sub):
 d=Document(); s=d.sections[0]; s.top_margin=s.bottom_margin=Inches(.65); s.left_margin=s.right_margin=Inches(.75)
 for name in ['Normal','Title','Subtitle','Heading 1','Heading 2']:
  st=d.styles[name]; st.font.name='Calibri'; st.font.color.rgb=RGBColor(0,0,0)
 d.styles['Normal'].font.size=Pt(10.5); d.styles['Normal'].paragraph_format.space_after=Pt(7)
 d.styles['Title'].font.size=Pt(25); d.styles['Heading 1'].font.size=Pt(15)
 d.add_paragraph('EKNIXIS', 'Subtitle'); d.add_paragraph(title,'Title'); d.add_paragraph(sub)
 f=s.footer.paragraphs[0]; f.text='Eknixis  |  Kodiak Container Tracking  |  '; fld=OxmlElement('w:fldSimple'); fld.set(qn('w:instr'),'PAGE'); f._p.append(fld)
 d.core_properties.author='Eknixis'; return d
def p(d,t): d.add_paragraph(t)
def h(d,t): d.add_paragraph(t,'Heading 1')
def table(d,headers,rows):
 t=d.add_table(rows=1, cols=len(headers)); t.style='Table Grid'
 for c,v in zip(t.rows[0].cells,headers):
  c.text=v; pr=c._tc.get_or_add_tcPr(); sh=OxmlElement('w:shd'); sh.set(qn('w:fill'),'F2F2F2'); pr.append(sh)
  for r in c.paragraphs[0].runs:r.bold=True
 for row in rows:
  for c,v in zip(t.add_row().cells,row):c.text=v
 for row in t.rows:
  pr=row._tr.get_or_add_trPr(); pr.append(OxmlElement('w:cantSplit'))
 d.add_paragraph()
def page(d):d.add_page_break()

d=new('Web Application Quotation','Kodiak Container Tracking Web Application')
table(d,['Quotation details','Value'],[
 ('Quotation number','EKN KOD 20261212 01'),('Date','12 December 2026'),('Prepared by','Eknixis'),('Prepared for','Kodiak | Customer legal name and address to be completed'),('Validity','30 calendar days from the quotation date')])
p(d,'Eknixis proposes to deliver the agreed Kodiak container tracking web application for AED 6,000, including deployment assistance, handover and twelve months of application maintenance from production go live. Azure subscriptions and other third party charges are payable separately by the customer.')
h(d,'Scope of supply')
table(d,['Area','Included deliverables'],[
 ('Access and administration','Secure sign in, role based access, employee and user administration, shipper and consignee management.'),
 ('Container operations','Container registration, shipment search and filters, manual milestone updates, hold and release, journey timeline and authorized attachments.'),
 ('Business information','Role scoped dashboards, agreed standard reports and exports, countries, states, shipping ports and business categories.'),
 ('Communication','Existing in application notifications and SMTP based application email configuration, subject to customer email service availability.'),
 ('Delivery','One production deployment to customer provided infrastructure, one remote administrator training session and configuration handover.')])
p(d,'Tracking reflects updates entered by authorized operations users. Carrier feeds, live GPS and external tracking integrations are excluded. Final screen and report scope will be confirmed in a signed scope checklist before work starts.')
page(d); h(d,'Price and payment')
table(d,['Item','Amount AED'],[('Application delivery and implementation','6,000.00'),('First year AMC for the delivered scope','Included'),('Total quoted service fee','6,000.00')])
p(d,'The fee is exclusive of any applicable VAT. Any legally applicable tax will be stated separately on the invoice. Hosting, domain registration, email services, certificates with a purchase cost, storage, backups and third party licences are excluded from this fee.')
table(d,['Milestone','Payment AED'],[('50 percent on written acceptance and project commencement','3,000.00'),('30 percent when the agreed build is available for user acceptance testing','1,800.00'),('20 percent on acceptance and before production handover','1,200.00')])
h(d,'Delivery and acceptance')
p(d,'The delivery schedule will be agreed in writing after the scope checklist, advance payment, customer content and infrastructure access are received. Customer or third party delays will move the agreed schedule.')
p(d,'The customer will nominate one approver and complete user acceptance testing within seven working days of delivery. Acceptance will be recorded in writing against the agreed checklist. Reproducible defects within scope will be corrected before acceptance; additional features will be estimated separately. Production go live requires customer approval.')
h(d,'Customer responsibilities')
p(d,'The customer supplies accurate master data, branding, authorized users, a domain, Azure billing ownership, SMTP service, timely approvals and access to a test environment. The customer remains responsible for business data accuracy, user access approvals and lawful use of uploaded material.')
h(d,'Changes and exclusions')
p(d,'New modules, mobile apps, ERP or accounting integration, carrier APIs, online payments, bulk historical data cleansing or migration, additional training, on site visits and independent security certification are excluded unless specifically agreed. Every scope change requires a written estimate and acceptance before implementation.')
page(d); h(d,'One year annual maintenance contract')
p(d,'AMC runs for twelve months from the recorded production go live date and covers the delivered and accepted application. It includes remote diagnosis, correction of reproducible application defects, minor configuration assistance and application dependency or security patches that do not require a major redesign.')
table(d,['Support provision','Proposed terms'],[('Support window','Monday to Friday, 9 am to 6 pm UAE time, excluding UAE public holidays.'),('Reporting channel','Designated Eknixis support email or ticket channel to be provided at handover.'),('Critical outage','Target initial response within four support hours.'),('Other incidents','Target initial response within one working day.'),('Resolution','Restoration and resolution estimates supplied after diagnosis; response targets are not guaranteed resolution times.'),('Renewal','Year two onward requires a separate quotation and written acceptance; no automatic renewal.')])
p(d,'AMC excludes new features, major redesigns or version migrations, routine data entry, customer caused data correction, third party outages, hardware and network faults, and changes made by other vendors. Infrastructure administration, continuous monitoring, backup operation, disaster recovery service and 24 hour support are excluded. Eknixis will assist with application related diagnosis within the support window; additional work will be quoted before proceeding.')
h(d,'Handover and commercial conditions')
p(d,'After full payment, Eknixis will provide the application deployment package, configuration and administrator handover. Customer business data remains the customer’s property. Source code ownership, repository transfer and rights to pre existing Eknixis components must be agreed separately in writing before acceptance; third party components remain subject to their licences.')
p(d,'Credentials and confidential business information will be used only for authorized delivery and support. Either party may request termination in writing; payment for completed work and approved committed costs will be reconciled against amounts already paid. Neither party assumes an unagreed availability guarantee or disaster recovery commitment under this quotation.')
h(d,'Acceptance')
p(d,'By signing, both parties accept the scope, fee, payment milestones and maintenance terms stated above and any attached signed scope checklist.')
p(d,'For the customer\nName and designation: ________________________\nSignature and date: __________________________')
p(d,'For Eknixis\nAuthorized signatory: _________________________\nSignature and date: __________________________')
d.save(OUT/'Eknixis_Quotation_Kodiak.docx')

d=new('System and Azure Prerequisites','Kodiak Container Tracking Web Application | 12 December 2026')
p(d,'This document defines the customer inputs, system configuration and proposed Azure setup required before production deployment. The application uses a Vue frontend, ASP.NET Core on .NET 10, PostgreSQL and filesystem based storage for uploads. The proposed sizes below are starting points for a small deployment, subject to workload validation and customer approval.')
h(d,'User devices and development systems')
table(d,['Component','Required or proposed configuration'],[('User computer','Supported Windows or macOS; proposed baseline of 4 GB RAM, a modern browser and 1366 by 768 display. No local database or application runtime required.'),('Browser and network','Current supported Edge, Chrome, Firefox or Safari with JavaScript and cookies enabled; reliable HTTPS connectivity. Validate mobile layouts on customer devices.'),('Build workstation','Proposed 4 CPU cores, 8 GB RAM and 20 GB free space; .NET 10 SDK, Node.js compatible with the locked Vite toolchain, npm and Git. Validate package engine constraints before installation.'),('Database','PostgreSQL with a currently supported version verified against the application EF Core and Npgsql packages; UTF 8 database and UTC timestamps.'),('Alternative private server','If Azure is not selected: proposed 2 vCPU, 8 GB RAM and 100 GB SSD for a small single server installation, supported OS, .NET 10 hosting runtime, PostgreSQL, HTTPS reverse proxy and separate backups. Benchmark before approval.')])
h(d,'Customer information required')
p(d,'Provide the customer legal name, technical and business approvers, production domain and DNS administrator, expected user and peak concurrent session counts, monthly container volume, average file sizes, retention policy and required availability. Confirm UAE data residency requirements and acceptable recovery time and data loss targets before choosing the region and backup topology.')
p(d,'Supply branding, company details, countries and ports, shipper and consignee records, user roles and SMTP sender details through an approved secure channel. Do not send passwords in the scope checklist or quotation.')
page(d); h(d,'Proposed Azure production configuration')
table(d,['Resource','Configuration baseline'],[('Subscription and region','Customer owned subscription with active billing, named administrators and MFA. Prefer UAE North subject to service availability, capacity and approved residency requirements.'),('Resource group','Dedicated production resource group, for example rg kodiak prod, with owner, environment and cost centre tags; separate test resources.'),('Application hosting','Azure App Service Windows with a dedicated paid plan. Proposed budget baseline: Basic B2 or equivalent capacity, approximately 2 vCPU and 3.5 GB RAM. Confirm current SKU availability and load test; use a higher tier for staging slots, scaling or availability requirements.'),('Application package','Build the Vue frontend and publish it in the API wwwroot folder; host UI and /api on one HTTPS origin. Select .NET 10 if available in the region, or approve a supported self contained deployment after validation.'),('Database','Azure Database for PostgreSQL Flexible Server; proposed 2 vCore and 8 GiB RAM General Purpose baseline, 32 GiB storage minimum starting allocation. Enable TLS, storage alerts and an approved retention policy. Validate regional SKU availability.'),('Persistent files','Azure Storage account and Azure Files share mounted to the application. Start with a 100 GiB capacity budget and usage alerts; choose provisioned capacity appropriate to the selected storage tier.'),('Network and secrets','Use private database connectivity and App Service VNet integration with a compatible plan; configure DNS and required subnets. Store secrets in Key Vault with narrowly scoped managed identity access. Restrict storage access according to the tested mount configuration.'),('Monitoring','Application Insights and Azure Monitor for errors, availability and capacity alerts; configure recipients, log retention and ingestion caps. Keep tokens, passwords and sensitive file content out of logs.')])
p(d,'These are planning recommendations, not a validated capacity guarantee or a cloud price quotation. Confirm the Azure estimate and customer monthly budget before provisioning. High availability, additional instances, disaster recovery and a full test environment require additional resources and charges.')
page(d); h(d,'Application configuration checklist')
table(d,['Setting','Deployment requirement'],[('ConnectionStrings__TrackingDatabase','PostgreSQL hostname, port 5432, database, restricted application user and secret; require validated TLS. Use a separate authorized identity for schema migrations where practical.'),('Jwt__SigningKey','Generate a strong random signing key of at least 48 bytes; keep it persistent and consistent across instances. Configure issuer and audience for this environment.'),('PhotoStorage__RootPath','Absolute persistent mounted folder for employee and company photos; grant application read and write access.'),('ContainerStorage__RootPath','Separate persistent mounted folder outside wwwroot for protected container evidence; default maximum file size is 10 MiB and 20 files per container.'),('EmailProtection__KeyPath','Persistent protected folder for email encryption key material; retain and secure it with the deployment backups. Validate identity permissions and recovery.'),('Smtp settings','Host, port, TLS mode, username, password, FromAddress, FromName and ApplicationUrl. Verify sender permissions, DNS records and outbound connectivity.'),('Production and bootstrap','Set ASPNETCORE_ENVIRONMENT to Production, restrict AllowedHosts, create the initial super administrator through the controlled bootstrap process, then remove the initial password and leave bootstrap disabled.'),('Origin and request limits','Use relative /api routes for the single origin deployment. If hosting separately, configure an explicit CORS allowlist. Validate proxy forwarding, authentication rate limits and multipart request size limits against the upload workflow.')])
h(d,'Backups and release readiness')
p(d,'Proposed backup policy: 14 days of PostgreSQL point in time restore retention and daily protected backups of photos, attachments and email protection keys, with 30 days of file recovery history. Confirm final retention and recovery objectives with the customer. Storage mounts require their own backup configuration; application backups alone do not cover mounted files. Test database and file recovery together before go live.')
p(d,'Eknixis will publish the release, apply reviewed migrations, validate sign in and role isolation, create and update a test journey, upload and download evidence, check reports and email, and confirm restart persistence. The customer approves the UAT checklist, backup ownership, support contacts and go live. Document rollback steps and verify a pre release backup before migration.')
p(d,'Customer IT owns billing, access, infrastructure monitoring and backup operation unless separately contracted. Eknixis supplies the application configuration and initial deployment assistance within the agreed scope. Do not activate production with demo credentials or test data.')
h(d,'Microsoft configuration references')
for t in ['App configuration: https://learn.microsoft.com/en-us/azure/app-service/configure-common','Storage mounts and backup exclusions: https://learn.microsoft.com/en-us/azure/app-service/configure-connect-to-azure-storage','PostgreSQL backup retention: https://learn.microsoft.com/en-us/azure/postgresql/backup-restore/concepts-backup-restore']:
 p(d,t)
d.save(OUT/'Eknixis_System_and_Azure_Prerequisites.docx')
print('Created both documents')
