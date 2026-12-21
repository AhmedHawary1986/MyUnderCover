import {
  cleanup,
  fireEvent,
  screen,
  waitFor,
  within,
} from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import type { CurrentRun } from "../api/types";
import { evaluations, queue, run } from "../test/fixtures";
import { renderAt, stubApi } from "../test/render";

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

const rowFor = (claimId: string) => screen.getByText(claimId).closest("tr");

describe("Claims queue", () => {
  it("shows each claim with both decisions, the check, and the model's work", async () => {
    stubApi({
      "/api/claims": () => queue,
      "/api/evaluations": () => evaluations,
    });
    renderAt("/");

    await waitFor(() =>
      expect(rowFor("CLM-1002")?.textContent).toContain(
        "DecidedApproved$500.00Approved$500.00Correct$0.0012312.3 sopenai/gpt-6-lunaProvider: OpenAI",
      ),
    );
    expect(rowFor("CLM-1003")?.textContent).toContain(
      "DecidedDeclinedApproved$1,450.00Incorrect$0.00123",
    );
    expect(rowFor("CLM-1004")?.textContent).toContain(
      "DecidedReferredReferred—$0.00123",
    );
    expect(rowFor("CLM-1001")?.textContent).toContain(
      "CLM-1001Trip delayMaya Patel$420.00Waiting—Approved$390.00Incorrect———",
    );
  });

  it("filters by status and counts the claims in each", async () => {
    stubApi({ "/api/claims": () => queue, "/api/evaluations": () => [] });
    renderAt("/");
    const filters = within(
      await screen.findByRole("group", { name: "Filter by status" }),
    );
    expect(
      filters.getAllByRole("button").map((button) => button.textContent),
    ).toEqual([
      "All 4",
      "Waiting 1",
      "In progress 0",
      "Waiting for sign-off 0",
      "Decided 3",
      "Left for a handler 0",
    ]);

    fireEvent.click(filters.getByRole("button", { name: "Waiting 1" }));
    expect(screen.getAllByRole("link", { name: /^CLM-/ })).toHaveLength(1);

    fireEvent.click(filters.getByRole("button", { name: "In progress 0" }));
    expect(screen.getByText("No claims in this state.")).toBeTruthy();

    fireEvent.click(filters.getByRole("button", { name: "All 4" }));
    expect(screen.getAllByRole("link", { name: /^CLM-/ })).toHaveLength(4);
  });
});

describe("Current run", () => {
  it("shows the to-do list in all four states and follows it as it changes", async () => {
    let current: CurrentRun = run;
    stubApi({
      "/api/claims": () => [],
      "/api/evaluations": () => [],
      "/api/model-runs/current": () => current,
    });
    renderAt("/");

    const rows = () =>
      [...screen.getByTestId("todo-list").children].map((li) => li.textContent);
    await waitFor(() =>
      expect(rows()).toEqual([
        "CLM-1001Trip delay, $420.00Done",
        "CLM-1002Baggage, $1,150.00Left for a handler",
        "CLM-1003Emergency medical, $3,800.00In progress",
        "Final checkTo do",
      ]),
    );
    const panel = screen.getByRole("region", { name: "Current run" });
    expect(panel.textContent).toContain("Running");
    expect(panel.textContent).toContain(
      "deepseek/deepseek-v4.1-flash · Cap: 5 · 2 of 4 items finished",
    );

    current = {
      ...run,
      cap: null,
      status: "finished",
      summary: "Two claims approved.",
      todoItems: run.todoItems.map((item) => ({
        ...item,
        status: item.status === "left_for_handler" ? item.status : "done",
      })),
    };
    await waitFor(() => expect(rows()[2]).toContain("Done"), { timeout: 4000 });
    expect(screen.getByTestId("run-summary").textContent).toBe(
      "Two claims approved.",
    );
    expect(panel.textContent).toContain("Latest runFinished");
    expect(panel.textContent).toContain("Whole queue · 4 of 4 items finished");
  });

  it("says so when there is no run yet, and when the queue cannot be loaded", async () => {
    stubApi({ "/api/claims": () => [], "/api/evaluations": () => [] });
    renderAt("/");
    expect(screen.queryByText(/No run yet/)).toBeNull();
    expect(await screen.findByText(/No run yet/)).toBeTruthy();
    cleanup();

    stubApi({});
    renderAt("/");
    expect(
      await screen.findByText("Could not load claims queue."),
    ).toBeTruthy();
  });

  it("keeps the queue on the page when a refresh fails", async () => {
    let up = true;
    stubApi({
      "/api/claims": () => (up ? queue : new Response("", { status: 500 })),
      "/api/evaluations": () => [],
    });
    renderAt("/");
    await screen.findByText("CLM-1001");

    up = false;
    const alert = await screen.findByRole("alert", {}, { timeout: 4000 });
    expect(alert.textContent).toBe(
      "Could not refresh the queue. Trying again.",
    );
    expect(screen.getByText("CLM-1001")).toBeTruthy();
  });
});
