using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Peppol.Contracts;
using Peppol.Core;
using Peppol.Desktop;
using Peppol.Infrastructure;
namespace Peppol.Tests;

internal static class DashboardChecks
{
    public static async Task Run(string root,Func<string,Func<Task>,Task> check)
    {
        await check("first-run German and server defaults",()=>{Equal(Preferences.DefaultServer,Preferences.Parse(null).Server);Equal("de",Preferences.Parse(null).Language);return Task.CompletedTask;});
        await check("night preference defaults, validation and serialization preserve server and language",()=>{var old=Preferences.Parse("{\"server\":\"https://custom.example\",\"language\":\"fr\"}");Equal("light",old.Appearance);var dark=old with{Appearance="dark"};Equal(dark,Preferences.Parse(dark.ToJson()));Equal("light",Preferences.Parse("{\"appearance\":\"invalid\"}").Appearance);Equal("dark",Preferences.Parse("{\"appearance\":\"dark\",\"language\":\"de\"}").Appearance);return Task.CompletedTask;});
        await check("legacy placeholder server migrates without overwriting language",()=>{var prefs=Preferences.Parse("{\"server\":\"https://peppol.internal/\",\"language\":\"fr\"}");Equal(Preferences.DefaultServer,prefs.Server);Equal("fr",prefs.Language);return Task.CompletedTask;});
        await check("explicit saved URL and English preference survive upgrade",()=>{var prefs=Preferences.Parse("{\"server\":\"https://custom.example.com\",\"language\":\"en\"}");Equal("https://custom.example.com",prefs.Server);Equal("en",prefs.Language);return Task.CompletedTask;});
        await check("corrupt preferences safely recover defaults",()=>{Equal(Preferences.Default,Preferences.Parse("{oops"));Equal("de",Preferences.Parse("{\"language\":\"unknown\"}").Language);return Task.CompletedTask;});
        foreach(var (text,language) in new[]{("22.10.2026","de"),("22/10/2026","fr"),("22/10/2026","en")})await check("typed calendar dates in "+language,()=>{True(ModernDatePicker.TryDate(text,language,out var date));Equal(new DateTime(2026,10,22),date);return Task.CompletedTask;});
        await check("invalid calendar dates are rejected",()=>{True(!ModernDatePicker.TryDate("31.02.2026","de",out _));True(!ModernDatePicker.TryDate("04/31/2026","en",out _));return Task.CompletedTask;});
        using var factory=new TestFactory(root,"","");using var client=factory.CreateClient(new WebApplicationFactoryClientOptions{BaseAddress=new Uri("https://localhost"),AllowAutoRedirect=false});
        var json=new JsonSerializerOptions(JsonSerializerDefaults.Web){Converters={new JsonStringEnumConverter()}};var now=DateTimeOffset.UtcNow;
        using(var scope=factory.Services.CreateScope())
        {
            var db=scope.ServiceProvider.GetRequiredService<Database>();
            StoredDocument Add(string number,DocumentState state,string direction="Outgoing",int age=1,DeliveryEnvironment env=DeliveryEnvironment.Test)
            {var d=new StoredDocument{Number=number,State=state,Direction=direction,CreatedUtc=now.AddDays(-age),Environment=env,OriginalHash=Guid.NewGuid().ToString("N"),Party="Test party",Currency="EUR"};db.Documents.Add(d);return d;}
            for(var i=0;i<125;i++){var doc=Add("PENDING-"+i,DocumentState.Ready,age:i==0?60:1);if(i==0){doc.Amount=1234.56m;doc.Party="Alpha";}if(i<12)db.Events.Add(new AuditEvent{DocumentId=doc.Id,Environment=doc.Environment,Actor="test",Action="Imported",TimestampUtc=now.AddMinutes(-i)});}
            for(var i=0;i<7;i++)Add("INCOMING-"+i,DocumentState.Received,"Incoming");for(var i=0;i<2;i++)Add("OLD-INCOMING-"+i,DocumentState.Received,"Incoming",60);
            for(var i=0;i<5;i++){var d=Add("DELIVERED-"+i,DocumentState.Delivered);db.Events.Add(new AuditEvent{DocumentId=d.Id,Environment=d.Environment,Action="Delivery confirmed",TimestampUtc=now.AddDays(-1)});}
            var olderInvoice=Add("OLDER-INVOICE-RECENT-DELIVERY",DocumentState.Delivered,age:60);db.Events.Add(new AuditEvent{DocumentId=olderInvoice.Id,Environment=olderInvoice.Environment,Action="Delivery notification",Details="{\"status\":\"OK\"}",TimestampUtc=now.AddDays(-1)});db.Events.Add(new AuditEvent{DocumentId=olderInvoice.Id,Environment=olderInvoice.Environment,Action="Delivery notification",Details="{\"status\": \"OK\"}",TimestampUtc=now.AddHours(-1)});
            var olderDelivery=Add("OLD-DELIVERY",DocumentState.Delivered);db.Events.Add(new AuditEvent{DocumentId=olderDelivery.Id,Environment=olderDelivery.Environment,Action="Delivery confirmed",TimestampUtc=now.AddDays(-60)});
            for(var i=0;i<4;i++)Add("ATTENTION-"+i,DocumentState.Invalid,age:i==0?60:1);Add("BUSINESS-REJECTION",DocumentState.Delivered).BusinessStatus="BusinessRejected";
            for(var i=0;i<20;i++)Add("LIVE-PENDING-"+i,DocumentState.Ready,env:DeliveryEnvironment.Live);for(var i=0;i<10;i++)Add("LIVE-ATTENTION-"+i,DocumentState.Invalid,env:DeliveryEnvironment.Live);
            db.Events.Add(new AuditEvent{Environment=DeliveryEnvironment.Test,Action="Settings changed",TimestampUtc=now});var live=await Task.FromResult(db.Documents.Local.First(x=>x.Environment==DeliveryEnvironment.Live));db.Events.Add(new AuditEvent{DocumentId=live.Id,Environment=DeliveryEnvironment.Live,Action="Imported",TimestampUtc=now});await db.SaveChangesAsync();
        }
        async Task<T> Get<T>(string route){var response=await client.GetAsync("/api/"+route);Equal(HttpStatusCode.OK,response.StatusCode);return (await response.Content.ReadFromJsonAsync<T>(json))!;}
        await check("dashboard aggregates all records beyond the first page",async()=>{var summary=await Get<DashboardView>("dashboard");Equal(125,summary.PendingOutgoing);Equal(7,summary.ReceivedLast30Days);Equal(6,summary.DeliveredLast30Days);Equal(5,summary.NeedsAttention);});
        await check("dashboard activity excludes administrative and live events",async()=>{var summary=await Get<DashboardView>("dashboard");Equal(10,summary.Activity.Count);True(summary.Activity.All(x=>!x.Number.StartsWith("LIVE",StringComparison.Ordinal)&&x.Action!="Settings changed"));});
        await check("paged archive returns total and stable non-overlapping pages",async()=>{var first=await Get<DocumentPage>("documents/page");var next=await Get<DocumentPage>("documents/page?skip=100");Equal(146,first.TotalCount);Equal(100,first.Items.Count);True(first.HasMore);Equal(46,next.Items.Count);True(!next.HasMore);True(!first.Items.Select(x=>x.Id).Intersect(next.Items.Select(x=>x.Id)).Any());});
        await check("pagination handles empty tail and negative offsets",async()=>{var tail=await Get<DocumentPage>("documents/page?skip=146");Equal(0,tail.Items.Count);Equal(146,tail.TotalCount);True(!tail.HasMore);var first=await Get<DocumentPage>("documents/page?skip=-5");Equal(0,first.Skip);});
        await check("dashboard card filters match pending and attention totals",async()=>{Equal(125,(await Get<DocumentPage>("documents/page?category=pending")).TotalCount);Equal(5,(await Get<DocumentPage>("documents/page?category=attention")).TotalCount);Equal(6,(await Get<DocumentPage>("documents/page?category=delivered-recent")).TotalCount);Equal(7,(await Get<DocumentPage>("documents/page?category=received-recent")).TotalCount);});
        await check("direction date and status filters produce exact totals",async()=>{Equal(9,(await Get<DocumentPage>("documents/page?direction=Incoming")).TotalCount);Equal(4,(await Get<DocumentPage>("documents/page?status=Invalid")).TotalCount);var from=Uri.EscapeDataString(now.AddDays(-30).ToString("O"));Equal(141,(await Get<DocumentPage>("documents/page?from="+from)).TotalCount);});
        await check("localized amount search retains original text and exact decimal",async()=>Equal(1,(await Get<DocumentPage>("documents/page?search=1.234%2C56&amount=1234.56")).TotalCount));
        await check("invalid date range is rejected",async()=>Equal(HttpStatusCode.BadRequest,(await client.GetAsync("/api/documents/page?from=2026-10-22T00%3A00%3A00Z&until=2026-10-01T00%3A00%3A00Z")).StatusCode));
        await check("legacy document list remains compatible",async()=>{var rows=await Get<List<DocumentView>>("documents");Equal(100,rows.Count);});
        using var anonymous=factory.CreateClient(new(){BaseAddress=new Uri("https://localhost")});anonymous.DefaultRequestHeaders.Add("X-Test-Anonymous","true");
        await check("dashboard and pagination require Windows authorization",async()=>{Equal(HttpStatusCode.Unauthorized,(await anonymous.GetAsync("/api/dashboard")).StatusCode);Equal(HttpStatusCode.Unauthorized,(await anonymous.GetAsync("/api/documents/page")).StatusCode);});
        await check("new document query translates for SQL Server without schema changes",()=>{using var db=new Database(new DbContextOptionsBuilder<Database>().UseSqlServer("Server=not-connected;Database=Peppol;Integrated Security=true").Options);var sql=DocumentQueries.Filter(db,DeliveryEnvironment.Test,null,null,null,null,null,null,"delivered-recent").ToQueryString();True(sql.Contains("Events"));True(!sql.Contains("BusinessResponseAt"));return Task.CompletedTask;});
    }
    private static void True(bool value){if(!value)throw new Exception("Assertion failed.");}
    private static void Equal<T>(T expected,T actual){if(!EqualityComparer<T>.Default.Equals(expected,actual))throw new Exception($"Expected {expected}; actual {actual}");}
}
