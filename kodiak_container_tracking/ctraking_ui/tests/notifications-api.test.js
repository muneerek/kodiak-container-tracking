import {test} from 'node:test';
import assert from 'node:assert/strict';
import {notificationsApi} from '../src/services/notifications-api.js';
test('notification API uses authenticated owner routes and PUT for read actions',async()=>{
 const calls=[];const api=notificationsApi(async(path,options)=>{calls.push({path,options});return {};});
 await api.list(2,10,true);await api.count();await api.read(12);await api.readAll();
 assert.equal(calls[0].path,'/notifications?page=2&pageSize=10&unreadOnly=true');assert.equal(calls[1].path,'/notifications/unread-count');assert.equal(calls[2].path,'/notifications/12/read');assert.equal(calls[2].options.method,'PUT');assert.equal(calls[3].path,'/notifications/read-all');assert.equal(calls[3].options.method,'PUT');assert.ok(calls.every(x=>!x.path.includes('userId')));
});
