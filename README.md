# Yggdrasil

Yggdrasil is a behavior tree library for .NET Standard 2.1. It shares tree definitions and task implementations across agents while keeping execution control state in independent runners. Agent data and game operations remain in the context supplied by your application.

## Packages

| Package | Purpose |
| --- | --- |
| [MackySoft.Yggdrasil](https://www.nuget.org/packages/MackySoft.Yggdrasil) | Tree construction, compilation, execution, interruption, and control state restoration |
| [MackySoft.Yggdrasil.Editing](https://www.nuget.org/packages/MackySoft.Yggdrasil.Editing) | Definition editing, editable documents, and undo/redo history |
| [MackySoft.Yggdrasil.Persistence.MessagePack](https://www.nuget.org/packages/MackySoft.Yggdrasil.Persistence.MessagePack) | MessagePack serialization of definitions and runner control state |

```sh
dotnet add package MackySoft.Yggdrasil --version 0.2.0
```

Editing and MessagePack are optional. The runtime has no Unity dependency.

## Run a tree

```csharp
using MackySoft.Yggdrasil.Compilation;
using MackySoft.Yggdrasil.Construction;
using MackySoft.Yggdrasil.Execution;
using MackySoft.Yggdrasil.Runtime;
using MackySoft.Yggdrasil.Tasks;

var tree = BehaviorTree.Define<AgentContext>(builder =>
{
    builder.Action<DoWork>();
}).Compile();

var context = new AgentContext { RemainingWork = 3 };
var runner = tree.CreateRunner();
try
{
    while (runner.Tick(context) == BehaviorStatus.Running)
    {
        // Advance your simulation between ticks.
    }
}
finally
{
    runner.Shutdown(context);
}

public sealed class AgentContext
{
    public int RemainingWork { get; set; }
}

public sealed class DoWork : IBehaviorAction<AgentContext>
{
    public BehaviorStatus Tick(in BehaviorTaskContext<AgentContext> taskContext)
    {
        if (taskContext.Context.RemainingWork > 0)
        {
            taskContext.Context.RemainingWork--;
        }
        return taskContext.Context.RemainingWork == 0
            ? BehaviorStatus.Success
            : BehaviorStatus.Running;
    }
}
```

Compile once and create a runner for each independent execution. Compilation resolves each task type once. Tasks must keep agent-specific mutable data in the supplied context; creating or restoring a runner does not create additional tasks.

Use `Sequence`, `Selector`, `ReactiveSelector`, and `When` to compose actions and conditions. Implement `IBehaviorAbortable<TContext>` when a task needs interruption notifications. The application owns the lifetime of tasks and injected services.

## Save and restore execution

```csharp
var state = runner.CaptureState();
var restored = tree.RestoreRunner(state);
if (!restored.IsSuccess)
{
    throw new InvalidOperationException(string.Join(" ", restored.Diagnostics));
}
var restoredRunner = restored.Value;
```

Control state contains only Ready/Running and the child indices leading to the running action. It contains no tree definition, task objects, services, or agent data. Capture it before shutting down the runner, alongside the application state needed by its context.

Restore against a compiled tree provided by the application. Code-defined trees remain defined by code. The application decides whether a changed game version can resume a saved path or should create a new runner and reevaluate. Definitions can be serialized separately when editable definition data is itself the authoritative source.

For MessagePack 4, add `MackySoft.Yggdrasil.Persistence.MessagePack` and compose `YggdrasilMessagePackFormatterFactory.Instance` before the default factory. Saving control state requires no task registration. To persist definitions, use `YggdrasilMessagePackFormatterFactory.ForDefinitions(...)` with the task and argument types that the definition may reference.

## Documentation

- [Runtime and control state](src/MackySoft.Yggdrasil/README.md)
- [Editing and undo/redo](src/MackySoft.Yggdrasil.Editing/README.md)
- [MessagePack serialization](src/MackySoft.Yggdrasil.Persistence.MessagePack/README.md)

## Development

Use the .NET SDK selected by `global.json` and Python 3.

```sh
bash scripts/verify.sh
```

The verification script checks formatting and dependencies, builds the solution, runs the tests, and verifies the generated packages with a separate consumer.

## Releases

All three packages use the version in `Directory.Build.props`. The release workflow verifies a matching version tag on `master`, publishes the packages to NuGet, and creates a GitHub Release after publication succeeds.

Configure a NuGet Trusted Publishing policy for repository owner `mackysoft`, repository `Yggdrasil`, and workflow file `release.yaml`. Leave Environment empty and allow new packages and versions matching `MackySoft.Yggdrasil*`. Set the repository Actions variable `NUGET_USER` to the publishing account's NuGet username. No API key secret is required.

Run `scripts/verify.sh` before pushing a version tag such as `0.2.0`. Pushing ordinary commits and pull requests only runs verification.

## License

[MIT](LICENSE)
