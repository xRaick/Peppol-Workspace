using Microsoft.Win32;
namespace Peppol.Desktop;

public static class LoginDestinationPolicy
{
    public const string PolicyKey=@"SOFTWARE\Policies\PeppolWorkspace";
    public static Uri ApprovedServer(string server)=>Validate(server,MachineOrigins());
    public static Uri Validate(string server,IEnumerable<string> administratorOrigins)
    {
        var candidate=Origin(server);
        var allowed=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var entry in administratorOrigins)
        {
            try{allowed.Add(Origin(entry).AbsoluteUri);}catch(InvalidOperationException){}
        }
        if(!allowed.Contains(candidate.AbsoluteUri))throw new InvalidOperationException(L.Text("ServerNotApproved"));
        return candidate;
    }
    private static Uri Origin(string text)
    {
        if(!Uri.TryCreate(text,UriKind.Absolute,out var uri)||uri.Scheme!="https"||uri.UserInfo.Length!=0||uri.HostNameType!=UriHostNameType.Dns||uri.Host.EndsWith('.')||uri.AbsolutePath!="/"||uri.Query.Length!=0||uri.Fragment.Length!=0)
            throw new InvalidOperationException(L.Text("ServerNotApproved"));
        return new UriBuilder(Uri.UriSchemeHttps,uri.IdnHost,uri.IsDefaultPort?-1:uri.Port){Path="/"}.Uri;
    }
    internal static string DefaultServer()
    {
        foreach (var address in MachineOrigins())
        {
            try { return Origin(address).GetLeftPart(UriPartial.Authority); }
            catch (InvalidOperationException) { }
        }
        return "";
    }
    private static string[] MachineOrigins()
    {
        try
        {
            using var machine=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,RegistryView.Registry64);
            using var key=machine.OpenSubKey(PolicyKey,false);
            return key?.GetValue("AllowedServerOrigins") is string[] origins?origins:[];
        }
        catch(Exception ex)when(ex is System.Security.SecurityException or UnauthorizedAccessException or System.IO.IOException){return [];}
    }
}
