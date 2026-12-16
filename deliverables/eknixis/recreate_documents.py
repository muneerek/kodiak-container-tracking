from pathlib import Path
from docx import Document
from docx.shared import Inches, Pt, RGBColor
from docx.oxml import OxmlElement
from docx.oxml.ns import qn
from docx.enum.table import WD_TABLE_ALIGNMENT, WD_CELL_VERTICAL_ALIGNMENT
from PIL import Image, ImageDraw, ImageFont

OUT = Path(__file__).parent
QA = OUT / 'qa_revised'
QA.mkdir(exist_ok=True)

def document(title, subtitle):
    d = Document()
    s = d.sections[0]
    s.page_width, s.page_height = Inches(8.27), Inches(11.69)
    s.top_margin = s.bottom_margin = Inches(.65)
    s.left_margin = s.right_margin = Inches(.72)
    for name in ['Normal', 'Title', 'Subtitle', 'Heading 1', 'Heading 2']:
        style = d.styles[name]
        style.font.name = 'Calibri'
        style.font.color.rgb = RGBColor(0, 0, 0)
    d.styles['Normal'].font.size = Pt(10.5)
    d.styles['Normal'].paragraph_format.space_after = Pt(6)
    d.styles['Normal'].paragraph_format.line_spacing = 1.06
    d.styles['Title'].font.size = Pt(25)
    d.styles['Title'].paragraph_format.space_after = Pt(7)
    for name, size in [('Heading 1', 14), ('Heading 2', 11)]:
        st = d.styles[name]; st.font.size = Pt(size)
        st.paragraph_format.space_before = Pt(10)
        st.paragraph_format.space_after = Pt(5)
    d.add_paragraph('EKNIXIS', 'Subtitle')
    d.add_paragraph(title, 'Title')
    d.add_paragraph(subtitle)
    footer = s.footer.paragraphs[0]
    footer.text = 'Eknixis  |  Kodiak  |  '
    footer.style.font.size = Pt(9)
    field = OxmlElement('w:fldSimple'); field.set(qn('w:instr'), 'PAGE'); footer._p.append(field)
    d.core_properties.author = 'Eknixis'
    return d

def p(d, text): return d.add_paragraph(text)
def h(d, text): return d.add_paragraph(text, 'Heading 1')
def page(d): d.add_page_break()
def table(d, headers, rows, widths):
    t = d.add_table(rows=1, cols=len(headers)); t.alignment = WD_TABLE_ALIGNMENT.CENTER
    t.autofit = False
    for col, width in zip(t.columns, widths): col.width = Inches(width)
    for c, title in zip(t.rows[0].cells, headers): c.text = title
    for row in rows:
        for c, text in zip(t.add_row().cells, row): c.text = text
    pr = t._tbl.tblPr
    borders = OxmlElement('w:tblBorders')
    for key in ['top', 'left', 'bottom', 'right', 'insideH', 'insideV']:
        e = OxmlElement('w:' + key); e.set(qn('w:val'), 'single'); e.set(qn('w:sz'), '4'); e.set(qn('w:color'), 'D9D9D9'); borders.append(e)
    pr.append(borders)
    for n, row in enumerate(t.rows):
        trpr = row._tr.get_or_add_trPr(); trpr.append(OxmlElement('w:cantSplit'))
        if n == 0: trpr.append(OxmlElement('w:tblHeader'))
        for c, width in zip(row.cells, widths):
            c.width = Inches(width); c.vertical_alignment = WD_CELL_VERTICAL_ALIGNMENT.CENTER
            tcpr = c._tc.get_or_add_tcPr(); margins = OxmlElement('w:tcMar')
            for side, value in [('top','65'),('bottom','65'),('left','95'),('right','95')]:
                e=OxmlElement('w:'+side); e.set(qn('w:w'),value); e.set(qn('w:type'),'dxa'); margins.append(e)
            tcpr.append(margins)
            for par in c.paragraphs:
                par.paragraph_format.space_after = Pt(2)
                par.paragraph_format.space_before = Pt(2)
                for run in par.runs: run.font.size = Pt(10)
            if n == 0:
                shade = OxmlElement('w:shd'); shade.set(qn('w:fill'),'F2F2F2'); tcpr.append(shade)
                for run in c.paragraphs[0].runs: run.bold = True
    d.add_paragraph().paragraph_format.space_after = Pt(0)
    return t

modules = [
    ('Login and users', 'Sign in, passwords, user accounts, roles and access control.'),
    ('Company and master data', 'Employees, shippers, consignees, business categories, countries, states and shipping ports.'),
    ('Container registration', 'Create and edit bookings, search records, assign container details and cancel registrations.'),
    ('Tracking and documents', 'Manual status updates, journey history, holds and releases, photos and document attachments.'),
    ('Dashboards and reports', 'Role based overview, existing consignee, shipper, detail and summary reports, and available exports.'),
    ('Notifications and email', 'Existing in app notifications, SMTP email settings and email history.')]

d = document('Web Application Quotation', 'Existing bug fixes and one year AMC for Kodiak Container Tracking')
p(d, 'Quotation EKN KOD 20261216 02  |  Date 16 December 2026\nFrom Eknixis  |  To Kodiak  |  Valid for 30 days')
p(d, 'Eknixis offers bug fixing and support for the existing web application for a total of AED 6,000, including one year of Annual Maintenance Contract (AMC). The work covers faults in existing features. New features, new modules and changes to business workflows are outside this quotation.')
h(d, 'Price')
table(d, ['Description', 'Amount'], [
    ('Bug fixes for the existing application', 'AED 6,000'),
    ('One year AMC and remote support', 'Included'),
    ('Total service fee', 'AED 6,000')], [5.1, 1.7])
p(d, 'Any applicable tax is additional and will be shown on the invoice. Azure hosting, domain, email service, storage, backups and third party charges are paid separately by the customer.')
h(d, 'Existing modules covered')
table(d, ['Module', 'Existing functions covered for bug fixes'], modules, [1.65, 5.15])
p(d, 'Before work starts, both parties will agree a list of reported bugs and the expected existing behaviour. Eknixis will diagnose the issues, apply fixes, test the affected functions and provide the corrected release for customer testing.')
page(d)
h(d, 'One year AMC and support')
p(d, 'AMC covers twelve months from a support start date agreed in writing. It includes remote diagnosis, correction of reproducible bugs in the existing modules, testing of affected functions, application of agreed fixes and assistance with existing application settings.')
table(d, ['Support item', 'Terms'], [
    ('Support hours', 'Monday to Friday, 9 am to 6 pm UAE time, excluding UAE public holidays.'),
    ('How to request support', 'Use the designated Eknixis email or support contact provided at handover. Include the error, affected screen and steps to reproduce it.'),
    ('Critical application outage', 'Target initial response within 4 support hours.'),
    ('Other application bugs', 'Target initial response within 1 working day.'),
    ('Fix timing', 'Eknixis provides an estimate after diagnosis. Response time means acknowledgement and review; it is not a guaranteed fix time.'),
    ('After the first year', 'AMC renewal is quoted separately. There is no automatic renewal.')], [1.65, 5.15])
h(d, 'Payment and completion')
p(d, '50% (AED 3,000) on acceptance; 30% (AED 1,800) when the agreed bug fixes are ready for customer testing; 20% (AED 1,200) after customer acceptance and before the production release of those fixes.')
p(d, 'The fix schedule will be agreed after review of the bug list and receipt of the required access. The customer will test fixes within 7 working days and confirm acceptance or report remaining faults. Production changes require customer approval.')
h(d, 'Simple conditions')
p(d, 'The customer provides a single contact, authorized system access, test data and a verified backup before production changes. Business data remains the customer’s property. Access and information shared with Eknixis will be used only for the agreed work and support.')
p(d, 'AMC excludes new development, redesign, integrations, new reports, major upgrades, data entry or correction, on site visits and 24 hour support. Hosting administration, backup operation and third party outages are also excluded. Any additional work needs a separate quotation and customer acceptance.')
p(d, 'The accompanying BRD describes the existing business functions and flow used to assess bugs. It does not add development scope or confirm that any specific bug has already been verified.')
h(d, 'Acceptance')
p(d, 'Customer name and designation: ____________________________________\nCustomer signature and date: _______________________________________\nEknixis authorized signature and date: _________________________________\nAgreed AMC start date: _____________________________________________')
d.save(OUT / 'Eknixis_Quotation_Kodiak_Revised.docx')

# A deterministic diagram keeps the business flow legible when printed.
font_path = 'C:/Windows/Fonts/calibri.ttf'
bold_path = 'C:/Windows/Fonts/calibrib.ttf'
font = ImageFont.truetype(font_path, 26)
small = ImageFont.truetype(font_path, 22)
bold = ImageFont.truetype(bold_path, 27)
im = Image.new('RGB', (1500, 1040), 'white'); draw = ImageDraw.Draw(im)
def box(x,y,w,height,title,body):
    draw.rounded_rectangle((x,y,x+w,y+height), radius=12, fill='#F3F6F9', outline='#788795', width=2)
    draw.text((x+w/2,y+19), title, font=bold, fill='black', anchor='mt')
    draw.multiline_text((x+w/2,y+80),body,font=small,fill='#263442',anchor='mm',align='center',spacing=5)
def arrow(points):
    draw.line(points,fill='#566575',width=4)
    x,y=points[-1]; px,py=points[-2]
    if y>py: tri=[(x,y),(x-9,y-15),(x+9,y-15)]
    elif x>px: tri=[(x,y),(x-15,y-9),(x-15,y+9)]
    else: tri=[(x,y),(x+15,y-9),(x+15,y+9)]
    draw.polygon(tri,fill='#566575')
box(420,15,660,115,'1  Set up records','Administrator maintains users, companies and ports')
arrow([(750,130),(750,170)])
box(420,170,660,115,'2  Register container','Shipper or authorized operations user enters\ncargo, route, dates and supporting files')
arrow([(750,285),(750,325)])
box(420,325,660,115,'3  Save booking','System validates data and creates a booking reference')
arrow([(750,440),(750,480)])
box(420,480,660,115,'4  Update journey','Authorized operations user records milestones,\nlocation, evidence and hold or release actions')
arrow([(750,595),(750,635)])
box(420,635,660,115,'5  View progress','Shipper sees own journeys; consignee sees\njourneys linked to that consignee at booking')
arrow([(750,750),(750,790)])
box(420,790,660,115,'6  Complete and review','Delivered journey retains history and files;\npermitted internal users review reports')
box(20,322,320,119,'Validation issue','Correct the highlighted\nfields and resubmit')
arrow([(420,380),(340,380)]); arrow([(180,322),(180,222),(420,222)])
draw.text((750,963),'Tracking is entered manually by operations users',font=font,fill='#263442',anchor='mt')
im.save(QA / 'business_flow.png')

d = document('Business Requirements Document', 'Kodiak Container Tracking existing application | Version 1.0 | 16 December 2026')
h(d, 'Purpose and scope')
p(d, 'The application provides one place to register containers, record shipment progress and share journey information with shippers and consignees. This BRD records the existing business functions and expected flow so reported bugs can be assessed consistently. The quoted work is limited to restoring existing behaviour through bug fixes and support.')
h(d, 'Users and responsibilities')
table(d, ['User', 'Business responsibility'], [
    ('Administrator', 'Manage users, companies and master data; maintain operational records and access.'),
    ('Authorized operations employee', 'Perform the functions allowed by the existing account permissions. Only authorized users may register on behalf of others or update tracking.'),
    ('Shipper', 'Register and edit own eligible bookings; view own journeys, attachments and company details.'),
    ('Consignee', 'View journeys assigned to the consignee when the booking was created, including permitted evidence.'),
    ('Permitted internal report user', 'View and export the existing reports according to the account type and access rules.')], [1.8,5.0])
h(d, 'Business functions')
table(d, ['Reference', 'Module', 'Expected existing outcome'], [
    ('BR 01','Access','Valid active users sign in; unauthorized users cannot view or change restricted data.'),
    ('BR 02','Companies and masters','Authorized staff maintain employees, shippers, consignees, categories, countries, states and ports.'),
    ('BR 03','Registration','Eligible users record cargo, route, dates and container information against a unique booking reference.'),
    ('BR 04','Tracking','Authorized operations users record milestones, event times, locations and evidence.'),
    ('BR 05','Documents','Permitted users upload, preview or download supported files within configured limits.'),
    ('BR 06','Overview and reports','Dashboards show data within user scope; existing reports and exports reflect the selected filters.'),
    ('BR 07','Communication','Existing notifications and application emails are available to intended recipients, subject to configured email services.')], [.75,1.5,4.55])
page(d); h(d, 'Container business flow')
p(d, 'The flow below describes normal operation. Record access is checked throughout the journey, including access to supporting files.')
d.add_picture(str(QA / 'business_flow.png'), width=Inches(6.65))
h(d, 'Tracking milestones')
p(d, 'Booked  >  Loaded  >  In transit  >  Arrived  >  Customs clearance  >  Delivered')
p(d, 'These are the existing milestone labels shown in typical business order. A hold is separate from the milestone and must be released before delivery. Cancellation is a separate registration action and retains the record and its history.')
h(d, 'Key business rules')
for text in [
    'At least two active ports are required for the normal origin and destination selection. Required fields and date rules must pass validation before a booking is saved.',
    'New shippers may register through the existing registration screen and sign in after successful registration. An administrator approval step is not part of this flow.',
    'Tracking events must be chronological. A consignee link saved at booking preserves historical visibility when the shipper is later reassigned.',
    'Blacklisted or inactive accounts cannot sign in under the existing access rules. Tracking is based on recorded operational updates, with no live GPS or carrier feed.'
]: p(d,text)
page(d); h(d, 'Bug reporting and correction flow')
p(d, 'Customer reports issue  >  Eknixis reproduces and classifies it  >  Fix and test  >  Customer retests  >  Customer approves release  >  Deploy and close')
p(d, 'If the issue cannot be reproduced, Eknixis requests the missing steps or evidence. If it requires a new feature or a change to an agreed business rule, it is recorded as a change request for a separate quotation. A failed retest returns the issue to diagnosis; it is not closed as accepted.')
h(d, 'Information needed for each bug')
p(d, 'Record the issue number, affected module, user role, booking reference if relevant, steps taken, expected result, actual result, screenshot or error message, occurrence time and business impact. Avoid including passwords or sensitive production data in screenshots.')
h(d, 'Acceptance checks for affected functions')
table(d, ['Area', 'Pass condition'], [
    ('Reported bug','The agreed reproduction steps now produce the expected existing result; the customer confirms the outcome.'),
    ('Role access','An authorized user can perform the affected action; an unrelated shipper or consignee cannot view the same protected record or file.'),
    ('Registration','Valid data saves once; invalid data shows a useful message. Retrying a failed attachment upload does not create a duplicate booking.'),
    ('Tracking','The update and evidence are retained; the journey history shows the correct order. A held journey cannot be marked delivered before release.'),
    ('Files','Permitted files can be retrieved after saving; rejected files show a clear validation message and stay inaccessible to unauthorized users.'),
    ('Reports and dashboard','Affected totals, filters and exports agree with the underlying authorized records.'),
    ('Notifications and email','Affected messages reach the intended in app recipient or configured email workflow; external delivery failures are distinguished from application bugs.'),
    ('Release','The customer approves the tested fix; a verified backup and rollback plan exist before production deployment.')], [1.45,5.35])
h(d, 'Responsibilities and approval')
p(d, 'The customer confirms expected behaviour, provides examples and access, tests the corrected functions and authorizes production changes. Eknixis diagnoses, fixes and tests application defects, shares release notes and supports the agreed release. Customer IT retains responsibility for hosting, backups and third party services unless separately contracted.')
p(d, 'Specific bugs, their priorities and completion dates will be recorded in an agreed issue list. This BRD is a business baseline for review, not a statement that every feature has passed acceptance testing.')
p(d, 'Customer approver and date: _______________________________________\nEknixis representative and date: ______________________________________')
d.save(OUT / 'Eknixis_Kodiak_BRD_and_Flow.docx')
print('Created revised quotation and BRD with embedded business flow')
