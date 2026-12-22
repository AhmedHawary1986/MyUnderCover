using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using UnderCover.Agent.Api;
using UnderCover.Agent.Harness;
using UnderCover.Evals.Payout;
using UnderCover.Evals.Tools;

namespace UnderCover.Evals;

public sealed record AgentAnswer(ClaimOutcome Decision, decimal Payout, string Rationale, decimal Cost);

// Decides one claim from its file, the policy record and the policy wording, with or without the payout tool.
public sealed class EvalAgent(AgentHarness harness, PayoutRules rules, string policyWording, bool withPayoutTool)
{
    private const string Instructions =
        """
        You are a claims handler at UnderCover Travel Insurance.
        Decide the claim you are given, using the policy wording below and the customer's policy record.

        Choose one decision:
        - approve: the wording covers the claim and the required documents are attached. Work out the payout using section 10.
        - decline: the wording does not cover the claim.
        - refer: a colleague needs to look at it, because a required document is missing, or the story and the documents disagree, or the wording does not settle the question.

        Use your tools to record your decision.
        """;

    private const string PayoutToolLine =
        "Use the payout tool to work out the payout on an approved claim, and record the payout it returns.";

    private static readonly JsonSerializerOptions Indented = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly string _instructions =
        $"{Instructions}\n{(withPayoutTool ? $"{PayoutToolLine}\n" : string.Empty)}\n{policyWording}";

    private readonly IReadOnlyList<AITool> _tools =
        withPayoutTool ? [DecisionTools.RecordDecision, DecisionTools.CalculatePayout] : [DecisionTools.RecordDecision];

    // A claim with no decision recorded would go to a handler, so it counts as a referral.
    public async Task<AgentAnswer> DecideAsync(EvalCase evalCase, string sessionId)
    {
        var context = new DecisionContext(evalCase.Policy, rules);
        await using var services = new ServiceCollection().AddSingleton(context).BuildServiceProvider();
        var cost = 0m;
        await harness.RunAsync(new AgentTask
        {
            Name = nameof(EvalAgent),
            SessionId = sessionId,
            Instructions = _instructions,
            Prompt = $"# Policy record\n\n{Format(evalCase.PolicyRecord)}\n\n# Claim\n\n{Format(evalCase.Claim)}",
            Tools = _tools,
            Services = services,
            InvokeTool = (call, ct) => call.Function.InvokeAsync(call.Arguments, ct),
            RecordModelCall = (call, _) =>
            {
                cost += call.Cost;
                return Task.CompletedTask;
            },
            TimeLimit = TimeSpan.FromMinutes(5),
        });

        var decision = context.Decision ?? new RecordedDecision(ClaimOutcome.Refer, 0, "Nothing recorded");
        return new AgentAnswer(decision.Decision, decision.Payout, decision.Rationale, cost);
    }

    private static string Format(JsonElement record) => JsonSerializer.Serialize(record, Indented);
}
