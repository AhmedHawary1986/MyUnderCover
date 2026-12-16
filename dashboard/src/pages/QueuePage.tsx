import { useEffect, useState } from "react";
import { Link } from "react-router-dom";
import {
  type ClaimQueueItem,
  formatClaimType,
  formatStatus,
  formatUsd,
  listClaims,
} from "../api";

export function QueuePage() {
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
            </tr>
          </thead>
          <tbody>
            {claims.map((claim) => (
              <tr key={claim.claimId} className="queue-row">
                <td className="mono">
                  <Link to={`/claims/${claim.claimId}`}>{claim.claimId}</Link>
                </td>
                <td>
                  <Link to={`/claims/${claim.claimId}`}>
                    {claim.customerName}
                  </Link>
                </td>
                <td>{formatClaimType(claim.claimType)}</td>
                <td className="mono">{formatUsd(claim.amountClaimed)}</td>
                <td>
                  <span className={`badge badge-${claim.status}`}>
                    {formatStatus(claim.status)}
                  </span>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </section>
  );
}
