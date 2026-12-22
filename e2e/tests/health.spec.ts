import { type APIRequestContext, expect, test } from "@playwright/test";

const API = "http://localhost:5000";

async function startRun(
  request: APIRequestContext,
  claimIds: string[],
  cap: number | null = null,
): Promise<number> {
  const run = await request.post(`${API}/api/model-runs`, {
    data: { model: "openai/gpt-6-luna", cap },
  });
  const { modelRunId } = await run.json();
  const todos = await request.post(
    `${API}/api/model-runs/${modelRunId}/todos`,
    {
      data: {
        items: claimIds.map((claimId) => ({
          text: `Work claim ${claimId}`,
          claimId,
        })),
      },
    },
  );
  expect(todos.status()).toBe(201);
  return modelRunId;
}

test.describe("UnderCover Claims Pilot", () => {
  test("queue shows 25 waiting claims with CLM-1001 first", async ({
    page,
  }) => {
    await page.goto("/");
    const rows = page.locator("tbody tr");
    await expect(rows).toHaveCount(25);
    await expect(rows.first()).toContainText("CLM-1001");
    await expect(rows.first()).toContainText("Waiting");
  });

  test("claim decided through the API shows decision, reason, section, and payment", async ({
    page,
    request,
  }) => {
    const modelRunId = await startRun(request, ["CLM-1001"]);
    await request.post(`${API}/api/claims/CLM-1001/start`, {
      data: { threadId: "e2e-1", modelRunId },
    });
    await request.post(`${API}/api/claims/CLM-1001/steps`, {
      data: {
        threadId: "e2e-1",
        kind: "tool_call",
        text: "get_claim(CLM-1001)",
      },
    });
    await request.post(`${API}/api/claims/CLM-1001/decision`, {
      data: {
        decision: "approve",
        payout: 420.0,
        calculation: "245 + 95 + 80 = 420",
        reason: "Covered trip delay over 6 hours with receipts.",
        policySection: "Section 4.2",
        threadId: "e2e-1",
      },
    });
    for (const cost of [0.0012, 0.0003]) {
      const costResp = await request.post(
        `${API}/api/claims/CLM-1001/model-calls`,
        {
          data: {
            model: "openai/gpt-6-luna",
            provider: "OpenAI",
            cost,
            durationMs: 2100,
          },
        },
      );
      expect(costResp.status()).toBe(204);
    }
    const payResp = await request.post(`${API}/api/claims/CLM-1001/payments`, {
      data: { amount: 420.0 },
    });
    expect(payResp.status()).toBe(201);

    await page.goto("/");
    const clm1001Row = page.locator("tbody tr", { hasText: "CLM-1001" });
    await expect(clm1001Row).toContainText("Approved");
    await expect(clm1001Row).toContainText("Correct");
    await expect(clm1001Row).toContainText("$0.0015");
    await expect(clm1001Row).toContainText("4.2 s");
    await expect(page.getByTestId("score")).toHaveText(
      "Correct claims: 1Wrong claims: 0",
    );
    await clm1001Row.click();

    await expect(page).toHaveURL(/\/claims\/CLM-1001$/);
    await expect(
      page
        .getByRole("region", { name: "Claim", exact: true })
        .getByText("Decided"),
    ).toBeVisible();
    await expect(
      page.getByText("Covered trip delay over 6 hours with receipts."),
    ).toBeVisible();
    await expect(page.getByText("Section 4.2")).toBeVisible();
    await expect(page.getByTestId("payment-info")).toContainText("$420.00");
    await expect(page.getByText("get_claim(CLM-1001)")).toBeVisible();
    await expect(page.getByTestId("model-cost")).toHaveText("$0.0015");
    await expect(page.getByTestId("model-duration")).toHaveText("4.2 s");
    await expect(page.getByTestId("evaluation")).toContainText("Correct");
    await expect(page.getByTestId("models-used")).toHaveText(
      "openai/gpt-6-lunaProvider: OpenAI",
    );
  });

  test("over-limit approval waits for sign-off, refuses payment, and signs off as Dana Whitfield", async ({
    page,
    request,
  }) => {
    const modelRunId = await startRun(request, ["CLM-1003"]);
    await request.post(`${API}/api/claims/CLM-1003/start`, {
      data: { threadId: "e2e-3", modelRunId },
    });
    await request.post(`${API}/api/claims/CLM-1003/decision`, {
      data: {
        decision: "approve",
        payout: 1450.0,
        calculation: "1450.00",
        reason: "Covered claim above handler sign-off threshold.",
        policySection: "Section 3.1",
        threadId: "e2e-3",
      },
    });
    const refusedPay = await request.post(
      `${API}/api/claims/CLM-1003/payments`,
      {
        data: { amount: 1450.0 },
      },
    );
    expect(refusedPay.status()).toBe(409);

    await page.goto("/");
    const clm1003Row = page.locator("tbody tr", { hasText: "CLM-1003" });
    await expect(clm1003Row).toContainText(
      "Approved$1,450.00Approved$3,750.00Incorrect",
    );
    await expect(page.getByTestId("score")).toHaveText(
      "Correct claims: 1Wrong claims: 1",
    );

    await page.goto("/claims/CLM-1003");
    await expect(page.getByText("Waiting for sign-off")).toBeVisible();
    await expect(page.getByTestId("evaluation")).toContainText("Incorrect");
    await expect(page.getByTestId("evaluation")).toContainText("$3,750.00");

    await page.getByLabel("Handler").selectOption("HND-01");
    await page.getByRole("button", { name: "Sign off" }).click();

    await expect(page.getByText("Decided")).toBeVisible();
    await expect(page.getByTestId("payment-info")).toContainText("$1,450.00");
    await expect(page.getByTestId("payment-info")).toContainText("HND-01");
  });

  test("instructions page is read only", async ({ page }) => {
    await page.goto("/instructions");
    await expect(page.getByTestId("queue-instructions")).toContainText(
      "Running the Queue",
    );
    await expect(page.getByTestId("claim-instructions")).toContainText(
      "Working a Claim",
    );
    await expect(page.locator("textarea, input")).toHaveCount(0);
  });
});
