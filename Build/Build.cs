using System;
using System.Linq;
using Fallout.Common;
using Fallout.Common.CI.GitHubActions;
using Fallout.Common.Execution;
using Fallout.Common.IO;
using Fallout.Common.Tooling;
using Fallout.Common.Tools.DotNet;
using Fallout.Common.Tools.GitVersion;
using Fallout.Common.Tools.ReportGenerator;
using Fallout.Common.Tools.Xunit;
using Fallout.Common.Utilities;
using Fallout.Common.Utilities.Collections;
using Fallout.Components;
using Fallout.Solutions;
using static Fallout.Common.Tools.DotNet.DotNetTasks;
using static Fallout.Common.Tools.ReportGenerator.ReportGeneratorTasks;
using static Fallout.Common.Tools.Xunit.XunitTasks;
using static Serilog.Log;

[UnsetVisualStudioEnvironmentVariables]
[DotNetVerbosityMapping]
class Build : FalloutBuild
{
    /* Support plugins are available for:
       - JetBrains ReSharper        https://fallout.build/resharper
       - JetBrains Rider            https://fallout.build/rider
       - Microsoft VisualStudio     https://fallout.build/visualstudio
       - Microsoft VSCode           https://fallout.build/vscode
    */

    public static int Main() => Execute<Build>(x => x.Push);

    GitHubActions GitHubActions => GitHubActions.Instance;

    string BranchSpec => GitHubActions?.Ref;

    string BuildNumber => GitHubActions?.RunNumber.ToString();

    [Parameter("The solution configuration to build. Default is 'Debug' (local) or 'CI' (server).")]
    readonly Configuration Configuration = IsLocalBuild ? Configuration.Debug : Configuration.CI;

    [Parameter("Use this parameter if you encounter build problems in any way, " +
        "to generate a .binlog file which holds some useful information.")]
    readonly bool? GenerateBinLog;

    [Parameter("The key to push to Nuget")]
    [Secret]
    readonly string NuGetApiKey;

    [Parameter("The key to use for scanning packages on GitHub")]
    [Secret]
    readonly string GitHubApiKey;

    [Solution(GenerateProjects = true)]
    readonly Solution Solution;

    [Required]
    [GitVersion(Framework = "net10.0", NoCache = true, NoFetch = true)]
    readonly GitVersion GitVersion;

    [NuGetPackage("PackageGuard", "PackageGuard.dll")]
    Tool PackageGuard;

    AbsolutePath ArtifactsDirectory => RootDirectory / "Artifacts";

    AbsolutePath TestResultsDirectory => RootDirectory / "TestResults";

    string SemVer;

    Target Clean => _ => _
        .Executes(() =>
        {
            ArtifactsDirectory.CreateOrCleanDirectory();
            TestResultsDirectory.CreateOrCleanDirectory();
        });

    Target CalculateNugetVersion => _ => _
        .Executes(() =>
        {
            SemVer = GitVersion.SemVer;

            if (IsPullRequest)
            {
                Information(
                    "Branch spec {branchspec} is a pull request. Adding build number {buildnumber}",
                    BranchSpec, BuildNumber);

                SemVer = string.Join('.', GitVersion.SemVer.Split('.').Take(3).Append(BuildNumber));
            }

            Information("SemVer = {semver}", SemVer);
        });

    bool IsPullRequest => GitHubActions?.IsPullRequest ?? false;

    Target Restore => _ => _
        .DependsOn(Clean)
        .Executes(() =>
        {
            DotNetRestore(s => s
                .SetProjectFile(Solution)
                .EnableNoCache()
                .SetConfigFile(RootDirectory / "nuget.config"));
        });

    Target Compile => _ => _
        .DependsOn(Restore)
        .DependsOn(CalculateNugetVersion)
        .Executes(() =>
        {
            ReportSummary(s => s
                .WhenNotNull(SemVer, (summary, semVer) => summary
                    .AddPair("Version", semVer)));

            DotNetBuild(s => s
                .SetProjectFile(Solution)
                .SetConfiguration(Configuration)
                .When(_ => GenerateBinLog == true, c => c
                    .SetBinaryLog(ArtifactsDirectory / $"{Solution.Core.FluentAssertions_Intellenum.Name}.binlog")
                )
                .EnableNoLogo()
                .EnableNoRestore()
                .SetVersion(SemVer)
                .SetAssemblyVersion(GitVersion.AssemblySemVer)
                .SetFileVersion(GitVersion.AssemblySemFileVer)
                .SetInformationalVersion(GitVersion.InformationalVersion));
        });

    Target ApiChecks => _ => _
        .DependsOn(Compile)
        .Executes(() =>
        {
            // xunit.v3 4.0.0 and later refuse to run through the classic VSTest pipeline (`dotnet test`)
            // on the .NET 10 SDK and later. Run through the native `Test` MSBuild target instead.
            Project project = Solution.Specs.Approval_Tests;

            DotNetBuild(s => s
                .SetProjectFile(project)
                .SetConfiguration(Configuration == Configuration.Debug ? "Debug" : "Release")
                .SetProcessEnvironmentVariable("DOTNET_CLI_UI_LANGUAGE", "en-US")
                .EnableNoRestore()
                .SetProperty(
                    "TestingPlatformCommandLineArguments",
                    $"--report-xunit-trx --report-xunit-trx-filename {project.Name}.trx " +
                    $"--results-directory {TestResultsDirectory}")
                .AddProcessAdditionalArguments("-t:Test"));
        });

    Target UnitTestsNet472 => _ => _
        .Unlisted()
        .DependsOn(Compile)
        .OnlyWhenDynamic(() => EnvironmentInfo.IsWin)
        .Executes(() =>
        {
            string[] testAssemblies = Solution.Specs.FluentAssertions_Intellenum_Specs.Directory
                .GlobFiles("bin/Debug/net472/*.Specs.dll")
                .Select(p => p.ToString())
                .ToArray();

            Assert.NotEmpty(testAssemblies.ToList());

            Xunit2(s => s
                .SetFramework("net472")
                .AddTargetAssemblies(testAssemblies)
            );
        });

    Target UnitTestsNet8OrGreater => _ => _
        .Unlisted()
        .DependsOn(Compile)
        .Executes(() =>
        {
            Project project = Solution.Specs.FluentAssertions_Intellenum_Specs;

            DotNetTest(s => s
                    .SetProjectFile(project)
                    .SetConfiguration(Configuration.Debug)
                    .SetProcessEnvironmentVariable("DOTNET_CLI_UI_LANGUAGE", "en-US")
                    .EnableNoBuild()
                    .SetDataCollector("XPlat Code Coverage")
                    .SetResultsDirectory(TestResultsDirectory)
                    .AddRunSetting(
                        "DataCollectionRunSettings.DataCollectors.DataCollector.Configuration.DoesNotReturnAttribute",
                        "DoesNotReturnAttribute")
                    .CombineWith(
                        project.GetTargetFrameworks().Except(["net472"]),
                        (frameworkSettings, framework) => frameworkSettings
                            .SetFramework(framework)
                            .AddLoggers($"trx;LogFileName={project.Name}_{framework}.trx")
                    ), completeOnFailure: true
            );
        });

    Target UnitTests => _ => _
        .DependsOn(UnitTestsNet472)
        .DependsOn(UnitTestsNet8OrGreater);

    Target CodeCoverage => _ => _
        .DependsOn(UnitTests)
        .Executes(() =>
        {
            ReportGenerator(s => s
                .SetProcessToolPath(NuGetToolPathResolver.GetPackageExecutable("ReportGenerator", "ReportGenerator.dll",
                    framework: "net11.0"))
                .SetTargetDirectory(TestResultsDirectory / "reports")
                .AddReports(TestResultsDirectory / "**/coverage.cobertura.xml")
                .AddReportTypes(
                    ReportTypes.lcov,
                    ReportTypes.HtmlInline_AzurePipelines_Dark)
                .AddFileFilters("-*.g.cs")
                .AddFileFilters("-*.nuget*")
                .SetAssemblyFilters("+FluentAssertions.Intellenum"));

            string link = TestResultsDirectory / "reports" / "index.html";
            Information($"Code coverage report: \x1b]8;;file://{link.Replace('\\', '/')}\x1b\\{link}\x1b]8;;\x1b\\");
        });

    Target ScanPackages => _ => _
        .DependsOn(Restore)
        .Executes(() =>
        {
            Environment.SetEnvironmentVariable("GITHUB_API_KEY", GitHubApiKey);

            AbsolutePath configPath = RootDirectory / ".packageguard" / "config.json";
            PackageGuard($"--config-path={configPath} --use-caching {RootDirectory}");

            // The SBOM describes the package, so it must not contain the dependencies of the build and the tests
            AbsolutePath projectPath = Solution.Core.FluentAssertions_Intellenum.Path;
            AbsolutePath sbomPath = ArtifactsDirectory / "sbom.json";
            PackageGuard($"--config-path={configPath} --use-caching {projectPath} --sbom=spdx --sbom-output {sbomPath}");
        });

    // NuGet.org doesn't render the HTML at the top of our README, so the package only includes the relevant sections.
    Target PreparePackageReadme => _ => _
        .DependsOn(Clean)
        .Executes(() =>
        {
            string[] headersToInclude = ["About", "How do I use it", "Versioning", "Credits"];

            string[] sections = (RootDirectory / "README.md").ReadAllText()
                .Split("\n## ")
                .Where(section => headersToInclude.Any(header => section.StartsWith(header, StringComparison.OrdinalIgnoreCase)))
                .ToArray();

            (ArtifactsDirectory / "Readme.md").WriteAllText("## " + string.Join("\n## ", sections));
        });

    Target Pack => _ => _
        .DependsOn(ApiChecks)
        .DependsOn(ScanPackages)
        .DependsOn(UnitTests)
        .DependsOn(CodeCoverage)
        .DependsOn(PreparePackageReadme)
        .Executes(() =>
        {
            ReportSummary(s => s
                .WhenNotNull(SemVer, (c, semVer) => c
                    .AddPair("Packed version", semVer)));

            DotNetPack(s => s
                .SetProject(Solution.Core.FluentAssertions_Intellenum)
                .SetOutputDirectory(ArtifactsDirectory)
                .SetConfiguration(Configuration == Configuration.Debug ? "Debug" : "Release")
                .EnableNoLogo()
                .EnableNoRestore()
                .EnableContinuousIntegrationBuild() // Necessary for deterministic builds
                .SetVersion(SemVer));
        });

    // The specs import the .targets file from the source folder, so only a project that installs the package can prove
    // that the support is registered automatically.
    Target VerifyPackageRegistersItself => _ => _
        .DependsOn(Pack)
        .Executes(() =>
        {
            AbsolutePath consumersDirectory = RootDirectory / "Tests" / "PackageConsumers";
            string[] frameworks = EnvironmentInfo.IsWin ? ["net472", "net8.0"] : ["net8.0"];

            DotNetRun(s => s
                .SetConfiguration(Configuration.Debug)
                .SetProperty("IntellenumPackageVersion", SemVer)
                .SetProperty("RestoreAdditionalProjectSources", ArtifactsDirectory)
                // NuGet would otherwise reuse the files of a package with the same version from an earlier build
                .SetProperty("RestorePackagesPath", ArtifactsDirectory / "packages")
                .SetProperty("RestoreForce", true)
                .CombineWith(
                    from project in new[] { "Direct", "Transitive" }
                    from framework in frameworks
                    select (project, framework),
                    (settings, consumer) => settings
                        .SetProjectFile(consumersDirectory / consumer.project / $"{consumer.project}.csproj")
                        .SetFramework(consumer.framework)));
        });

    Target Push => _ => _
        .DependsOn(VerifyPackageRegistersItself)
        .OnlyWhenDynamic(() => IsTag)
        .ProceedAfterFailure()
        .Executes(() =>
        {
            var packages = ArtifactsDirectory.GlobFiles("*.nupkg");

            Assert.NotEmpty(packages);

            DotNetNuGetPush(s => s
                .SetApiKey(NuGetApiKey)
                .EnableSkipDuplicate()
                .SetSource("https://api.nuget.org/v3/index.json")
                .EnableNoSymbols()
                .CombineWith(packages,
                    (v, path) => v.SetTargetPath(path)));
        });

    bool IsTag => BranchSpec != null && BranchSpec.Contains("refs/tags", StringComparison.OrdinalIgnoreCase);
}
