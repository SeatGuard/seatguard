using System.ComponentModel;
using ModelContextProtocol.Server;

namespace SeatGuard.SampleMcp;

/// <summary>
/// Placeholder tools for the demo. Replace them with your own; SeatGuard only needs the tool names,
/// mapped to features in "SeatGuard:Mcp:ToolFeatures" (appsettings.json).
/// </summary>
[McpServerToolType]
public sealed class SampleTools
{
    [McpServerTool(Name = "get_summary", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Returns a short summary. Included in every paid plan.")]
    public static string GetSummary([Description("Any record ID.")] string id) =>
        $"Summary for {id}: basic information available on all plans.";

    [McpServerTool(Name = "get_detailed_report", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Returns the detailed report. Included only in higher plans.")]
    public static string GetDetailedReport([Description("Any record ID.")] string id) =>
        $"Detailed report for {id}: advanced information available only on higher plans.";

    [McpServerTool(Name = "get_help", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Explains what this server can do. Free for anyone signed in.")]
    public static string GetHelp() =>
        "This demo has a summary tool (all plans), a detailed report tool (higher plans) and this help tool (free).";
}
