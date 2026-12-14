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

    private static readonly Regex MarkdownLinkTarget = new(
        @"\]\(([^)\s]*)\)",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex Heading = new(
        @"^(#{1,6}) ",
        RegexOptions.CultureInvariant | RegexOptions.Compiled | RegexOptions.Multiline);

    [Fact]
    public void PackagedReadmesStandOnTheirOwn()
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
            [("en", "docs/mod/README.md"), ("zh-hans", "docs/mod/README.zh-Hans.md")],
            readmes);

        var english = Read(Path.Combine(root, "docs/mod/README.md"));
        var chinese = Read(Path.Combine(root, "docs/mod/README.zh-Hans.md"));

        AssertPageReadme(english, "## ⚠️ Risk notice");
        AssertPageReadme(chinese, "## ⚠️ 风险说明");
        Assert.Equal(HeadingLevels(english), HeadingLevels(chinese));

        Assert.NotEqual(Read(Path.Combine(root, "README_EN.md")), english);
        Assert.NotEqual(Read(Path.Combine(root, "README.md")), chinese);
    }

    private static void AssertPageReadme(string markdown, string riskHeading)
    {
        Assert.Contains("`luoning.grok-oauth`", markdown, StringComparison.Ordinal);
        Assert.Contains(riskHeading, markdown, StringComparison.Ordinal);

        var visible = StripCode(markdown);
        foreach (Match tag in HtmlTag.Matches(visible))
        {
            Assert.True(Autolink.IsMatch(tag.Value), $"Raw HTML in the mod details readme: {tag.Value}");
        }

        foreach (Match target in MarkdownLinkTarget.Matches(visible))
        {
            Assert.True(
                target.Groups[1].Value.StartsWith("https://", StringComparison.Ordinal),
                $"Only absolute HTTPS links render on the mod details page: {target.Value}");
        }
    }

    private static IEnumerable<string> HeadingLevels(string markdown) =>
        Heading.Matches(markdown).Select(match => match.Groups[1].Value);

    private static string Read(string path) =>
        File.ReadAllText(path).Replace("\r\n", "\n").Trim();

    private static string StripCode(string markdown)
    {
        var withoutFences = Regex.Replace(
            markdown,
            "```.*?```",
            string.Empty,
            RegexOptions.Singleline | RegexOptions.CultureInvariant);
        return Regex.Replace(withoutFences, "`[^`\n]*`", string.Empty, RegexOptions.CultureInvariant);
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
