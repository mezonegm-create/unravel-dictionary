using System.IO.Compression;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Data.Sqlite;

namespace Unravel.Core.Updates;

public sealed class ManifestAsset
{
    [JsonPropertyName("version")] public string Version { get; set; } = "";
    [JsonPropertyName("asset")] public string Asset { get; set; } = "";
    [JsonPropertyName("url")] public string Url { get; set; } = "";
    [JsonPropertyName("size")] public long Size { get; set; }
    [JsonPropertyName("sha256")] public string Sha256 { get; set; } = "";
    [JsonPropertyName("notes")] public string? Notes { get; set; }
    [JsonPropertyName("schema")] public int Schema { get; set; }
    [JsonPropertyName("headwords")] public int Headwords { get; set; }
    [JsonPropertyName("added_headwords")] public int AddedHeadwords { get; set; }
}

public sealed class UpdateManifest
{
    [JsonPropertyName("manifest_version")] public int ManifestVersion { get; set; } = 1;
    [JsonPropertyName("product")] public string Product { get; set; } = "";
    [JsonPropertyName("published_utc")] public string PublishedUtc { get; set; } = "";
    [JsonPropertyName("release_url")] public string ReleaseUrl { get; set; } = "";
    [JsonPropertyName("app")] public ManifestAsset? App { get; set; }
    [JsonPropertyName("database")] public ManifestAsset? Database { get; set; }

    public static UpdateManifest Parse(byte[] json)
    {
        var m = JsonSerializer.Deserialize<UpdateManifest>(json) ?? throw new InvalidDataException("Empty update manifest.");
        m.Validate();
        return m;
    }

    public void Validate()
    {
        if (Product != "Unravel") throw new InvalidDataException("The update manifest is not for Unravel.");
        if (ManifestVersion != 1) throw new InvalidDataException($"Unsupported manifest version {ManifestVersion}.");
        foreach (var a in new[] { App, Database })
        {
            if (a == null) continue;
            if (!System.Version.TryParse(a.Version, out _)) throw new InvalidDataException($"Invalid version '{a.Version}'.");
            if (!Uri.TryCreate(a.Url, UriKind.Absolute, out var u) || u.Scheme != Uri.UriSchemeHttps)
                throw new InvalidDataException("Update URLs must use HTTPS.");
            if (!UpdateService.AllowedHosts.Contains(u.Host))
                throw new InvalidDataException($"Update host '{u.Host}' is not trusted.");
            if (a.Sha256.Length != 64 || !a.Sha256.All(Uri.IsHexDigit)) throw new InvalidDataException("Invalid SHA-256 checksum.");
            if (a.Size <= 0) throw new InvalidDataException("Invalid update size.");
        }
    }
}

public sealed class UpdateCheckResult
{
    public UpdateManifest? Manifest { get; init; }
    public Version CurrentApp { get; init; } = new(1, 0, 0);
    public Version? CurrentDb { get; init; }
    public bool AppUpdateAvailable => Manifest?.App != null && Version.Parse(Manifest.App.Version) > CurrentApp;
    public bool DbUpdateAvailable => Manifest?.Database != null && (CurrentDb == null || Version.Parse(Manifest.Database.Version) > CurrentDb)
                                     && Manifest.Database.Schema <= Data.DictionaryDatabase.SupportedSchemaVersion;
    public bool SignatureVerified { get; init; }
}

/// <summary>
/// Optional updates from GitHub Releases. The release contains <c>unravel-update-manifest.json</c>
/// and its ECDSA P-256 signature (<c>.sig</c>); every downloaded file is checked against the
/// SHA-256 in the signed manifest before it is used.
/// </summary>
public sealed class UpdateService
{
    public const string Repository = "mezonegm-create/unravel-dictionary";
    public const string ManifestName = "unravel-update-manifest.json";
    public static readonly HashSet<string> AllowedHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "github.com", "objects.githubusercontent.com", "release-assets.githubusercontent.com", "api.github.com",
    };

    /// <summary>Public key (SubjectPublicKeyInfo, base64) matching the maintainer's offline signing key.</summary>
    public const string ManifestPublicKey = ManifestKey.PublicKey;

    private readonly HttpClient _http;
    private readonly string? _publicKey;

    public UpdateService(HttpClient? http = null, string? publicKey = ManifestPublicKey)
    {
        _http = http ?? new HttpClient { Timeout = TimeSpan.FromMinutes(30) };
        _http.DefaultRequestHeaders.UserAgent.Clear();
        _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Unravel-Dictionary", "1.0"));
        _publicKey = publicKey;
    }

    public static bool VerifySignature(byte[] manifest, byte[] signature, string publicKeyBase64)
    {
        if (string.IsNullOrWhiteSpace(publicKeyBase64)) return false;
        using var ecdsa = ECDsa.Create();
        ecdsa.ImportSubjectPublicKeyInfo(Convert.FromBase64String(publicKeyBase64), out _);
        var sig = TryBase64(signature) ?? signature;
        return ecdsa.VerifyData(manifest, sig, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence)
               || ecdsa.VerifyData(manifest, sig, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
    }

    private static byte[]? TryBase64(byte[] data)
    {
        try { return Convert.FromBase64String(Encoding.ASCII.GetString(data).Trim()); }
        catch (FormatException) { return null; }
    }

    /// <summary>Reads the latest release, downloads and verifies the manifest.</summary>
    public async Task<UpdateCheckResult> CheckAsync(Version currentApp, Version? currentDb, CancellationToken ct = default)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{Repository}/releases/latest");
        req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        using var resp = await _http.SendAsync(req, ct).ConfigureAwait(false);
        if ((int)resp.StatusCode == 404) throw new InvalidOperationException("No published release was found on GitHub yet.");
        resp.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await resp.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false));
        string? manifestUrl = null, sigUrl = null;
        foreach (var a in doc.RootElement.GetProperty("assets").EnumerateArray())
        {
            var name = a.GetProperty("name").GetString();
            var url = a.GetProperty("browser_download_url").GetString();
            if (name == ManifestName) manifestUrl = url;
            if (name == ManifestName + ".sig") sigUrl = url;
        }
        if (manifestUrl == null) throw new InvalidDataException("The latest release does not contain an update manifest.");
        var manifestBytes = await _http.GetByteArrayAsync(manifestUrl, ct).ConfigureAwait(false);
        bool verified = false;
        if (_publicKey != null && _publicKey.Length > 0)
        {
            if (sigUrl == null) throw new InvalidDataException("The update manifest is not signed.");
            var sig = await _http.GetByteArrayAsync(sigUrl, ct).ConfigureAwait(false);
            if (!VerifySignature(manifestBytes, sig, _publicKey))
                throw new InvalidDataException("The update manifest signature is invalid. The update was rejected.");
            verified = true;
        }
        var manifest = UpdateManifest.Parse(manifestBytes);
        return new UpdateCheckResult { Manifest = manifest, CurrentApp = currentApp, CurrentDb = currentDb, SignatureVerified = verified };
    }

    /// <summary>Downloads to a temporary file and verifies size and SHA-256 before returning its path.</summary>
    public async Task<string> DownloadVerifiedAsync(ManifestAsset asset, string directory, IProgress<double>? progress = null, CancellationToken ct = default)
    {
        Directory.CreateDirectory(directory);
        var final = Path.Combine(directory, Path.GetFileName(asset.Asset));
        var part = final + ".part";
        using (var resp = await _http.GetAsync(asset.Url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false))
        {
            resp.EnsureSuccessStatusCode();
            await using var src = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            await using var dst = File.Create(part);
            var buf = new byte[1 << 16];
            long total = 0;
            int n;
            while ((n = await src.ReadAsync(buf, ct).ConfigureAwait(false)) > 0)
            {
                await dst.WriteAsync(buf.AsMemory(0, n), ct).ConfigureAwait(false);
                total += n;
                progress?.Report(asset.Size > 0 ? Math.Min(1.0, (double)total / asset.Size) : 0);
                if (total > asset.Size + 1024) throw new InvalidDataException("The download is larger than announced and was rejected.");
            }
        }
        VerifyFile(part, asset.Size, asset.Sha256);
        if (File.Exists(final)) File.Delete(final);
        File.Move(part, final);
        return final;
    }

    public static void VerifyFile(string path, long size, string sha256)
    {
        var info = new FileInfo(path);
        if (info.Length != size)
        {
            File.Delete(path);
            throw new InvalidDataException($"Downloaded size {info.Length:N0} does not match the expected {size:N0} bytes. The file was deleted.");
        }
        var actual = Sha256Of(path);
        if (!actual.Equals(sha256, StringComparison.OrdinalIgnoreCase))
        {
            File.Delete(path);
            throw new InvalidDataException("Checksum mismatch: the downloaded file is corrupted or was tampered with. It was deleted.");
        }
    }

    public static string Sha256Of(string path)
    {
        using var fs = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(fs)).ToLowerInvariant();
    }
}

/// <summary>Validates and atomically installs a new dictionary database with rollback.</summary>
public static class DatabaseInstaller
{
    public const string DbFileName = "unravel-dictionary.db";

    /// <summary>Cheap check used at start-up: returns the database version or null if the file is unusable.</summary>
    public static string? ReadVersion(string dbPath)
    {
        try
        {
            using var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = dbPath, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
            c.Open();
            using var cmd = c.CreateCommand();
            cmd.CommandText = "SELECT value FROM meta WHERE key='db_version'";
            return cmd.ExecuteScalar() as string;
        }
        catch { return null; }
    }

    public static (bool Ok, string Message, int Headwords, string Version) Validate(string dbPath)
    {
        try
        {
            using var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = dbPath, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
            c.Open();
            using var cmd = c.CreateCommand();
            cmd.CommandText = "PRAGMA quick_check";
            if ((string?)cmd.ExecuteScalar() != "ok") return (false, "Database integrity check failed.", 0, "");
            cmd.CommandText = "SELECT value FROM meta WHERE key='schema_version'";
            if (!int.TryParse(cmd.ExecuteScalar() as string, out var schema)) return (false, "Missing schema version.", 0, "");
            if (schema > Data.DictionaryDatabase.SupportedSchemaVersion) return (false, $"Schema {schema} needs a newer Unravel.", 0, "");
            cmd.CommandText = "SELECT value FROM meta WHERE key='db_version'";
            var ver = cmd.ExecuteScalar() as string ?? "";
            cmd.CommandText = "SELECT COUNT(*) FROM entries";
            var n = Convert.ToInt32(cmd.ExecuteScalar());
            cmd.CommandText = "SELECT COUNT(*) FROM forms";
            cmd.ExecuteScalar();
            cmd.CommandText = "SELECT data FROM entries ORDER BY id LIMIT 1";
            if (cmd.ExecuteScalar() is byte[] blob) Data.DictionaryDatabase.Decode(blob);
            if (n <= 0) return (false, "The database contains no entries.", 0, ver);
            return (true, "OK", n, ver);
        }
        catch (Exception ex)
        {
            return (false, "The database could not be opened: " + ex.Message, 0, "");
        }
    }

    /// <summary>Extracts (if zipped), validates and installs the database into <paramref name="targetDirectory"/>.
    /// The previous database is kept as a .bak file and restored if anything fails.</summary>
    public static string Install(string downloaded, string targetDirectory)
    {
        Directory.CreateDirectory(targetDirectory);
        var target = Path.Combine(targetDirectory, DbFileName);
        var staged = Path.Combine(targetDirectory, DbFileName + ".new");
        var backup = Path.Combine(targetDirectory, DbFileName + ".bak");
        if (File.Exists(staged)) File.Delete(staged);
        if (downloaded.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            using var zip = ZipFile.OpenRead(downloaded);
            var entry = zip.Entries.FirstOrDefault(e => e.Name.EndsWith(".db", StringComparison.OrdinalIgnoreCase))
                        ?? throw new InvalidDataException("The update package does not contain a database.");
            entry.ExtractToFile(staged, true);
        }
        else File.Copy(downloaded, staged, true);

        var (ok, msg, _, _) = Validate(staged);
        if (!ok)
        {
            File.Delete(staged);
            throw new InvalidDataException("The new dictionary was rejected: " + msg);
        }
        // A search that is still running can hold the old file open for a moment, so try a few times.
        // If it still cannot be replaced, remove the staged copy so no stray ".new" file is left behind.
        for (int attempt = 1; ; attempt++)
        {
            Data.DictionaryDatabase.ReleaseFileHandles();
            try
            {
                if (File.Exists(target)) File.Replace(staged, target, backup, ignoreMetadataErrors: true);
                else File.Move(staged, target);
                break;
            }
            catch (IOException) when (attempt < 10)
            {
                Thread.Sleep(300);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                try { if (File.Exists(staged)) File.Delete(staged); } catch { }
                throw new IOException("The dictionary is in use and could not be replaced. Close other Unravel windows and try again. Nothing was changed.", ex);
            }
        }

        var (ok2, msg2, _, _) = Validate(target);
        if (!ok2)
        {
            if (!Rollback(targetDirectory)) { try { File.Delete(target); } catch { } }
            throw new InvalidDataException("The installed dictionary failed verification and the previous version was restored: " + msg2);
        }
        return target;
    }

    /// <summary>Restores the previous database (.bak) and uses up that backup, so undoing again goes back
    /// to the dictionary that came with the app. Returns false when no backup exists.</summary>
    public static bool Rollback(string targetDirectory)
    {
        var target = Path.Combine(targetDirectory, DbFileName);
        var backup = Path.Combine(targetDirectory, DbFileName + ".bak");
        if (!File.Exists(backup)) return false;
        Data.DictionaryDatabase.ReleaseFileHandles();
        File.Move(backup, target, overwrite: true);
        return true;
    }
}
