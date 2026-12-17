import { expect, test } from "@playwright/test";

const API = "http://localhost:5000";

test.describe("UnderCover Claims Pilot", () => {
  test("queue shows 25 waiting claims with CLM-1001 first", async ({ page }) => {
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
    await request.post(`${API}/api/claims/CLM-1001/start`, {
      data: { threadId: "e2e-1" },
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
    for (const amount of [0.0012, 0.0003]) {
      const costResp = await request.post(
        `${API}/api/claims/CLM-1001/model-costs`,
        { data: { amount } },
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
    await clm1001Row.click();

    await expect(page).toHaveURL(/\/claims\/CLM-1001$/);
    await expect(page.getByText("Decided")).toBeVisible();
    await expect(
      page.getByText("Covered trip delay over 6 hours with receipts."),
    ).toBeVisible();
    await expect(page.getByText("Section 4.2")).toBeVisible();
    await expect(page.getByTestId("payment-info")).toContainText("$420.00");
    await expect(page.getByText("get_claim(CLM-1001)")).toBeVisible();
    await expect(page.getByTestId("model-cost")).toHaveText("$0.0015");
    await expect(page.getByTestId("evaluation")).toContainText("Correct");
  });

  test("over-limit approval waits for sign-off, refuses payment, and signs off as Dana Whitfield", async ({
    page,
    request,
  }) => {
    await request.post(`${API}/api/claims/CLM-1003/start`, {
      data: { threadId: "e2e-3" },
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
    await expect(page.getByTestId("instructions-content")).toContainText(
      "UnderCover Agent Instructions",
    );
    await expect(page.locator("textarea, input")).toHaveCount(0);
  });
});
