import type { ClaimDetail } from "../api/types";
import { OutcomeBadge } from "../components/Badges";
import { formatUsd } from "../format";
import { SignOffForm } from "./SignOffForm";

export function DecisionPanel({
  claim,
  onSignedOff,
}: {
  claim: ClaimDetail;
  onSignedOff: () => void;
}) {
  const { decision, payment } = claim;
  if (!decision) {
    return (
      <section className="panel" aria-label="Decision">
        <h3>Decision</h3>
        <p className="muted">
          {claim.status === "needs_handler"
            ? "The agent could not finish this claim, so a handler decides it."
            : "No decision yet."}
        </p>
      </section>
    );
  }

  return (
    <section className="panel" aria-label="Decision">
      <h3>Decision</h3>
      <div className="decision-summary">
        <OutcomeBadge outcome={decision.decision} />
        <span className="mono decision-payout">
          {formatUsd(decision.payout)}
        </span>
        {payment && (
          <span className="muted" data-testid="payment-info">
            Paid {formatUsd(payment.amount)} by {payment.paidBy}
          </span>
        )}
      </div>
      <p className="decision-reason">{decision.reason}</p>
      <div className="card">
        <div className="label">Calculation</div>
        <p className="mono small prose">{decision.calculation}</p>
      </div>
      <p className="muted small">Based on {decision.policySection}</p>
      {claim.status === "awaiting_sign_off" && (
        <SignOffForm claimId={claim.claimId} onSignedOff={onSignedOff} />
      )}
    </section>
  );
}
