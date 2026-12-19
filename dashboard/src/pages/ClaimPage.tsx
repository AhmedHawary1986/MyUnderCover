import { useEffect, useState } from "react";
import { Link, useParams } from "react-router-dom";
import { EvaluationBadge } from "../EvaluationBadge";
import { ModelsUsed } from "../ModelsUsed";
import {
  type ClaimDetail,
  type ClaimEvaluation,
  type HandlerInfo,
  type PolicyDetail,
  formatClaimType,
  formatDecision,
  formatDuration,
  formatModelCost,
  formatStatus,
  formatUsd,
  getClaim,
  getPolicy,
  listHandlers,
  signOffClaim,
} from "../api";

const SETTLING_MS = 60_000;

// The agent still pays and finishes its run after it records the decision.
function agentMayBeWorking(claim: ClaimDetail): boolean {
  return (
    claim.status === "in_progress" ||
    (claim.decision !== null &&
      Date.now() - Date.parse(claim.decision.decidedAt) < SETTLING_MS)
  );
}

export function ClaimPage({
  evaluations,
  onDecided,
}: {
  evaluations: ClaimEvaluation[];
  onDecided: () => void;
}) {
  const { claimId } = useParams<{ claimId: string }>();
  const [claim, setClaim] = useState<ClaimDetail | null>(null);
  const [policy, setPolicy] = useState<PolicyDetail | null>(null);
  const [handlers, setHandlers] = useState<HandlerInfo[]>([]);
  const [selectedHandler, setSelectedHandler] = useState<string>("");
  const [signingOff, setSigningOff] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (!claimId) return;
    getClaim(claimId)
      .then((data) => {
        setClaim(data);
        return getPolicy(data.policyId).then(setPolicy);
      })
      .catch(() => setError("Could not load claim."));

    listHandlers()
      .then((list) => {
        setHandlers(list);
        if (list.length > 0) {
          setSelectedHandler(list[0].handlerId);
        }
      })
      .catch(() => undefined);
  }, [claimId]);

  useEffect(() => {
    if (!claimId || !claim || !agentMayBeWorking(claim)) return;
    const timer = window.setInterval(() => {
      getClaim(claimId)
        .then(setClaim)
        .catch(() => undefined);
    }, 2000);
    return () => window.clearInterval(timer);
  }, [claimId, claim]);

  const decidedAt = claim?.decision?.decidedAt;
  useEffect(() => {
    if (decidedAt) onDecided();
  }, [decidedAt, onDecided]);

  const evaluation = evaluations.find((e) => e.claimId === claimId);

  async function handleSignOff() {
    if (!claimId || !selectedHandler) return;
    setSigningOff(true);
    try {
      await signOffClaim(claimId, selectedHandler);
      const updated = await getClaim(claimId);
      setClaim(updated);
    } finally {
      setSigningOff(false);
    }
  }

  if (error) {
    return (
      <section className="panel">
        <p>{error}</p>
        <Link to="/">Back to queue</Link>
      </section>
    );
  }

  if (!claim) {
    return (
      <section className="panel">
        <p>Loading claim...</p>
      </section>
    );
  }

  return (
    <div>
      <section className="panel">
        <div
          style={{
            display: "flex",
            justifyContent: "space-between",
            alignItems: "center",
            flexWrap: "wrap",
            gap: "0.75rem",
          }}
        >
          <div>
            <Link
              to="/"
              style={{
                display: "inline-block",
                marginBottom: "0.35rem",
                color: "var(--accent-text)",
                fontWeight: 500,
              }}
            >
              Back to queue
            </Link>
            <div>
              <span className="mono">{claim.claimId}</span>
            </div>
            <h2 style={{ margin: "0.25rem 0 0" }}>{claim.summary}</h2>
            <p style={{ margin: "0.25rem 0 0", color: "var(--ink-muted)" }}>
              {claim.customerName} · {formatClaimType(claim.claimType)} ·{" "}
              {claim.incidentLocation} ({claim.incidentDate})
            </p>
          </div>
          <span className={`badge badge-${claim.status}`}>
            {formatStatus(claim.status)}
          </span>
        </div>
      </section>

      <div className="grid-two">
        <div>
          <section className="panel">
            <h3>Customer story</h3>
            <p>{claim.story}</p>
          </section>

          <section className="panel">
            <h3>Items claimed</h3>
            <div className="table-wrap">
              <table className="queue-table">
                <thead>
                  <tr>
                    <th>Item</th>
                    <th>Category</th>
                    <th>Amount</th>
                  </tr>
                </thead>
                <tbody>
                  {claim.items.map((item, idx) => (
                    <tr key={idx}>
                      <td>{item.description}</td>
                      <td>{item.category}</td>
                      <td className="mono">{formatUsd(item.amount)}</td>
                    </tr>
                  ))}
                  <tr>
                    <td colSpan={2}>
                      <strong>Total claimed</strong>
                    </td>
                    <td className="mono">
                      <strong>{formatUsd(claim.amountClaimed)}</strong>
                    </td>
                  </tr>
                </tbody>
              </table>
            </div>
          </section>

          <section className="panel">
            <h3>Documents ({claim.documents.length})</h3>
            <ul className="step-list">
              {claim.documents.map((doc, idx) => (
                <li key={idx} className="step-item">
                  <strong>{doc.name}</strong>
                  <p style={{ margin: "0.35rem 0 0" }}>{doc.content}</p>
                </li>
              ))}
            </ul>
          </section>
        </div>

        <div>
          {policy && (
            <section className="panel">
              <h3>Policy summary</h3>
              <p className="mono">{policy.policyId}</p>
              <p>
                <strong>{policy.plan.name}</strong>
              </p>
              <p>
                Destination: {policy.trip.destination} ({policy.trip.departsOn}{" "}
                to {policy.trip.returnsOn})
              </p>
              <p className="mono">
                Deductible: {formatUsd(policy.plan.deductible)} · Per-item:{" "}
                {formatUsd(policy.plan.perItemLimit)}
              </p>
            </section>
          )}

          <section className="panel">
            <h3>Decision</h3>
            {claim.decision ? (
              <div>
                <p>
                  <strong>{claim.decision.decision.toUpperCase()}</strong> ·{" "}
                  <span className="mono">
                    {formatUsd(claim.decision.payout)}
                  </span>
                </p>
                <p>{claim.decision.reason}</p>
                <p style={{ color: "var(--ink-muted)" }}>
                  Policy section: {claim.decision.policySection}
                </p>
                <p className="mono" style={{ fontSize: "0.85rem" }}>
                  Calculation: {claim.decision.calculation}
                </p>
                {claim.payment && (
                  <p className="mono" data-testid="payment-info">
                    Paid {formatUsd(claim.payment.amount)} by{" "}
                    {claim.payment.paidBy}
                  </p>
                )}
                {claim.status === "awaiting_sign_off" && (
                  <div className="signoff-form">
                    <select
                      aria-label="Handler"
                      className="select"
                      value={selectedHandler}
                      onChange={(e) => setSelectedHandler(e.target.value)}
                    >
                      {handlers.map((h) => (
                        <option key={h.handlerId} value={h.handlerId}>
                          {h.name}
                        </option>
                      ))}
                    </select>
                    <button
                      type="button"
                      className="btn"
                      disabled={signingOff}
                      onClick={() => void handleSignOff()}
                    >
                      Sign off
                    </button>
                  </div>
                )}
              </div>
            ) : (
              <p style={{ color: "var(--ink-muted)" }}>No decision yet.</p>
            )}
          </section>

          <section className="panel">
            <h3>Agent check</h3>
            <div data-testid="models-used">
              <ModelsUsed models={claim.modelsUsed} />
            </div>
            <p>
              Model cost:{" "}
              <span className="mono" data-testid="model-cost">
                {formatModelCost(claim.modelCost)}
              </span>
            </p>
            <p>
              LLM time:{" "}
              <span className="mono" data-testid="model-duration">
                {formatDuration(claim.modelDurationMs)}
              </span>
            </p>
            <div data-testid="evaluation">
              <EvaluationBadge evaluation={evaluation} />
              {evaluation && (
                <p>
                  Handler&apos;s decision:{" "}
                  {formatDecision(evaluation.expectedDecision)} ·{" "}
                  <span className="mono">
                    {formatUsd(evaluation.expectedPayout)}
                  </span>
                </p>
              )}
            </div>
          </section>

          <section className="panel">
            <h3>Agent steps</h3>
            {claim.steps.length === 0 ? (
              <p style={{ color: "var(--ink-muted)" }}>No steps recorded.</p>
            ) : (
              <ul className="step-list" data-testid="steps-list">
                {claim.steps.map((step) => (
                  <li key={step.id} className="step-item">
                    <div className="step-meta">
                      <span className="mono">{step.kind}</span>
                    </div>
                    <div className="mono" style={{ fontSize: "0.85rem" }}>
                      {step.text}
                    </div>
                  </li>
                ))}
              </ul>
            )}
          </section>
        </div>
      </div>
    </div>
  );
}
