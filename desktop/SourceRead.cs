using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace XiaobaDesktop
{
    // The sender supplies a single read signal. Never open a URL, fetch a thread or save the input.
    internal static class SourceRead
    {
        internal static int Run(string command, Stream input)
        {
            DateTime started = DateTime.UtcNow;
            bool hook = command == "--codex-continue";
            if (!hook && command != "--github-read") return 2;
            try
            {
                bool oversized;
                var fields = Messages.ReadFields(input, hook ? 1024 * 1024 : 32768, out oversized);
                if (!hook) return GitHub(fields, started);

                // A missing/invalid hook payload must never block a prompt or acknowledge a whole source.
                object value;
                Guid id;
                if (fields != null && fields.TryGetValue("hook_event_name", out value) &&
                    value as string == "UserPromptSubmit" && fields.TryGetValue("session_id", out value) &&
                    value is string && ((string)value).Length == 36 &&
                    Guid.TryParseExact((string)value, "D", out id) && id != Guid.Empty)
                {
                    string session = id.ToString("D");
                    MarkEarlier(started, n => Messages.IsCodexReply(n) &&
                        String.Equals(n.threadId, session, StringComparison.OrdinalIgnoreCase));
                }
                return 0;
            }
            catch (IOException) { return hook ? 0 : 1; }
            catch (UnauthorizedAccessException) { return hook ? 0 : 1; }
            finally { if (hook) Console.WriteLine("{}"); }
        }

        private static int GitHub(Dictionary<string, object> fields, DateTime started)
        {
            object value;
            if (fields == null || !fields.TryGetValue("unread", out value) || !(value is bool)) return 2;
            if ((bool)value) return 0;
            DateTime read;
            string stamp = fields.TryGetValue("last_read_at", out value) ? value as string : null;
            if (stamp == null || !Regex.IsMatch(stamp, @"[0-9]Z\z") ||
                !DateTime.TryParseExact(stamp, "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'",
                    CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                    out read) || read > started) return 2;

            var subject = fields.TryGetValue("subject", out value) ? value as Dictionary<string, object> : null;
            if (subject == null || !subject.TryGetValue("url", out value) || !(value is string)) return 2;
            // Match the raw URL so URI normalization can't turn a different path into an allowed one.
            var target = Regex.Match((string)value, @"\Ahttps://api\.github\.com/repos/" +
                @"([a-zA-Z0-9](?:-?[a-zA-Z0-9]){0,38}/(?!\.{1,2}/)[a-zA-Z0-9_.-]{1,100})/" +
                @"(issues|pulls)/([1-9][0-9]{0,9})\z");
            if (!target.Success) return 2;
            bool issue = target.Groups[2].Value == "issues";
            if (subject.TryGetValue("type", out value) && value as string != (issue ? "Issue" : "PullRequest"))
                return 2;
            string url = "https://github.com/" + target.Groups[1].Value +
                (issue ? "/issues/" : "/pull/") + target.Groups[3].Value;
            var link = new Regex(@"\A" + Regex.Escape(url) + @"(?:#issuecomment-[1-9][0-9]*)?\z",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            return MarkEarlier(read, n => String.Equals(n.source, "GitHub", StringComparison.OrdinalIgnoreCase) &&
                n.url != null && link.IsMatch(n.url)) ? 0 : 1;
        }

        private static bool MarkEarlier(DateTime cutoff, Predicate<Notice> matches)
        {
            bool complete = true;
            // An unread item can move from inbox to history while this command is running.
            foreach (string folder in new[] { Messages.Inbox, Messages.History })
            {
                if (!Directory.Exists(folder)) continue;
                foreach (string file in Directory.GetFiles(folder, "*.json"))
                {
                    string id = Path.GetFileNameWithoutExtension(file);
                    long ticks;
                    if (!Messages.TryNoticeTicks(id, out ticks) || ticks >= cutoff.Ticks) continue;
                    try
                    {
                        Notice notice = Messages.Read(file, false);
                        if (notice != null && notice.state == "review" && matches(notice))
                            Messages.MarkAsRead(id);
                    }
                    catch (FileNotFoundException) { }
                    catch (IOException) { complete = false; }
                    catch (UnauthorizedAccessException) { complete = false; }
                }
            }
            return complete;
        }
    }
}
