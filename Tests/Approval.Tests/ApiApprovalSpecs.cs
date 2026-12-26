using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Xml.Linq;
using System.Xml.XPath;
using DiffPlex.DiffBuilder;
using DiffPlex.DiffBuilder.Model;
using PublicApiGenerator;
using Xunit;

namespace Approval.Tests;

public class ApiApprovalSpecs
{
    [Theory]
    [ClassData(typeof(TargetFrameworksTheoryData))]
    public void The_public_api_is_approved(string framework)
    {
        var configuration = typeof(ApiApprovalSpecs).Assembly.GetCustomAttribute<AssemblyConfigurationAttribute>()!.Configuration;

        var assemblyFile = CombinedPaths(
            "Src", "FluentAssertions.Intellenum", "bin", configuration, framework, "FluentAssertions.Intellenum.dll");

        var assembly = Assembly.LoadFile(assemblyFile);
        var publicApi = assembly.GeneratePublicApi(options: null);
        WriteReceivedApi(publicApi, framework);
        var expected = ReadApprovedApi(framework);

        var diff = InlineDiffBuilder.Diff(expected, publicApi);

        Assert.False(diff.HasDifferences, StringifyDiff(diff));
    }

    private class TargetFrameworksTheoryData : TheoryData<string>
    {
        public TargetFrameworksTheoryData()
        {
            var csproj = CombinedPaths("Src", "FluentAssertions.Intellenum", "FluentAssertions.Intellenum.csproj");
            var project = XDocument.Load(csproj);
            var targetFrameworks = project.XPathSelectElement("/Project/PropertyGroup/TargetFrameworks");
            AddRange(targetFrameworks!.Value.Split(';'));
        }
    }

    private static string GetSolutionDirectory([CallerFilePath] string path = "") =>
        Path.Combine(Path.GetDirectoryName(path)!, "..", "..");

    private static string CombinedPaths(params string[] paths) =>
        Path.GetFullPath(Path.Combine(paths.Prepend(GetSolutionDirectory()).ToArray()));

    private static void WriteReceivedApi(string publicApi, string framework) =>
        File.WriteAllText(ApiFilePath($"{framework}.received.txt"), publicApi);

    private static string ReadApprovedApi(string framework)
    {
        var approvedPath = ApiFilePath($"{framework}.verified.txt");

        return File.Exists(approvedPath) ? File.ReadAllText(approvedPath) : string.Empty;
    }

    private static string ApiFilePath(string fileName) =>
        CombinedPaths("Tests", "Approval.Tests", "ApprovedApi", "FluentAssertions.Intellenum", fileName);

    private static string StringifyDiff(DiffPaneModel diff)
    {
        var builder = new StringBuilder();

        foreach (var line in diff.Lines)
        {
            switch (line.Type)
            {
                case ChangeType.Inserted:
                    builder.Append("+ ");
                    break;
                case ChangeType.Deleted:
                    builder.Append("- ");
                    break;
                default:
                    // omit unchanged lines
                    continue;
            }

            builder.AppendLine(line.Text);
        }

        return builder.ToString();
    }
}
