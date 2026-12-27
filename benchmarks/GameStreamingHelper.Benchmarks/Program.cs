using BenchmarkDotNet.Running;

// Usage: dotnet run -c Release --project benchmarks/GameStreamingHelper.Benchmarks -- --filter "*" --exporters json
BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);
