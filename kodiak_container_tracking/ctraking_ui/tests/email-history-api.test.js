import test from 'node:test';
import assert from 'node:assert/strict';
import {emailHistoryApi} from '../src/services/email-history-api.js';
test('email history preserves pagination, filters and encoded search; retries use POST', async()=>{
 const calls=[];const api=emailHistoryApi(async(...args)=>{calls.push(args);return {};});
 await api.list({page:2,status:'Failed',search:' person+ops@example.com '});
 const params=new URL(calls[0][0],'https://example.test').searchParams;
 assert.equal(params.get('page'),'2');assert.equal(params.get('pageSize'),'25');
 assert.equal(params.get('status'),'Failed');assert.equal(params.get('search'),'person+ops@example.com');
 await api.resend(12);assert.deepEqual(calls[1],['/email/history/12/resend',{method:'POST'}]);
 await api.list();assert.equal(new URL(calls[2][0],'https://example.test').searchParams.has('status'),false);
});
