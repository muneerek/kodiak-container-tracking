export function consigneeApi(request) {
  return {
    list: (page = 1, pageSize = 25, search = '') => request('/consignees?page=' + page + '&pageSize=' + pageSize + (search ? '&search=' + encodeURIComponent(search) : '')),
    get: id => request('/consignees/' + id),
    create: body => request('/consignees', { method: 'POST', body }),
    update: (id, version, body) => request('/consignees/' + id, { method: 'PUT', version, body }),
    remove: (id, version) => request('/consignees/' + id, { method: 'DELETE', version }),
    createWithLogin: body => request('/consignees/with-login', {method:'POST',body,signal:AbortSignal.timeout(60000)}),
    logins: id => request('/consignees/'+id+'/logins'),
    resendEmail: (id,userId) => request('/consignees/'+id+'/logins/'+userId+'/resend',{method:'POST',signal:AbortSignal.timeout(60000)}),
    addLogin: (id,body) => request('/consignees/'+id+'/login',{method:'POST',body,signal:AbortSignal.timeout(60000)}),
    resetLogin: (id,userId,version,body) => request('/consignees/'+id+'/logins/'+userId,{method:'PUT',version,body,signal:AbortSignal.timeout(60000)}),
    uploadLogo(id,version,blob){const body=new FormData();body.append('photo',blob,'logo.jpg');return request('/consignees/'+id+'/logo',{method:'PUT',version,body});},
    removeLogo:(id,version)=>request('/consignees/'+id+'/logo',{method:'DELETE',version}),
    async countries() {
      const records = []; let page = 1; let total;
      do { const result = await request('/masters/Countries?page=' + page++ + '&pageSize=100'); records.push(...result.items); total = result.totalCount; } while (records.length < total);
      return records;
    }
  };
}
