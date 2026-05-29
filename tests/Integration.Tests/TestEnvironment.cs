using Xunit;

namespace DocumentPublishing.Integration.Tests;

/// Reads required env vars at test-startup time. Throws SkipException-style
/// failure with a clear message if any are missing — the workflow is the only
/// runner that sets these, so a local `dotnet test` of this project surfaces
/// "use the integration workflow" rather than a cryptic null-ref.
internal static class TestEnvironment
{
    public static string ServiceBusNamespace =>
        Require("INTEGRATION_SB_NAMESPACE");

    public static string ServiceBusTopic =>
        Optional("INTEGRATION_SB_TOPIC") ?? "sbt-sharepoint-events";

    public static string LogAnalyticsWorkspaceId =>
        Require("INTEGRATION_LAWS_WORKSPACE_ID");

    public static TimeSpan PollTimeout =>
        TimeSpan.FromSeconds(int.Parse(Optional("INTEGRATION_POLL_TIMEOUT_SECONDS") ?? "360"));

    public static TimeSpan DeadLetterPollTimeout =>
        TimeSpan.FromSeconds(int.Parse(Optional("INTEGRATION_DEADLETTER_TIMEOUT_SECONDS") ?? "600"));

    public static TimeSpan PollInterval => TimeSpan.FromSeconds(15);

    private static string Require(string name)
    {
        var value = Environment.GetEnvironmentVariable(name);
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new SkipException(
                $"Required env var {name} not set. These tests run via the `integration` workflow (workflow_dispatch).");
        }
        return value;
    }

    private static string? Optional(string name)
    {
        var value = Environment.GetEnvironmentVariable(name);
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }
}

/// xunit doesn't ship a first-class skip; throwing this is the conventional dodge
/// (it surfaces as a failure but with a clear "not run" message in the log).
internal sealed class SkipException : Exception
{
    public SkipException(string message) : base(message) { }
}
