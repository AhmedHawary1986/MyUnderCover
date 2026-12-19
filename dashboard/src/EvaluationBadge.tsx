import type { ClaimEvaluation } from "./api";

export function EvaluationBadge({
  evaluation,
}: {
  evaluation: ClaimEvaluation | undefined;
}) {
  if (!evaluation || evaluation.correct === null) {
    return <span className="muted-dash">—</span>;
  }
  return evaluation.correct ? (
    <span className="badge badge-correct">Correct</span>
  ) : (
    <span className="badge badge-incorrect">Incorrect</span>
  );
}
