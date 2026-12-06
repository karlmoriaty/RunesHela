# Architecture

RunesHela treats the CLI as a compiler problem. A declaration is analysed once at build time and
projected into every artifact; the runtime never discovers anything.

## Design principles

| # | Principle | Technical meaning | Anti-pattern |
|---|---|---|---|
| P1 | **Compile-time first** | Anything knowable at generation time (names, types, defaults, help, candidates) never reaches runtime | Reflecting over commands at startup |
| P2 | **Single-pass parsing** | One left-to-right scan; no backtracking, no multi-pass matching | Multi-pass syntax handling |
| P3 | **Zero reflection** | No `Type.GetType`, `Activator`, `MethodInfo.Invoke`, `Expression.Compile` | Constructing commands dynamically |
| P4 | **Zero third-party dependencies** | The runtime depends on the BCL only | Pulling a dependency tree in for logging or config |
| P5 | **Single source of truth** | Every artifact derives from one `CommandModel` | Hand-written help drifting from code |
| P6 | **Contract first** | Output shapes, error structures, exit codes are public API | Error text churning between releases |
| P7 | **Determinism** | Output order, generated files, build results are reproducible | Depending on dictionary iteration order |
| P8 | **Verifiable** | Every claim has a test, budget, or benchmark | "It feels fast" |
| P9 | **Composable** | No opinions forced on rendering, DI, logging, serialization | Shipping a UI layer |
| P10 | **Diagnosable failures** | Generator and runtime errors carry codes, hints, docs | Blank exceptions |

## Pipeline

```mermaid
flowchart TD
    A[PostInitialization] -->|register attributes| B[Discovery]
    B --> C[Build model<br/>Symbol to Model]
    C --> D[Validate]
    D -->|error| E[Diagnostics]
    D -->|ok| F[Generate command unit]
    F --> G[Generate routing/entry]
    G --> H[Generate metadata/artifact providers]
    H --> I[AddSource]
```

- Discovery uses `ForAttributeWithMetadataName("RunesHela.CommandAttribute")`, so only annotated
  types are visited.
- Every pipeline stage emits equatable, immutable data (`EquatableArray`, records); no stage
  captures `Compilation`, `ISymbol`, or `SyntaxNode`.
- A failed command emits a diagnostic and skips its code generation instead of causing cascading
  failures.

## Package shape

| Assembly | Target | Role |
|---|---|---|
| `RunesHela` | `net10.0` | Runtime: attributes, `RunesHelaApp`, `IConsole`, error model, filters |
| `RunesHela.Generator` | `netstandard2.0` | Roslyn incremental generator, shipped inside the package under `analyzers/dotnet/cs` |

`RunesHela` is a single NuGet package containing the runtime, XML docs, and the generator, so
runtime and generator versions cannot mismatch.

## Boundaries

- The generator reads source symbols only, never the runtime.
- The runtime reads generated descriptors and constants only, never scanning assemblies.
- Artifact commands read the generated model only, never re-parsing source.

## Design documents

The reasoning, alternatives, and measurements are public:

| Document | Contents |
|---|---|
| [00 Research and opportunity](../00-research-and-opportunity.md) | Competitive landscape, market gap, positioning |
| [01 Product requirements](../01-product-requirements.md) | Goals, personas, requirements, targets |
| [02 Technical design](../02-technical-design.md) | Model, generator, runtime, artifacts |
| [03 Implementation plan](../03-implementation-plan.md) | Milestones and task breakdown |
| [04 Acceptance checklist](../04-acceptance-checklist.md) | Acceptance criteria |
| [05 Architecture decisions](../05-architecture-decisions.md) | ADR-001 to ADR-016 |
| [06 Decision log](../06-decisions.md) | Closed naming, licensing, and scope decisions |

## Related

- [Performance and Native AOT](performance-and-aot.md)
- [Artifacts](artifacts.md)
