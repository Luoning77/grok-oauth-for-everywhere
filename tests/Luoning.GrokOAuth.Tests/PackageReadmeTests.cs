using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace Luoning.GrokOAuth.Tests;

public class PackageReadmeTests
{
    private static readonly Regex HtmlTag = new(
        @"<[A-Za-z/!][^>\n]*>",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex Autolink = new(
        @"^<https?://[^>\s]+>$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    [Fact]
    public void PackagedReadmesStayInSyncAndContainNoHtml()
    {
        var root = FindRepositoryRoot();
        var project = XDocument.Load(Path.Combine(root, "Luoning.GrokOAuth.csproj"));
        var readmes = project
            .Descendants()
            .Where(element => element.Name.LocalName == "EverywhereModLocalization")
            .Select(element => (
                Language: (string?)element.Attribute("Include"),
                Path: element.Elements().Single(child => child.Name.LocalName == "Readme").Value.Trim()))
            .ToArray();

        Assert.Equal(
            [("en", "docs/mod-readme.en.md"), ("zh-hans", "docs/mod-readme.zh-hans.md")],
            readmes);

        AssertReadme(
            Path.Combine(root, "README.md"),
            Path.Combine(root, "docs/mod-readme.zh-hans.md"),
            "## ⚠️ 风险说明",
            "> **⚠️ 非官方项目，使用前请阅读文末的「风险说明」。**");
        AssertReadme(
            Path.Combine(root, "README_EN.md"),
            Path.Combine(root, "docs/mod-readme.en.md"),
            "## ⚠️ Risk notice",
            "> **⚠️ Unofficial project. Please read the \"Risk notice\" at the end before use.**");
    }

    private static void AssertReadme(string githubPath, string packagePath, string riskHeading, string bannerStart)
    {
        var github = File.ReadAllText(githubPath).Replace("\r\n", "\n");
        var package = File.ReadAllText(packagePath).Replace("\r\n", "\n");
        var riskStart = github.IndexOf(riskHeading, StringComparison.Ordinal);
        Assert.True(riskStart >= 0, riskHeading);
        var risk = github[riskStart..];
        Assert.Contains(risk, package, StringComparison.Ordinal);
        Assert.Contains(bannerStart, package, StringComparison.Ordinal);
        Assert.Equal(bannerStart, ExtractBanner(github).Split('\n')[0]);
        Assert.Equal(ExtractBanner(github), ExtractBanner(package));

        var visible = StripCode(package);
        foreach (Match tag in HtmlTag.Matches(visible))
        {
            Assert.True(Autolink.IsMatch(tag.Value), $"Raw HTML in package readme: {tag.Value}");
        }
    }

    private static string ExtractBanner(string markdown)
    {
        var lines = markdown.Split('\n');
        for (var index = 0; index < lines.Length; index++)
        {
            if (!lines[index].StartsWith("> **⚠️", StringComparison.Ordinal))
            {
                continue;
            }

            var block = new List<string> { lines[index] };
            for (var next = index + 1; next < lines.Length && lines[next].StartsWith('>'); next++)
            {
                block.Add(lines[next]);
            }

            return string.Join('\n', block);
        }

        throw new InvalidOperationException("Risk banner was not found.");
    }

    private static string StripCode(string markdown)
    {
        var withoutFences = Regex.Replace(
            markdown,
            "```.*?```",
            "",
            RegexOptions.Singleline | RegexOptions.CultureInvariant);
        return Regex.Replace(withoutFences, "`[^`\n]*`", "", RegexOptions.CultureInvariant);
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Luoning.GrokOAuth.csproj")) &&
                File.Exists(Path.Combine(directory.FullName, "README.md")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Repository root was not found.");
    }
}
