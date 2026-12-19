import { formatDecision, formatUsd } from "./api";

export function DecisionBadge({
  decision,
  payout,
}: {
  decision: string | null | undefined;
  payout: number | null | undefined;
}) {
  if (!decision) {
    return <span className="muted-dash">—</span>;
  }
  return (
    <>
      <span className={`badge badge-decision-${decision}`}>
        {formatDecision(decision)}
      </span>
      {!!payout && <div className="mono payout">{formatUsd(payout)}</div>}
    </>
  );
}
