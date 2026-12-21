import type {
  ClaimEvaluation,
  ClaimStatus,
  Outcome,
  RunStatus,
  TodoStatus,
} from "../api/types";
import {
  claimStatusLabels,
  formatUsd,
  outcomeLabels,
  runStatusLabels,
  todoStatusLabels,
} from "../format";

export function StatusBadge({ status }: { status: ClaimStatus }) {
  return (
    <span className={`badge badge-${status}`}>{claimStatusLabels[status]}</span>
  );
}

export function TodoBadge({ status }: { status: TodoStatus }) {
  return (
    <span className={`badge badge-todo-${status}`}>
      {todoStatusLabels[status]}
    </span>
  );
}

export function RunBadge({ status }: { status: RunStatus }) {
  return (
    <span className={`badge badge-run-${status}`}>
      {runStatusLabels[status]}
    </span>
  );
}

export function OutcomeBadge({ outcome }: { outcome: Outcome }) {
  return (
    <span className={`badge badge-decision-${outcome}`}>
      {outcomeLabels[outcome]}
    </span>
  );
}

export function OutcomeCell({
  outcome,
  payout,
}: {
  outcome: Outcome | null | undefined;
  payout: number | null | undefined;
}) {
  if (!outcome) {
    return <span className="muted">—</span>;
  }
  return (
    <>
      <OutcomeBadge outcome={outcome} />
      {!!payout && <div className="mono payout">{formatUsd(payout)}</div>}
    </>
  );
}

export function EvaluationBadge({
  evaluation,
}: {
  evaluation: ClaimEvaluation | undefined;
}) {
  if (!evaluation || evaluation.correct === null) {
    return <span className="muted">—</span>;
  }
  return evaluation.correct ? (
    <span className="badge badge-correct">Correct</span>
  ) : (
    <span className="badge badge-incorrect">Incorrect</span>
  );
}
