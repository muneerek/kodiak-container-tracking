import {test} from 'node:test';
import assert from 'node:assert/strict';
import {reportsApi} from '../src/services/reports-api.js';
import {reportCsv,reportWorkbook,buildReportPdf} from '../src/services/report-export.js';
import {mkdir,writeFile} from 'node:fs/promises';
const row={label:'Atlas Exports and Industrial Components',code:'SHP-000001',origin:'Nhava Sheva',destination:'Jebel Ali',total:12,inTransit:4,delivered:5,onHold:1,overdue:2,cancelled:0,weightKg:18400.5,packages:320};
const detail={booking:'KD-000002',container:'MSCU7823418',type:'40HC',shipper:row.label,consignee:'GulfBridge Distribution',origin:row.origin,destination:row.destination,cargo:'Cotton textiles and finished apparel. Sealed cartons, palletized for delivery.',reference:'PO-2026-0098',departure:'2026-10-27',expectedArrival:'2026-11-08',trackingStatus:3,isOnHold:false,registrationStatus:1,location:'Arabian Sea',vessel:'MSC Aurora',lastEventAt:'2026-11-02T08:00:00Z',registeredOn:'2026-10-27T08:00:00Z',weightKg:18400.5,packages:320,documents:3};
const meta={title:'Shipper-wise report',generatedAt:'2026-11-02T08:00:00Z',filters:['Registration: Active','Departure: 2026-10-01 to 2026-11-30'],totals:row};
test('report requests preserve filters and export requests omit visible-page pagination',async()=>{
 const calls=[];const api=reportsApi(async(path,options)=>{calls.push({path,options});return {};});
 await api.read('details',{search:'Atlas & Co',registrationStatus:0,onHold:false,consigneeId:7},2,10);await api.export('details',{search:'Atlas & Co',registrationStatus:0,onHold:false,consigneeId:7});
 const first=new URL('https://local'+calls[0].path),second=new URL('https://local'+calls[1].path);assert.equal(first.searchParams.get('search'),'Atlas & Co');assert.equal(first.searchParams.get('registrationStatus'),'0');assert.equal(first.searchParams.get('onHold'),'false');assert.equal(first.searchParams.get('page'),'2');assert.equal(second.searchParams.get('page'),null);assert.equal(second.searchParams.get('consigneeId'),'7');assert.ok(calls[1].options.signal);
});
test('CSV escapes delimiters and spreadsheet formulas while preserving report numbers',()=>{
 const csv=reportCsv('shippers',[{...row,label:'=HYPERLINK("x","a,b")'}]);assert.ok(csv.startsWith('\uFEFF'));assert.ok(csv.includes("\"'=HYPERLINK"));assert.ok(csv.includes('"18400.5"'));assert.ok(csv.includes('"Containers"'));
});
test('Excel workbook round-trips numeric cells and includes filters in a separate sheet',async()=>{
 const {XLSX,book}=await reportWorkbook('shippers',[row],meta);const bytes=XLSX.write(book,{type:'array',bookType:'xlsx'});const loaded=XLSX.read(bytes,{type:'array'}),values=XLSX.utils.sheet_to_json(loaded.Sheets.Report);assert.equal(values[0]['Containers'],12);assert.equal(values[0]['Weight (kg)'],18400.5);assert.ok(loaded.Sheets['Report information']);
});
test('all four PDFs render with titles and multipage reports repeat headers and footers',async()=>{
 const {DOMMatrix,Path2D,ImageData}=await import('@napi-rs/canvas');Object.assign(globalThis,{DOMMatrix,Path2D,ImageData});const {getDocument}=await import('pdfjs-dist/legacy/build/pdf.mjs');
 for(const kind of ['consignees','shippers','details','summary','multipage']){
  const reportKind=kind==='multipage'?'shippers':kind,rows=kind==='details'?[detail]:kind==='multipage'?Array.from({length:90},(_,i)=>({...row,label:'Partner '+(i+1),code:'SHP-'+i})):[row];
  const title=reportKind==='details'?'Container detailed report':reportKind==='summary'?'Container consolidated report':reportKind==='consignees'?'Consignee-wise report':'Shipper-wise report';
  const pdf=await buildReportPdf(reportKind,rows,{...meta,title});const bytes=new Uint8Array(pdf.output('arraybuffer'));assert.ok(bytes.length>1000);const parsed=await getDocument({data:bytes,useSystemFonts:true}).promise;let text='';for(let i=1;i<=parsed.numPages;i++){const page=await parsed.getPage(i);const content=await page.getTextContent();const value=content.items.map(x=>x.str).join(' ');assert.ok(value.includes('kodiak.'));assert.ok(value.includes('Internal business report'));text+=value;}
  assert.ok(text.includes(title));if(kind==='multipage')assert.ok(parsed.numPages>1);if(kind==='details'){assert.ok(text.includes('MSCU7823418'));assert.ok(text.includes('MSC Aurora'));}
  if(process.env.REPORT_PDF_QA_DIR){await mkdir(process.env.REPORT_PDF_QA_DIR,{recursive:true});await writeFile(process.env.REPORT_PDF_QA_DIR+'/'+kind+'.pdf',new Uint8Array(pdf.output('arraybuffer')));}await parsed.destroy();
 }
});
