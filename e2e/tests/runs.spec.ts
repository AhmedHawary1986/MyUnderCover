import { type APIRequestContext, expect, test } from "@playwright/test";

const API = "http://localhost:5000/api";

async function post(
  request: APIRequestContext,
  path: string,
  data: object,
  expected = 200,
) {
  const response = await request.post(`${API}${path}`, { data });
  expect(response.status(), path).toBe(expected);
  return response;
}

// Plays the agent's part through the API, while the page stays open.
test.describe("A run of the UnderCover Agent", () => {
  test.beforeAll(async ({ request }) => {
    await post(request, "/reseed", {});
  });

  test("capped at two claims, shows its list filling in and being ticked off", async ({
    page,
    request,
  }) => {
    await page.goto("/");
    const panel = page.getByRole("region", { name: "Current run" });
    const items = page.getByTestId("todo-list").locator("li");

    const run = await post(
      request,
      "/model-runs",
      { model: "deepseek/deepseek-v4.1-flash", cap: 2 },
      201,
    );
    const { modelRunId } = await run.json();
    await expect(panel).toContainText("Cap: 2");
    await expect(panel).toContainText("The to-do list is empty.");

    const added = await post(
      request,
      `/model-runs/${modelRunId}/todos`,
      {
        items: [
          { text: "Trip delay, $123.00", claimId: "CLM-1013" },
          { text: "Baggage delay, $186.00", claimId: "CLM-1004" },
          { text: "Passport, $243.00", claimId: "CLM-1005" },
          { text: "Final check", claimId: null },
        ],
      },
      201,
    );
    const finalCheck = (await added.json())[3].todoId;
    await expect(items).toHaveCount(4);
    await expect(items.nth(0)).toContainText("To do");

    await post(request, "/claims/CLM-1013/start", {
      threadId: "run-1",
      modelRunId,
    });
    await expect(items.nth(0)).toContainText("In progress");
    await post(
      request,
      "/claims/CLM-1013/decision",
      {
        decision: "refer",
        payout: 0,
        calculation: "None.",
        reason: "A receipt is missing.",
        policySection: "Section 3",
        threadId: "run-1",
      },
      201,
    );
    await expect(items.nth(0)).toContainText("Done");

    for (const threadId of ["run-2", "run-3"]) {
      await post(request, "/claims/CLM-1004/start", { threadId, modelRunId });
      await post(
        request,
        "/claims/CLM-1004/steps",
        {
          threadId,
          kind: "section_read",
          text: "Policy wording: 4. Baggage Delay",
        },
        201,
      );
      await post(request, "/claims/CLM-1004/fail", {
        threadId,
        reason: `The model timed out on ${threadId}.`,
      });
    }
    await expect(items.nth(1)).toContainText("Left for a handler");

    await post(
      request,
      "/claims/CLM-1005/start",
      { threadId: "run-4", modelRunId },
      409,
    );
    await expect(items.nth(2)).toContainText("To do");
    await expect(
      page.locator("tbody tr", { hasText: "CLM-1005" }),
    ).toContainText("Waiting");

    const ticked = await request.put(
      `${API}/model-runs/${modelRunId}/todos/${finalCheck}`,
      { data: { status: "done" } },
    );
    expect(ticked.status()).toBe(200);
    await post(
      request,
      `/model-runs/${modelRunId}/finish`,
      { status: "finished", summary: "One claim referred, one left for you." },
      204,
    );
    await expect(items.nth(3)).toContainText("Done");
    await expect(page.getByTestId("run-summary")).toHaveText(
      "One claim referred, one left for you.",
    );
    await expect(panel).toContainText("Finished");
  });

  test("a claim that failed twice shows both attempts and the sections read", async ({
    page,
  }) => {
    await page.goto("/claims/CLM-1004");
    await expect(page.getByText("Left for a handler")).toBeVisible();
    await expect(page.getByTestId("sections-read")).toHaveText(
      "Policy wording: 4. Baggage Delay",
    );
    const steps = page.getByTestId("steps-list");
    await expect(steps).toContainText("Attempt 1");
    await expect(steps).toContainText("The model timed out on run-2.");
    await expect(steps).toContainText("Attempt 2");
    await expect(steps).toContainText("The model timed out on run-3.");
  });
});
