import { useEffect, useState } from "react";
import { Link, useNavigate } from "react-router-dom";
import { DecisionBadge } from "../DecisionBadge";
import { EvaluationBadge } from "../EvaluationBadge";
import { ModelsUsed } from "../ModelsUsed";
import { RunPanel } from "../RunPanel";
import {
  type ClaimEvaluation,
  type ClaimQueueItem,
  type CurrentRun,
  formatClaimType,
  formatDuration,
  formatModelCost,
  formatStatus,
  formatUsd,
  getCurrentRun,
  listClaims,
} from "../api";

const REFRESH_MS = 2000;

export function QueuePage({
  evaluations,
  onRefresh,
}: {
  evaluations: ClaimEvaluation[];
  onRefresh: () => void;
}) {
  const navigate = useNavigate();
  const [claims, setClaims] = useState<ClaimQueueItem[]>([]);
  const [run, setRun] = useState<CurrentRun | null>();
  const [failed, setFailed] = useState(false);

  useEffect(() => {
    function refresh() {
      Promise.all([listClaims(), getCurrentRun()])
        .then(([latestClaims, latestRun]) => {
          setClaims(latestClaims);
          setRun(latestRun);
          setFailed(false);
        })
        .catch(() => setFailed(true));
    }

    refresh();
    const timer = window.setInterval(() => {
      refresh();
      onRefresh();
    }, REFRESH_MS);
    return () => window.clearInterval(timer);
  }, [onRefresh]);

  if (failed && claims.length === 0) {
    return (
      <section className="panel">
        <p>Could not load claims queue.</p>
      </section>
    );
  }

  return (
    <>
      {run !== undefined && <RunPanel run={run} />}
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
    </>
  );
}
