# RunesHela（中文说明）

**把 CLI 当作编译器问题：一份声明，编译出全部产物。**

[English](README.md) | 简体中文

RunesHela 是一个面向 .NET 的编译期 CLI 框架：开发者只声明命令类，编译器生成解析器、
绑定器、路由、帮助、补全、Man 页、JSON Schema 与 MCP 工具。生成代码不使用反射，运行时
零第三方依赖，绑定热路径零分配。

**状态**：V1.9.0 已发布到 GitHub Release；`main` 当前版本为 V2.1.0（NuGet 发布待 trusted publishing 配置修复）。

[快速开始](docs/quickstart.md) · [变更日志](CHANGELOG.md) · [文档](#文档) · [English](README.md)

---

## 为什么选择 RunesHela

- **一份模型，全部产物**：帮助、`--help --json`、`describe`、`schema`、补全脚本、Man 页、
  Markdown 文档、MCP Manifest 全部来自同一命令模型，不会漂移。
- **零反射、零运行时依赖**：生成器在编译期生成解析器与绑定器，生成代码不扫描程序集、
  不调用反射。
- **零分配热路径**：5 个选项的解析与绑定除命令实例外不产生分配。
- **Native AOT 优先**：CI 验证 Native AOT、Trim、Single-file 与 ReadyToRun。
- **Agent 原生契约**：非 TTY 行为、带下一步的结构化错误、破坏性守卫、稳定退出码、
  自描述，以及零第三方依赖的 MCP server：stdio 与 Streamable HTTP 传输、协议协商、
  并发可取消的工具调用、资源与提示词暴露与一条命令完成客户端安装。
- **内置结构化输出**：命令只需描述一次表格、记录或 JSON，`--format text|json|ndjson|table`、
  `--fields`、`--no-header`、`--pretty` 即可分别为人类、脚本与 Agent 渲染，无需在每个命令里
  手写格式化代码。

---

## 安装

```text
dotnet add package RunesHela --version 1.0.1
```

目标框架：`net10.0`（C# 14）。包内含运行时、XML 文档与
`analyzers/dotnet/cs` 下的源生成器。

---

## 快速开始

```csharp
using RunesHela;

return RunesHelaApp.Run(args);

/// <summary>
/// Greets a person.
/// </summary>
/// <example>greet Ada --count 2</example>
[Command("greet", Description = "Greets a person.")]
public sealed class GreetCommand
{
    /// <summary>Person to greet.</summary>
    [Argument(0, Description = "Person to greet.")]
    public string Name { get; init; } = "world";

    /// <summary>Repeat count.</summary>
    [Option(Short = 'c', Description = "Repeat count.", Env = "APP_COUNT")]
    [Range(1, 5)]
    public int Count { get; init; } = 1;

    public int Run()
    {
        for (var i = 0; i < Count; i++)
        {
            Console.WriteLine("Hello, " + Name + "!");
        }

        return 0;
    }
}
```

不需要 `partial`、接口、基类或手写解析器。

```text
app greet Ada --count 2
app greet --help
app greet --help --json
app describe
app schema
app mcp --manifest
```

使用文档注释（`<summary>` / `<example>`）时需启用
`<GenerateDocumentationFile>true</GenerateDocumentationFile>`；否则请使用
`[Command(Description = ...)]` 与 `[Option(Description = ...)]`。

---

## 生成的产物

| 产物 | 命令 | 内容 |
|---|---|---|
| 人类帮助 | `app --help`、`app <command> --help` | Usage、参数、选项、默认值、ENV、示例、退出码 |
| 机器帮助 | `--help --json` | 供工具/Agent 消费的稳定 JSON 模型 |
| 完整模型 | `app describe` | 全部命令、选项、参数、默认值、ENV、配置键、退出码 |
| JSON Schema | `app schema` | 配置 Schema（JSON Schema 2020-12） |
| 补全 | `app completion bash\|zsh\|fish\|pwsh` | 静态补全脚本；隐藏 `__complete` 提供动态候选 |
| 文档 | `app docs`、`app man` | 由模型生成的 Markdown 与 roff |
| MCP | `app mcp --manifest`、`app mcp --stdio`、`app mcp --http`、`app mcp --install` | 带输出 Schema 的工具清单、支持资源/提示词与取消的并发 JSON-RPC stdio 与 Streamable HTTP server、客户端配置安装器 |

保留命令名（`describe`、`schema`、`mcp`、`completion`、`docs`、`man`、`__complete`）
由诊断 `RHL025` 保护。

---

## 绑定、校验与配置

- **语法**：`--opt=value`、`--opt value`、`-o value`、`-o=value`、布尔旗标、
  `--no-flag`、`--` 终止符、重复/逗号分隔数组、负数位置参数、合并短选项（`-abc`）与
  短选项附加值（`-c5`、`-c=5`、`-abc5`）。
- **响应文件**：`@args.txt` 展开 UTF-8 参数文件（引号、`\"`/`\\` 转义、嵌套文件相对所在文件解析、
  `@@` 传字面量 `@`）；限制为嵌套深度 8、10000 个参数、单文件 1 MiB，失败返回
  `RHL_USAGE_RESPONSE_FILE`（退出码 2）。
- **类型**：基元、枚举、`Guid`、`DateTime(Offset)`、`TimeSpan`、`Uri`、`FileInfo`、
  `DirectoryInfo`、数组、可空、`IParsable<T>`。
- **优先级**：CLI > 环境变量 > JSON 配置 > 属性初始化器。
- **环境变量**：显式 `[Option(Env = "...")]` 或 `APP_COMMAND_OPTION` 约定；布尔接受
  `1/0`、`true/false`、`yes/no`、`on/off`。
- **配置**：`--config <PATH>` 或 `RHL_CONFIG`；点路径键（`deploy.environment`），
  可用 `[Option(Config = "...")]` 覆盖；`[assembly: RunesHelaConfigFile]` 启用隐式
  `appsettings.json` 发现。
- **校验**：`[Required]`、`[Range]`、`[Regex]`、`[Length]` 在生成代码中执行。
- **错误**：稳定 `RHL_*` 错误码、did-you-mean 建议、`nextSteps`、`docsUrl`，以及
  0/1/2/3/4/5/6/7/130/141 退出码矩阵；`[Secret]` 在所有输出中脱敏。

完整契约见 [错误码与诊断](docs/errors.md)。

---

## Agent 契约

- 非 TTY 输出不含 ANSI；数据走 stdout，诊断走 stderr。
- 破坏性命令（`IsDestructive = true`）在无交互输入且缺少 `--yes` 时立即失败，不会挂起。
- `describe` 与 `--help --json` 暴露完整模型，供 Agent 生成与修复调用。
- `mcp --stdio` 支持 `initialize`、`tools/list`、`tools/call`、`resources/list`、
  `resources/read`；结果包含 stdout/stderr、`isError` 与 `structuredContent.exitCode`。
- 错误包含可执行的下一步，Agent 无需猜测即可重试。

---

## MCP

```text
app mcp --manifest                 # 带输入/输出 Schema 的工具清单
app mcp --stdio                    # 基于 stdin/stdout 的 JSON-RPC 2.0 server
app mcp --http                     # Streamable HTTP server：http://127.0.0.1:3000/mcp
app mcp --http --host 0.0.0.0 --port 8080
app mcp --install                  # 注册到 ./.mcp.json（Claude Code）
app mcp --install --http           # 改为写入 HTTP 端点配置
app mcp --install --url https://example.com/mcp --print
app mcp --install --client cursor
app mcp --install --client codex   # ~/.codex/config.toml
app mcp --install --print          # 只打印配置，不写文件
```

- 协议版本协商：`2025-06-18`、`2025-03-26`、`2024-11-05`。
- stdio 与 Streamable HTTP 传输：HTTP 端点支持会话（`Mcp-Session-Id`）、`DELETE` 终止、
  `MCP-Protocol-Version` 与 `Origin` 校验、chunked 请求体、JSON 响应与 SSE
  （`GET /mcp` 心跳事件流，以及客户端偏好时以 SSE 编码的 `POST` 响应）。
- 工具调用在线程池并发执行，stdout/stderr 捕获相互隔离；`notifications/cancelled`
  通过处理器的 `CancellationToken` 取消进行中的调用。
- 每个工具暴露 `outputSchema`；生成产物同时作为资源暴露：`runeshela://describe`、
  `runeshela://docs`、`runeshela://schema`、`runeshela://help`。
- 每个可见命令同时暴露为一个提示词（`prompts/list`、`prompts/get`），内容由生成的帮助
  文本构成，支持可选的 `request` 参数。
- 服务端主动通知：`logging/setLevel` + `notifications/message` 日志（支持自定义
  `RunesHelaMcpNotifications.Log`）、由 `_meta.progressToken` 驱动的
  `notifications/progress`（支持自定义 `ReportProgress`）、
  `RunesHelaMcpNotifications.Notify*ListChanged()` 广播，以及
  `resources/subscribe` / `NotifyResourceUpdated(uri)` 资源更新通知，均可通过 stdio 或 HTTP SSE 流送达。
- `--install` 合并已有 JSON/TOML 配置，支持 `claude-code`、`claude-desktop`、`cursor`、
  `vscode`、`codex`；`--install --http`（或 `--url`）写入 `type: "http"` + `url` 的远程端点条目。

详见 [MCP 与 Agent 指南](docs/guide/mcp-and-agents.md)。

---

## 结构化输出

命令处理器只需描述一次数据，框架按调用方指定的格式渲染：

```csharp
public int Run()
{
    RunesHelaOutput.WriteTable(
        new[] { "name", "count" },
        new[]
        {
            new RunesHelaValue[] { "alpha", 2 },
            new RunesHelaValue[] { "beta", 10 },
        });
    return 0;
}
```

```text
app report                                      # 面向人类的对齐表格
app report --format json                        # [{"name":"alpha","count":2},...]
app report --format ndjson                      # 每行一个 JSON 对象
app report --format table --no-header
app report --format json --fields count,name --pretty
```

- `RunesHelaOutput.WriteRecord(...)`：单条记录可渲染为 `key: value` 文本、JSON 对象或两列表格。
- `RunesHelaOutput.WriteJson(w => ...)`：使用 `RunesHelaJsonWriter` 构建嵌套 JSON。
- `RunesHelaOutput.WriteVerbose(...)`：仅在 `--verbose`/`-v` 且未指定 `--quiet` 时写入 stderr。
- 全局选项可放在命令前或命令后：`--format <text|plain|json|ndjson|table>`、`--fields <a,b>`、
  `--no-header`、`--pretty`、`--quiet`、`--verbose`。

详见 [结构化输出指南](docs/guide/output.md)。

---

## 测试与模板

```text
dotnet new install RunesHela.Templates
dotnet new runeshela-cli -n MyCli
```

使用 `RunesHela.Testing` 包可在内存中运行生成的应用：

```csharp
using RunesHela.Testing;

var result = await RunesHelaTestHost.RunAsync(new[] { "greet", "Ada", "--loud" });
Assert.Equal(0, result.ExitCode);
Assert.Equal("HELLO, ADA!\n", result.NormalizedStdout);
```

`RunesHelaTestOptions` 支持 `Services`、`Input`、`InputRedirected`、`Ansi`；
`RunesHelaTestServices` 提供极简 DI 容器；`RunesHelaTestResult` 暴露 `ExitCode`、`Stdout`、
`Stderr` 及换行归一化属性。

详见 [测试与模板指南](docs/guide/testing.md)。

---

## 交互提示

`RunesHela.Prompts` 包提供终端交互提示，提示信息写到 stderr，标准输入被重定向时立即失败：

```csharp
using RunesHela.Prompts;

var name = RunesHelaPrompts.Text("Name", "world");
var token = RunesHelaPrompts.Text("API token", secret: true);
var confirmed = RunesHelaPrompts.Confirm("Deploy?", defaultValue: false);
var target = RunesHelaPrompts.Select("Target", new[] { "staging", "production" });
var features = RunesHelaPrompts.MultiSelect("Features", new[] { "api", "web" }, new[] { 0 });
```

交互前可检查 `RunesHelaPrompts.IsInteractive`；输入被重定向时抛出 `RunesHelaPromptException`。
详见 [交互提示指南](docs/guide/interactive.md)。

---

## 性能与 AOT

| 指标 | 目标 | 当前 |
|---|---|---|
| 解析 + 绑定（5 选项） | ≤ 1 µs，0 B | CI 预算门禁；净分配 0 B |
| 帮助/错误分配 | 0 B / 小 | 性能测试断言 |
| Native AOT 启动增量 | ≤ 1 ms | 0.11 ms |

Native AOT 二进制体积不设预算：功能优先于体积。裁剪、单文件与 ReadyToRun 发布继续受支持并在 CI
中验证，运行时保持零第三方依赖。

---

## 兼容性

- 三位数版本号（`MAJOR.MINOR.PATCH`，十进制进位：`0.0.9` → `0.1.0`）；小改动进第三位，
  大改动进第二位。当前版本为 `2.1.0`。
- 公共 API 由 `tests/RunesHela.Tests/PublicApiTests.approved.txt` 跟踪，变更需显式更新基线。
- 生成的 JSON 均含 `schemaVersion`；次版本允许新增字段，删除/改义需要大版本。
- 退出码与 stdout/stderr 分离属于兼容契约。

参见 [CHANGELOG.md](CHANGELOG.md) 与 [发布流程](docs/release.md)。

---

## 文档

| 文档 | 内容 |
|---|---|
| [Quickstart](docs/quickstart.md) | 安装、声明命令、配置、MCP、AOT |
| [结构化输出](docs/guide/output.md) | `RunesHelaOutput`、格式、字段投影、JSON 写入器 |
| [测试与模板](docs/guide/testing.md) | `dotnet new runeshela-cli`、`RunesHela.Testing` 主机与选项 |
| [交互提示](docs/guide/interactive.md) | `RunesHela.Prompts` 确认、文本、密钥、单选、多选 |
| [MCP 与 Agent](docs/guide/mcp-and-agents.md) | 协议协商、并发工具调用、取消、资源、客户端安装 |
| [迁移指南](docs/migration.md) | 从 System.CommandLine、Spectre.Console.Cli、ConsoleAppFramework、手写 `Main` 迁移 |
| [错误码](docs/errors.md) | 运行时 `RHL_*`、编译期 `RHLxxx`、退出码 |
| [发布流程](docs/release.md) | 版本、可信发布、回滚、供应链 |
| [基准报告](docs/benchmarks/M8-benchmark-report.md) | M0–M8 性能、AOT、打包报告 |
| [English README](README.md) | English documentation |

更深入的设计文档（`docs/00`–`docs/06`，含架构决策记录与基准报告）已全部为英文。

---

## 从源码构建

```text
dotnet restore RunesHela.slnx
dotnet build RunesHela.slnx -c Release -m:1
dotnet test tests/RunesHela.Tests -c Release
dotnet test tests/RunesHela.Generator.Tests -c Release
dotnet test tests/RunesHela.Integration.Tests -c Release
dotnet test tests/RunesHela.Performance.Tests -c Release
```

打包（运行时 + analyzer + 符号包）：

```text
dotnet pack src/RunesHela/RunesHela.csproj -c Release -o artifacts/packages
```

---

## 贡献、安全与许可

- [贡献指南](CONTRIBUTING.md)：构建、测试、DCO 签名（`git commit -s`）与 PR 检查。
- [安全策略](SECURITY.md)：私密漏洞报告与披露时间线。
- [Apache-2.0](LICENSE)，另见 [NOTICE](NOTICE)。

RunesHela 与其他 CLI 框架无关联；运行时仅依赖 BCL。

---

<p align="center">
  <img src="https://raw.githubusercontent.com/karlmoriaty/RunesHela/main/docs/assets/karlmoriaty-logo-128.png" alt="karlmoriaty" width="72" height="72"><br>
  <sub>由 <a href="https://github.com/karlmoriaty">karlmoriaty</a> 构建与维护 · 3070687583@qq.com</sub>
</p>
