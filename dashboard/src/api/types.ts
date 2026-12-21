export type ClaimStatus =
  "waiting" | "in_progress" | "awaiting_sign_off" | "decided" | "needs_handler";

export type Outcome = "approve" | "decline" | "refer";

export type RunStatus = "running" | "finished" | "stopped";

export type TodoStatus = "to_do" | "in_progress" | "done" | "left_for_handler";

export type StepKind =
  "tool_call" | "tool_result" | "section_read" | "note" | "failure";

export interface ModelUse {
  model: string;
  provider: string;
}

export interface ClaimQueueItem {
  claimId: string;
  customerName: string;
  claimType: string;
  amountClaimed: number;
  status: ClaimStatus;
  decision: Outcome | null;
  payout: number | null;
  modelCost: number | null;
  modelDurationMs: number | null;
  modelsUsed: ModelUse[];
}

export interface TodoItem {
  todoId: number;
  position: number;
  text: string;
  claimId: string | null;
  status: TodoStatus;
}

export interface CurrentRun {
  modelRunId: number;
  model: string;
  cap: number | null;
  status: RunStatus;
  startedAt: string;
  finishedAt: string | null;
  summary: string | null;
  claimsRemaining: number;
  todoItems: TodoItem[];
}

export interface ClaimEvaluation {
  claimId: string;
  correct: boolean | null;
  expectedDecision: Outcome;
  expectedPayout: number;
}

export interface ClaimItem {
  description: string;
  category: string;
  amount: number;
}

export interface ClaimDocument {
  name: string;
  type: string;
  content: string;
}

export interface ClaimStep {
  id: number;
  threadId: string;
  kind: StepKind;
  text: string;
  recordedAt: string;
}

export interface ClaimDecision {
  decision: Outcome;
  payout: number;
  calculation: string;
  reason: string;
  policySection: string;
  threadId: string;
  decidedAt: string;
  signedOffByHandlerId: string | null;
  signedOffAt: string | null;
}

export interface ClaimPayment {
  amount: number;
  paidBy: string;
  paidAt: string;
}

export interface ClaimDetail {
  claimId: string;
  policyId: string;
  customerId: string;
  customerName: string;
  claimType: string;
  submittedOn: string;
  incidentDate: string;
  incidentLocation: string;
  summary: string;
  story: string;
  items: ClaimItem[];
  amountClaimed: number;
  documents: ClaimDocument[];
  status: ClaimStatus;
  queuePosition: number;
  decision: ClaimDecision | null;
  payment: ClaimPayment | null;
  steps: ClaimStep[];
  modelCost: number | null;
  modelDurationMs: number | null;
  modelsUsed: ModelUse[];
}

export interface PolicyDetail {
  policyId: string;
  customerId: string;
  purchasedOn: string;
  soldThrough: string;
  trip: {
    destination: string;
    departsOn: string;
    returnsOn: string;
    tripCost: number;
  };
  travelers: string[];
  status: string;
  plan: {
    planId: string;
    name: string;
    deductible: number;
    perItemLimit: number;
  };
  addOns: Array<{
    addOnId: string;
    name: string;
    effect: string;
  }>;
}

export interface HandlerInfo {
  handlerId: string;
  name: string;
  role: string;
  canApproveOverLimit: boolean;
}
