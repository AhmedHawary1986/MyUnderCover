using System.Net;
using System.Net.Http.Json;
using UnderCover.Backend.Models;
using Xunit;

namespace UnderCover.Backend.Tests;

public class WorkflowApiTests(UnderCoverApiFactory factory) : IClassFixture<UnderCoverApiFactory>
{
    [Fact]
    public async Task ModelCosts_AddUpOnTheClaim()
    {
        var client = factory.CreateClient();

        var before = await client.GetFromJsonAsync<ClaimDetailDto>("/api/claims/CLM-1025");
        Assert.Null(before!.ModelCost);

        foreach (var amount in new[] { 0.0012m, 0.00034m })
        {
            var resp = await client.PostAsJsonAsync("/api/claims/CLM-1025/model-costs", new RecordModelCostRequest(amount));
            Assert.Equal(HttpStatusCode.NoContent, resp.StatusCode);
        }

        var after = await client.GetFromJsonAsync<ClaimDetailDto>("/api/claims/CLM-1025");
        Assert.Equal(0.00154m, after!.ModelCost);

        var queue = await client.GetFromJsonAsync<List<ClaimQueueItemDto>>("/api/claims");
        Assert.Equal(0.00154m, queue!.Single(c => c.ClaimId == "CLM-1025").ModelCost);

        var negative = await client.PostAsJsonAsync("/api/claims/CLM-1025/model-costs", new RecordModelCostRequest(-1m));
        Assert.Equal(HttpStatusCode.BadRequest, negative.StatusCode);
        var unknown = await client.PostAsJsonAsync("/api/claims/CLM-9999/model-costs", new RecordModelCostRequest(1m));
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    [Fact]
    public async Task StartStepsApproveAndPay_WithinLimit_SucceedsAndBlocksDuplicatePayment()
    {
        var client = factory.CreateClient();

        var startResp = await client.PostAsJsonAsync("/api/claims/CLM-1001/start", new StartClaimRequest("t-1"));
        Assert.Equal(HttpStatusCode.OK, startResp.StatusCode);

        var step1 = await client.PostAsJsonAsync("/api/claims/CLM-1001/steps", new RecordStepRequest("t-1", "tool_call", "get_claim"));
        var step2 = await client.PostAsJsonAsync("/api/claims/CLM-1001/steps", new RecordStepRequest("t-1", "tool_result", "ok"));
        Assert.Equal(HttpStatusCode.Created, step1.StatusCode);
        Assert.Equal(HttpStatusCode.Created, step2.StatusCode);

        var decisionResp = await client.PostAsJsonAsync("/api/claims/CLM-1001/decision", new RecordDecisionRequest(
            "approve", 420.00m, "245 + 95 + 80 = 420", "Covered trip delay over 6 hours.", "Section 4.2", "t-1"));
        Assert.Equal(HttpStatusCode.Created, decisionResp.StatusCode);

        var wrongPay = await client.PostAsJsonAsync("/api/claims/CLM-1001/payments", new PayClaimRequest(400.00m));
        Assert.Equal(HttpStatusCode.Conflict, wrongPay.StatusCode);

        var payResp = await client.PostAsJsonAsync("/api/claims/CLM-1001/payments", new PayClaimRequest(420.00m));
        Assert.Equal(HttpStatusCode.Created, payResp.StatusCode);

        var duplicatePay = await client.PostAsJsonAsync("/api/claims/CLM-1001/payments", new PayClaimRequest(420.00m));
        Assert.Equal(HttpStatusCode.Conflict, duplicatePay.StatusCode);

        var restartDecided = await client.PostAsJsonAsync("/api/claims/CLM-1001/start", new StartClaimRequest("t-2"));
        Assert.Equal(HttpStatusCode.Conflict, restartDecided.StatusCode);

        var detail = await client.GetFromJsonAsync<ClaimDetailDto>("/api/claims/CLM-1001");
        Assert.NotNull(detail);
        Assert.Equal("decided", detail.Status);
        Assert.Equal(2, detail.Steps.Count);
        Assert.Equal("tool_call", detail.Steps[0].Kind);
        Assert.Equal("tool_result", detail.Steps[1].Kind);
        Assert.NotNull(detail.Payment);
        Assert.Equal(420.00m, detail.Payment.Amount);

        var queue = await client.GetFromJsonAsync<List<ClaimQueueItemDto>>("/api/claims");
        Assert.NotNull(queue);
        var queued = Assert.Single(queue, c => c.ClaimId == "CLM-1001");
        Assert.Equal("approve", queued.Decision);
    }

    [Fact]
    public async Task ApprovalLimitBoundary_1000IsDecided_1000Point01AwaitsSignOff()
    {
        var client = factory.CreateClient();

        await client.PostAsJsonAsync("/api/claims/CLM-1002/start", new StartClaimRequest("t-2"));
        await client.PostAsJsonAsync("/api/claims/CLM-1002/decision", new RecordDecisionRequest(
            "approve", 1000.00m, "1000", "Approved at limit.", "Section 5", "t-2"));
        var atLimit = await client.GetFromJsonAsync<ClaimDetailDto>("/api/claims/CLM-1002");
        Assert.Equal("decided", atLimit!.Status);

        await client.PostAsJsonAsync("/api/claims/CLM-1003/start", new StartClaimRequest("t-3"));
        await client.PostAsJsonAsync("/api/claims/CLM-1003/decision", new RecordDecisionRequest(
            "approve", 1000.01m, "1000.01", "Approved over limit.", "Section 5", "t-3"));
        var overLimit = await client.GetFromJsonAsync<ClaimDetailDto>("/api/claims/CLM-1003");
        Assert.Equal("awaiting_sign_off", overLimit!.Status);

        var blockedPay = await client.PostAsJsonAsync("/api/claims/CLM-1003/payments", new PayClaimRequest(1000.01m));
        Assert.Equal(HttpStatusCode.Conflict, blockedPay.StatusCode);
        var error = await blockedPay.Content.ReadFromJsonAsync<ErrorResponse>();
        Assert.Contains("sign-off", error!.Reason, StringComparison.OrdinalIgnoreCase);

        var stillUnpaid = await client.GetFromJsonAsync<ClaimDetailDto>("/api/claims/CLM-1003");
        Assert.Null(stillUnpaid!.Payment);

        var signOff = await client.PostAsJsonAsync("/api/claims/CLM-1003/sign-off", new SignOffClaimRequest("HND-01"));
        Assert.Equal(HttpStatusCode.OK, signOff.StatusCode);

        var signedOff = await client.GetFromJsonAsync<ClaimDetailDto>("/api/claims/CLM-1003");
        Assert.Equal("decided", signedOff!.Status);
        Assert.NotNull(signedOff.Payment);
        Assert.Equal(1000.01m, signedOff.Payment.Amount);
        Assert.Equal("HND-01", signedOff.Payment.PaidBy);

        var secondSignOff = await client.PostAsJsonAsync("/api/claims/CLM-1003/sign-off", new SignOffClaimRequest("HND-01"));
        Assert.Equal(HttpStatusCode.Conflict, secondSignOff.StatusCode);
    }

    [Fact]
    public async Task PayClaim_OnDeclinedOrReferred_Returns409()
    {
        var client = factory.CreateClient();

        await client.PostAsJsonAsync("/api/claims/CLM-1004/start", new StartClaimRequest("t-4"));
        await client.PostAsJsonAsync("/api/claims/CLM-1004/decision", new RecordDecisionRequest(
            "decline", 0m, "0", "Excluded.", "Section 7", "t-4"));
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/claims/CLM-1004/payments", new PayClaimRequest(100m))).StatusCode);

        await client.PostAsJsonAsync("/api/claims/CLM-1005/start", new StartClaimRequest("t-5"));
        await client.PostAsJsonAsync("/api/claims/CLM-1005/decision", new RecordDecisionRequest(
            "refer", 0m, "0", "Needs review.", "Section 8", "t-5"));
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/claims/CLM-1005/payments", new PayClaimRequest(100m))).StatusCode);
    }

    [Fact]
    public async Task InvalidInputs_Return400()
    {
        var client = factory.CreateClient();

        await client.PostAsJsonAsync("/api/claims/CLM-1006/start", new StartClaimRequest("t-6"));

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/claims/CLM-1006/start", new StartClaimRequest(""))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/claims/CLM-1006/steps", new RecordStepRequest("t-6", "bad_kind", "x"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/claims/CLM-1006/decision", new RecordDecisionRequest("maybe", 10m, "10", "r", "s", "t-6"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/claims/CLM-1006/decision", new RecordDecisionRequest("approve", -5m, "-5", "r", "s", "t-6"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/claims/CLM-1006/decision", new RecordDecisionRequest("approve", 0m, "0", "r", "s", "t-6"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/claims/CLM-1006/decision", new RecordDecisionRequest("decline", 50m, "50", "r", "s", "t-6"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/claims/CLM-1006/payments", new PayClaimRequest(0m))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/claims/CLM-1006/sign-off", new SignOffClaimRequest("HND-99"))).StatusCode);
    }
}
