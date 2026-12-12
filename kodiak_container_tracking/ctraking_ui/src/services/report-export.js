import {trackingStatusName} from './container-tracking.js';
export const numericReportKeys=new Set(['total','inTransit','delivered','onHold','overdue','cancelled','weightKg','packages','documents']);
export function reportColumns(kind){
 const column=(key,label)=>({key,label,numeric:numericReportKeys.has(key)});
 const totals=[['total','Containers'],['inTransit','In transit'],['delivered','Delivered'],['onHold','On hold'],['overdue','Overdue'],['cancelled','Cancelled'],['weightKg','Weight (kg)'],['packages','Packages']];
 if(kind==='details')return [['booking','Booking'],['container','Container'],['shipper','Shipper'],['consignee','Consignee'],['type','Type'],['origin','Origin'],['destination','Destination'],['cargo','Cargo'],['reference','Reference'],['departure','Departure'],['expectedArrival','Expected arrival'],['status','Current status'],['location','Latest location'],['vessel','Vessel'],['lastEventAt','Last event (UTC)'],['registeredOn','Registered (UTC)'],['weightKg','Weight (kg)'],['packages','Packages'],['documents','Documents']].map(x=>column(...x));
 const identity=kind==='summary'?[['origin','Origin'],['destination','Destination'],['code','Container type']]:[['label',kind==='consignees'?'Consignee':'Shipper'],['code','Code']];
 return [...identity,...totals].map(x=>column(...x));
}
export function reportCell(row,key){
 if(key==='status')return row.registrationStatus===2?'Cancelled':row.isOnHold?'On hold':trackingStatusName(row.trackingStatus);
 const value=row[key];if(value===null||value===undefined||value==='')return '';
 if(key==='lastEventAt'||key==='registeredOn')return new Date(value).toISOString().replace('T',' ').slice(0,19);
 return value;
}
function csvCell(value){let text=String(value??'');if(/^[\s]*[=+@-]/.test(text))text="'"+text;return '"'+text.replaceAll('"','""')+'"';}
export function reportCsv(kind,rows){const columns=reportColumns(kind);return '\uFEFF'+[columns.map(c=>c.label),...rows.map(row=>columns.map(c=>reportCell(row,c.key)))].map(row=>row.map(csvCell).join(',')).join('\r\n');}
export async function reportWorkbook(kind,rows,metadata){
 const XLSX=await import('xlsx'),columns=reportColumns(kind);
 const sheet=XLSX.utils.aoa_to_sheet([columns.map(c=>c.label),...rows.map(row=>columns.map(c=>reportCell(row,c.key)))]);
 sheet['!cols']=columns.map(c=>({wch:c.numeric?16:['cargo','shipper','consignee','label'].includes(c.key)?32:23}));
 sheet['!autofilter']={ref:XLSX.utils.encode_range({s:{r:0,c:0},e:{r:rows.length,c:columns.length-1}})};
 const book=XLSX.utils.book_new();XLSX.utils.book_append_sheet(book,sheet,'Report');
 XLSX.utils.book_append_sheet(book,XLSX.utils.aoa_to_sheet([['KODIAK OPERATIONS',metadata.title],['Generated (UTC)',metadata.generatedAt],['Rows',rows.length],...metadata.filters.map(x=>['Filter',x]),[],['Measure','Value'],...Object.entries(metadata.totals).map(([key,value])=>[key,value]),[],['Note','In transit, hold and overdue counts may overlap. Cancelled registrations are excluded from operational counts.']]),'Report information');return {XLSX,book};
}
export async function buildReportPdf(kind,rows,metadata){
 if(rows.length>(kind==='details'?500:10000))throw new Error('This PDF is too large. Narrow the filters, or use Excel or CSV for the full report.');
 const [{jsPDF},{autoTable}]=await Promise.all([import('jspdf'),import('jspdf-autotable')]);
 const details=kind==='details',doc=new jsPDF({orientation:details?'portrait':'landscape',unit:'mm',format:'a4',compress:true});
 const width=doc.internal.pageSize.getWidth(),height=doc.internal.pageSize.getHeight();
 const navy=[30,57,80],blue=[0,132,180],muted=[86,109,127];
 const filters=metadata.filters.length?metadata.filters.join('  |  '):'All matching registrations';
 function header(){doc.setFillColor(...navy);doc.rect(0,0,width,29,'F');doc.setTextColor(255);doc.setFont('helvetica','bold');doc.setFontSize(19);doc.text('kodiak.',14,13);doc.setFontSize(10);doc.text(metadata.title,14,22);doc.setFont('helvetica','normal');doc.setFontSize(8);doc.text(new Date(metadata.generatedAt).toISOString().replace('T',' ').slice(0,16)+' UTC',width-14,13,{align:'right'});doc.setTextColor(...muted);doc.setFontSize(8);const lines=doc.splitTextToSize(filters,width-28);doc.text(lines,14,36);return 39+lines.length*3.5;}
 if(details){
  rows.forEach((row,index)=>{if(index)doc.addPage();const y=header();doc.setFont('helvetica','bold');doc.setFontSize(17);doc.setTextColor(...navy);doc.text(String(row.container),14,y+9);doc.setFontSize(10);doc.setTextColor(...blue);doc.text(row.booking+'  |  '+reportCell(row,'status'),14,y+17);
   const fields=reportColumns('details').filter(c=>!['booking','container','status'].includes(c.key));
   autoTable(doc,{startY:y+23,head:[['Shipment information','Details']],body:fields.map(c=>[c.label,reportCell(row,c.key)===''?'Not provided':String(c.numeric?Number(reportCell(row,c.key)).toLocaleString('en-US',{maximumFractionDigits:3}):reportCell(row,c.key))]),theme:'striped',margin:{top:y+23,left:14,right:14,bottom:18},styles:{fontSize:10,cellPadding:3.5,textColor:navy,overflow:'linebreak'},headStyles:{fillColor:navy,textColor:255,fontStyle:'bold'},alternateRowStyles:{fillColor:[240,246,249]},columnStyles:{0:{cellWidth:48,fontStyle:'bold'}},rowPageBreak:'avoid',willDrawPage:data=>{if(data.pageNumber>1)header();}});
  });
 }else{
  const y=header();const measures=[['Containers',metadata.totals.total],['In transit',metadata.totals.inTransit],['Delivered',metadata.totals.delivered],['On hold',metadata.totals.onHold],['Overdue',metadata.totals.overdue]];const cardWidth=(width-28-16)/5;
  measures.forEach(([label,value],i)=>{const x=14+i*(cardWidth+4);doc.setFillColor(237,245,249);doc.roundedRect(x,y+1,cardWidth,20,2,2,'F');doc.setFontSize(8);doc.setTextColor(...muted);doc.text(label,x+4,y+7);doc.setFontSize(16);doc.setTextColor(...navy);doc.setFont('helvetica','bold');doc.text(Number(value||0).toLocaleString('en-US'),x+4,y+16);doc.setFont('helvetica','normal');});
  const columns=reportColumns(kind),totalRow={...metadata.totals,label:'TOTAL',origin:'TOTAL',code:'',destination:''};
  const pdfCell=(row,c)=>c.numeric?Number(reportCell(row,c.key)||0).toLocaleString('en-US',{maximumFractionDigits:3}):String(reportCell(row,c.key));
  autoTable(doc,{startY:y+28,head:[columns.map(c=>c.label)],body:rows.map(row=>columns.map(c=>pdfCell(row,c))),foot:[columns.map(c=>pdfCell(totalRow,c))],showFoot:'lastPage',theme:'striped',margin:{top:y+5,left:14,right:14,bottom:21},styles:{fontSize:8,cellPadding:2.7,textColor:navy,overflow:'linebreak'},headStyles:{fillColor:navy,textColor:255},footStyles:{fillColor:[219,236,244],textColor:navy,fontStyle:'bold'},alternateRowStyles:{fillColor:[241,247,250]},didParseCell:cell=>{if(columns[cell.column.index]?.numeric)cell.cell.styles.halign='right';},columnStyles:Object.fromEntries(columns.map((c,i)=>[i,c.numeric?{halign:'right'}:{}])),rowPageBreak:'avoid',willDrawPage:data=>{if(data.pageNumber>1)header();}});
 }
 const pages=doc.getNumberOfPages();for(let i=1;i<=pages;i++){doc.setPage(i);doc.setDrawColor(210,225,234);doc.line(14,height-14,width-14,height-14);doc.setTextColor(...muted);doc.setFont('helvetica','normal');doc.setFontSize(8);doc.text('Kodiak operations | '+rows.length+' report rows | Internal business report',14,height-9);doc.text(i+' / '+pages,width-14,height-9,{align:'right'});}
 return doc;
}
export function downloadReportBlob(blob,name){const url=URL.createObjectURL(blob),link=document.createElement('a');link.href=url;link.download=name;document.body.appendChild(link);link.click();link.remove();setTimeout(()=>URL.revokeObjectURL(url),1000);}
