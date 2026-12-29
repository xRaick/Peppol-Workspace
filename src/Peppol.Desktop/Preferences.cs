using System.IO;
using System.Text.Json;
namespace Peppol.Desktop;

public sealed record Preferences(string Server,string Language,string Appearance="light")
{
    public static string DefaultServer => LoginDestinationPolicy.DefaultServer();
    public static Preferences Default=>new(DefaultServer,"de");
    public static Preferences Parse(string? json)
    {
        if(string.IsNullOrWhiteSpace(json))return Default;
        try
        {
            var values=JsonSerializer.Deserialize<Dictionary<string,string>>(json)??[];
            var server=values.GetValueOrDefault("server",DefaultServer).Trim();
            if(string.IsNullOrWhiteSpace(server)||server.TrimEnd('/').Equals("https://peppol.internal",StringComparison.OrdinalIgnoreCase))server=DefaultServer;
            var language=values.GetValueOrDefault("language","de");if(language is not("de" or "fr" or "en"))language="de";
            var appearance=values.GetValueOrDefault("appearance","light");if(appearance is not("dark" or "light"))appearance="light";
            return new(server,language,appearance);
        }
        catch(JsonException){return Default;}
    }
    public static string FilePath=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PeppolWorkspace","preferences.json");
    public static Preferences Load(){try{return Parse(File.Exists(FilePath)?File.ReadAllText(FilePath):null);}catch(IOException){return Default;}catch(UnauthorizedAccessException){return Default;}}
    public string ToJson()=>JsonSerializer.Serialize(new Dictionary<string,string>{{"server",Server},{"language",Language},{"appearance",Appearance}});
    public void Save(){Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);File.WriteAllText(FilePath,ToJson());}
}
