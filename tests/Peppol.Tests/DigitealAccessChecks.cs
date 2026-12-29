using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Peppol.Contracts;
using Peppol.Core;
using Peppol.Infrastructure;
namespace Peppol.Tests;

internal static class DigitealAccessChecks
{
    public static async Task Run(string root,Func<string,Func<Task>,Task> check)
    {
        using var factory=new TestFactory(Path.Combine(root,"digiteal-access-"+Guid.NewGuid()),"","");using var client=factory.CreateClient(new(){BaseAddress=new Uri("https://localhost")});client.DefaultRequestHeaders.Add("X-Peppol-Client","desktop-v1");var network=factory.Services.GetRequiredService<FakeNetwork>();const string route="/api/admin/digiteal/test-access";
        await check("Digiteal access test requires administrator rights",async()=>{Assert((await client.PostAsJsonAsync(route,new{})).StatusCode==HttpStatusCode.Forbidden);Assert(network.Requests.Count==0);});
        client.DefaultRequestHeaders.Add("X-Test-Admin","true");
        async Task<DigitealTestResult> Probe(){var r=await client.PostAsJsonAsync(route,new{environment="Live"});r.EnsureSuccessStatusCode();return (await r.Content.ReadFromJsonAsync<DigitealTestResult>())!;}
        await check("Digiteal probe reads saved secret and sends only one sandbox GET with no document",async()=>
        {
            var save=new SettingsUpdate(new(){{"Test.Username","new-user"},{"Test.Password","saved-fixture"}});Assert((await client.PutAsJsonAsync("/api/admin/settings",save)).IsSuccessStatusCode);Assert((await client.PutAsJsonAsync("/api/admin/settings",new SettingsUpdate(new(){{"Test.Password",""}}))).IsSuccessStatusCode);
            var settings=await client.GetFromJsonAsync<Dictionary<string,string>>("/api/admin/settings");Assert(settings!["Test.PasswordConfigured"]=="True"&&!settings.ContainsKey("Test.Password")&&!settings.ContainsValue("saved-fixture"));
            network.Reply(200,"[]");var result=await Probe();Assert(result==new DigitealTestResult("DigitealTestAccepted",200));Assert(network.Requests.Count==1&&network.LastMethod==HttpMethod.Get&&network.LastBody.Length==0);Assert(network.Requests[0].Host=="api-test.digiteal.eu"&&network.Requests[0].AbsolutePath.EndsWith("/peppol/registered-participants",StringComparison.Ordinal));Assert(network.LastAuthorization==Convert.ToBase64String(Encoding.UTF8.GetBytes("new-user:saved-fixture")));
            using var scope=factory.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<Database>();Assert(!await db.Jobs.AnyAsync()&&!await db.Attempts.AnyAsync()&&!await db.Documents.AnyAsync());
        });
        await check("Digiteal probe distinguishes authentication, authorization, ambiguous 404 and outage",async()=>
        {
            foreach(var item in new[]{(401,"{}","DigitealTestUnauthorized"),(403,"{}","DigitealTestForbidden"),(404,"{}","DigitealTestInconclusive"),(404,"{\"status\":\"RECIPIENT_NOT_IN_PEPPOL\"}","DigitealTestInconclusive"),(429,"{}","DigitealTestRateLimited"),(503,"{}","DigitealTestUnavailable")}){network.Reply(item.Item1,item.Item2);Assert(await Probe()==new DigitealTestResult(item.Item3,item.Item1));}
        });
        await check("Digiteal probe never follows a redirect or retries",async()=>{var count=network.Requests.Count;network.Reply(302,"");Assert((await Probe()).Outcome=="DigitealTestRedirect");Assert(network.Requests.Count==count+1);});
    }
    private static void Assert(bool value){if(!value)throw new InvalidOperationException("Digiteal access probe assertion failed.");}
}
