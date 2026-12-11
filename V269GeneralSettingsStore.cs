using System.Text.Json;

namespace GerenciadorAplicativos;

// Preferências locais exclusivamente de apresentação/comportamento da janela.
// Consentimento e registro de inicialização têm suas próprias fontes reais.
internal sealed record V269GeneralOptions(bool Notifications = true, bool MinimizeToTray = true);

internal static class V269GeneralSettingsStore
{
    internal static string PathForUser => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "GerenciadorFinal", "geral-v269.json");

    internal static V269GeneralOptions Read(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            if (stream.Length <= 4096)
                return JsonSerializer.Deserialize<V269GeneralOptions>(stream) ?? new();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or
            JsonException or System.Security.SecurityException) { }
        return new();
    }

    internal static void Write(string path, V269GeneralOptions value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(value));
            File.Move(temporary, path, overwrite: true);
        }
        finally { File.Delete(temporary); }
    }
}
