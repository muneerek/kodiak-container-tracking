using System.Text.Json;
using Kodiak.ContainerTracking.Business.Exceptions;
using Kodiak.ContainerTracking.DataAccess.Repositories;
namespace Kodiak.ContainerTracking.Business.Services;
public sealed record ReportResponse(string Kind,int Page,int PageSize,long TotalCount,JsonElement Items,JsonElement Totals,DateTimeOffset GeneratedAt,DateOnly BusinessDate);
public sealed class ReportService(IReportRepository repository,TimeProvider clock)
{
    public Task<ReportOptions> OptionsAsync(CancellationToken ct)=>repository.OptionsAsync(ct);
    public async Task<ReportResponse> ReadAsync(string kind,ReportFilters filters,int page,int size,bool export,CancellationToken ct){
        if(kind is not ("consignees" or "shippers" or "details" or "summary"))throw new BusinessException(404,"report_not_found","Select an available report.");
        if(!export)ServiceValidation.Page(page,size);
        if(filters.Search?.Length>100)throw new BusinessException(400,"invalid_search","Search is limited to 100 characters.");
        if(filters.DateField is not ("departure" or "arrival" or "registered"))throw new BusinessException(400,"invalid_date_field","Select a valid date field.");
        if(filters.From>filters.To)throw new BusinessException(400,"invalid_date_range","The start date must be on or before the end date.");
        if(filters.ConsigneeId is <=0||filters.ShipperId is <=0||filters.OriginPortId is <=0||filters.DestinationPortId is <=0||filters.RegistrationStatus is not (null or 0 or 1 or 2)||filters.TrackingStatus is <1 or >6||filters.ContainerType?.Length>20)
            throw new BusinessException(400,"invalid_report_filter","One or more report filters are invalid.");
        var generated=clock.GetUtcNow();var today=DateOnly.FromDateTime(generated.UtcDateTime);
        var data=await repository.ReadAsync(kind,filters with {Search=filters.Search?.Trim(),RegistrationStatus=filters.RegistrationStatus==0?null:filters.RegistrationStatus},export?1:page,export?50001:size,today,ct);
        if(export&&data.TotalCount>50000)throw new BusinessException(400,"report_too_large","This export exceeds 50,000 report rows. Narrow the date range or filters and try again.");
        return new(kind,export?1:page,export?(int)data.TotalCount:size,data.TotalCount,data.Items,data.Totals,generated,today);
    }
}
