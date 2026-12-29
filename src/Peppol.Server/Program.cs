using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.Negotiate;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.DataProtection.XmlEncryption;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Peppol.Contracts;
using Peppol.Core;
using Peppol.Infrastructure;

var builder=WebApplication.CreateBuilder(args.Where(x=>x!="--migrate").ToArray());
builder.Configuration.AddJsonFile("appsettings.Local.json",true,true);
builder.Services.AddPeppol(builder.Configuration);
builder.Services.AddDataProtection().SetApplicationName("Peppol.Workspace.Server");
builder.Services.AddOptions<KeyManagementOptions>().Configure<IConfiguration,ILoggerFactory>((options,configuration,loggerFactory)=>
{
    var archiveRoot=configuration["Archive:Root"]??Path.Combine(AppContext.BaseDirectory,"archive");
    var keyRoot=configuration["DataProtection:KeyPath"]??Path.Combine(archiveRoot,".system","data-protection");
    options.XmlRepository=new FileSystemXmlRepository(new DirectoryInfo(Path.GetFullPath(keyRoot)),loggerFactory);
    options.XmlEncryptor=new DpapiXmlEncryptor(true,loggerFactory);
});
builder.Services.AddAuthentication(NegotiateDefaults.AuthenticationScheme).AddNegotiate();
builder.Services.AddAuthorization(o=>{o.AddPolicy("User",p=>p.RequireAuthenticatedUser().AddRequirements(new CompanyRole(false)));o.AddPolicy("Admin",p=>p.RequireAuthenticatedUser().AddRequirements(new CompanyRole(true)));});
builder.Services.AddScoped<IAuthorizationHandler,CompanyRoleHandler>();
builder.Services.ConfigureHttpJsonOptions(o=>o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.Configure<FormOptions>(o=>o.MultipartBodyLengthLimit=60_000_000);
builder.WebHost.ConfigureKestrel(o=>o.Limits.MaxRequestBodySize=60_000_000);
builder.Services.Configure<ForwardedHeadersOptions>(o=>{o.ForwardedHeaders=ForwardedHeaders.XForwardedFor|ForwardedHeaders.XForwardedProto;if(IPAddress.TryParse(builder.Configuration["ReverseProxy:Address"],out var ip))o.KnownProxies.Add(ip);});
var app=builder.Build();
if(args.Contains("--migrate",StringComparer.Ordinal)){using var scope=app.Services.CreateScope();await scope.ServiceProvider.GetRequiredService<Database>().Database.MigrateAsync();return;}
app.Services.GetRequiredService<OperationalLogs>().Write("Information","Server","ServiceStarted",typeof(OperationalLogs).Assembly.GetName().Version?.ToString()??"");
app.UseForwardedHeaders();
app.Use(async(context,next)=>
{
    if(!context.Request.IsHttps){context.Response.StatusCode=400;await context.Response.WriteAsync("HTTPS is required.");return;}
    if(context.Request.Path.StartsWithSegments("/api")&&context.Request.Method is not("GET" or "HEAD")&&context.Request.Headers["X-Peppol-Client"]!="desktop-v1"){context.Response.StatusCode=403;return;}
    try{await next();}
    catch(Exception ex) when((ex is InvalidOperationException or InvalidDataException or System.Xml.XmlException or JsonException or FormatException or DbUpdateException or KeyNotFoundException)&&!(context.Request.Path.StartsWithSegments("/api/admin/email-tests")&&SqlFailure(ex)?.Number is 208 or 229))
    {app.Services.GetRequiredService<OperationalLogs>().Write("Warning","Server","RequestRejected",context.Request.Path+"; "+ex.GetType().Name+": "+ex.Message);context.Response.StatusCode=ex is DbUpdateException?409:400;await context.Response.WriteAsJsonAsync(new{message=ex is DbUpdateException?"Another operation changed this document. Refresh and review its history.":ex.Message});}
    catch(Exception ex)when(context.Request.Path.StartsWithSegments("/api")&&!context.Response.HasStarted&&!context.RequestAborted.IsCancellationRequested)
    {
        var reference=Guid.NewGuid().ToString("N")[..12];var emailTest=context.Request.Path.StartsWithSegments("/api/admin/email-tests");var sql=SqlFailure(ex);var code=emailTest&&sql?.Number==208?"SmtpTestDatabaseMissing":emailTest&&sql?.Number==229?"SmtpTestDatabasePermission":emailTest&&ex is CryptographicException?"SmtpSecretUnreadable":"ApiInternalError";
        var detail=$"Reference {reference}; {context.Request.Method} {context.Request.Path}; {ex.GetType().Name}{(sql!=null?$" (SQL {sql.Number})":"")}: {ex.Message}";app.Services.GetRequiredService<OperationalLogs>().Write("Error","Server","RuntimeError",detail);app.Logger.LogError("Peppol API failure: {Diagnostic}",OperationalLogs.Redact(detail));
        context.Response.StatusCode=code is "SmtpTestDatabaseMissing" or "SmtpTestDatabasePermission"?503:500;await context.Response.WriteAsJsonAsync(new{message=code,reference});
    }
});
app.UseAuthentication();app.UseAuthorization();
var api=app.MapGroup("/api").RequireAuthorization("User");
api.MapGet("/session",async(HttpContext http,Configuration config,IAuthorizationService auth)=>new SessionInfo(http.User.Identity!.Name??"",(await auth.AuthorizeAsync(http.User,null,"Admin")).Succeeded,await config.Current(),await config.RecipientSimulation(await config.Current()),typeof(Database).Assembly.GetName().Version!.ToString(3)));
api.MapGet("/dashboard",async(Database db,Configuration config)=>await DocumentQueries.Dashboard(db,await config.Current(),DateTimeOffset.UtcNow));
api.MapGet("/partners",async(string? search,string? role,string? status,int? skip,Partners partners,Configuration config)=>await partners.Page(await config.Current(),search,role,status,skip??0));
api.MapGet("/partners/detail",async(string identifier,Partners partners,Configuration config)=>await partners.Query(await config.Current()).SingleAsync(p=>p.Identifier==identifier));
api.MapPut("/partners/invoice-email",async(string identifier,PartnerInvoiceEmailUpdate update,Partners partners,Configuration config,HttpContext http)=>
{
    var environment=await config.Current();
    if(update.Environment!=environment)throw new InvalidOperationException("PartnerInvoiceEmailRefresh");
    if(update.InvoiceEmail==null)throw new InvalidOperationException("InvalidPartnerInvoiceEmail");
    await partners.SaveInvoiceEmail(environment,identifier,update.InvoiceEmail,Actor(http));
    return new Peppol.Contracts.ActionResult("Saved");
});
api.MapGet("/documents/page",async(string? search,string? direction,string? status,string? channel,string? category,string? partner,string? ids,decimal? amount,DateTimeOffset? from,DateTimeOffset? until,int? skip,Database db,Configuration config)=>
{
    var offset=Math.Max(0,skip??0);const int take=100;
    if(from!=null&&until!=null&&from>=until)throw new InvalidOperationException("The end date must follow the start date.");
    var query=DocumentQueries.Filter(db,await config.Current(),search,direction,status,channel,from,until,category,amount);
    if(!string.IsNullOrWhiteSpace(partner))query=query.Where(d=>(d.Direction=="Outgoing"?d.Recipient:d.Sender)==partner);
    if(ids!=null){var keys=ids.Split(',',StringSplitOptions.RemoveEmptyEntries).Select(Guid.Parse).Distinct().ToArray();if(keys.Length>100)throw new InvalidOperationException("Batch exceeds 100 documents.");query=query.Where(d=>keys.Contains(d.Id));}
    var total=await query.CountAsync();var rows=await query.OrderByDescending(x=>x.CreatedUtc).ThenBy(x=>x.Id).Skip(offset).Take(take).ToListAsync();
    var simulationIds=rows.Select(x=>(Guid?)x.Id).ToArray();
    var lookupEvents=await db.Events.AsNoTracking().Where(e=>simulationIds.Contains(e.DocumentId)&&(e.Action=="Recipient lookup"||e.Action=="Recipient lookup simulated")).OrderByDescending(e=>e.Id).Select(e=>new{e.DocumentId,e.Action}).ToListAsync();
    var simulated=lookupEvents.GroupBy(e=>e.DocumentId).Where(g=>g.First().Action=="Recipient lookup simulated").Select(g=>g.Key).ToHashSet();
    var rowIds=rows.Select(x=>x.Id).ToArray();var validationJobs=await db.Jobs.AsNoTracking().Where(j=>j.Kind=="Validate"&&rowIds.Contains(j.ReferenceId)&&j.State!="Done").OrderBy(j=>j.State=="Running"?0:j.State=="Ready"?1:2).ThenByDescending(j=>j.AvailableUtc).ToListAsync();var attempts=await db.Attempts.AsNoTracking().Where(a=>rowIds.Contains(a.DocumentId)).OrderByDescending(a=>a.CreatedUtc).ThenByDescending(a=>a.Id).ToListAsync();
    return new DocumentPage(rows.Select(x=>x.View() with{LookupSimulated=simulated.Contains(x.Id),DeliveryChannel=x.Direction=="Incoming"?"Peppol":attempts.FirstOrDefault(a=>a.DocumentId==x.Id)?.Channel??"",ProcessingStatus=x.State==DocumentState.Imported?(validationJobs.FirstOrDefault(j=>j.ReferenceId==x.Id) is{} task?task.State=="Running"?"ValidationRunning":task.State=="Failed"?"ValidationFailed":task.Failures>0?"ValidationRetry":"ValidationQueued":"ValidationMissingJob"):""}).ToArray(),total,offset,take,offset+rows.Count<total);
});
api.MapGet("/documents",async(string? search,string? direction,string? status,string? channel,DateTimeOffset? from,DateTimeOffset? until,int? skip,Database db,Configuration config)=>
{
    var env=await config.Current();var query=db.Documents.AsNoTracking().Where(x=>x.Environment==env&&x.State!=DocumentState.Deleted);
    if(!string.IsNullOrWhiteSpace(search)){var numeric=decimal.TryParse(search,System.Globalization.NumberStyles.Number,System.Globalization.CultureInfo.InvariantCulture,out var amount);query=query.Where(x=>x.Number.Contains(search)||x.Party.Contains(search)||x.Sender.Contains(search)||x.Recipient.Contains(search)||x.Currency.Contains(search)||(numeric&&x.Amount==amount));}
    if(from!=null)query=query.Where(x=>x.CreatedUtc>=from);if(until!=null)query=query.Where(x=>x.CreatedUtc<until);
    if(channel is "Peppol" or "Email")query=query.Where(x=>db.Attempts.Any(a=>a.DocumentId==x.Id&&a.Channel==channel)||(channel=="Peppol"&&x.Direction=="Incoming"));
    if(!string.IsNullOrWhiteSpace(direction))query=query.Where(x=>x.Direction==direction);
    if(Enum.TryParse<DocumentState>(status,out var state))query=query.Where(x=>x.State==state);
    return (await query.OrderByDescending(x=>x.CreatedUtc).ThenBy(x=>x.Id).Skip(Math.Max(0,skip??0)).Take(100).ToListAsync()).Select(x=>x.View());
});
api.MapPost("/documents",async(HttpRequest request,Database db,Documents docs,Configuration config,HttpContext http)=>
{
    var form=await request.ReadFormAsync();if(form.TryGetValue("environment",out var expected)&&expected.ToString()!=(await config.Current()).ToString())throw new InvalidOperationException("Environment changed. Refresh before importing.");var results=new List<ImportResult>();var required=form["requiresPeppol"]=="true";
    foreach(var file in form.Files){using var data=new MemoryStream();await file.CopyToAsync(data);results.Add(await docs.Import(data.ToArray(),file.FileName,required,Actor(http)));}return results;
}).DisableAntiforgery();
api.MapGet("/documents/{id:guid}",async(Guid id,Database db,Configuration config,Partners partners,Archive archive,Documents docs)=>
{
    var d=await Load(id,db,config);var artifacts=await db.Artifacts.Where(x=>x.DocumentId==id).OrderBy(x=>x.Name).ThenBy(x=>x.Id).ToListAsync();InvoicePreview? invoice=null;var previewIssue="";
    var original=artifacts.FirstOrDefault(x=>x.Kind=="Original");
    if(original!=null)try{invoice=InvoiceReader.Read(await archive.Read(original));}catch(Exception ex)when(ex is InvalidDataException or System.Xml.XmlException or IOException or UnauthorizedAccessException){previewIssue="PreviewUnavailable";app.Services.GetRequiredService<OperationalLogs>().Write("Warning","Server","PreviewUnavailable",ex.GetType().Name,d.Environment,documentId:d.Id);}
    var invoiceEmail=d.State is DocumentState.RecipientMissing or DocumentState.UnsupportedRecipient?await partners.InvoiceEmail(d):"";
    var validationPending=d.Direction=="Outgoing"&&await docs.ValidationPending(d);
    return new DocumentDetail(d.View() with{LookupSimulated=await docs.SimulatedLookup(d)},artifacts.Select(x=>x.View()).ToArray(),(await db.Events.Where(x=>x.DocumentId==id).OrderBy(x=>x.TimestampUtc).ThenBy(x=>x.Id).ToListAsync()).Select(x=>new HistoryView(x.TimestampUtc,x.Actor,x.Action,x.Details)).ToArray(),d.Preview,d.Validation,await partners.PeppolOnly(d),invoice,previewIssue,await docs.CanDelete(d),await config.RecipientSimulation(d.Environment),await docs.CanAttachPdf(d),!validationPending&&await docs.CanRepairXml(d),invoiceEmail,validationPending);
});
api.MapGet("/documents/{id:guid}/xml-corrections",async(Guid id,Database db,Configuration config,Documents docs)=>
    await docs.ReviewXmlCorrections(await Load(id,db,config)));
api.MapPost("/documents/{id:guid}/xml-corrections",async(Guid id,XmlCorrectionApproval approval,Database db,Configuration config,Documents docs,HttpContext http)=>
{
    await docs.ApproveXmlCorrections(await Load(id,db,config),approval,Actor(http));
    return new ActionResult("XmlRepairValidationQueued");
});
api.MapPost("/documents/{id:guid}/validate",async(Guid id,Database db,Configuration config,Documents docs,HttpContext http)=>{await docs.Revalidate(await Load(id,db,config),Actor(http));return new Peppol.Contracts.ActionResult("Validation queued.");});
api.MapPut("/documents/{id:guid}/inbox-processing",async(Guid id,InboxProcessingUpdate update,Database db,Configuration config,Documents docs,HttpContext http)=>
{
    if(update.Processed is not bool processed)throw new InvalidOperationException("InboxProcessingStatusRequired");
    var document=await Load(id,db,config);
    await docs.SetInboxProcessed(document,processed,Actor(http));
    return new ActionResult(processed?"InboxProcessed":"InboxUnprocessed");
});
api.MapPost("/documents/{id:guid}/delete",async(Guid id,DeleteApproval approval,Database db,Configuration config,Documents docs,HttpContext http)=>{await docs.Delete(await Load(id,db,config),Actor(http),approval.Confirmed);return new Peppol.Contracts.ActionResult("DraftDeleted");});
api.MapPost("/documents/{id:guid}/lookup",async(Guid id,Database db,Configuration config,Documents docs,HttpContext http)=>{await docs.Lookup(await Load(id,db,config),Actor(http));return new Peppol.Contracts.ActionResult("Recipient check completed.");});
api.MapPost("/documents/{id:guid}/send",async(Guid id,SendApproval approval,Database db,Configuration config,Documents docs,HttpContext http)=>{await docs.QueueSend(await Load(id,db,config),Actor(http),approval.Confirmed,approval.TransmissionId,approval.TransmissionSha256);return new Peppol.Contracts.ActionResult("Sending queued.");});
api.MapGet("/documents/{id:guid}/email",async(Guid id,string? language,Database db,Configuration config,Documents docs)=>await docs.Draft(await Load(id,db,config),language??"de"));
api.MapPost("/documents/{id:guid}/email",async(Guid id,EmailApproval approval,Database db,Configuration config,Documents docs,HttpContext http)=>{await docs.QueueEmail(await Load(id,db,config),approval,Actor(http));return new Peppol.Contracts.ActionResult("Email queued.");});
api.MapPost("/documents/{id:guid}/pdf",async(Guid id,bool? peppol,bool? append,HttpRequest request,Database db,Configuration config,Archive archive,Documents docs,HttpContext http)=>
{
    var document=await Load(id,db,config);
    if(!await docs.CanAttachPdf(document))throw new InvalidOperationException("PdfAttachBeforeDelivery");
    var form=await request.ReadFormAsync();
    if(form.Files.Count==0)throw new InvalidDataException("PdfFileLimit");

    var existing=await docs.ActivePdfs(document);
    var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    if(append==true)names.UnionWith(existing.Select(file=>file.Name));
    var files=new List<(string Name,byte[] Bytes)>(form.Files.Count);
    foreach(var file in form.Files)
    {
        var name=Path.GetFileName(file.FileName);
        if(!name.EndsWith(".pdf",StringComparison.OrdinalIgnoreCase)||file.Length>PeppolAttachments.MaximumPdfBytes)
            throw new InvalidDataException("PdfFileLimit");
        if(!names.Add(name))throw new InvalidDataException("PdfAttachmentDuplicate");

        using var data=new MemoryStream();
        await file.CopyToAsync(data);
        var bytes=data.ToArray();
        if(!bytes.AsSpan().StartsWith("%PDF-"u8))throw new InvalidDataException("PdfFileLimit");
        files.Add((name,bytes));
    }
    await docs.PreserveLegacyFallbackXml(document);
    if(append!=true)
        foreach(var file in existing)file.Kind="PreviousNavisionPdf";
    db.Entry(document).Property(x=>x.State).IsModified=true;
    var actor=Actor(http);
    foreach(var file in files)
    {
        await archive.Add(document,file.Name,"NavisionPdf",file.Bytes);
        db.Audit(document,actor,"Navision PDF attached",file.Name);
    }
    if(peppol==true)await docs.QueuePdfValidation(document,actor);
    await db.SaveChangesAsync();
    return new Peppol.Contracts.ActionResult(peppol==true?"PeppolPdfValidationQueued":"PDF archived.");
}).DisableAntiforgery();
api.MapGet("/documents/{id:guid}/artifacts/{fileId:guid}",async(Guid id,Guid fileId,Database db,Configuration config,Archive archive,HttpContext http)=>{var d=await Load(id,db,config);var file=await db.Artifacts.SingleAsync(x=>x.Id==fileId&&x.DocumentId==id);var bytes=await archive.Read(file);db.Audit(d,Actor(http),"File exported",file.Name);await db.SaveChangesAsync();return Results.File(bytes,"application/octet-stream",file.Name);});
api.MapGet("/documents/{id:guid}/embedded",async(Guid id,Database db,Configuration config,ReceivedAttachments attachments)=>await attachments.List(await Load(id,db,config)));
api.MapGet("/documents/{id:guid}/embedded/{index:int}",async(Guid id,int index,Guid sourceId,string sourceSha256,Database db,Configuration config,ReceivedAttachments attachments,HttpContext http)=>
{
    var result=await attachments.Download(await Load(id,db,config),index,sourceId,sourceSha256,Actor(http));http.Response.Headers["X-Content-Type-Options"]="nosniff";return Results.File(result.Bytes,"application/octet-stream",result.File.Name);
});
api.MapPost("/documents/{id:guid}/render-pdf",async(Guid id,PdfRenderingRequest request,Database db,Configuration config,Archive archive,HttpContext http)=>
{
    var document=await Load(id,db,config);
    var source=document.Direction=="Outgoing"&&document.Environment==DeliveryEnvironment.Test?await db.Artifacts.SingleOrDefaultAsync(x=>x.DocumentId==id&&x.Kind=="Transmission"):null;
    source??=await db.Artifacts.SingleAsync(x=>x.DocumentId==id&&x.Kind=="Original");
    var rendering=await archive.Rendering(document,await archive.Read(source),request.Language);
    db.Audit(document,Actor(http),"PDF rendering requested",$"{rendering.Id}; source {source.Id}; {request.Language}");await db.SaveChangesAsync();return rendering.View();
});
api.MapGet("/documents/{id:guid}/evidence",async(Guid id,Database db,Configuration config,Archive archive,HttpContext http)=>Results.File(await archive.Evidence(await Load(id,db,config),Actor(http)),"application/zip",$"evidence-{id:N}.zip"));
var admin=api.MapGroup("/admin").RequireAuthorization("Admin");
admin.MapGet("/inbox-notifications",async(Guid documentId,Database db,Configuration config)=>{var env=await config.Current();return await db.InboxNotifications.AsNoTracking().Where(x=>x.DocumentId==documentId&&x.Environment==env).OrderBy(x=>x.Mailbox).ToListAsync();});
admin.MapGet("/logs",async(DateTimeOffset? from,DateTimeOffset? until,string? level,string? search,Guid? documentId,int? skip,Database db,Configuration config,OperationalLogs logs)=>await ProcessingDiagnostics.Logs(db,config,logs,from,until,level,search,documentId,skip??0));
admin.MapGet("/logs/export",async(DateTimeOffset? from,DateTimeOffset? until,string? level,string? search,Guid? documentId,Configuration config,OperationalLogs logs)=>Results.File(JsonSerializer.SerializeToUtf8Bytes(logs.Read(await config.Current(),from??DateTimeOffset.UtcNow.AddDays(-7),until??DateTimeOffset.UtcNow.AddMinutes(1),level,search,documentId)),"application/json","peppol-operational-logs.json"));
admin.MapGet("/processing/jobs",async(string? state,string? search,Guid? documentId,int? skip,Database db,Configuration config)=>await ProcessingDiagnostics.Jobs(db,await config.Current(),state,search,documentId,skip??0));
admin.MapPut("/partners/policy",async(string identifier,PartnerPolicyUpdate update,Partners partners,Configuration config,HttpContext http)=>{var env=await config.Current();if(update.Environment!=null&&update.Environment!=env)throw new InvalidOperationException("Environment changed. Refresh before saving policy.");await partners.Save(env,identifier,update.PeppolOnly,Actor(http),update.InvoiceEmail);return new Peppol.Contracts.ActionResult("Policy saved.");});
admin.MapPost("/email-tests",async(StartEmailTest request,EmailDiagnostics diagnostics,HttpContext http)=>Results.Accepted(value:await diagnostics.Start(request.RequestId,Actor(http),request.Environment)));
admin.MapGet("/email-tests/{id:guid}",async(Guid id,Database db,Configuration config)=>{var env=await config.Current();var test=await db.EmailTests.AsNoTracking().SingleOrDefaultAsync(t=>t.Id==id&&t.Environment==env);return test==null?Results.NotFound():Results.Ok(test.View());});
admin.MapGet("/settings",async(Configuration config)=>await config.Public());
admin.MapGet("/company/registration",async(CompanyManagement companies,HttpContext http)=>await companies.Check(Actor(http)));
admin.MapPost("/company/register",async(CompanySetupRequest request,CompanyManagement companies,HttpContext http)=>Results.Accepted(value:await companies.Start(CompanyManagement.Register,request,Actor(http))));
admin.MapPost("/company/update",async(CompanySetupRequest request,CompanyManagement companies,HttpContext http)=>Results.Accepted(value:await companies.Start(CompanyManagement.Update,request,Actor(http))));
admin.MapGet("/company/operations/latest",async(CompanyManagement companies,Database db,Configuration config)=>{var env=await config.Current();var id=await db.Jobs.Where(x=>x.Environment==env&&(x.Kind==CompanyManagement.Register||x.Kind==CompanyManagement.Update)).OrderByDescending(x=>x.AvailableUtc).ThenByDescending(x=>x.Id).Select(x=>(Guid?)x.Id).FirstOrDefaultAsync();return id==null?null:await companies.Status(id.Value);});
admin.MapGet("/company/operations/{id:guid}",async(Guid id,CompanyManagement companies)=>await companies.Status(id));
admin.MapGet("/webhooks/status",async(Configuration config,Digiteal provider)=>
{
    var env=await config.Current();var response=await provider.Request(env,HttpMethod.Get,"webhook");
    if(response.Code!=200)throw new InvalidOperationException("WebhookStatusFailed");
    using var json=JsonDocument.Parse(response.Body);var root=json.RootElement;
    var subscriptions=root.TryGetProperty("webHooks",out var list)&&list.ValueKind==JsonValueKind.Array?list.EnumerateArray().Select(x=>new WebhookSubscription(Digiteal.Text(x,"type"),Digiteal.Text(x,"url"))).ToArray():[];
    return new WebhookStatus(env,Digiteal.Text(root,"login"),subscriptions);
});
admin.MapPost("/digiteal/test-access",async(Digiteal provider,OperationalLogs logs,HttpContext http)=>
{
    var result=await provider.CheckTestAccess(http.RequestAborted);
    logs.Write(result.Outcome=="DigitealTestAccepted"?"Information":"Warning","Digiteal",result.Outcome,result.HttpStatus is int code?$"Test credential check; HTTP {code}":"Test credential check",DeliveryEnvironment.Test);
    return result;
});
admin.MapPut("/settings",async(SettingsUpdate update,Configuration config,HttpContext http)=>{await config.Save(update,Actor(http));return new Peppol.Contracts.ActionResult("Settings saved.");});
admin.MapGet("/health",async(Database db,Configuration config)=>
{
    var root=config.ArchiveRoot;var exists=Directory.Exists(root);var free=exists?new DriveInfo(Path.GetPathRoot(root)!).AvailableFreeSpace:0;
    var heartbeat=await config.Get("Worker.LastHeartbeat");DateTimeOffset? last=DateTimeOffset.TryParse(heartbeat,out var parsed)?parsed:null;
    return new HealthView(await db.Database.CanConnectAsync(),exists,await db.Jobs.CountAsync(x=>x.State=="Ready"||x.State=="Running"),await db.Jobs.CountAsync(x=>x.State=="Failed"),await db.Inbox.Select(x=>(DateTimeOffset?)x.ReceivedUtc).MaxAsync(),free,"PHIVE: see validation reports for the pinned rule version",last,last>DateTimeOffset.UtcNow.AddMinutes(-5));
});
admin.MapGet("/jobs",async(Database db)=>await db.Jobs.Where(x=>x.State=="Failed"||x.State=="Ready").OrderBy(x=>x.AvailableUtc).Take(100).Select(x=>new{x.Id,x.Environment,x.Kind,x.State,x.Failures,x.Error}).ToListAsync());
admin.MapPost("/jobs/{id:guid}/retry",async(Guid id,Database db,Configuration config,HttpContext http)=>{var env=await config.Current();var job=await db.Jobs.SingleAsync(x=>x.Id==id&&x.Environment==env);if(job.State!="Failed")throw new InvalidOperationException("Only failed jobs can be retried here.");if(job.Kind=="Validate"){var document=await db.Documents.SingleAsync(d=>d.Id==job.ReferenceId&&d.Environment==job.Environment);if(document.State==DocumentState.Deleted)throw new InvalidOperationException("DeleteDraftBlocked");if(document.State==DocumentState.NeedsAttention)document.State=DocumentState.Imported;}job.State="Ready";job.Failures=0;job.AvailableUtc=DateTimeOffset.UtcNow;db.Audit(null,Actor(http),"Job retry approved",id.ToString(),job.Environment);await db.SaveChangesAsync();return new Peppol.Contracts.ActionResult("Retry queued.");});
admin.MapPost("/documents/{id:guid}/allow-resend",async(Guid id,ResendApproval approval,Database db,Configuration config,Documents docs,HttpContext http)=>
{
    var d=await Load(id,db,config);if(d.State is not(DocumentState.OutcomeUnknown or DocumentState.Rejected)||!approval.Confirmed||string.IsNullOrWhiteSpace(approval.Reason))throw new InvalidOperationException("An administrator must confirm a reason after checking the provider and archive for an existing delivery.");
    var attempts=await db.Attempts.Where(x=>x.DocumentId==id&&x.ActiveKey!=null).ToListAsync();foreach(var a in attempts)a.ActiveKey=null;
    d.State=DocumentState.Invalid;db.Audit(d,Actor(http),"Resend unlocked after review",approval.Reason);await db.SaveChangesAsync();await docs.Revalidate(d,Actor(http));return new Peppol.Contracts.ActionResult("Revalidation queued. Review and approve a new send afterwards.");
});
admin.MapPost("/webhooks/configure",async(WebhookApproval approval,Configuration config,Digiteal provider,Database db,HttpContext http)=>
{
    if(!approval.Confirmed)throw new InvalidOperationException("Confirm replacing the provider webhook configuration.");var env=await config.Current();if(approval.Environment!=null&&approval.Environment!=env)throw new InvalidOperationException("EnvironmentChanged");var address=await config.Get("Webhook.PublicBaseUrl");
    if(!Uri.TryCreate(address,UriKind.Absolute,out var uri)||uri.Scheme!="https"||uri.UserInfo.Length>0)throw new InvalidOperationException("Configure a public HTTPS webhook base URL.");
    if(uri.AbsolutePath.Trim('/')!=""||uri.Query.Length>0||uri.Fragment.Length>0)throw new InvalidOperationException("WebhookBaseUrlInvalid");
    var login=await config.Get($"{env}.WebhookUsername");var password=await config.Get($"{env}.WebhookPassword");if(login.Length==0||password.Length<20)throw new InvalidOperationException("Set webhook credentials with a password of at least 20 characters.");
    var types=new[]{"PEPPOL_DOCUMENT_RECEIVED","PEPPOL_SEND_PROCESSING_OUTCOME","PEPPOL_TRANSPORT_ACK_RECEIVED","PEPPOL_MLR_RECEIVED","PEPPOL_INVOICE_RESPONSE_RECEIVED","PEPPOL_FUTURE_VALIDATION_FAILED"};
    using var content=new StringContent(JsonSerializer.Serialize(new{login,password,webHooks=types.Select(type=>new{type,url=address.TrimEnd('/')+"/webhooks/"+env.ToString().ToLowerInvariant()})}),Encoding.UTF8,"application/json");
    var result=await provider.Request(env,HttpMethod.Post,"webhook/configuration",content);db.Audit(null,Actor(http),"Webhook configuration requested",$"HTTP {result.Code}; {string.Join(",",types)}",env);await db.SaveChangesAsync();if(result.Code!=200)throw new InvalidOperationException("Digiteal did not accept the webhook configuration. Check your integrator rights.");return new Peppol.Contracts.ActionResult("Webhook subscriptions configured. Verify reception with a test document.");
});

app.MapPost("/webhooks/{environment}",async(string environment,HttpRequest request,Configuration config,Database db,Archive archive)=>
{
    if(environment is not("test" or "live"))return Results.NotFound();var env=environment=="test"?DeliveryEnvironment.Test:DeliveryEnvironment.Live;await config.EnsureEnvironment(env);
    var login=await config.Get($"{env}.WebhookUsername");var password=await config.Get($"{env}.WebhookPassword");
    if(login.Length==0||password.Length<20)return Results.StatusCode(503);
    var expected=Encoding.UTF8.GetBytes("Basic "+Convert.ToBase64String(Encoding.UTF8.GetBytes(login+":"+password)));var supplied=Encoding.UTF8.GetBytes(request.Headers.Authorization.ToString());
    if(!CryptographicOperations.FixedTimeEquals(expected,supplied))return Results.Unauthorized();
    request.EnableBuffering(64*1024,60_000_000);using var memory=new MemoryStream();await request.Body.CopyToAsync(memory);var raw=memory.ToArray();request.Body.Position=0;
    string payload;
    if(request.HasFormContentType)
    {
        var form=await request.ReadFormAsync();var fields=new SortedDictionary<string,object?>(StringComparer.Ordinal);
        foreach(var pair in form)
        {
            if(pair.Value.Count!=1)throw new InvalidDataException("Duplicate webhook field.");
            var value=pair.Value.ToString();if(value.TrimStart().StartsWith('{')){using var nested=JsonDocument.Parse(value);if(pair.Key is "notification" or "payload" or "metadata")foreach(var property in nested.RootElement.EnumerateObject())fields[property.Name]=property.Value.Clone();else fields[pair.Key]=nested.RootElement.Clone();}else fields[pair.Key]=value;
        }
        foreach(var file in form.Files){using var bytes=new MemoryStream();await file.CopyToAsync(bytes);fields["peppolFileContent"]=Convert.ToBase64String(bytes.ToArray());}
        payload=JsonSerializer.Serialize(fields);
    }
    else{using var parsed=JsonDocument.Parse(raw);payload=Canonical(parsed.RootElement);}
    using(var parsed=JsonDocument.Parse(payload))if(Digiteal.Text(parsed.RootElement,"changeType").Length==0)throw new InvalidDataException("Missing webhook changeType.");
    var hash=Archive.Hash(Encoding.UTF8.GetBytes(payload));if(await db.Inbox.AnyAsync(x=>x.Environment==env&&x.Hash==hash))return Results.Ok();
    var inbox=new InboxMessage{Environment=env,Hash=hash,Payload=payload,ContentType=request.ContentType??"",RawKey=await archive.PutRaw(env,Guid.NewGuid(),raw,"webhook")};db.Inbox.Add(inbox);db.Jobs.Add(new WorkItem{Environment=env,Kind="Webhook",ReferenceId=inbox.Id});
    try{await db.SaveChangesAsync();}catch(DbUpdateException){db.ChangeTracker.Clear();if(!await db.Inbox.AnyAsync(x=>x.Environment==env&&x.Hash==hash))throw;}return Results.Ok();
}).AllowAnonymous().DisableAntiforgery();
await app.RunAsync();

static Microsoft.Data.SqlClient.SqlException? SqlFailure(Exception ex){for(Exception? current=ex;current!=null;current=current.InnerException)if(current is Microsoft.Data.SqlClient.SqlException sql)return sql;return null;}
static string Actor(HttpContext context)=>context.User.Identity?.Name??"unknown";
static async Task<StoredDocument> Load(Guid id,Database db,Configuration config){var env=await config.Current();return await db.Documents.SingleOrDefaultAsync(x=>x.Id==id&&x.Environment==env&&x.State!=DocumentState.Deleted)??throw new KeyNotFoundException("Document not found in the selected environment.");}
static string Canonical(JsonElement root)=>root.ValueKind switch{JsonValueKind.Object=>"{"+string.Join(",",root.EnumerateObject().OrderBy(x=>x.Name,StringComparer.Ordinal).Select(x=>JsonSerializer.Serialize(x.Name)+":"+Canonical(x.Value)))+"}",JsonValueKind.Array=>"["+string.Join(",",root.EnumerateArray().Select(Canonical))+"]",_=>root.GetRawText()};
public sealed record CompanyRole(bool AdminOnly):IAuthorizationRequirement;
public partial class Program {}
public sealed class CompanyRoleHandler(Configuration config):AuthorizationHandler<CompanyRole>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context,CompanyRole requirement)
    {
        var admin=await config.Get("Access.AdminGroup");var user=await config.Get("Access.UserGroup");
        if((admin.Length>0&&context.User.IsInRole(admin))||(!requirement.AdminOnly&&user.Length>0&&context.User.IsInRole(user)))context.Succeed(requirement);
    }
}
