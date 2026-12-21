import { cleanup, fireEvent, screen, waitFor } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import type { ClaimDetail } from "../api/types";
import {
  claim,
  decidedClaim,
  evaluations,
  handlers,
  policy,
  step,
} from "../test/fixtures";
import { renderAt, stubApi } from "../test/render";

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

function stubClaim(
  current: () => ClaimDetail,
  signOff: () => unknown = () => null,
) {
  stubApi({
    "/api/claims/CLM-1001": current,
    "/api/claims/CLM-1001/sign-off": signOff,
    "/api/policies/POL-2001": () => policy,
    "/api/handlers": () => handlers,
    "/api/evaluations": () => evaluations,
  });
}

const awaitingSignOff: ClaimDetail = {
  ...decidedClaim,
  status: "awaiting_sign_off",
  payment: null,
};

describe("Claim page", () => {
  it("shows the decision, payment, policy, file, and steps", async () => {
    stubClaim(() => ({
      ...decidedClaim,
      steps: [step(1, "t-1", "tool_call", "get_claim(CLM-1001)")],
    }));
    renderAt("/claims/CLM-1001");

    expect(await screen.findByText("Covered delay.")).toBeTruthy();
    expect(screen.getByText("My flight home was canceled.")).toBeTruthy();
    expect(screen.getByText("Paid in full.")).toBeTruthy();
    expect(screen.getByText("get_claim(CLM-1001)")).toBeTruthy();
    expect(screen.getByTestId("payment-info").textContent).toBe(
      "Paid $420.00 by agent",
    );
    expect(await screen.findByText("UnderCover Premium")).toBeTruthy();
    expect(screen.getByText("Electronics Plus")).toBeTruthy();
    expect(screen.getByText("Jun 10, 2026 to Jun 18, 2026")).toBeTruthy();
    expect(screen.getByTestId("model-cost").textContent).toBe("$0.00123");
    expect(screen.getByTestId("model-duration").textContent).toBe("12.3 s");
    expect(screen.getByTestId("models-used").textContent).toBe(
      "openai/gpt-6-lunaProvider: OpenAI",
    );
    await waitFor(() =>
      expect(screen.getByTestId("evaluation").textContent).toBe(
        "IncorrectHandler's decision: Approved · $390.00",
      ),
    );
  });

  it("lists the sections read and groups steps by attempt, picking up a retry", async () => {
    const first = [
      step(1, "t-1", "section_read", "Policy wording: 3. Trip Delay"),
      step(2, "t-1", "failure", "Provider down."),
    ];
    const second = [
      step(3, "t-2", "section_read", "Policy wording: 3. Trip Delay"),
      step(4, "t-2", "section_read", "Claims manual: 9. Repeat claims"),
      step(5, "t-2", "failure", "Timed out."),
    ];
    let current: ClaimDetail = { ...claim, steps: first };
    stubClaim(() => current);
    renderAt("/claims/CLM-1001");

    expect(await screen.findByText("Attempt 1")).toBeTruthy();
    expect(screen.queryByText("Attempt 2")).toBeNull();
    expect(screen.getByText("No decision yet.")).toBeTruthy();

    current = {
      ...claim,
      status: "needs_handler",
      steps: [...first, ...second],
    };
    expect(
      await screen.findByText("Attempt 2", {}, { timeout: 4000 }),
    ).toBeTruthy();
    expect(screen.getByText("Left for a handler")).toBeTruthy();
    expect(screen.getByText(/so a handler decides it/)).toBeTruthy();
    expect(
      [...screen.getByTestId("sections-read").children].map(
        (li) => li.textContent,
      ),
    ).toEqual([
      "Policy wording: 3. Trip Delay",
      "Claims manual: 9. Repeat claims",
    ]);
    const attempts = [...screen.getByTestId("steps-list").children];
    expect(attempts.map((attempt) => attempt.hasAttribute("open"))).toEqual([
      false,
      true,
    ]);
    expect(attempts[0].textContent).toContain("Provider down.");
    expect(attempts[0].textContent).not.toContain("Timed out.");
    expect(attempts[1].textContent).toContain("Timed out.");
  });

  it("signs off as a handler who may approve over the limit", async () => {
    let signedOff = false;
    stubClaim(
      () =>
        signedOff
          ? {
              ...decidedClaim,
              payment: {
                amount: 1450,
                paidBy: "HND-01",
                paidAt: "2026-07-20T00:00:05Z",
              },
            }
          : awaitingSignOff,
      () => {
        signedOff = true;
        return {};
      },
    );
    renderAt("/claims/CLM-1001");

    const option = await screen.findByRole("option");
    expect(option.textContent).toBe("Dana Whitfield");
    fireEvent.click(screen.getByRole("button", { name: "Sign off" }));

    expect(await screen.findByText("Decided")).toBeTruthy();
    expect(screen.getByTestId("payment-info").textContent).toContain(
      "$1,450.00",
    );
  });

  it("shows why a sign-off was refused", async () => {
    stubClaim(
      () => awaitingSignOff,
      () =>
        Response.json(
          { reason: "Claim CLM-1001 is not waiting for sign-off." },
          { status: 409 },
        ),
    );
    renderAt("/claims/CLM-1001");

    await screen.findByRole("option");
    fireEvent.click(screen.getByRole("button", { name: "Sign off" }));

    expect((await screen.findByRole("alert")).textContent).toBe(
      "Claim CLM-1001 is not waiting for sign-off.",
    );
  });

  it("says so when the claim cannot be loaded", async () => {
    stubApi({});
    renderAt("/claims/CLM-9999");
    expect(await screen.findByText("Could not load claim.")).toBeTruthy();
  });
});
