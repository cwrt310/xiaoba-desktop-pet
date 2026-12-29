using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Cache;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace XiaobaDesktop
{
    internal sealed class UpdateRelease
    {
        internal readonly Version Version;
        internal readonly string Digest;
        internal readonly int Size;

        internal UpdateRelease(Version version, string digest, int size)
        {
            if (version == null || version.Build < 0 || version.Revision != -1 ||
                version.Major > 65534 || version.Minor > 65534 || version.Build > 65534 ||
                size <= 0 || size > UpdateFeed.MaxPackage || !Regex.IsMatch(digest ?? "", @"\A[0-9a-fA-F]{64}\z"))
                throw new InvalidDataException("更新包信息不完整。");
            Version = version;
            Digest = digest.ToLowerInvariant();
            Size = size;
        }
    }

    internal static class UpdateFeed
    {
        private const string Repo = "cwrt310/xiaoba-desktop-pet";
        private const string Latest = "https://api.github.com/repos/" + Repo + "/releases/latest";
        private const string Exe = "Windows/XiaobaDesktop.exe";
        private const int MaxMetadata = 512 * 1024;
        internal const int MaxPackage = 64 * 1024 * 1024;

        private static string ArchiveName(Version version)
        {
            return "Xiaoba-v" + version + "-Windows-Codex.zip";
        }

        // Never follow an asset URL from the feed or the moving /latest/download alias.
        private static string ArchiveUrl(Version version)
        {
            return "https://github.com/" + Repo + "/releases/download/v" + version + "/" + ArchiveName(version);
        }

        internal static bool CanUpgrade(Version current, string displayVersion, Version target)
        {
            if (current == null || target == null || current.Build < 0 || target.Build < 0 || target.Revision > 0)
                return false;
            // The feed has three fields, while the CLR appends a zero revision.
            if (target.ToString(3) != current.ToString(3)) return target > current;
            return current.Revision <= 0 && Regex.IsMatch(displayVersion ?? "",
                @"\A" + Regex.Escape(current.ToString(3)) + @"-preview\.[1-9][0-9]*\z");
        }

        internal static bool StableBinary(AssemblyName name, FileVersionInfo info)
        {
            // With no informational version, csc uses the four-part file version.
            return name.Name == "XiaobaDesktop" && info.ProductName == "Xiaoba Desktop Pet" &&
                name.Version.Revision == 0 && info.FileVersion == name.Version.ToString() &&
                (info.ProductVersion == info.FileVersion || info.ProductVersion == name.Version.ToString(3));
        }

        internal static UpdateRelease Check(Version current, string displayVersion)
        {
            return Parse(Fetch(Latest, 0, null), current, displayVersion);
        }

        internal static string Download(UpdateRelease release, string stageExe, Action<int> progress)
        {
            byte[] zip = Fetch(ArchiveUrl(release.Version), release.Size, progress);
            string hash = Extract(release, zip, stageExe);
            if (progress != null) progress(100);
            return hash;
        }

        private static Dictionary<string, object> Json(byte[] bytes)
        {
            if (bytes.Length > MaxMetadata) throw new InvalidDataException("更新信息过大。");
            try
            {
                var json = new UTF8Encoding(false, true).GetString(bytes);
                var result = new JavaScriptSerializer { RecursionLimit = 20 }.DeserializeObject(json)
                    as Dictionary<string, object>;
                if (result != null) return result;
            }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
            catch (InvalidCastException) { }
            catch (FormatException) { }
            catch (OverflowException) { }
            throw new InvalidDataException("无法读取更新信息。");
        }

        private static T Field<T>(Dictionary<string, object> fields, string key)
        {
            object value;
            if (fields == null || !fields.TryGetValue(key, out value) || !(value is T))
                throw new InvalidDataException("更新信息缺失或格式错误。");
            return (T)value;
        }

        internal static UpdateRelease Parse(byte[] bytes, Version current, string displayVersion = null)
        {
            if (current == null) throw new ArgumentNullException("current");
            var data = Json(bytes);
            string tag = Field<string>(data, "tag_name");
            Version version;
            if (Field<bool>(data, "draft") || Field<bool>(data, "prerelease") || tag.Length < 6 ||
                !Version.TryParse(tag.Substring(1), out version) || version.Build < 0 ||
                version.Revision != -1 || tag != "v" + version)
                throw new InvalidDataException("未找到有效的正式版本。");
            if (!CanUpgrade(current, displayVersion, version)) return null;

            UpdateRelease release = null;
            foreach (object item in Field<object[]>(data, "assets"))
            {
                var asset = item as Dictionary<string, object>;
                if (Field<string>(asset, "name") != ArchiveName(version)) continue;
                string digest = Field<string>(asset, "digest");
                if (release != null || Field<string>(asset, "state") != "uploaded" ||
                    Field<string>(asset, "browser_download_url") != ArchiveUrl(version) ||
                    !digest.StartsWith("sha256:", StringComparison.Ordinal))
                    throw new InvalidDataException("更新包来源或校验信息异常。");
                release = new UpdateRelease(version, digest.Substring(7), Field<int>(asset, "size"));
            }
            if (release == null) throw new InvalidDataException("未找到对应版本的 Windows 更新包。");
            return release;
        }

        internal static bool AllowedRedirect(Uri uri)
        {
            return uri != null && uri.IsAbsoluteUri && uri.Scheme == Uri.UriSchemeHttps &&
                uri.IsDefaultPort && uri.UserInfo.Length == 0 && uri.Host == "release-assets.githubusercontent.com";
        }

        private static byte[] Fetch(string url, int expected, Action<int> progress)
        {
            // The standalone Framework compiler can default to legacy TLS versions.
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            var elapsed = Stopwatch.StartNew();
            var uri = new Uri(url);
            for (int redirects = 0; ; redirects++)
            {
                var request = (HttpWebRequest)WebRequest.Create(uri);
                request.UserAgent = "XiaobaDesktop-Updater";
                request.Accept = expected == 0 ? "application/vnd.github+json" : "application/octet-stream";
                request.CachePolicy = new RequestCachePolicy(RequestCacheLevel.NoCacheNoStore);
                request.AllowAutoRedirect = false;
                request.Timeout = request.ReadWriteTimeout = 15000;
                HttpWebResponse response;
                try { response = (HttpWebResponse)request.GetResponse(); }
                catch (WebException ex)
                {
                    if (ex.Response != null) ex.Response.Close();
                    throw;
                }
                using (response)
                {
                    int code = (int)response.StatusCode;
                    if (code == 301 || code == 302 || code == 303 || code == 307 || code == 308)
                    {
                        if (expected == 0 || redirects >= 2 ||
                            !Uri.TryCreate(response.Headers["Location"], UriKind.Absolute, out uri) || !AllowedRedirect(uri))
                            throw new InvalidDataException("更新地址发生异常跳转。");
                        continue;
                    }
                    int limit = expected == 0 ? MaxMetadata : expected;
                    if (code != 200 || response.ContentLength > limit ||
                        (expected != 0 && response.ContentLength >= 0 && response.ContentLength != expected))
                        throw new InvalidDataException("更新响应或文件大小异常。");
                    using (var input = response.GetResponseStream())
                    {
                        var bytes = new byte[limit];
                        int total = 0, reported = -1;
                        while (total < limit)
                        {
                            if (elapsed.Elapsed.TotalSeconds > (expected == 0 ? 30 : 300))
                                throw new TimeoutException("下载更新超时。");
                            int count = input.Read(bytes, total, Math.Min(65536, limit - total));
                            if (count == 0) break;
                            total += count;
                            int percent = (int)(99L * total / limit);
                            if (progress != null && percent != reported) progress(reported = percent);
                        }
                        if ((expected != 0 && total != expected) || (total == limit && input.ReadByte() != -1))
                            throw new InvalidDataException("更新数据长度不符。");
                        if (total != limit) Array.Resize(ref bytes, total);
                        return bytes;
                    }
                }
            }
        }

        private static ZipArchiveEntry Member(ZipArchive zip, string name, int limit)
        {
            ZipArchiveEntry match = null;
            foreach (var entry in zip.Entries)
            {
                if (!String.Equals(entry.FullName.Replace('\\', '/'), name, StringComparison.OrdinalIgnoreCase)) continue;
                if (match != null || entry.FullName != name || entry.Length <= 0 || entry.Length > limit)
                    throw new InvalidDataException("更新包中的文件重复或无效。");
                match = entry;
            }
            if (match == null) throw new InvalidDataException("更新包缺少必要文件。");
            return match;
        }

        // Also bound actual output. A ZIP's advertised uncompressed length is not a read limit.
        private static void Copy(ZipArchiveEntry entry, Stream target)
        {
            using (var input = entry.Open())
            {
                byte[] buffer = new byte[65536];
                int count, total = 0;
                while ((count = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    total += count;
                    if (total > entry.Length) throw new InvalidDataException("解压后文件过大。");
                    target.Write(buffer, 0, count);
                }
                if (total != entry.Length) throw new InvalidDataException("解压后文件不完整。");
            }
        }

        internal static string Hash(Stream stream)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }

        internal static string Extract(UpdateRelease release, byte[] archive, string stageExe)
        {
            using (var input = new MemoryStream(archive, false))
            {
                if (archive.Length != release.Size || Hash(input) != release.Digest)
                    throw new InvalidDataException("更新包 SHA-256 校验失败。");
                input.Position = 0;
                using (var zip = new ZipArchive(input, ZipArchiveMode.Read))
                using (var manifest = new MemoryStream())
                {
                    Copy(Member(zip, "manifest.json", 65536), manifest);
                    var fields = Json(manifest.ToArray());
                    if (Field<string>(fields, "version") != release.Version.ToString())
                        throw new InvalidDataException("更新清单版本不符。");
                    var hashes = Field<Dictionary<string, object>>(fields, "sha256");
                    string expected = Field<string>(hashes, Exe);
                    var exe = Member(zip, Exe, MaxPackage);
                    bool created = false;
                    try
                    {
                        using (var output = new FileStream(stageExe, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                        {
                            created = true;
                            Copy(exe, output);
                        }
                        using (var file = File.OpenRead(stageExe))
                        {
                            string digest = Hash(file);
                            if (!String.Equals(expected, digest, StringComparison.OrdinalIgnoreCase))
                                throw new InvalidDataException("程序 SHA-256 校验失败。");
                            // Read metadata only. Never load or launch code from the package here.
                            var name = AssemblyName.GetAssemblyName(stageExe);
                            var info = FileVersionInfo.GetVersionInfo(stageExe);
                            if (!StableBinary(name, info) || name.Version.ToString(3) != release.Version.ToString())
                                throw new InvalidDataException("程序名称或版本不符。");
                            return digest;
                        }
                    }
                    catch
                    {
                        if (created) File.Delete(stageExe);
                        throw;
                    }
                }
            }
        }
    }
}
