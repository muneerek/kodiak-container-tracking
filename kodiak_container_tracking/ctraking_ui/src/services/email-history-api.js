export function emailHistoryApi(request) {
  return {
    list: ({page=1, status='', search=''}={}) => {
      const params = new URLSearchParams({page:String(page), pageSize:'25'});
      if (status) params.set('status', status);
      if (search.trim()) params.set('search', search.trim());
      return request(`/email/history?${params}`);
    },
    resend: id => request(`/email/history/${id}/resend`, {method:'POST'})
  };
}
