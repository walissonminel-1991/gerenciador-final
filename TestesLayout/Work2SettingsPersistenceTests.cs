using GerenciadorAplicativos;

internal static class Work2SettingsPersistenceTests
{
    internal static void Run(Action<bool, string> check)
    {
        string dir = Path.Combine(Path.GetTempPath(), "gf-work2-settings-" + Guid.NewGuid().ToString("N"));
        string path = Path.Combine(dir, "prefs.json");
        try
        {
            check(V269GeneralSettingsStore.Read(path) == new V269GeneralOptions() && !Directory.Exists(dir),
                "Leitura inicial sem interface não grava no disco.");
            foreach (bool notifications in new[] { false, true })
            foreach (bool tray in new[] { false, true })
            {
                var expected = new V269GeneralOptions(notifications, tray);
                V269GeneralSettingsStore.Write(path, expected);
                check(V269GeneralSettingsStore.Read(path) == expected, "Preferências preservadas entre sessões.");
                check(Directory.GetFiles(dir).SequenceEqual(new[] { path }), "Gravação não deixa temporários.");
                byte[] before = File.ReadAllBytes(path);
                check(V269GeneralSettingsStore.Read(path) == expected && File.ReadAllBytes(path).SequenceEqual(before),
                    "Releitura não altera preferências persistidas.");
            }
            foreach (string invalid in new[] { "{", "null", "[]", new string(' ', 4097) })
            {
                File.WriteAllText(path, invalid);
                check(V269GeneralSettingsStore.Read(path) == new V269GeneralOptions(), "Preferência inválida mantém padrão.");
                check(File.ReadAllText(path) == invalid, "Leitura não sobrescreve entrada inválida.");
            }
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }
}
