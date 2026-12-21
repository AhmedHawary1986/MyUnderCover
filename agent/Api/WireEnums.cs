using System.Text.Json;
using System.Text.Json.Serialization;

namespace UnderCover.Agent.Api;

[JsonConverter(typeof(JsonStringEnumConverter<ClaimStatus>))]
public enum ClaimStatus
{
    [JsonStringEnumMemberName("waiting")]
    Waiting,
    [JsonStringEnumMemberName("in_progress")]
    InProgress,
    [JsonStringEnumMemberName("awaiting_sign_off")]
    AwaitingSignOff,
    [JsonStringEnumMemberName("decided")]
    Decided,
    [JsonStringEnumMemberName("needs_handler")]
    NeedsHandler,
}

[JsonConverter(typeof(JsonStringEnumConverter<ClaimOutcome>))]
public enum ClaimOutcome
{
    [JsonStringEnumMemberName("approve")]
    Approve,
    [JsonStringEnumMemberName("decline")]
    Decline,
    [JsonStringEnumMemberName("refer")]
    Refer,
}

[JsonConverter(typeof(JsonStringEnumConverter<TodoStatus>))]
public enum TodoStatus
{
    [JsonStringEnumMemberName("to_do")]
    ToDo,
    [JsonStringEnumMemberName("in_progress")]
    InProgress,
    [JsonStringEnumMemberName("done")]
    Done,
    [JsonStringEnumMemberName("left_for_handler")]
    LeftForHandler,
}

[JsonConverter(typeof(JsonStringEnumConverter<RunStatus>))]
public enum RunStatus
{
    [JsonStringEnumMemberName("running")]
    Running,
    [JsonStringEnumMemberName("finished")]
    Finished,
    [JsonStringEnumMemberName("stopped")]
    Stopped,
}

[JsonConverter(typeof(JsonStringEnumConverter<StepKind>))]
public enum StepKind
{
    [JsonStringEnumMemberName("tool_call")]
    ToolCall,
    [JsonStringEnumMemberName("tool_result")]
    ToolResult,
    [JsonStringEnumMemberName("section_read")]
    SectionRead,
    [JsonStringEnumMemberName("note")]
    Note,
}

public static class WireEnum
{
    // The value as the API writes it, such as awaiting_sign_off.
    public static string ToWireName(this Enum value) =>
        JsonSerializer.SerializeToElement(value, value.GetType()).GetString()!;
}
