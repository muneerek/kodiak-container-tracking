using System.Net;
using System.Text.Json;
using Kodiak.ContainerTracking.Business.Exceptions;
using Kodiak.ContainerTracking.Business.Services;
using Kodiak.ContainerTracking.DataAccess.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
namespace Kodiak.ContainerTracking.Tests;
public sealed class ReportsTests
{
    private sealed class Repository:IReportRepository {
        public int Page,Size;public ReportFilters? Filters;public long Count=2;
        public Task<ReportData> ReadAsync(string kind,ReportFilters filters,int page,int size,DateOnly today,CancellationToken ct){Page=page;Size=size;Filters=filters;return Task.FromResult(new ReportData(JsonSerializer.SerializeToElement(new[]{new{label="Customer",total=2}}),Count,JsonSerializer.SerializeToElement(new{total=2})));}
        public Task<ReportOptions> OptionsAsync(CancellationToken ct)=>Task.FromResult(new ReportOptions([],[],[]));
    }
    [Fact]
    public async Task Page_and_export_use_identical_filters_and_export_is_not_limited_to_the_visible_page(){
        var repo=new Repository();var service=new ReportService(repo,TimeProvider.System);var filters=new ReportFilters(Search:" cargo ",ConsigneeId:2,From:new(2026,1,1),To:new(2026,12,31));
        var page=await service.ReadAsync("consignees",filters,2,10,false,default);Assert.Equal(2,repo.Page);Assert.Equal(10,repo.Size);Assert.Equal("cargo",repo.Filters!.Search);Assert.Equal(2,page.TotalCount);
        await service.ReadAsync("consignees",filters,2,10,true,default);Assert.Equal(1,repo.Page);Assert.Equal(50001,repo.Size);Assert.Equal(2,repo.Filters.ConsigneeId);Assert.Equal(filters.From,repo.Filters.From);
        repo.Count=50001;var error=await Assert.ThrowsAsync<BusinessException>(()=>service.ReadAsync("details",filters,1,10,true,default));Assert.Equal("report_too_large",error.Code);
    }
    [Fact]
    public async Task Invalid_filters_and_pagination_are_rejected_before_querying(){
        var service=new ReportService(new Repository(),TimeProvider.System);
        foreach(var filters in new[]{new ReportFilters(From:new(2026,2,1),To:new(2026,1,1)),new ReportFilters(TrackingStatus:9),new ReportFilters(ConsigneeId:-1),new ReportFilters(DateField:"invalid"),new ReportFilters(RegistrationStatus:3)})await Assert.ThrowsAsync<BusinessException>(()=>service.ReadAsync("details",filters,1,25,false,default));
        await Assert.ThrowsAsync<BusinessException>(()=>service.ReadAsync("unknown",new(),1,25,false,default));
        await Assert.ThrowsAsync<BusinessException>(()=>service.ReadAsync("details",new(),0,25,false,default));
    }
    [Fact]
    public async Task Report_endpoints_enforce_internal_access_and_bind_all_registrations_as_null(){
        var repo=new Repository();using var factory=new ApiFactory();using var host=factory.WithWebHostBuilder(builder=>builder.ConfigureServices(services=>{services.RemoveAll<IReportRepository>();services.AddSingleton<IReportRepository>(repo);}));
        using var admin=host.CreateClient();admin.DefaultRequestHeaders.Add("X-Test-Access","admin");
        Assert.Equal(HttpStatusCode.OK,(await admin.GetAsync("/api/reports/details?registrationStatus=0&page=2&pageSize=10&consigneeId=7")).StatusCode);Assert.Null(repo.Filters!.RegistrationStatus);Assert.Equal(7,repo.Filters.ConsigneeId);Assert.Equal(2,repo.Page);
        using var employee=host.CreateClient();employee.DefaultRequestHeaders.Add("X-Test-Access","employee");Assert.Equal(HttpStatusCode.OK,(await employee.GetAsync("/api/reports/options")).StatusCode);
        using var external=host.CreateClient();external.DefaultRequestHeaders.Add("X-Test-Access","consignee");Assert.Equal(HttpStatusCode.Forbidden,(await external.GetAsync("/api/reports/details")).StatusCode);Assert.Equal(HttpStatusCode.Forbidden,(await external.GetAsync("/api/reports/details/export")).StatusCode);
        using var anonymous=host.CreateClient();Assert.Equal(HttpStatusCode.Unauthorized,(await anonymous.GetAsync("/api/reports/details")).StatusCode);
    }
}
