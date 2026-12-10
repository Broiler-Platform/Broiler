using Broiler.DependencyGraph.Cli;
using Broiler.DependencyGraph.Core.Analysis;

// Register MSBuild from the installed .NET SDK before any MSBuild/NuGet types are loaded
MsBuildEnvironment.EnsureRegistered();

return await CliRunner.RunAsync(args, Console.Out, Console.Error);
