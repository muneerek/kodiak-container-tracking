<script setup>
import {computed,onBeforeUnmount,ref,watch} from 'vue';
import {RefreshCw} from 'lucide-vue-next';
import {useAuth} from '../composables/useAuth.js';
import {employeeApi} from '../services/employee-api.js';
const props=defineProps({employee:Object,mode:String,busy:Boolean});
const emit=defineEmits(['busy','updated','notice']);
const {request}=useAuth(),api=employeeApi(request);
const accounts=ref([]),accountId=ref(null),loading=ref(false),working=ref(false),error=ref(''),notice=ref(''),sent=ref(false),createEnabled=ref(true),showPassword=ref(false);
const form=ref({userName:'',password:'',confirmPassword:'',sendEmail:true});
const current=computed(()=>accounts.value.find(x=>x.appUserId===Number(accountId.value)));
const disabled=computed(()=>props.busy||working.value||loading.value);
let disposed=false,generation=0;
function clear(){form.value.password='';form.value.confirmPassword='';showPassword.value=false;}
watch(accountId,()=>{form.value.userName=current.value?.userName||'';clear();});
async function load(){if(!props.employee?.uniqueId)return;const token=++generation;loading.value=true;error.value='';try{const result=await api.logins(props.employee.uniqueId);if(disposed||token!==generation)return;accounts.value=result;accountId.value=result[0]?.appUserId??null;form.value.userName=current.value?.userName||'';}catch(failure){if(!disposed&&token===generation)error.value=failure.message;}finally{if(!disposed&&token===generation)loading.value=false;}}
watch(()=>props.employee?.uniqueId,()=>{generation++;loading.value=false;error.value='';accounts.value=[];accountId.value=null;clear();load();},{immediate:true});
function generate(){const bytes=crypto.getRandomValues(new Uint8Array(18));const password=btoa(String.fromCharCode(...bytes));form.value.password=password;form.value.confirmPassword=password;}
function credentials(){if(!createEnabled.value)return null;if(form.value.password.length<12||form.value.password!==form.value.confirmPassword)throw new Error('Enter a password of 12-128 characters with matching confirmation.');return {...form.value};}
async function action(resend=false){if(disabled.value||!props.employee)return;working.value=true;emit('busy',true);error.value='';try{
 const result=resend?await api.resendEmail(props.employee.uniqueId,current.value.appUserId):current.value?await api.resetLogin(props.employee.uniqueId,current.value.appUserId,current.value.version,credentialsForEdit()):await api.addLogin(props.employee.uniqueId,credentialsForEdit());
 if(disposed)return;const delivery=resend?result:result.email;notice.value=delivery.message;sent.value=delivery.sent;emit('notice',delivery);if(!resend){clear();emit('updated',result.employee);}await load();
 }catch(failure){if(!disposed)error.value=failure.message;}finally{working.value=false;emit('busy',false);}}
function credentialsForEdit(){if(form.value.password.length<12||form.value.password!==form.value.confirmPassword)throw new Error('Enter a password of 12-128 characters with matching confirmation.');return {...form.value};}
defineExpose({credentials,clear});
onBeforeUnmount(()=>{disposed=true;generation++;clear();});
</script>
<template>
 <section class="employee-login-details" aria-labelledby="employee-login-heading">
  <h3 id="employee-login-heading">Login details</h3><p>Create an employee login or reset an existing password. Employee accounts have access to all operational modules.</p>
  <label v-if="mode==='create'" class="login-toggle"><input type="checkbox" v-model="createEnabled" :disabled="disabled"/>Create a login for this employee</label>
  <p v-if="loading" role="status">Loading login details...</p>
  <template v-if="accounts.length"><label v-if="accounts.length>1">Account<select v-model="accountId" :disabled="disabled"><option v-for="account in accounts" :key="account.appUserId" :value="account.appUserId">{{account.userName}}</option></select></label><p><strong>{{current?.userName}}</strong> &middot; {{current?.isActive?'Active login':'Inactive login'}} &middot; {{current?.userType===1?'Administrator':'Employee'}}</p></template>
  <p v-else-if="mode==='view'&&!loading">No login has been created for this employee.</p>
  <div v-if="current?.email" class="login-delivery"><div><strong>Email: {{current.email.status}}</strong><p>{{current.email.message}}</p><small v-if="current.email.lastAttemptOn">Last attempt {{new Date(current.email.lastAttemptOn).toLocaleString()}} &middot; {{current.email.attempts}} attempt(s)</small><small v-if="current.email.sentOn">Sent {{new Date(current.email.sentOn).toLocaleString()}}</small></div><button v-if="current.email.canResend" type="button" class="btn secondary small-btn" @click="action(true)" :disabled="disabled||employee?.userStatus!==1"><RefreshCw :size="14"/>{{working?'Sending...':'Resend email'}}</button></div>
  <fieldset v-if="mode!=='view'&&(mode!=='create'||createEnabled)" class="employee-fields" :disabled="disabled"><legend class="sr-only">Employee login credentials</legend>
   <label>Username *<input v-model="form.userName" :readonly="!!current" :required="mode==='create'&&createEnabled" maxlength="256" autocomplete="off"/></label>
   <label>{{current?'New password':'Initial password'}} *<input v-model="form.password" :type="showPassword?'text':'password'" :required="mode==='create'&&createEnabled" minlength="12" maxlength="128" autocomplete="new-password"/></label>
   <label>Confirm password *<input v-model="form.confirmPassword" :type="showPassword?'text':'password'" :required="mode==='create'&&createEnabled" maxlength="128" autocomplete="new-password"/></label>
   <div class="password-tools"><button type="button" class="text-btn" @click="generate">Generate password</button><button type="button" class="text-btn" @click="showPassword=!showPassword">{{showPassword?'Hide password':'Show password'}}</button></div>
   <label class="registration-wide login-toggle"><input type="checkbox" v-model="form.sendEmail"/>Email the username and password{{employee?.emailId?' to '+employee.emailId:''}}</label>
   <small class="registration-wide">Uses the application email configuration. Missing email addresses or unavailable SMTP leave the login saved for later delivery. Resend retries without changing the password.</small>
   <button v-if="mode==='edit'" type="button" class="btn secondary registration-wide" @click="action()" :disabled="disabled||employee?.userStatus!==1||current?.isActive===false">{{working?'Saving login...':current?'Reset password and save login':'Create login'}}</button>
  </fieldset>
  <p v-if="error" class="form-error" role="alert">{{error}}<button v-if="employee" type="button" class="text-btn" @click="load" :disabled="working||busy">Reload login</button></p>
  <p v-if="notice" class="login-notice" :class="{sent}" role="status">{{notice}}</p>
 </section>
</template>
<style scoped>
.employee-login-details{margin-top:24px;padding-top:22px;border-top:1px solid #cbdce544}.employee-login-details h3{font-size:16px;margin:0 0 10px}.employee-login-details>p,.employee-login-details small{font-size:13px;line-height:1.8;color:var(--muted)}.login-toggle{display:flex!important;flex-direction:row!important;align-items:center;gap:10px;font-size:13px;margin:12px 0}.login-toggle input{width:16px!important;height:16px;flex-shrink:0}.password-tools{display:flex;gap:16px;align-items:center;flex-wrap:wrap}.login-delivery{display:flex;justify-content:space-between;align-items:flex-start;gap:16px;padding:16px;border:1px solid #a4bfd43b;border-radius:8px;margin:14px 0;font-size:13px}.login-delivery p{margin:6px 0;font-size:13px;line-height:1.7;color:var(--muted)}.login-delivery small{display:block}.login-delivery button{flex-shrink:0}.login-notice{padding:12px 15px;background:#fff5df;color:#8c691e!important;border-radius:7px}.login-notice.sent{background:#e9f7f1;color:#267e67!important}html[data-theme="dark"] .login-notice{background:#be943521;color:#e9ce8d!important}html[data-theme="dark"] .login-notice.sent{background:#23877326;color:#8cddc7!important}@media(max-width:600px){.login-delivery{flex-direction:column}}
</style>
