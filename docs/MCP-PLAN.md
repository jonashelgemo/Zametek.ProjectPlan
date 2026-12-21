# Plan for the MCP server

This document is the plan to let an AI agent work with the plan that is open in the desktop application, through the Model Context Protocol (MCP). It records the decisions, the design, the phases and the risks.

Status: the maintainer took the recommendation for each point in [Open decisions](#open-decisions) (2026-12-02). Phases 0 and 1 are finished (refer to [Phase 1: the results](#phase-1-the-results)). On 2026-12-18 the maintainer added a use: an agent builds a new plan from an architecture (refer to [Building a plan from an architecture](#building-a-plan-from-an-architecture)). Phases 2 and 3 are finished (refer to [Phases 2 and 3: the results](#phases-2-and-3-the-results)). Phase 4 is not started.

## What the work gives to a user

A user iterates on a plan together with an agent, such as Claude Code. The user keeps the plan open in the desktop application. The agent reads the plan and changes it, and the window shows each change at once. The agent can:

- read the project: its scenarios, the activities, the dependencies, the resources, the work streams, the holidays, the metrics and the compilation errors
- make a new scenario of its own from the scenario on show, and change that scenario: the activities, the dependencies, the estimates, the resources, the work streams, the holidays and the start of the project
- run the schedule simulation of a scenario that it may change
- compare scenarios: their metrics side by side, and what is different between them.

The work is non-destructive. An agent changes only a scenario that allows it. The user's own scenarios do not allow it until the user says so. An agent never saves the project. The user decides what to keep, as with any change made in the window.

## The decisions

The maintainer made these decisions before the plan was written:

- **The server is local only.** No remote server, no HTTP endpoint, no API key. `zpp serve` does not change.
- **The agent works on the open plan only.** The tools act on the project in the desktop application. There are no tools that work on files on the disk.
- **The agent reads and changes the plan.** The changes cover everything that a user changes when they iterate on a solution: the activities, the dependencies, the resources, the work streams, the holidays and the settings of the scenario.
- **The server is opt-in.** A setting of the desktop application switches it on. It is off by default.
- **Each scenario has a switch: agents may change it.** The switch is off for each scenario that exists, and for each scenario that a user makes. It is on for each scenario that an agent makes. The user can turn it on or off for any scenario. Thus a base version stays read-only for agents, and the agents iterate in scenarios of their own.
- **The agent can compare options.** An option is a scenario.
- **The agent can start a new plan** (2026-12-18). `new_project` replaces the open project with an empty one, but only when the open project has no unsaved changes. The base scenario of the new project allows agents. The agent can also build into a branch of an existing plan.
- **The architecture comes from Napkin** (2026-12-18). The agent reads the IDesign design through the Napkin MCP server and turns it into activities and dependencies. The server of this application knows nothing of Napkin.

## The design

### The parts, in the terms of IDesign

The repository already has the layers. MCP is one more client. The work adds no business logic of its own: each tool calls what a panel of the desktop calls.

```
Clients     Desktop panels       MCP tools (new)       zpp, zpp serve
                 │                     │                     │
Managers   ICoreViewModel,      PlanAgentManager (new)   JobRunner
           IProjectScenario-    over the same view
           ManagerViewModel     models as the panels
Engines    GraphCompilation, ResourceScheduling, MetricCalculation,
           Simulation (no change)
Access     ProjectFileOpen/Save, imports and exports (no change)
```

- **The tools** are thin. Each one checks its arguments, calls the manager, and gives back a result as JSON. They use the official C# SDK, `ModelContextProtocol` (version 2.4.0 when the plan was written).
- **The manager** (`PlanAgentManager`, behind the contract `IPlanAgentManager`) holds the rules of the work: the switch of the scenarios, the order of the calls into the core, and the compile after a change. It calls `ICoreViewModel` and `IProjectScenarioManagerViewModel` exactly as the panels do. It never reads or writes a file.
- **A host** (`McpSocketHost`) listens on the socket, and runs one MCP server for each connection, over the stream of the connection.

### The connection

An agent starts `zpp mcp`. It speaks MCP on its standard input and output, which is how Claude Code starts a local server:

```
claude mcp add projectplan -- zpp mcp
```

`zpp mcp` is a pipe. It connects to a Unix domain socket of the desktop application, and copies the bytes in both directions until either side closes. It does not read the messages. Thus the desktop application runs the MCP server itself, and there is no second protocol between `zpp` and the desktop to keep in step.

- **The socket** is in the folder of the settings of the user, next to `UserSettings.json`: for example `~/.config/Zametek/projectplan.net/mcp.sock`. `zpp` and the desktop application find it in the same way, from one shared helper.
- **Only the user can connect.** The socket has mode 600 on Linux and macOS. On Windows, its access list holds that user alone. These are the rules that `zpp serve` uses for its socket (`UnixSocketFileHelper.RestrictToOwner`). The work moves the parts of that helper that do not depend on Kestrel to a shared place, and `zpp serve` and the desktop both use them. The behavior of `zpp serve` does not change.
- **A socket that a killed application left behind** is removed, by the rules that `zpp serve` uses (`IsServedAsync`, `IsLeftBehind`).
- **A second window of the application** finds the socket in use. It does not listen, and it writes a warning to its log. The first window keeps the agents.
- **When the desktop application does not run, or its setting is off,** `zpp mcp` writes one line to the standard error stream and exits with a code of its own. The agent then reports that the server failed to connect.

`zpp mcp` never builds the engine. The rule of `zpp --server` applies: a run that only sends bytes somewhere else loads nothing of the view models.

### The setting of the desktop application

A new setting, `AllowAgentConnections`, is off by default. It follows `KeepRecoveryCopy` through each layer:

- `AppSettingsModel` and its stored version (`v0_6_1.AppSettingsModel`), with the default false
- `ISettingService`, `SettingServiceBase` and the `SettingService` of the desktop
- `IMainViewModel` and `MainViewModel`, with a command that toggles it
- a menu item with a check box, next to "Keep Recovery Copy", with its text in `Menus.resx`.

The host starts when the setting turns on and stops when it turns off. The Browser head has no host: it has no socket, and the setting is not shown there.

### The switch of a scenario

A scenario node gets a new member, `IsAgentEditable`, next to `IsTracked`. The node view model shows it as `IsTracked` is shown, and the browser of the scenarios gets a menu item to toggle it. An agent cannot toggle the switch. Only the user can.

The member is part of the project file. The nodes are still stored as `v0_6_0.ProjectScenarioNodeModel`, and so the change needs a new version of the file, v0.6.3, with its converter, its mapping, `zpp.schema.json`, [PROJECT-FILE.md](PROJECT-FILE.md) and the tests of the schema. A file of an older version loads with the switch off for each scenario. Refer to [Open decisions](#open-decisions) for the alternative, a reserved tag.

### The rule for a change

Each tool that changes the plan does the same check first: the scenario on show must have `IsAgentEditable`. If it does not, the tool changes nothing. It answers with an error that names the scenario and tells the agent to call `branch_scenario`.

`branch_scenario` makes the scenario of the agent. It needs one new public seam of the scenario manager, `BranchLoadedProjectScenario(name, labels)`, which does what Duplicate and Load do in the browser, without the dialogs:

1. `BuildProject()`, so that the scenario on show keeps the edits that it has
2. `ProjectScenarioNodeHelper.CloneSubtrees` of the node on show, under the same parent, with a unique name (the name that the agent gives, or a name from the time)
3. the tag `agent` on the clone, and `IsAgentEditable` on
4. the load of the clone, so that the window shows it.

The core and the panels do not change for this. A cut and paste reloads its clone in the same way.

### The threads

The MCP server runs each call on the thread pool. A panel runs its commands on the thread pool too (`Task.Run`). Thus the manager follows the rules of [ARCHITECTURE.md](ARCHITECTURE.md) section 7 as each panel does:

- A change calls the method of the core that the panel calls: `AddManagedActivities`, `UpdateManagedActivities`, `RemoveManagedActivities`, `UpdateManagedResourceIds`, and the setters of `ResourceSettings`, `WorkStreamSettings`, `HolidaySettings` and `RequestedProjectStart`.
- The duration, the estimates and the dependencies of an activity change as a cell of the grid changes them: `BeginEdit`, the setters, `EndEdit` (as `SetActivityDuration` does).
- After a change, the manager calls `ReviseTrackers()` and then `RunAutoCompile()`, in that order, as the panels do. The answer of the tool waits for the compile, and it gives the new finish, the change of each main metric, and the compilation errors.
- One call can hold many changes, for example ten activities. They go to the core as one batch, and the plan compiles one time.
- Calls from agents run one at a time. A second call waits for the first. The core allows changes from two threads, but the order of two agents' changes would then be a matter of luck.
- Nothing reads the wall clock. The time comes from `IDateTimeCalculator`.

When automatic compilation is off, a change does not compile. The answer says that the outputs are stale, and the agent can call `compile`.

### The tools

The names are short verbs, as in other MCP servers. Each tool that takes ids takes the ids that the window shows.

Read (any scenario):

- `get_project`: the title, the file, whether there are changes that are not saved, and the tree of the scenarios, each with its id, name, tags, `IsTracked`, `IsAgentEditable` and whether it is on show
- `get_scenario`: the scenario on show: its start and finish, its main metrics, whether the outputs are stale, and its compilation errors
- `list_activities`: each activity with its id, name, the three estimates, the dependencies, the planning dependencies, the resource dependencies, the successors, the target resources and work streams, the constraint dates, the schedule (earliest and latest start and finish, slack), and whether it is critical
- `list_resources`, `list_work_streams`, `list_holidays`
- `get_metrics`: the metrics of the project and of each resource
- `get_simulation`: the settings of the simulation and its last result, if there is one.

Scenarios:

- `new_project`: an empty project in the place of the open one, only when the open project has no unsaved changes. Its base scenario allows agents
- `load_scenario`: shows another scenario in the window. The scenario on show keeps its edits, as when a user changes the scenario
- `branch_scenario`: makes a scenario of the agent from the scenario on show, and shows it
- `rename_scenario`: only a scenario with `IsAgentEditable`.

Changes (only the scenario on show, and only with `IsAgentEditable`):

- `add_activities`, `update_activities`, `remove_activities`, `add_milestone`. An update changes only the members that it names, also the dependencies and the planning dependencies
- `save_resources` (an id that exists is changed, a new id is added), `remove_resources`, `set_resource_defaults`
- `save_work_streams`, `remove_work_streams`
- `save_holidays`, `remove_holidays`: a holiday is a date with an optional rule of recurrence, as in the Holidays panel
- `set_project_start`
- `set_calendar`: the days that are not working days (none, the weekends, or the holidays). Holidays count only with the custom calendar
- `set_simulation_settings`, `run_simulation`
- `compile`.

No tool saves, opens, imports, exports, or removes a scenario. Those stay with the user.

### Comparing options

`compare_scenarios` takes two or more scenarios, and one of them as the base. It answers with:

- the main metrics of each scenario side by side, and the difference from the base: the finish, the duration, the costs, the billings, the effort, the risk metrics, and the result of the simulation where there is one
- what changed from the base: the activities added, removed and changed (field by field), the dependencies, the resources, the work streams, the holidays and the start.

The difference is a pure function of two `ProjectScenarioModel` values. It has its own tests and needs no view model.

The metrics come from the scenarios themselves, as the scenario chart gets them (`BuildTrackedMetrics`). The scenario on show has fresh metrics. Another scenario has the metrics of its last compile, which can be stale, for example in a file that a program wrote. The answer says which metrics are fresh. Phase 4 decides whether to compile each scenario in a job of the engine, on a copy of the project (`BuildProjectCopy`), so that the window does not change. Refer to [The risks](#the-risks).

### Where the files go

These follow [ARCHITECTURE.md](ARCHITECTURE.md) section 13:

- `src/Zametek.Mcp.ProjectPlan`, a new library: `Contracts` (`IPlanAgentManager`), `Models` (the records that the tools answer with), `Tools` (one class for each group of tools), `Server` (`McpSocketHost`), and `PlanAgentManager` at its root
- `src/Zametek.ViewModel.ProjectPlan`: the new public seams of the scenario manager, the switch of the node, and the shared socket helper next to `FileStreamHelper`
- `src/Zametek.ProjectPlan.Desktop`: the registration of the host in `DesktopPlatformModule`, and the start and stop of the host when the setting changes
- `src/Zametek.ProjectPlan.CommandLine/Mcp`: `zpp mcp`, a command next to `serve` that `Program.MainAsync` finds by its first word
- `test/Zametek.Mcp.ProjectPlan.Tests`, with the same folders.

### The tests

- The manager against a real `CoreViewModel` with no UI, as the view model tests make it: each change, the refusal on a scenario without the switch, and the branch.
- The tools from end to end through an MCP client of the SDK, over a stream in memory.
- `zpp mcp` against a socket of a test, also when nothing listens.
- The new version of the file: a file of v0.6.2 loads with the switch off, and a save and a load keep the switch. The test of the schema covers the new member.
- The difference of two scenarios, with data of its own.

### Building a plan from an architecture

A user designs a system in Napkin, in the terms of IDesign. The user then asks the agent to plan the project. The agent:

1. reads the design with the tools of Napkin: the components, and the use cases as call chains
2. calls `new_project`, or `branch_scenario` in a plan that exists
3. adds the work streams, the resources and the holidays
4. adds the activities in one call of `add_activities`, with the ids and the dependencies of each
5. reads the finish, the critical path and the metrics, and iterates in new branches.

The rules of the mapping belong to the agent, not to this server. The instructions of the server name the usual rules of the method of IDesign: one activity for each component, a component that calls another depends on it, and the activities that are not code (requirements, architecture, the test plan, system tests). The server checks only the plan itself: the ids, the dependencies and the compile.

`add_activities` takes the ids of the activities from the agent, so that one call can hold the activities and the dependencies between them. An id that exists already is an error, and the call changes nothing.

## The phases

| Phase | Work                                                  |
|-------|-------------------------------------------------------|
| 0     | Build with devenv. Prove the SDK over a socket.       |
| 1     | Setting, socket, host, `zpp mcp`, read tools.         |
| 2     | The switch, file v0.6.3, new project, branch, load.   |
| 3     | The change tools.                                     |
| 4     | Compare scenarios.                                    |
| 5     | Documents, changelog, TODO.                           |

Each phase ends with the build, the tests, and a check in the real application with Claude Code. Phase 5 writes a guide for users (how to switch it on, how to add the server to an agent, and what the agent can and cannot do), a section in [COMMAND-LINE.md](COMMAND-LINE.md) for `zpp mcp`, and a section in [ARCHITECTURE.md](ARCHITECTURE.md) for the host and its threads.

## The risks

- **A change from the pool while the user types in a grid.** The core allows this, and the panels do it already. But a cell that the user is editing can hold an old value until the user leaves it. Phase 3 checks this in the real application.
- **The panels of the settings keep their own lists.** The Resources panel builds a `ResourceSettingsModel` from its own rows and sets it on the core. A change from the manager must reach those rows, or the next apply of the panel writes the old resources back. Phase 3 checks how each settings panel follows the core, before it adds the tools of that panel.
- **Fresh metrics for a comparison.** A job of the engine in the desktop needs the engine's own container, and `ProjectPlanEngine.Initialize` sets up ReactiveUI, which the desktop has already set up with Avalonia. Phase 4 proves this or keeps the stored metrics.
- **The size of the answers.** A plan of a thousand activities makes a large answer. `list_activities` takes a filter (ids, critical only, a work stream) and gives a page at a time.
- **An agent that changes too much.** The switch keeps the user's scenarios safe, and nothing is saved without the user. The recovery copy keeps the work of the window if the application stops.

## Open decisions

The maintainer took the recommendation for each point (2026-12-02): the switch is a member of the node in v0.6.3, holidays are for the whole plan, an agent may show another scenario, an agent may not remove a scenario, and a scenario of an agent is not tracked.

1. **Where the switch is kept.** In the file, as a member of the node in a new version v0.6.3 (recommended: it is a real switch, as `IsTracked` is, and a user cannot make it by mistake). The alternative is a reserved tag, for example `agent-editable`. A tag needs no new version of the file, and the browser can show and toggle it already. But a user can type it by hand, and its meaning is hidden in a name.
2. **Holidays of one person.** A holiday is for the whole plan. The plan has no time off for one resource, and the scheduling library does not know of it. Thus "add vacations" in this plan means holidays of the whole plan. Time off for one person is work in the scheduling library first, and is not in this plan.
3. **Whether the agent may show another scenario.** `load_scenario` changes what the window shows, but it changes no data (recommended: allow it, because a comparison and an iteration need it).
4. **Whether the agent may remove its own scenarios.** Recommended: no. The user removes them in the browser.
5. **Whether a scenario of an agent is tracked.** Recommended: no. The user decides what goes on the scenario chart.

## Phase 1: the results

Phases 0 and 1 were done together on 2026-12-02. An agent can now read the open plan. It cannot change it yet.

### What exists now

- **The setting.** Settings > Allow Agent Connections (MCP), off by default, kept in `UserSettings.json` as `AllowAgentConnections`. The Browser head does not show it (`MainView.CanHostAgents`).
- **The host.** `AgentSocketHost` listens on `mcp.sock` in the folder of the settings (`SettingFileHelper.DefaultAgentSocketLocation`), while the setting is on. The application starts it after the main window shows, and stops it at the end. Each connection gets its own MCP server over the stream of the connection.
- **The manager and the read tools.** `PlanAgentManager` and `PlanReadTools`: `get_project`, `get_scenario`, `list_activities`, `list_resources`, `list_work_streams`, `list_holidays`, `get_metrics` and `get_simulation`. Each tool says that it only reads (`readOnlyHint`).
- **`zpp mcp`.** The pipe between an agent and the socket, with `--socket` for another socket and `--help`. It exits with 5 when no application takes agents, and says how to turn them on.
- **The tests.** `Zametek.Mcp.ProjectPlan.Tests` runs the manager against the view models of the engine's container with the sample plans, and an agent over a real socket, on the wire. `AgentBridgeTests` in the tests of `zpp` runs the pipe.

### Decisions in phase 1

- **The core of the SDK only.** `ModelContextProtocol.Core` 2.4.0 has `McpServer.Create` over a `StreamServerTransport`, and the tools come from `McpServerTool.Create` of the methods that have `McpServerTool`. The application needs none of the hosting of the SDK.
- **The tests speak the wire.** Version 2.4.0 of the SDK has no client over a plain stream. A test client (`JsonRpcLineClient`) sends and reads the JSON-RPC messages, one to a line. This also holds the framing that `zpp mcp` passes on.
- **The answers reuse the models.** The resources, the work streams, the holidays, the metrics and the simulation are the models of `Zametek.Common.ProjectPlan`, as they are. Only the tree of the scenarios, the state of the scenario and the activities have records of their own, because the view models hold them in a shape that an agent cannot read.
- **Shared code moved, and did not get a copy.** `SettingFileHelper` moved from the desktop to the view models, so that `zpp` finds the socket where the desktop makes it. The rules of a socket that are not of Kestrel (`RestrictToOwner`, `IsServedAsync`, `IsLeftBehind`) moved to `LocalSocketFile`, and `UnixSocketFileHelper` of `zpp serve` calls them with its own messages. `GetNodePath` of the scenario manager is now public, so that a tool gives the path that the scenario chart gives.

### What is not done

- The switch of a scenario, the branch and the tools that change the plan (phases 2 and 3), and the comparison (phase 4).
- The guide for users and the sections of COMMAND-LINE.md and ARCHITECTURE.md (phase 5). `zpp mcp --help` says how to use it.
- A check in the real application with Claude Code. The tests run the host over a real socket, but nobody has yet used it from the window.
- Three tests of `zpp serve` fail on macOS, also before this work (refer to the entry in [TODO.md](TODO.md)). A connection to a file that is not a socket gives `ENOTSOCK` on macOS, and Linux gives `ECONNREFUSED`, which is the one answer that `IsServedAsync` takes for "nothing listens". The host of the agents takes such a file for one that it cannot use, and leaves it alone.

## Phases 2 and 3: the results

### What exists now

- **The switch.** `IsAgentEditable` on each scenario node, in file v0.6.3. A file of v0.6.2 or older opens with the switch off. The browser of the scenarios has a toggle with a bot icon next to the eye of tracking.
- **The scenario tools.** `new_project`, `branch_scenario`, `load_scenario` and `rename_scenario`, over three new seams of the scenario manager: `BranchLoadedProjectScenario`, `LoadProjectScenario` and `RenameProjectScenarioNode`.
- **The change tools.** Each tool in [The tools](#the-tools), and `set_calendar`. Each change checks all of its input before it changes anything.

### Decisions in phases 2 and 3

- **The metrics of an answer.** The window builds the metrics in a cascade that runs after each compile, a moment later. A change therefore builds them itself, on its own thread, as `JobRunner` does, so that its answer has the new finish.
- **The calendar is a change tool.** The sample plans have no non-working days, and so a holiday has no effect until the calendar is custom.
- **Saved changes, not adds and updates, for the settings.** `save_resources`, `save_work_streams` and `save_holidays` add an item with a new id and change an item with an id that exists.
- **A copy keeps the switch.** A scenario that the user copies or pastes keeps the switch of its source, as it keeps the other members of the node.
- **The errors for the agent.** The SDK hides the message of an exception. The tools therefore turn a refusal (`AgentRuleException`, and the `InvalidOperationException` of a seam) into an `McpException`, whose message the agent reads.

### What is not done

- Phase 4 (compare scenarios) and phase 5 (documents and changelog).
- The plans of the tests of `zpp` stay at v0.6.1 and v0.6.2, so that those tests keep the read of older files. The check of the schema against the plans of the latest version thus finds only the fixture of v0.6.3.

