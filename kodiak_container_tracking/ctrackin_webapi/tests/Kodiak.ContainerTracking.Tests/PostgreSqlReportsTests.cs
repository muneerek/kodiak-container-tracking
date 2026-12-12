using Kodiak.ContainerTracking.Business.Configuration;
using Kodiak.ContainerTracking.Business.Contracts;
using Kodiak.ContainerTracking.Business.Services;
using Kodiak.ContainerTracking.DataAccess.Entities;
using Kodiak.ContainerTracking.DataAccess.Persistence;
using Kodiak.ContainerTracking.DataAccess.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
namespace Kodiak.ContainerTracking.Tests;
public sealed class PostgreSqlReportsTests
{
    private sealed class Actor:ICurrentActor {public long? UserId=>null;public string Subject=>"report-test";public bool IsSuperAdmin=>true;}
    [PostgreSqlFact]
    public async Task Procedure_returns_correct_groups_pages_totals_and_combined_filters(){
        var connection=new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("KODIAK_TEST_POSTGRES")){Database="postgres",Pooling=false};
        await using var admin=new NpgsqlConnection(connection.ConnectionString);await admin.OpenAsync();var name="kodiak_report_test_"+Guid.NewGuid().ToString("N");
        await using(var create=new NpgsqlCommand($"CREATE DATABASE \"{name}\"",admin))await create.ExecuteNonQueryAsync();
        try{
            connection.Database=name;await using var db=new TrackingDbContext(new DbContextOptionsBuilder<TrackingDbContext>().UseNpgsql(connection.ConnectionString).Options);await db.Database.MigrateAsync();
            var actor=new Actor();var masters=new MasterRepository(db);var parties=new PartyRepository(db);var users=new UserManagementRepository(db);var work=new TrackingUnitOfWork(db);var codes=Options.Create(new UniqueCodeOptions());
            var masterService=new MasterService(masters,work,actor);var country=await masterService.CreateAsync(MasterKind.Countries,new MasterRequest("ZZ","Report country"),default);
            var origin=await masterService.CreateAsync(MasterKind.ShippingPorts,new MasterRequest(null,"Alpha port",CountryId:country.Id),default);var destination=await masterService.CreateAsync(MasterKind.ShippingPorts,new MasterRequest(null,"Beta port",CountryId:country.Id),default);
            var partyService=new PartyService(parties,masters,users,work,actor,codes,new TechnicalAccountAccess(users,actor),new ShipperAccess(users,actor));
            var a=await partyService.CreateCompanyAsync(PartyType.Consignee,TestData.Consignee("Customer A"),default);var b=await partyService.CreateCompanyAsync(PartyType.Consignee,TestData.Consignee("Customer B"),default);
            var sa=await partyService.CreateShipperAsync(TestData.Shipper(a.UniqueId,"Shipper A"),default);var sb=await partyService.CreateShipperAsync(TestData.Shipper(b.UniqueId,"Shipper B"),default);
            var service=new ContainerService(new ContainerRepository(db),parties,masters,users,work,actor,Options.Create(new ContainerStorageOptions()));var today=DateOnly.FromDateTime(DateTime.UtcNow);
            for(var i=0;i<4;i++)await service.CreateAsync(new ContainerRequest(i==2?"20STD":"40HC","Cargo "+i,100+i,10,origin.Id,destination.Id,today.AddDays(-10),i==0?today.AddDays(-1):today.AddDays(5),ShipperId:i==2?sb.UniqueId:sa.UniqueId),default);
            var records=await db.ContainerRegistrations.OrderBy(x=>x.Id).ToArrayAsync();records[0].TrackingStatus=ContainerTrackingStatus.InTransit;records[0].IsOnHold=true;records[1].TrackingStatus=ContainerTrackingStatus.Delivered;records[3].Status=RegistrationStatus.Cancelled;await db.SaveChangesAsync();
            var repo=new ReportRepository(db);var first=await repo.ReadAsync("consignees",new(),1,1,today,default);var second=await repo.ReadAsync("consignees",new(),2,1,today,default);
            Assert.Equal(2,first.TotalCount);Assert.Equal("Customer A",first.Items[0].GetProperty("label").GetString());Assert.Equal(2,first.Items[0].GetProperty("total").GetInt32());Assert.Equal("Customer B",second.Items[0].GetProperty("label").GetString());Assert.Equal(3,first.Totals.GetProperty("total").GetInt32());Assert.Equal(1,first.Totals.GetProperty("overdue").GetInt32());Assert.Equal(1,first.Totals.GetProperty("onHold").GetInt32());Assert.Equal(1,first.Totals.GetProperty("delivered").GetInt32());
            var summary=await repo.ReadAsync("summary",new(),1,100,today,default);Assert.Equal(2,summary.TotalCount);
            var detail=await repo.ReadAsync("details",new(ConsigneeId:a.UniqueId,ShipperId:sa.UniqueId,OriginPortId:origin.Id,DestinationPortId:destination.Id,TrackingStatus:3,OnHold:true,DateField:"arrival",From:today.AddDays(-1),To:today.AddDays(-1)),1,100,today,default);Assert.Equal(1,detail.TotalCount);Assert.Equal(records[0].Code,detail.Items[0].GetProperty("booking").GetString());
            var all=await repo.ReadAsync("shippers",new(RegistrationStatus:null),1,100,today,default);Assert.Equal(4,all.Totals.GetProperty("total").GetInt32());Assert.Equal(1,all.Totals.GetProperty("cancelled").GetInt32());
            Assert.Equal(0,(await repo.ReadAsync("details",new(Search:"' OR 1=1 --"),1,10,today,default)).TotalCount);
            var empty=await repo.ReadAsync("consignees",new(Search:"missing data"),1,10,today,default);Assert.Equal(0,empty.TotalCount);Assert.Equal(0,empty.Items.GetArrayLength());Assert.Equal(0,empty.Totals.GetProperty("total").GetInt32());
        }finally{await using var drop=new NpgsqlCommand($"DROP DATABASE \"{name}\"",admin);await drop.ExecuteNonQueryAsync();}
    }
}
