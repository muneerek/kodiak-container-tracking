export function notificationsApi(request){return {
 list:(page=1,pageSize=10,unreadOnly=false)=>request('/notifications?'+new URLSearchParams({page:String(page),pageSize:String(pageSize),unreadOnly:String(unreadOnly)})),
 count:()=>request('/notifications/unread-count'),
 read:id=>request('/notifications/'+id+'/read',{method:'PUT'}),
 readAll:()=>request('/notifications/read-all',{method:'PUT'})
};}
