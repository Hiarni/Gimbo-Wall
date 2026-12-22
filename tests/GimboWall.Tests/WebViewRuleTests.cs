using GimboWall.Common.Models;
using GimboWall.Service.Rules;
using Xunit;

namespace GimboWall.Tests;

public class WebViewRuleTests
{
    /// <summary>Any program may write below %LOCALAPPDATA%: a copy named like a newer runtime version there took the allow of the
    /// user's runtime without a prompt. Only the shared runtime under Program Files keeps its allow across versions.</summary>
    [Fact]
    public void OnlyTheSharedRuntimeKeepsItsAllowAcrossVersions()
    {
        var file = Path.Combine(Path.GetTempPath(), "gimbowall-webview-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var store = new RuleStore(file);
            const string user = @"C:\Users\x\AppData\Local\Microsoft\EdgeWebView\Application\";
            var shared = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) + @"\Microsoft\EdgeWebView\Application\";
            store.Upsert(new AppRule { AppPath = user + @"131.0.1.0\msedgewebview2.exe", Verdict = Verdict.Allow });
            store.Upsert(new AppRule { AppPath = shared + @"131.0.1.0\msedgewebview2.exe", Verdict = Verdict.Allow });

            Assert.False(store.TryGet(user + @"999.0.0.0\msedgewebview2.exe", out _));
            Assert.True(store.TryGet(user + @"131.0.1.0\msedgewebview2.exe", out _));
            Assert.True(store.TryGet(shared + @"132.0.2.0\msedgewebview2.exe", out var rule));
            Assert.Equal(shared + @"131.0.1.0\msedgewebview2.exe", rule.AppPath, ignoreCase: true);
        }
        finally { File.Delete(file); }
    }
}
