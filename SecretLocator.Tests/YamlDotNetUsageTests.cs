using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace SecretLocator.Tests;

/// <summary>
/// YamlDotNet is used for its low-level parser only: its reflection serialiser gives trim and AOT warnings. So the only
/// lines of the library that may name YamlDotNet are usings of <c>YamlDotNet.Core</c>, <c>.Core.Events</c> and
/// <c>.Core.Tokens</c> (an alias allowed), and the package is referenced once, at the exact version. A bare
/// <c>Scanner</c> loops without end on malformed input, so only <c>YamlSource.ScanComments</c> may run one.
/// </summary>
public partial class YamlDotNetUsageTests
{
    [GeneratedRegex(@"(?<![A-Za-z0-9_])Scanner(?![A-Za-z0-9_])")]
    private static partial Regex BareScannerWord();

    [GeneratedRegex(@"^\s*using\s+(?:[A-Za-z_][A-Za-z0-9_]*\s*=\s*)?YamlDotNet\.Core(?:\.Events|\.Tokens)?\s*;\s*$")]
    private static partial Regex ParserUsing();

    /// <summary>A line of comment only: <c>/* x */ code</c> is code.</summary>
    private static bool IsWholeLineComment(string line)
    {
        var t = line.TrimStart();
        if (t.StartsWith("//", StringComparison.Ordinal)) return true;
        if (!t.StartsWith("/*", StringComparison.Ordinal) && !t.StartsWith('*')) return false;
        var close = t.IndexOf("*/", StringComparison.Ordinal);
        return close < 0 || t[(close + 2)..].Trim().Length == 0;
    }

    private static bool NamesMoreThanTheParser(string line) =>
        line.Contains("YamlDotNet", StringComparison.Ordinal) && !IsWholeLineComment(line) && !ParserUsing().IsMatch(line);

    private static bool NamesABareScanner(string line) => !IsWholeLineComment(line) && BareScannerWord().IsMatch(line);

    /// <summary>The library's source files with their lines, build output left out.</summary>
    private static List<(string Name, string[] Lines)> Sources()
    {
        var library = Path.Combine(Repository.Root(), "SecretLocator");
        var files = Directory.EnumerateFiles(library, "*.cs", SearchOption.AllDirectories)
            .Select(f => (Name: Path.GetRelativePath(library, f).Replace('\\', '/'), Path: f))
            .Where(f => !f.Name.StartsWith("obj/", StringComparison.Ordinal) && !f.Name.StartsWith("bin/", StringComparison.Ordinal))
            .Select(f => (f.Name, File.ReadAllLines(f.Path))).ToList();
        Assert.Contains(files, f => f.Name == "Yaml/YamlSource.cs");
        Assert.Contains(files, f => f.Name == "SecretScan.cs");
        return files;
    }

    private static string[] Lines(Func<string, bool> bad, string? except = null) =>
        [.. from f in Sources() where f.Name != except from l in f.Lines.Index() where bad(l.Item) select $"{f.Name}:{l.Index + 1}"];

    [Fact]
    public void TheLibrary_NamesYamlDotNetOnlyInParserUsings() => Assert.Empty(Lines(NamesMoreThanTheParser));

    [Fact]
    public void BareScanner_OnlyInYamlSource() => Assert.Empty(Lines(NamesABareScanner, except: "Yaml/YamlSource.cs"));

    [Fact]
    public void YamlDotNet_IsReferencedOnce_AtTheExactVersion()
    {
        var root = Repository.Root();
        string[] projects = ["Directory.Build.props", "SecretLocator/SecretLocator.csproj", "SecretLocator.Tests/SecretLocator.Tests.csproj"];
        // A <Using Include="YamlDotNet..."/> item is a global using the line scan can't see.
        Assert.Equal(["SecretLocator/SecretLocator.csproj: PackageReference YamlDotNet [18.1.2]"],
            from p in projects
            from e in XDocument.Load(Path.Combine(root, p)).Descendants()
            where e.Name.LocalName.ToLowerInvariant() is "packagereference" or "packageversion" or "using" // MSBuild ignores case
            let name = (string?)e.Attribute("Include") ?? (string?)e.Attribute("Update") ?? ""
            where name.StartsWith("YamlDotNet", StringComparison.OrdinalIgnoreCase)
            select $"{p}: {e.Name.LocalName} {name} {(string?)e.Attribute("Version")}");
    }

    [Theory]
    [InlineData("using YamlDotNet.Serialization;")]
    [InlineData("var d = new YamlDotNet.Serialization.DeserializerBuilder();")]
    [InlineData("using Y = YamlDotNet;")]
    [InlineData("global::YamlDotNet.RepresentationModel.YamlStream s;")]
    [InlineData("using YamlDotNet.Core2;")]
    [InlineData("using YamlDotNet.Core.ObjectPool;")]
    [InlineData("using YamlDotNet.Core; // the parser")]
    [InlineData("global using YamlDotNet.Core;")]
    [InlineData("var p = new YamlDotNet.Core.Parser(r);")]
    [InlineData("/* x */ using YamlDotNet.Serialization;")]
    public void EachForbiddenForm_IsFound(string line) => Assert.True(NamesMoreThanTheParser(line));

    [Theory]
    [InlineData("using YamlDotNet.Core;")]
    [InlineData("using YamlDotNet.Core.Events;")]
    [InlineData("using YEvents = YamlDotNet.Core.Events;")]
    [InlineData("// YamlDotNet's bare Scanner runs only in ScanComments")]
    [InlineData(" * YamlDotNet")]
    public void TheParserUsings_AreAllowed(string line) => Assert.False(NamesMoreThanTheParser(line));

    [Theory]
    [InlineData("var s = new Scanner(r, true);", true)]
    [InlineData("var s = new Y.Scanner(r);", true)]
    [InlineData("var s = (Scanner)x;", true)]
    [InlineData("using S = YamlDotNet.Core.Scanner;", true)]
    [InlineData("var p = new Parser(r); // a bare Scanner here", true)]
    [InlineData("/* x */ var s = new Scanner(r);", true)]
    [InlineData("IScanner s = inner;", false)]
    [InlineData("var w = new SpanRecordingScanner(inner);", false)]
    [InlineData("// a bare Scanner runs only in ScanComments", false)]
    public void ABareScanner_IsFound(string line, bool found) => Assert.Equal(found, NamesABareScanner(line));
}
