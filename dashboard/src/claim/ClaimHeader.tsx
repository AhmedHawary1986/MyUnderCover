import type { ClaimDetail } from "../api/types";
import { StatusBadge } from "../components/Badges";
import { Facts } from "../components/Facts";
import { formatCode, formatDate, formatUsd } from "../format";

export function ClaimHeader({ claim }: { claim: ClaimDetail }) {
  return (
    <section className="panel" aria-label="Claim">
      <div className="panel-heading">
        <span className="mono muted">{claim.claimId}</span>
        <StatusBadge status={claim.status} />
      </div>
      <h2 className="claim-title">{claim.summary}</h2>
      <Facts
        facts={[
          {
            label: "Claimed",
            value: (
              <span className="mono">{formatUsd(claim.amountClaimed)}</span>
            ),
          },
          { label: "Customer", value: claim.customerName },
          { label: "Type", value: formatCode(claim.claimType) },
          { label: "Incident", value: formatDate(claim.incidentDate) },
          { label: "Location", value: claim.incidentLocation },
          { label: "Filed", value: formatDate(claim.submittedOn) },
        ]}
      />
    </section>
  );
}
