using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace OmniStats;

internal static class ReleaseUpdater
{
    private const string Root = "https://github.com/hiagopsilva/omniStats/releases";
    private const string Api = "https://api.github.com/repos/hiagopsilva/omniStats/releases?per_page=100";
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };
    static ReleaseUpdater() => Http.DefaultRequestHeaders.UserAgent.ParseAdd("OmniStats-Updater/1.0");
    private sealed record Release(string Tag, Version Core, int Preview, string Download, string Checksum, long Size);
    public static string CurrentVersion => typeof(ReleaseUpdater).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "0.0.0";
    private static (Version Core, int Preview)? Parse(string value)
    {
        var match = Regex.Match(value, @"^v?(\d+\.\d+\.\d+)(?:-preview\.(\d+))?$");
        if (!match.Success || !Version.TryParse(match.Groups[1].Value, out var core)) return null;
        if (!match.Groups[2].Success) return (core, int.MaxValue);
        return int.TryParse(match.Groups[2].Value, out var preview) ? (core, preview) : null;
    }
    private static bool Newer(Release r, (Version Core, int Preview) current) =>
        r.Core > current.Core || (r.Core == current.Core && r.Preview > current.Preview);
    private static async Task<Release?> FindAsync(CancellationToken token)
    {
        using var response = await Http.GetAsync(Api, token);
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token));
        var releases = new List<Release>();
        foreach (var item in doc.RootElement.EnumerateArray())
        {
            if (item.GetProperty("draft").GetBoolean()) continue;
            var tag = item.GetProperty("tag_name").GetString() ?? "";
            var version = Parse(tag);
            if (version is null) continue;
            string? exe = null, sum = null; long size = 0;
            foreach (var asset in item.GetProperty("assets").EnumerateArray())
            {
                var name = asset.GetProperty("name").GetString();
                var url = asset.GetProperty("browser_download_url").GetString();
                if (url != $"{Root}/download/{tag}/{name}") continue;
                if (name == "OmniStats-Setup.exe") { exe = url; size = asset.GetProperty("size").GetInt64(); }
                if (name == "OmniStats-Setup.sha256") sum = url;
            }
            if (exe is not null && sum is not null && size > 0 && size <= 512L * 1024 * 1024)
                releases.Add(new(tag, version.Value.Core, version.Value.Preview, exe, sum, size));
        }
        var current = Parse(CurrentVersion) ?? throw new InvalidOperationException("Versao local invalida.");
        return releases.Where(r => Newer(r, current)).OrderByDescending(r => r.Core).ThenByDescending(r => r.Preview).FirstOrDefault();
    }
    public static async Task<string?> CheckAndDownloadAsync(Action<string> status, CancellationToken token)
    {
        status("Verificando atualizacoes...");
        var release = await FindAsync(token);
        if (release is null)
        {
            MessageBox.Show($"Voce ja possui a versao mais recente disponivel ({CurrentVersion}).", "OmniStats", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return null;
        }
        if (MessageBox.Show($"Nova versao: {release.Tag}\nInstalada: {CurrentVersion}\n\nBaixar e preparar o instalador oficial? ({release.Size / 1048576d:F0} MB)\nO instalador e uma previa sem assinatura digital. O firmware so sera gravado se voce confirmar essa opcao.",
            "OmniStats", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return null;
        status("Baixando atualizacao...");
        var checksum = await Http.GetStringAsync(release.Checksum, token);
        var match = Regex.Match(checksum.Trim(), @"\A([a-fA-F0-9]{64})\s+\*?OmniStats-Setup\.exe\z");
        if (!match.Success) throw new InvalidDataException("Checksum invalido.");
        var dir = Path.Combine(Path.GetTempPath(), "OmniStats", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "OmniStats-Setup.exe");
        try
        {
            using var response = await Http.GetAsync(release.Download, HttpCompletionOption.ResponseHeadersRead, token);
            response.EnsureSuccessStatusCode();
            await using (var input = await response.Content.ReadAsStreamAsync(token))
            await using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                var buffer = new byte[65536]; long total = 0; int count;
                while ((count = await input.ReadAsync(buffer.AsMemory(), token)) > 0)
                {
                    total += count;
                    if (total > release.Size) throw new InvalidDataException("Tamanho do instalador inesperado.");
                    await output.WriteAsync(buffer.AsMemory(0, count), token);
                    status($"Baixando atualizacao... {total * 100 / release.Size}%");
                }
                if (total != release.Size) throw new InvalidDataException("Download incompleto.");
            }
            await using (var file = File.OpenRead(path))
            {
                var actual = Convert.ToHexString(await SHA256.HashDataAsync(file, token));
                if (!actual.Equals(match.Groups[1].Value, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("SHA-256 diferente do publicado. Instalador descartado.");
            }
            // Preserve Windows' Internet-origin warning for the unsigned installer.
            File.WriteAllText(path + ":Zone.Identifier", "[ZoneTransfer]\r\nZoneId=3\r\n");
            if (MessageBox.Show("Download verificado. Encerrar o OmniStats e abrir o instalador agora?", "OmniStats", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                return path;
            Directory.Delete(dir, true);
            return null;
        }
        catch { try { Directory.Delete(dir, true); } catch { } throw; }
    }
    public static void Launch(string path) => Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
}
