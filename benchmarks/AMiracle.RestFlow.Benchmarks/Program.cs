// BenchmarkDotNet harness — entry point only. Each benchmark lives in its own file.
using BenchmarkDotNet.Running;

BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);

public partial class Program;
