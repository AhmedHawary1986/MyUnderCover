import {
  cleanup,
  fireEvent,
  render,
  screen,
  waitFor,
} from "@testing-library/react";
import { MemoryRouter } from "react-router-dom";
import { afterEach, describe, expect, it, vi } from "vitest";
import { App } from "./App";

afterEach(() => {
  cleanup();
  vi.useRealTimers();
  vi.unstubAllGlobals();
});

const samplePolicy = {
  policyId: "POL-2001",
  customerId: "CUS-3001",
  purchasedOn: "2026-04-22",
  soldThrough: "Meridian Air",
  trip: {
    destination: "Rome, Italy",
    departsOn: "2026-06-10",
    returnsOn: "2026-06-18",
    tripCost: 3100,
  },
  travelers: ["Maya Patel"],
  status: "active",
  plan: {
    planId: "premium",
    name: "UnderCover Premium",
    deductible: 50,
    perItemLimit: 300,
  },
  addOns: [],
};

const sampleHandlers = [
  {
    handlerId: "HND-01",
    name: "Dana Whitfield",
    role: "Senior Claims Handler",
    canApproveOverLimit: true,
  },
];

const sampleModels = [{ model: "openai/gpt-6-luna", provider: "OpenAI" }];

const sampleEvaluations = [
  {
    claimId: "CLM-1001",
    correct: false,
    expectedDecision: "approve",
    expectedPayout: 390,
  },
  {
    claimId: "CLM-1002",
    correct: true,
    expectedDecision: "approve",
    expectedPayout: 500,
  },
  {
    claimId: "CLM-1003",
    correct: false,
    expectedDecision: "approve",
    expectedPayout: 1450,
  },
  {
    claimId: "CLM-1004",
    correct: null,
    expectedDecision: "refer",
    expectedPayout: 0,
  },
];

describe("Dashboard", () => {
  it("renders the queue with decisions, navigates on row click, and toggles dark mode", async () => {
    vi.stubGlobal(
      "fetch",
      vi.fn().mockImplementation(async (url: string) => {
        if (url === "/api/claims") {
          return {
            ok: true,
            json: async () => [
              {
                claimId: "CLM-1001",
                customerName: "Maya Patel",
                claimType: "trip_delay",
                amountClaimed: 420,
                status: "waiting",
                decision: null,
                payout: null,
                modelCost: null,
                modelDurationMs: null,
                modelsUsed: [],
              },
              {
                claimId: "CLM-1002",
                customerName: "Tom Becker",
                claimType: "baggage",
                amountClaimed: 500,
                status: "decided",
                decision: "approve",
                payout: 500,
                modelCost: 0.00123,
                modelDurationMs: 12340,
                modelsUsed: sampleModels,
              },
              {
                claimId: "CLM-1003",
                customerName: "Aiko Tanaka",
                claimType: "trip_cancellation",
                amountClaimed: 1450,
                status: "decided",
                decision: "decline",
                payout: 0,
                modelCost: 0.00123,
                modelDurationMs: 12340,
                modelsUsed: sampleModels,
              },
              {
                claimId: "CLM-1004",
                customerName: "Liam Brooks",
                claimType: "medical",
                amountClaimed: 900,
                status: "decided",
                decision: "refer",
                payout: 0,
                modelCost: 0.00123,
                modelDurationMs: 12340,
                modelsUsed: sampleModels,
              },
            ],
          };
        }
        if (url === "/api/evaluations") {
          return { ok: true, json: async () => sampleEvaluations };
        }
        if (url === "/api/claims/CLM-1001") {
          return {
            ok: true,
            json: async () => ({
              claimId: "CLM-1001",
              policyId: "POL-2001",
              customerId: "CUS-3001",
              customerName: "Maya Patel",
              claimType: "trip_delay",
              submittedOn: "2026-06-24",
              incidentDate: "2026-06-18",
              incidentLocation: "Rome, Italy",
              summary: "Flight canceled",
              story: "My flight home was canceled.",
              items: [],
              amountClaimed: 420,
              documents: [],
              status: "waiting",
              queuePosition: 1,
              decision: null,
              payment: null,
              modelCost: 0.00123,
              modelDurationMs: 12340,
              modelsUsed: sampleModels,
              steps: [],
            }),
          };
        }
        if (url === "/api/policies/POL-2001") {
          return { ok: true, json: async () => samplePolicy };
        }
        return { ok: true, json: async () => sampleHandlers };
      }),
    );

    render(
      <MemoryRouter initialEntries={["/"]}>
        <App />
      </MemoryRouter>,
    );

    await waitFor(() => {
      expect(screen.getByText("CLM-1001")).toBeTruthy();
      expect(screen.getByText("$420.00")).toBeTruthy();
      expect(screen.getByText("Waiting")).toBeTruthy();
      const rowFor = (id: string) =>
        screen.getByText(id).closest("tr")?.textContent;
      expect(rowFor("CLM-1002")).toContain(
        "DecidedApproved$500.00Approved$500.00Correct$0.0012312.3 sopenai/gpt-6-lunaProvider: OpenAI",
      );
      expect(rowFor("CLM-1003")).toContain(
        "DecidedDeclinedApproved$1,450.00Incorrect$0.00123",
      );
      expect(rowFor("CLM-1004")).toContain("DecidedReferredReferred—$0.00123");
      expect(rowFor("CLM-1001")).toContain(
        "Waiting—Approved$390.00Incorrect———",
      );
      expect(screen.getByTestId("score").textContent).toBe(
        "Correct claims: 1Wrong claims: 2",
      );
    });

    fireEvent.click(screen.getByRole("button", { name: "Dark mode" }));
    expect(document.documentElement.getAttribute("data-theme")).toBe("dark");

    fireEvent.click(screen.getByText("Maya Patel"));
    await waitFor(() => {
      expect(screen.getByText("My flight home was canceled.")).toBeTruthy();
      expect(screen.getByText("Back to queue")).toBeTruthy();
    });
  });

  it("renders a decided claim with decision, payment, policy, and steps", async () => {
    vi.stubGlobal(
      "fetch",
      vi.fn().mockImplementation(async (url: string) => {
        if (url === "/api/evaluations") {
          return { ok: true, json: async () => sampleEvaluations };
        }
        if (url === "/api/claims/CLM-1001") {
          return {
            ok: true,
            json: async () => ({
              claimId: "CLM-1001",
              policyId: "POL-2001",
              customerId: "CUS-3001",
              customerName: "Maya Patel",
              claimType: "trip_delay",
              submittedOn: "2026-06-24",
              incidentDate: "2026-06-18",
              incidentLocation: "Rome, Italy",
              summary: "Flight canceled",
              story: "My flight home was canceled.",
              items: [
                {
                  description: "Hotel",
                  category: "accommodation",
                  amount: 420,
                },
              ],
              amountClaimed: 420,
              documents: [
                { name: "Receipt", type: "receipt", content: "$420.00" },
              ],
              status: "decided",
              queuePosition: 1,
              decision: {
                decision: "approve",
                payout: 420,
                calculation: "420",
                reason: "Covered delay.",
                policySection: "Section 4.2",
                threadId: "t-1",
                decidedAt: "2026-06-24T00:00:00Z",
                signedOffByHandlerId: null,
                signedOffAt: null,
              },
              payment: {
                amount: 420,
                paidBy: "agent",
                paidAt: "2026-06-24T00:00:01Z",
              },
              modelCost: 0.00123,
              modelDurationMs: 12340,
              modelsUsed: sampleModels,
              steps: [
                {
                  id: 1,
                  threadId: "t-1",
                  kind: "tool_call",
                  text: "get_claim(CLM-1001)",
                  recordedAt: "2026-06-24T00:00:00Z",
                },
              ],
            }),
          };
        }
        if (url === "/api/policies/POL-2001") {
          return { ok: true, json: async () => samplePolicy };
        }
        return { ok: true, json: async () => sampleHandlers };
      }),
    );

    render(
      <MemoryRouter initialEntries={["/claims/CLM-1001"]}>
        <App />
      </MemoryRouter>,
    );

    await waitFor(() => {
      expect(screen.getByText("My flight home was canceled.")).toBeTruthy();
      expect(screen.getByText("Covered delay.")).toBeTruthy();
      expect(screen.getByTestId("payment-info").textContent).toContain(
        "$420.00",
      );
      expect(screen.getByText("get_claim(CLM-1001)")).toBeTruthy();
      expect(screen.getByTestId("model-cost").textContent).toBe("$0.00123");
      expect(screen.getByTestId("model-duration").textContent).toBe("12.3 s");
      expect(screen.getByTestId("models-used").textContent).toBe(
        "openai/gpt-6-lunaProvider: OpenAI",
      );
      expect(screen.getByTestId("evaluation").textContent).toBe(
        "IncorrectHandler's decision: Approved · $390.00",
      );
    });
  });

  it("polls an in-progress claim and picks up new steps", async () => {
    let claimCalls = 0;
    vi.stubGlobal(
      "fetch",
      vi.fn().mockImplementation(async (url: string) => {
        if (url === "/api/claims/CLM-1002") {
          claimCalls++;
          return {
            ok: true,
            json: async () => ({
              claimId: "CLM-1002",
              policyId: "POL-2001",
              customerId: "CUS-3001",
              customerName: "Tom Becker",
              claimType: "baggage",
              submittedOn: "2026-07-20",
              incidentDate: "2026-06-21",
              incidentLocation: "Frankfurt",
              summary: "Lost bag",
              story: "Lost my bag.",
              items: [],
              amountClaimed: 500,
              documents: [],
              status: "in_progress",
              queuePosition: 2,
              decision: null,
              payment: null,
              modelCost: 0.00123,
              modelDurationMs: 12340,
              modelsUsed: sampleModels,
              steps:
                claimCalls === 1
                  ? [
                      {
                        id: 1,
                        threadId: "t-2",
                        kind: "tool_call",
                        text: "step-one",
                        recordedAt: "2026-07-20T00:00:00Z",
                      },
                    ]
                  : [
                      {
                        id: 1,
                        threadId: "t-2",
                        kind: "tool_call",
                        text: "step-one",
                        recordedAt: "2026-07-20T00:00:00Z",
                      },
                      {
                        id: 2,
                        threadId: "t-2",
                        kind: "tool_result",
                        text: "step-two",
                        recordedAt: "2026-07-20T00:00:02Z",
                      },
                    ],
            }),
          };
        }
        if (url === "/api/policies/POL-2001") {
          return { ok: true, json: async () => samplePolicy };
        }
        return { ok: true, json: async () => sampleHandlers };
      }),
    );

    render(
      <MemoryRouter initialEntries={["/claims/CLM-1002"]}>
        <App />
      </MemoryRouter>,
    );

    await waitFor(() => {
      expect(screen.getByText("step-one")).toBeTruthy();
    });

    await waitFor(
      () => {
        expect(screen.getByText("step-two")).toBeTruthy();
      },
      { timeout: 4000 },
    );
  });

  it("signs off an awaiting_sign_off claim", async () => {
    let signedOff = false;
    vi.stubGlobal(
      "fetch",
      vi.fn().mockImplementation(async (url: string, init?: RequestInit) => {
        if (
          url === "/api/claims/CLM-1003/sign-off" &&
          init?.method === "POST"
        ) {
          signedOff = true;
          return {
            ok: true,
            json: async () => ({
              amount: 1450,
              paidBy: "HND-01",
              paidAt: "2026-07-20T00:00:00Z",
            }),
          };
        }
        if (url === "/api/claims/CLM-1003") {
          return {
            ok: true,
            json: async () => ({
              claimId: "CLM-1003",
              policyId: "POL-2001",
              customerId: "CUS-3001",
              customerName: "Aiko Tanaka",
              claimType: "trip_cancellation",
              submittedOn: "2026-07-20",
              incidentDate: "2026-06-21",
              incidentLocation: "Lisbon",
              summary: "Canceled trip",
              story: "Had to cancel.",
              items: [],
              amountClaimed: 1450,
              documents: [],
              status: signedOff ? "decided" : "awaiting_sign_off",
              queuePosition: 3,
              decision: {
                decision: "approve",
                payout: 1450,
                calculation: "1450",
                reason: "Covered cancellation.",
                policySection: "Section 3",
                threadId: "t-3",
                decidedAt: "2026-07-20T00:00:00Z",
                signedOffByHandlerId: signedOff ? "HND-01" : null,
                signedOffAt: signedOff ? "2026-07-20T00:00:05Z" : null,
              },
              payment: signedOff
                ? {
                    amount: 1450,
                    paidBy: "HND-01",
                    paidAt: "2026-07-20T00:00:05Z",
                  }
                : null,
              modelCost: 0.00123,
              modelDurationMs: 12340,
              modelsUsed: sampleModels,
              steps: [],
            }),
          };
        }
        if (url === "/api/policies/POL-2001") {
          return { ok: true, json: async () => samplePolicy };
        }
        return { ok: true, json: async () => sampleHandlers };
      }),
    );

    render(
      <MemoryRouter initialEntries={["/claims/CLM-1003"]}>
        <App />
      </MemoryRouter>,
    );

    await waitFor(() => {
      expect(screen.getByText("Waiting for sign-off")).toBeTruthy();
    });

    fireEvent.click(screen.getByRole("button", { name: "Sign off" }));

    await waitFor(() => {
      expect(screen.getByText("Decided")).toBeTruthy();
      expect(screen.getByTestId("payment-info").textContent).toContain(
        "$1,450.00",
      );
    });
  });

  it("renders both sets of instructions read only", async () => {
    vi.stubGlobal(
      "fetch",
      vi.fn().mockImplementation(async (url: string) => ({
        ok: true,
        json: async () => [],
        text: async () =>
          url === "/api/agent/instructions/queue"
            ? "# Running the Queue"
            : "# Working a Claim",
      })),
    );

    render(
      <MemoryRouter initialEntries={["/instructions"]}>
        <App />
      </MemoryRouter>,
    );

    await waitFor(() => {
      expect(screen.getByTestId("queue-instructions").textContent).toBe(
        "# Running the Queue",
      );
      expect(screen.getByTestId("claim-instructions").textContent).toBe(
        "# Working a Claim",
      );
    });
    expect(screen.queryByRole("textbox")).toBeNull();
  });

  it("mounts via main.tsx", async () => {
    vi.stubGlobal(
      "fetch",
      vi.fn().mockResolvedValue({ ok: true, json: async () => [] }),
    );
    const root = document.createElement("div");
    root.id = "root";
    document.body.appendChild(root);
    await import("./main");
    await waitFor(() => {
      expect(root.textContent).toContain("UnderCover Claims");
    });
    root.remove();
  });
});
