using System.Data;
using System.Text.Json;
using Kodiak.ContainerTracking.DataAccess.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;
namespace Kodiak.ContainerTracking.DataAccess.Repositories;

public sealed record ReportFilters(string? Search=null,int? ConsigneeId=null,int? ShipperId=null,int? OriginPortId=null,
    int? DestinationPortId=null,string? ContainerType=null,int? TrackingStatus=null,bool? OnHold=null,int? RegistrationStatus=1,
    string DateField="departure",DateOnly? From=null,DateOnly? To=null);
public sealed record ReportData(JsonElement Items,long TotalCount,JsonElement Totals);
public sealed record ReportOption(int Id,string Name);
public sealed record ReportOptions(IReadOnlyList<ReportOption> Consignees,IReadOnlyList<ReportOption> Shippers,IReadOnlyList<ReportOption> Ports);
public interface IReportRepository {
    Task<ReportData> ReadAsync(string kind,ReportFilters filters,int page,int size,DateOnly today,CancellationToken ct);
    Task<ReportOptions> OptionsAsync(CancellationToken ct);
}
public sealed class ReportRepository(TrackingDbContext db):IReportRepository
{
    public async Task<ReportData> ReadAsync(string kind,ReportFilters filters,int page,int size,DateOnly today,CancellationToken ct){
        var connection=(NpgsqlConnection)db.Database.GetDbConnection();var opened=connection.State!=ConnectionState.Open;
        if(opened)await connection.OpenAsync(ct);
        try{
            await using var command=new NpgsqlCommand("CALL ctracking.\"containerReport\"(@kind,@filters,@page,@size,@today,NULL)",connection){CommandTimeout=120};
            command.Parameters.AddWithValue("kind",kind);command.Parameters.AddWithValue("filters",NpgsqlDbType.Jsonb,JsonSerializer.Serialize(filters,new JsonSerializerOptions(JsonSerializerDefaults.Web)));
            command.Parameters.AddWithValue("page",page);command.Parameters.AddWithValue("size",size);command.Parameters.AddWithValue("today",NpgsqlDbType.Date,today);
            await using var reader=await command.ExecuteReaderAsync(ct);await reader.ReadAsync(ct);
            using var document=JsonDocument.Parse(reader.GetString(0));var root=document.RootElement;
            return new(root.GetProperty("items").Clone(),root.GetProperty("totalCount").GetInt64(),root.GetProperty("totals").Clone());
        }finally{if(opened)await connection.CloseAsync();}
    }
    public async Task<ReportOptions> OptionsAsync(CancellationToken ct)=>new(
        await db.Consignees.AsNoTracking().OrderBy(x=>x.Name).Select(x=>new ReportOption(x.UniqueId,x.Name+" ("+x.UniqueCode+")")).ToListAsync(ct),
        await db.Shippers.AsNoTracking().OrderBy(x=>x.Name).Select(x=>new ReportOption(x.UniqueId,x.Name+" ("+x.UniqueCode+")")).ToListAsync(ct),
        await db.ShippingPorts.AsNoTracking().OrderBy(x=>x.Name).Select(x=>new ReportOption(x.Id,x.Name+" ("+x.Code+")")).ToListAsync(ct));
}
