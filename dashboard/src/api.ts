export interface ModelUse {
  model: string;
  provider: string;
}

export interface ClaimQueueItem {
  claimId: string;
  customerName: string;
  claimType: string;
  amountClaimed: number;
  status: string;
  decision: string | null;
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
  status: string;
}

export interface CurrentRun {
  modelRunId: number;
  model: string;
  cap: number | null;
  status: string;
  startedAt: string;
  finishedAt: string | null;
  summary: string | null;
  claimsRemaining: number;
  todoItems: TodoItem[];
}

export interface ClaimEvaluation {
  claimId: string;
  correct: boolean | null;
  expectedDecision: string;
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
  kind: string;
  text: string;
  recordedAt: string;
}

export interface ClaimDecision {
  decision: string;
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
  status: string;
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

const usdFormatter = new Intl.NumberFormat("en-US", {
  style: "currency",
  currency: "USD",
});

export function formatUsd(amount: number): string {
  return usdFormatter.format(amount);
}

const modelCostFormatter = new Intl.NumberFormat("en-US", {
  style: "currency",
  currency: "USD",
  minimumFractionDigits: 4,
  maximumFractionDigits: 6,
});

export function formatModelCost(cost: number | null): string {
  return cost === null ? "—" : modelCostFormatter.format(cost);
}

export function formatDuration(durationMs: number | null): string {
  return durationMs === null ? "—" : `${(durationMs / 1000).toFixed(1)} s`;
}

export function formatStatus(status: string): string {
  switch (status) {
    case "waiting":
      return "Waiting";
    case "in_progress":
      return "In progress";
    case "awaiting_sign_off":
      return "Waiting for sign-off";
    case "decided":
      return "Decided";
    case "needs_handler":
      return "Left for a handler";
    default:
      return status;
  }
}

export function formatTodoStatus(status: string): string {
  switch (status) {
    case "to_do":
      return "To do";
    case "in_progress":
      return "In progress";
    case "done":
      return "Done";
    case "left_for_handler":
      return "Left for a handler";
    default:
      return status;
  }
}

export function formatRunStatus(status: string): string {
  return status.charAt(0).toUpperCase() + status.slice(1);
}

export function formatDecision(decision: string | null): string {
  switch (decision) {
    case "approve":
      return "Approved";
    case "decline":
      return "Declined";
    case "refer":
      return "Referred";
    default:
      return "—";
  }
}

export function formatClaimType(claimType: string): string {
  return claimType
    .split("_")
    .map((part) => part.charAt(0).toUpperCase() + part.slice(1))
    .join(" ");
}

async function fetchJson<T>(url: string, init?: RequestInit): Promise<T> {
  const response = await fetch(url, init);
  if (!response.ok) {
    throw new Error(`Request failed: ${response.status}`);
  }
  return (await response.json()) as T;
}

export function listClaims(): Promise<ClaimQueueItem[]> {
  return fetchJson<ClaimQueueItem[]>("/api/claims");
}

// Before the first run there is nothing to show, and the backend answers 404.
export async function getCurrentRun(): Promise<CurrentRun | null> {
  const response = await fetch("/api/model-runs/current");
  if (response.status === 404) {
    return null;
  }
  if (!response.ok) {
    throw new Error(`Request failed: ${response.status}`);
  }
  return (await response.json()) as CurrentRun;
}

export function getClaim(claimId: string): Promise<ClaimDetail> {
  return fetchJson<ClaimDetail>(`/api/claims/${claimId}`);
}

export function listEvaluations(): Promise<ClaimEvaluation[]> {
  return fetchJson<ClaimEvaluation[]>("/api/evaluations");
}

export function getPolicy(policyId: string): Promise<PolicyDetail> {
  return fetchJson<PolicyDetail>(`/api/policies/${policyId}`);
}

export function listHandlers(): Promise<HandlerInfo[]> {
  return fetchJson<HandlerInfo[]>("/api/handlers");
}

export function signOffClaim(
  claimId: string,
  handlerId: string,
): Promise<ClaimPayment> {
  return fetchJson<ClaimPayment>(`/api/claims/${claimId}/sign-off`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ handlerId }),
  });
}

export async function getInstructions(
  part: "queue" | "claim",
): Promise<string> {
  const response = await fetch(`/api/agent/instructions/${part}`);
  if (!response.ok) {
    throw new Error(`Request failed: ${response.status}`);
  }
  return response.text();
}
