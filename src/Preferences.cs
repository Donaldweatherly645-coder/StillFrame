using System.Text.Json;
namespace StillFrame;

internal sealed record Options(string Source, string Parent, int Step, bool Seconds, bool Png);
internal sealed record Recording(string Path, int Width, int Height, double Rate, double Duration, double Frames)
{
    public long Estimate(int interval, bool seconds) =>
        (long)Math.Ceiling((seconds ? Duration : Frames) / interval);
}

internal sealed record Preferences(int Step, bool Seconds, bool Png)
{
    internal static string SettingsPath {get;set;} = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AnimalsOnceWeWere", "StillFrame", "gui-1.2.json");

    public static Preferences Read()
    {
        try
        {
            if (JsonSerializer.Deserialize<Preferences>(File.ReadAllText(SettingsPath)) is {Step: >=1 and <=99999} p)
                return p;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
        return new(5,true,false);
    }
    public bool Save()
    {
        string tmp = SettingsPath + "." + Guid.NewGuid().ToString("N");
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
            File.WriteAllText(tmp, JsonSerializer.Serialize(this));
            File.Move(tmp, SettingsPath, true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }
}
