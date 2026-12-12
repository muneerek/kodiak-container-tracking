import {test} from 'node:test';
import assert from 'node:assert/strict';
import {emailSettingsApi} from '../src/services/email-settings-api.js';
import {consigneeApi} from '../src/services/consignee-api.js';
test('email settings use admin endpoints and preserve initial version zero and blank password',async()=>{
 const calls=[];const api=emailSettingsApi(async(path,options)=>{calls.push({path,options});return {};});
 await api.get();await api.save('0',{host:'smtp.example.com',password:''});
 assert.equal(calls[0].path,'/settings/email');assert.equal(calls[1].options.method,'PUT');assert.equal(calls[1].options.version,'0');assert.equal(calls[1].options.body.password,'');
});
test('resend targets a saved consignee login without sending or resetting a password',async()=>{
 const api=consigneeApi(async(path,options)=>{assert.equal(path,'/consignees/8/logins/12/resend');assert.equal(options.method,'POST');assert.equal(options.body,undefined);});await api.resendEmail(8,12);
});
