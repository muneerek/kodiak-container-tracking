import { test } from 'node:test';
import assert from 'node:assert/strict';
import { consigneeApi } from '../src/services/consignee-api.js';

test('consignee login and logo operations preserve credentials, versions and multipart uploads', async () => {
 const calls=[]; const api=consigneeApi(async (path,options)=>{calls.push({path,options});return {};});
 const login={userName:'recipient',password:'temporary-password',confirmPassword:'temporary-password',sendEmail:true};
 await api.createWithLogin({company:{companyName:'Customer'},login});
 await api.logins(8); await api.addLogin(8,login); await api.resetLogin(8,12,'4',login);
 await api.uploadLogo(8,'5',new Blob(['image'],{type:'image/jpeg'})); await api.removeLogo(8,'6');
 assert.equal(calls[0].path,'/consignees/with-login');assert.deepEqual(calls[0].options.body.login,login);
 assert.equal(calls[1].path,'/consignees/8/logins');assert.equal(calls[2].options.method,'POST');
 assert.equal(calls[3].path,'/consignees/8/logins/12');assert.equal(calls[3].options.version,'4');
 assert.equal(calls[4].path,'/consignees/8/logo');assert.ok(calls[4].options.body instanceof FormData);
 assert.equal(calls[4].options.body.get('photo').name,'logo.jpg');assert.equal(calls[4].options.version,'5');
 assert.equal(calls[5].options.method,'DELETE');assert.equal(calls[5].options.version,'6');
});
test('consignee CRUD uses API routes, versions, and paged country lookup',async()=>{
 const calls=[];let countryPage=0;const api=consigneeApi(async(path,options)=>{calls.push({path,options});return path.startsWith('/masters/Countries') ? {items:[{id:++countryPage}],totalCount:2} : {uniqueId:8};});
 await api.list(2,10);await api.get(8);await api.create({companyName:'Customer'});await api.update(8,'2',{companyName:'Updated'});await api.remove(8,'3');const countries=await api.countries();
 assert.equal(calls[0].path,'/consignees?page=2&pageSize=10');assert.equal(calls[1].path,'/consignees/8');assert.equal(calls[2].options.method,'POST');assert.equal(calls[3].options.method,'PUT');assert.equal(calls[3].options.version,'2');assert.equal(calls[4].options.method,'DELETE');assert.equal(calls[4].options.version,'3');assert.deepEqual(countries,[{id:1},{id:2}]);
});

test('consignee directory search preserves paging and encodes query text', async () => {
 const api = consigneeApi(async path => { assert.equal(path, '/consignees?page=2&pageSize=10&search=Atlas%20%26%20Co'); return {items:[], totalCount:0}; });
 await api.list(2, 10, 'Atlas & Co');
});
