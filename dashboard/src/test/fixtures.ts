import type {
  ClaimDetail,
  ClaimEvaluation,
  ClaimQueueItem,
  ClaimStep,
  CurrentRun,
  HandlerInfo,
  ModelUse,
  PolicyDetail,
  StepKind,
} from "../api/types";

export const models: ModelUse[] = [
  { model: "openai/gpt-6-luna", provider: "OpenAI" },
];

export const policy: PolicyDetail = {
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
  addOns: [{ addOnId: "electronics", name: "Electronics Plus", effect: "" }],
};

export const handlers: HandlerInfo[] = [
  {
    handlerId: "HND-01",
    name: "Dana Whitfield",
    role: "Senior Claims Handler",
    canApproveOverLimit: true,
  },
  {
    handlerId: "HND-02",
    name: "Sam Ortiz",
    role: "Claims Handler",
    canApproveOverLimit: false,
  },
];

export const evaluations: ClaimEvaluation[] = [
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

const worked = {
  status: "decided",
  modelCost: 0.00123,
  modelDurationMs: 12340,
  modelsUsed: models,
} as const;

export const queue: ClaimQueueItem[] = [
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
    ...worked,
    claimId: "CLM-1002",
    customerName: "Tom Becker",
    claimType: "baggage",
    amountClaimed: 500,
    decision: "approve",
    payout: 500,
    modelsUsed: models,
  },
  {
    ...worked,
    claimId: "CLM-1003",
    customerName: "Aiko Tanaka",
    claimType: "trip_cancellation",
    amountClaimed: 1450,
    decision: "decline",
    payout: 0,
  },
  {
    ...worked,
    claimId: "CLM-1004",
    customerName: "Liam Brooks",
    claimType: "medical",
    amountClaimed: 900,
    decision: "refer",
    payout: 0,
  },
];

export const run: CurrentRun = {
  modelRunId: 4,
  model: "deepseek/deepseek-v4.1-flash",
  cap: 5,
  status: "running",
  startedAt: "2026-12-19T10:00:00Z",
  finishedAt: null,
  summary: null,
  claimsRemaining: 3,
  todoItems: [
    {
      todoId: 1,
      position: 1,
      text: "Trip delay, $420.00",
      claimId: "CLM-1001",
      status: "done",
    },
    {
      todoId: 2,
      position: 2,
      text: "Baggage, $1,150.00",
      claimId: "CLM-1002",
      status: "left_for_handler",
    },
    {
      todoId: 3,
      position: 3,
      text: "Emergency medical, $3,800.00",
      claimId: "CLM-1003",
      status: "in_progress",
    },
    {
      todoId: 4,
      position: 4,
      text: "Final check",
      claimId: null,
      status: "to_do",
    },
  ],
};

export const claim: ClaimDetail = {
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
  items: [{ description: "Hotel", category: "accommodation", amount: 420 }],
  amountClaimed: 420,
  documents: [{ name: "Receipt", type: "receipt", content: "Paid in full." }],
  status: "waiting",
  queuePosition: 1,
  decision: null,
  payment: null,
  steps: [],
  modelCost: null,
  modelDurationMs: null,
  modelsUsed: [],
};

export const decidedClaim: ClaimDetail = {
  ...claim,
  ...worked,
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
  payment: { amount: 420, paidBy: "agent", paidAt: "2026-06-24T00:00:01Z" },
};

export function step(
  id: number,
  threadId: string,
  kind: StepKind,
  text: string,
): ClaimStep {
  return { id, threadId, kind, text, recordedAt: "2026-12-19T10:00:00Z" };
}
