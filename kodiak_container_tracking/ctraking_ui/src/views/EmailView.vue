<script setup>
import {onMounted,onBeforeUnmount,ref} from 'vue';
import {Mail,RefreshCw,Send} from 'lucide-vue-next';
import {useAuth} from '../composables/useAuth.js';
import {emailHistoryApi} from '../services/email-history-api.js';
const {request}=useAuth(), api=emailHistoryApi(request);
const items=ref([]),total=ref(0),page=ref(1),status=ref(''),search=ref(''),loading=ref(false),sending=ref(null),error=ref(''),notice=ref('');
let disposed=false;
async function load(){loading.value=true;error.value='';try{const result=await api.list({page:page.value,status:status.value,search:search.value});if(!disposed){items.value=result.items;total.value=result.totalCount;}}catch(e){if(!disposed)error.value=e.message;}finally{if(!disposed)loading.value=false;}}
function filter(){page.value=1;load();}
async function resend(item){if(sending.value!==null)return;sending.value=item.id;error.value='';notice.value='';try{const result=await api.resend(item.id);if(!disposed){notice.value=result.message;await load();}}catch(e){if(!disposed){await load();error.value=e.message;}}finally{if(!disposed)sending.value=null;}}
function date(value){return value?new Date(value).toLocaleString():'—';}
onMounted(load);onBeforeUnmount(()=>{disposed=true;});
</script>
<template>
 <section class="email-history" aria-labelledby="email-title">
  <div class="page-heading"><div><p class="eyebrow">COMMUNICATION</p><h1 id="email-title">Email</h1><p>Outgoing email history and delivery results.</p></div><button class="btn secondary" @click="load" :disabled="loading||sending!==null"><RefreshCw :size="16"/>Refresh</button></div>
  <div class="panel email-panel">
   <h2><Mail :size="20"/> Sent history</h2>
   <p class="email-help">Successful and failed delivery attempts. Sent means the mail server accepted the email. Resend uses the recipient’s current saved email address.</p>
   <form class="email-filters" @submit.prevent="filter"><label>Search<input v-model="search" maxlength="200" placeholder="Recipient or subject" :disabled="loading||sending!==null"/></label><label>Delivery status<select v-model="status" :disabled="loading||sending!==null"><option value="">All statuses</option><option value="Sent">Sent</option><option value="Failed">Failed</option><option value="Sending">Sending</option></select></label><button class="btn secondary" :disabled="loading||sending!==null">Apply</button></form>
   <p v-if="error" class="form-error" role="alert">{{error}}</p><p v-if="notice" class="employee-notice" role="status">{{notice}}</p>
   <p v-if="loading" role="status">Loading email history...</p>
   <p v-else-if="!items.length" class="email-empty">No email attempts found.</p>
   <div v-else class="email-table-wrap"><table><thead><tr><th>Attempted</th><th>Recipient</th><th>Subject</th><th>Status</th><th>Delivery result</th><th>Action</th></tr></thead><tbody><tr v-for="item in items" :key="item.id"><td>{{date(item.createdOn)}}</td><td><strong>{{item.recipientName}}</strong><small>{{item.recipient||'No email address'}}</small><small>{{item.category}}</small></td><td>{{item.subject}}</td><td><span class="email-status" :class="item.status.toLowerCase()">{{item.status}}</span></td><td>{{item.message}}</td><td><button v-if="item.canResend" class="btn secondary small-btn" @click="resend(item)" :disabled="sending!==null||loading"><Send :size="14"/>{{sending===item.id?'Sending...':'Resend'}}</button><span v-else-if="item.status==='Failed'" class="email-help">Unavailable — check the account’s login details.</span><span v-else>—</span></td></tr></tbody></table></div>
   <div class="email-pagination"><span>{{total}} attempts · Page {{page}} of {{Math.max(1,Math.ceil(total/25))}}</span><div><button class="btn secondary small-btn" :disabled="page<=1||loading||sending!==null" @click="page--;load()">Previous</button><button class="btn secondary small-btn" :disabled="page*25>=total||loading||sending!==null" @click="page++;load()">Next</button></div></div>
  </div>
 </section>
</template>
<style scoped>
.email-panel{padding:24px}.email-panel h2{display:flex;align-items:center;gap:10px}.email-help{font-size:13px;color:var(--muted,#718598);line-height:1.6}.email-filters{display:flex;align-items:end;gap:16px;flex-wrap:wrap;margin:24px 0}.email-filters label{display:grid;gap:8px;font-size:13px}.email-filters input,.email-filters select{padding:10px 12px;border:1px solid #91b5d255;border-radius:8px;background:transparent;color:inherit}.email-table-wrap{overflow-x:auto}table{width:100%;border-collapse:collapse;text-align:left;font-size:13px}th,td{padding:14px 12px;border-bottom:1px solid #91b5d233;vertical-align:top}th{white-space:nowrap}td small{display:block;margin-top:5px;color:var(--muted,#718598)}.email-status{display:inline-block;padding:4px 9px;border-radius:6px;background:#078cbe20;color:#078cbe}.email-status.sent{color:#16844b;background:#16844b18}.email-status.failed{color:#d74b4b;background:#d74b4b18}.email-pagination{display:flex;justify-content:space-between;align-items:center;gap:16px;margin-top:20px;font-size:13px}.email-pagination>div{display:flex;gap:8px}.email-empty{padding:32px;text-align:center}@media(max-width:650px){.email-panel{padding:16px}.email-pagination{flex-wrap:wrap}.email-filters label{width:100%}}
</style>
