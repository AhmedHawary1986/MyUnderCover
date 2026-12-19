import { useEffect, useState } from "react";
import { Link, useNavigate } from "react-router-dom";
import { DecisionBadge } from "../DecisionBadge";
import { EvaluationBadge } from "../EvaluationBadge";
import { ModelsUsed } from "../ModelsUsed";
import {
  type ClaimEvaluation,
  type ClaimQueueItem,
  formatClaimType,
  formatDuration,
  formatModelCost,
  formatStatus,
  formatUsd,
  listClaims,
} from "../api";

export function QueuePage({ evaluations }: { evaluations: ClaimEvaluation[] }) {
  const navigate = useNavigate();
  const [claims, setClaims] = useState<ClaimQueueItem[]>([]);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    listClaims()
      .then(setClaims)
      .catch(() => setError("Could not load claims queue."));
  }, []);

  if (error) {
    return (
      <section className="panel">
        <p>{error}</p>
      </section>
    );
  }

  return (
    <section className="panel">
      <h2>Claims queue</h2>
      <div className="table-wrap">
        <table className="queue-table">
          <thead>
            <tr>
              <th>Claim</th>
              <th>Customer</th>
              <th>Type</th>
              <th>Claimed</th>
              <th>Status</th>
              <th>LLM decision</th>
              <th>Handler decision</th>
              <th>Check</th>
              <th>Model cost</th>
              <th>LLM time</th>
              <th>Model</th>
            </tr>
          </thead>
          <tbody>
            {claims.map((claim) => {
              const evaluation = evaluations.find(
                (e) => e.claimId === claim.claimId,
              );
              return (
                <tr
                  key={claim.claimId}
                  className="queue-row"
                  onClick={() => navigate(`/claims/${claim.claimId}`)}
                >
                  <td className="mono">
                    <Link
                      to={`/claims/${claim.claimId}`}
                      onClick={(e) => e.stopPropagation()}
                    >
                      {claim.claimId}
                    </Link>
                  </td>
                  <td>{claim.customerName}</td>
                  <td>{formatClaimType(claim.claimType)}</td>
                  <td className="mono">{formatUsd(claim.amountClaimed)}</td>
                  <td>
                    <span className={`badge badge-${claim.status}`}>
                      {formatStatus(claim.status)}
                    </span>
                  </td>
                  <td>
                    <DecisionBadge
                      decision={claim.decision}
                      payout={claim.payout}
                    />
                  </td>
                  <td>
                    <DecisionBadge
                      decision={evaluation?.expectedDecision}
                      payout={evaluation?.expectedPayout}
                    />
                  </td>
                  <td>
                    <EvaluationBadge evaluation={evaluation} />
                  </td>
                  <td className="mono">{formatModelCost(claim.modelCost)}</td>
                  <td className="mono">
                    {formatDuration(claim.modelDurationMs)}
                  </td>
                  <td>
                    <ModelsUsed models={claim.modelsUsed} />
                  </td>
                </tr>
              );
            })}
          </tbody>
        </table>
      </div>
    </section>
  );
}
