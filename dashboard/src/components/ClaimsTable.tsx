import { Link, useNavigate } from "react-router-dom";
import type { ClaimEvaluation, ClaimQueueItem } from "../api/types";
import {
  formatCode,
  formatDuration,
  formatModelCost,
  formatUsd,
} from "../format";
import { EvaluationBadge, OutcomeCell, StatusBadge } from "./Badges";
import { ModelsUsed } from "./ModelsUsed";

export function ClaimsTable({
  claims,
  evaluations,
}: {
  claims: ClaimQueueItem[];
  evaluations: ClaimEvaluation[];
}) {
  return (
    <div className="table-wrap">
      <table className="data-table">
        <thead>
          <tr>
            <th>Claim</th>
            <th>Customer</th>
            <th className="number">Claimed</th>
            <th>Status</th>
            <th>LLM decision</th>
            <th>Handler decision</th>
            <th>Check</th>
            <th className="number">Model cost</th>
            <th className="number">LLM time</th>
            <th>Model</th>
          </tr>
        </thead>
        <tbody>
          {claims.map((claim) => (
            <ClaimRow
              key={claim.claimId}
              claim={claim}
              evaluation={evaluations.find((e) => e.claimId === claim.claimId)}
            />
          ))}
        </tbody>
      </table>
    </div>
  );
}

function ClaimRow({
  claim,
  evaluation,
}: {
  claim: ClaimQueueItem;
  evaluation: ClaimEvaluation | undefined;
}) {
  const navigate = useNavigate();
  const path = `/claims/${claim.claimId}`;
  return (
    <tr className="queue-row" onClick={() => navigate(path)}>
      <td>
        <Link
          className="mono claim-link"
          to={path}
          onClick={(event) => event.stopPropagation()}
        >
          {claim.claimId}
        </Link>
        <div className="muted small">{formatCode(claim.claimType)}</div>
      </td>
      <td>{claim.customerName}</td>
      <td className="mono number">{formatUsd(claim.amountClaimed)}</td>
      <td>
        <StatusBadge status={claim.status} />
      </td>
      <td>
        <OutcomeCell outcome={claim.decision} payout={claim.payout} />
      </td>
      <td>
        <OutcomeCell
          outcome={evaluation?.expectedDecision}
          payout={evaluation?.expectedPayout}
        />
      </td>
      <td>
        <EvaluationBadge evaluation={evaluation} />
      </td>
      <td className="mono number">{formatModelCost(claim.modelCost)}</td>
      <td className="mono number">{formatDuration(claim.modelDurationMs)}</td>
      <td>
        <ModelsUsed models={claim.modelsUsed} />
      </td>
    </tr>
  );
}
