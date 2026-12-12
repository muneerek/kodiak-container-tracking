export const reportTabs=[
 {id:'consignees',label:'Consignee-wise',title:'Consignee-wise report',description:'Container activity and cargo totals for each consignee.'},
 {id:'shippers',label:'Shipper-wise',title:'Shipper-wise report',description:'Container activity and cargo totals for each shipper.'},
 {id:'details',label:'Container details',title:'Container detailed report',description:'Individual container records, routes, cargo and latest tracking information.'},
 {id:'summary',label:'Container summary',title:'Container consolidated report',description:'Consolidated container totals by origin, destination and container type.'}
];
export function reportsApi(request){
 const query=filters=>{const params=new URLSearchParams();for(const [key,value] of Object.entries(filters))if(key==='registrationStatus')params.set(key,value==null||value===''?'0':String(value));else if(value!==''&&value!==null&&value!==undefined)params.set(key,String(value));return params;};
 return {
  options:()=>request('/reports/options'),
  read(kind,filters,page=1,pageSize=25,signal){const params=query(filters);params.set('page',page);params.set('pageSize',pageSize);return request('/reports/'+kind+'?'+params,{signal});},
  export:(kind,filters)=>request('/reports/'+kind+'/export?'+query(filters),{signal:AbortSignal.timeout(120000)})
 };
}
