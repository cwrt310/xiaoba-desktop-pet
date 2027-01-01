using System;
using System.IO;
using System.Security.Principal;

namespace XiaobaDesktop
{
    internal static class Profile
    {
#if TEST_HARNESS
        internal static readonly string Home = Path.Combine(Path.GetTempPath(),"XiaobaTests-"+Guid.NewGuid().ToString("N"));
        internal static readonly string Channel = @"Local\XiaobaTest-" + Guid.NewGuid().ToString("N");
#else
        internal static readonly string Home = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "XiaobaDesktop");
        internal static readonly string Channel = @"Local\XiaobaDesktop-" + WindowsIdentity.GetCurrent().User.Value;
#endif
    }
}
