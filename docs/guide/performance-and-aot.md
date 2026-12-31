# Performance and Native AOT

Every performance claim has a test, a budget, or a benchmark behind it. Budgets run in CI, so a
regression fails the build instead of shipping silently.

## Current numbers

| Metric | Target | Current |
|---|---|---|
| Parsing + binding (5 options) | ≤ 1 µs, 0 B | budget enforced in CI; 0 B net allocation |
| Help / error allocation | 0 B / small | enforced by performance tests |
| Native AOT startup delta | ≤ 1 ms | 0.11 ms |

## Why the hot path is allocation-free

- The parser is a single left-to-right scan with no backtracking and no multi-pass matching.
- Binding assigns values into the command instance through generated static methods.
- Generated code contains no `Type.GetType`, `Activator`, `MethodInfo.Invoke`, or
  `Expression.Compile`.
- Help text is constant string data, not formatted at runtime.

## Native AOT

CI validates Native AOT, trimming, single-file, and ReadyToRun configurations on `win-x64`,
`linux-x64`, and `osx-arm64`.

```text
dotnet publish -c Release -r linux-x64 -p:PublishAot=true
```

The runtime depends only on the BCL. Binary size is not budgeted: feature breadth takes
priority over footprint. CI still records the AOT size delta for visibility, and trimming,
single-file, and ReadyToRun publishing remain validated.

## Benchmark reports

| Milestone | Question answered |
|---|---|
| [M0](../benchmarks/M0-benchmark-report.md) | Is the approach feasible at all? |
| [M2](../benchmarks/M2-benchmark-report.md) | Binding latency and allocations in the MVP |
| [M3](../benchmarks/M3-benchmark-report.md) | Performance gates, AOT, CI budgets |
| [M4](../benchmarks/M4-benchmark-report.md) | Does the agent contract cost anything? |
| [M5](../benchmarks/M5-benchmark-report.md) | Completion and documentation artifacts |
| [M6](../benchmarks/M6-benchmark-report.md) | Configuration cost |
| [M7](../benchmarks/M7-benchmark-report.md) | MCP server cost |
| [M8](../benchmarks/M8-benchmark-report.md) | Packaging, AOT size, release |

## Related

- [Architecture](architecture.md)
- [Artifacts](artifacts.md)
