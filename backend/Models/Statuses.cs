namespace UnderCover.Backend.Models;

public static class ClaimStatus
{
    public const string Waiting = "waiting";
    public const string InProgress = "in_progress";
    public const string AwaitingSignOff = "awaiting_sign_off";
    public const string Decided = "decided";
    public const string NeedsHandler = "needs_handler";
}

public static class ClaimOutcome
{
    public const string Approve = "approve";
    public const string Decline = "decline";
    public const string Refer = "refer";
}

public static class RunStatus
{
    public const string Running = "running";
    public const string Finished = "finished";
    public const string Stopped = "stopped";
}

public static class TodoStatus
{
    public const string ToDo = "to_do";
    public const string InProgress = "in_progress";
    public const string Done = "done";
    public const string LeftForHandler = "left_for_handler";
}

public static class StepKind
{
    public const string ToolCall = "tool_call";
    public const string ToolResult = "tool_result";
    public const string SectionRead = "section_read";
    public const string Note = "note";
    public const string Failure = "failure";
}
