import type {
  ClaimStatus,
  Outcome,
  RunStatus,
  StepKind,
  TodoStatus,
} from "./api/types";

export const claimStatusLabels: Record<ClaimStatus, string> = {
  waiting: "Waiting",
  in_progress: "In progress",
  awaiting_sign_off: "Waiting for sign-off",
  decided: "Decided",
  needs_handler: "Left for a handler",
};

export const todoStatusLabels: Record<TodoStatus, string> = {
  to_do: "To do",
  in_progress: "In progress",
  done: "Done",
  left_for_handler: "Left for a handler",
};

export const runStatusLabels: Record<RunStatus, string> = {
  running: "Running",
  finished: "Finished",
  stopped: "Stopped",
};

export const outcomeLabels: Record<Outcome, string> = {
  approve: "Approved",
  decline: "Declined",
  refer: "Referred",
};

export const stepKindLabels: Record<StepKind, string> = {
  tool_call: "Call",
  tool_result: "Result",
  section_read: "Section read",
  note: "Note",
  failure: "Failure",
};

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

const dateFormatter = new Intl.DateTimeFormat("en-US", {
  dateStyle: "medium",
  timeZone: "UTC",
});

// The backend sends calendar dates, such as 2026-06-18, with no time zone.
export function formatDate(date: string): string {
  return dateFormatter.format(new Date(date));
}

// Turns a code from the data, such as trip_delay, into a label.
export function formatCode(code: string): string {
  const words = code.replaceAll("_", " ");
  return words.charAt(0).toUpperCase() + words.slice(1);
}
