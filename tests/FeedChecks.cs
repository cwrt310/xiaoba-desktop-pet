using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using XiaobaDesktop;

internal static class FeedChecks
{
    private const string Exe = "Windows/XiaobaDesktop.exe";
    private const string Root = "https://github.com/cwrt310/xiaoba-desktop-pet/releases/download/";

    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException("Update feed: " + label);
    }

    private static void Reject(Action action, string label)
    {
        try { action(); }
        catch (InvalidDataException) { return; }
        throw new InvalidOperationException("Update feed accepted " + label);
    }

    private static string Hash(byte[] bytes)
    {
        using (var sha = SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
    }

    private static string Metadata(string version, string hash, int size, bool duplicate = false)
    {
        string tag = "v" + version;
        string name = "Xiaoba-" + tag + "-Windows-Codex.zip";
        var asset = new {
            name, browser_download_url = Root + tag + "/" + name,
            digest = "sha256:" + hash, size, state = "uploaded"
        };
        var assets = new List<object> { new { name = "Xiaoba-Windows-Codex.zip" }, asset };
        if (duplicate) assets.Add(asset);
        return new JavaScriptSerializer().Serialize(new { tag_name = tag, draft = false, prerelease = false, assets });
    }

    private static UpdateRelease Parse(string json, string current, string display = null)
    {
        return UpdateFeed.Parse(Encoding.UTF8.GetBytes(json), Version.Parse(current), display);
    }

    private static void CheckFeed()
    {
        string hash = new string('c', 64);
        string data = Metadata("1.10.0", hash, 123);
        var update = Parse(data, "1.9.99.0");
        Check(update.Version == new Version(1, 10, 0) && update.Digest == hash && update.Size == 123,
            "numeric comparison and exact versioned asset");
        Check(Parse(data, "1.10.0") == null && Parse(data, "1.10.0.0") == null, "equal version");
        Check(Parse(data, "2.0.0") == null, "downgrade");
        const string preview = "2.0.0-preview.1";
        string stable = Metadata("2.0.0", hash, 123);
        Check(Parse(stable, "2.0.0", preview) != null && Parse(stable, "2.0.0.0", preview) != null,
            "preview can take the corresponding stable release");
        Check(Parse(data, "2.0.0", preview) == null, "preview cannot downgrade");
        foreach (string display in new[] { "2.0.0", "2.0.0.0", "2.0.0-preview.0", "2.0.0-preview.01",
            "2.0.0-preview.1\n", "2.0.0-beta.1", "2.0.1-preview.1" })
            Check(Parse(stable, "2.0.0", display) == null, "no same-version reinstall for " + display);
        Reject(() => Parse(stable.Replace("prerelease\":false", "prerelease\":true"), "2.0.0", preview),
            "prerelease flag on same-number target");
        Reject(() => Parse(Metadata(preview, hash, 123), "2.0.0", preview), "preview tag");
        foreach (string bad in new[] {
            "{", data.Replace("draft\":false", "draft\":true"), data.Replace("prerelease\":false", "prerelease\":true"),
            data.Replace("v1.10.0", "v1.10.0-beta"), data.Replace("v1.10.0", "v1.10.0.0"),
            data.Replace("v1.10.0", "v1.010.0"), data.Replace("uploaded", "open"),
            data.Replace("Xiaoba-v1.10.0-", "Xiaoba-"), data.Replace("github.com", "github.com.example.org"),
            data.Replace("sha256:", "sha1:"), data.Replace("digest", "missing"), data.Replace(hash, hash + "\\n"),
            Metadata("1.10.0", hash, 123, true), Metadata("1.10.0", hash, 0),
            Metadata("1.10.0", hash, UpdateFeed.MaxPackage + 1)
        })
            Reject(() => Parse(bad, "1.0.0"), "invalid release " + bad);

        const string host = "release-assets.githubusercontent.com";
        Check(UpdateFeed.AllowedRedirect(new Uri("https://" + host + "/file?token=x")), "GitHub CDN");
        foreach (string bad in new[] { "http://" + host, "https://" + host + ".example.org",
            "https://user@" + host, "https://" + host + ":8080", "file:///c:/update.zip" })
            Check(!UpdateFeed.AllowedRedirect(new Uri(bad)), "redirect " + bad);
    }

    private static void Add(ZipArchive zip, string name, byte[] bytes)
    {
        using (var output = zip.CreateEntry(name, CompressionLevel.NoCompression).Open())
            output.Write(bytes, 0, bytes.Length);
    }

    private static byte[] Package(string version, byte[] exe, string hash, string extra = null)
    {
        var manifest = new { version, sha256 = new Dictionary<string, string> { { Exe, hash } } };
        using (var buffer = new MemoryStream())
        {
            using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, true))
            {
                Add(zip, Exe, exe);
                Add(zip, "manifest.json", Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(manifest)));
                Add(zip, "Codex/ignored.ps1", new byte[] { 1 });
                if (extra != null) Add(zip, extra, new byte[] { 2 });
            }
            return buffer.ToArray();
        }
    }

    private static UpdateRelease Release(string version, byte[] zip)
    {
        return Parse(Metadata(version, Hash(zip), zip.Length), "0.0.0");
    }

    // Build the opposite channel in the isolated profile so both are tested on every branch.
    private static byte[] Fixture(string directory, string version, bool preview)
    {
        var path = Path.Combine(directory, "XiaobaDesktop.exe");
        var options = new System.CodeDom.Compiler.CompilerParameters { GenerateExecutable = true, OutputAssembly = path };
        using (var compiler = new Microsoft.CSharp.CSharpCodeProvider())
        {
            var result = compiler.CompileAssemblyFromSource(options, "using System.Reflection;\n" +
                "[assembly: AssemblyVersion(\"" + version + ".0\")]\n" +
                "[assembly: AssemblyProduct(\"Xiaoba Desktop Pet\")]\n" +
                (preview ? "[assembly: AssemblyInformationalVersion(\"" + version + "-preview.1\")]\n" : "") +
                "class Fixture { public static void Main() {} }");
            Check(!result.Errors.HasErrors, "compile channel fixture");
        }
        byte[] bytes = File.ReadAllBytes(path);
        File.Delete(path);
        return bytes;
    }

    internal static void Run()
    {
        CheckFeed();
        // The isolated test harness has the same assembly name and version as the production build.
        var harness = Assembly.GetExecutingAssembly();
        string version = harness.GetName().Version.ToString(3);
        string directory = Directory.CreateDirectory(Path.Combine(Profile.Home, "feed")).FullName;
        string stage = Path.Combine(directory, "stage.new");
        bool preview = Program.DisplayVersion != version;
        byte[] running = File.ReadAllBytes(harness.Location);
        byte[] other = Fixture(directory, version, !preview);
        byte[] mislabeled = preview ? running : other;
        byte[] badZip = Package(version, mislabeled, Hash(mislabeled));
        Reject(() => UpdateFeed.Extract(Release(version, badZip), badZip, stage), "preview labeled stable");
        Check(!File.Exists(stage), "preview must not be staged");
        byte[] exe = preview ? other : running;
        string hash = Hash(exe);
        byte[] zip = Package(version, exe, hash);
        var release = Release(version, zip);
        Check(UpdateFeed.Extract(release, zip, stage) == hash && Hash(File.ReadAllBytes(stage)) == hash,
            "verified executable");
        Check(Directory.GetFileSystemEntries(directory).Length == 1, "extract only the desktop program");
        File.WriteAllText(stage, "untouched");
        try { UpdateFeed.Extract(release, zip, stage); Check(false, "existing stage accepted"); }
        catch (IOException) { }
        Check(File.ReadAllText(stage) == "untouched", "never overwrite or delete an existing stage");
        File.Delete(stage);

        // Change only the local file timestamp, preserving an otherwise readable ZIP.
        zip[10] ^= 1;
        Reject(() => UpdateFeed.Extract(release, zip, stage), "corrupt ZIP");
        byte[] dummy = { 1, 2, 3 };
        foreach (byte[] bad in new[] {
            Package("0.0.0", dummy, Hash(dummy)), Package(version, dummy, hash),
            Package(version, dummy, Hash(dummy), Exe), Package(version, dummy, Hash(dummy), "manifest.json"),
            Package(version, dummy, Hash(dummy), @"windows\XiaobaDesktop.exe")
        })
            Reject(() => UpdateFeed.Extract(Release(version, bad), bad, stage), "inconsistent archive");

        string wrong = "65534.1.0";
        byte[] mismatch = Package(wrong, exe, hash);
        Reject(() => UpdateFeed.Extract(Release(wrong, mismatch), mismatch, stage), "mismatched assembly version");
        Check(!File.Exists(stage), "failed verification leaves no executable");
    }
}
