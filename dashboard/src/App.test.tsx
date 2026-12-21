import {
  cleanup,
  fireEvent,
  screen,
  waitFor,
  within,
} from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { claim, evaluations, policy, queue } from "./test/fixtures";
import { renderAt, stubApi } from "./test/render";

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

describe("App", () => {
  it("shows the score, opens a claim from its row, and toggles dark mode", async () => {
    stubApi({
      "/api/claims": () => queue,
      "/api/evaluations": () => evaluations,
      "/api/claims/CLM-1001": () => claim,
      "/api/policies/POL-2001": () => policy,
    });
    renderAt("/");

    const customer = await screen.findByText("Maya Patel");
    await waitFor(() =>
      expect(screen.getByTestId("score").textContent).toBe(
        "Correct claims: 1Wrong claims: 2",
      ),
    );

    fireEvent.click(screen.getByRole("button", { name: "Dark mode" }));
    expect(document.documentElement.getAttribute("data-theme")).toBe("dark");

    fireEvent.click(customer);
    expect(
      await screen.findByText("My flight home was canceled."),
    ).toBeTruthy();
    expect(screen.getByText("Back to queue")).toBeTruthy();
  });

  it("shows both sets of instructions read only", async () => {
    stubApi({
      "/api/evaluations": () => [],
      "/api/agent/instructions/queue": () =>
        new Response("# Running the Queue"),
      "/api/agent/instructions/claim": () => new Response("# Working a Claim"),
    });
    renderAt("/instructions");

    await waitFor(() =>
      expect(screen.getByTestId("queue-instructions").textContent).toBe(
        "# Running the Queue",
      ),
    );
    expect(screen.getByTestId("claim-instructions").textContent).toBe(
      "# Working a Claim",
    );
    expect(screen.queryByRole("textbox")).toBeNull();
  });

  it("mounts via main.tsx", async () => {
    stubApi({ "/api/claims": () => [], "/api/evaluations": () => [] });
    const root = document.createElement("div");
    root.id = "root";
    document.body.appendChild(root);
    await import("./main");
    expect(await within(root).findByText("UnderCover Claims")).toBeTruthy();
    root.remove();
  });
});
