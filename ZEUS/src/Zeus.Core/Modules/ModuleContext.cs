using Zeus.Core.Configuration;
using Zeus.Core.Events;
using Zeus.Core.Logging;

namespace Zeus.Core.Modules;

/// <summary>Services handed to each module at start-up.</summary>
public sealed record ModuleContext(ZeusLogger Logger, EventBus Events, AppPaths Paths, ModuleHost Host);
