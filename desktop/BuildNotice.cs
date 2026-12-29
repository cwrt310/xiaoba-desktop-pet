using System;
using System.Globalization;
using System.Linq;

namespace XiaobaDesktop
{
    internal static class BuildNotice
    {
        // Only accept a short display name. No paths, flags, URLs or log payload.
        private static bool ValidProject(string name)
        {
            return !String.IsNullOrEmpty(name) && name.Length <= 48 &&
                name[0] != '-' && name == name.Trim() && name.Any(Char.IsLetterOrDigit) &&
                name.All(c => Char.IsLetterOrDigit(c) || " ._+-#".IndexOf(c) >= 0);
        }

        internal static Notice Parse(string[] args)
        {
            if (args.Length != 2 && args.Length != 3) return null;
            int code;
            if (!Int32.TryParse(args[1], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out code) ||
                args[1] != code.ToString(CultureInfo.InvariantCulture)) return null;
            if (args.Length == 3 && !ValidProject(args[2])) return null;
            return new Notice {
                source = "构建",
                title = (code == 0 ? "构建成功" : "构建失败") + (args.Length == 3 ? " · " + args[2] : ""),
                text = "退出码 " + args[1],
                state = code == 0 ? "review" : "failed"
            };
        }
    }
}
