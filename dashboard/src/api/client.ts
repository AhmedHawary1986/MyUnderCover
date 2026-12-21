import type {
  ClaimDetail,
  ClaimEvaluation,
  ClaimPayment,
  ClaimQueueItem,
  CurrentRun,
  HandlerInfo,
  PolicyDetail,
} from "./types";

export class ApiError extends Error {
  readonly status: number;

  constructor(status: number, reason: string) {
    super(reason);
    this.status = status;
  }
}

// Every call goes through here, so a refusal always throws with the backend's reason.
async function send(path: string, init?: RequestInit): Promise<Response> {
  const response = await fetch(path, init);
  if (response.ok) {
    return response;
  }
  const body = (await response.json().catch(() => null)) as {
    reason?: string;
  } | null;
  throw new ApiError(
    response.status,
    body?.reason ?? `The request failed with status ${response.status}.`,
  );
}

async function getJson<T>(path: string): Promise<T> {
  const response = await send(path);
  return (await response.json()) as T;
}

export function listClaims(): Promise<ClaimQueueItem[]> {
  return getJson("/api/claims");
}

export function getClaim(claimId: string): Promise<ClaimDetail> {
  return getJson(`/api/claims/${claimId}`);
}

export function listEvaluations(): Promise<ClaimEvaluation[]> {
  return getJson("/api/evaluations");
}

export function getPolicy(policyId: string): Promise<PolicyDetail> {
  return getJson(`/api/policies/${policyId}`);
}

export function listHandlers(): Promise<HandlerInfo[]> {
  return getJson("/api/handlers");
}

// Before the first run there is nothing to show, and the backend answers 404.
export async function getCurrentRun(): Promise<CurrentRun | null> {
  try {
    return await getJson<CurrentRun>("/api/model-runs/current");
  } catch (error) {
    if (error instanceof ApiError && error.status === 404) {
      return null;
    }
    throw error;
  }
}

export async function signOffClaim(
  claimId: string,
  handlerId: string,
): Promise<ClaimPayment> {
  const response = await send(`/api/claims/${claimId}/sign-off`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ handlerId }),
  });
  return (await response.json()) as ClaimPayment;
}

export async function getInstructions(
  part: "queue" | "claim",
): Promise<string> {
  const response = await send(`/api/agent/instructions/${part}`);
  return response.text();
}
