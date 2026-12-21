import { useEffect } from "react";
import { Link, useParams } from "react-router-dom";
import type { ClaimEvaluation } from "../api/types";
import { AgentCheck } from "../claim/AgentCheck";
import { AgentSteps, SectionsRead } from "../claim/AgentSteps";
import { ClaimHeader } from "../claim/ClaimHeader";
import { CustomerFile } from "../claim/CustomerFile";
import { DecisionPanel } from "../claim/DecisionPanel";
import { PolicyPanel } from "../claim/PolicyPanel";
import { useClaim } from "../claim/useClaim";

export function ClaimPage({
  evaluations,
  onDecided,
}: {
  evaluations: ClaimEvaluation[];
  onDecided: () => void;
}) {
  const { claimId = "" } = useParams<{ claimId: string }>();
  const { claim, policy, failed, refresh } = useClaim(claimId);

  const decidedAt = claim?.decision?.decidedAt;
  useEffect(() => {
    if (decidedAt) onDecided();
  }, [decidedAt, onDecided]);

  return (
    <>
      <Link to="/" className="back-link">
        Back to queue
      </Link>
      {claim ? (
        <>
          <ClaimHeader claim={claim} />
          <div className="claim-grid">
            <div>
              <DecisionPanel claim={claim} onSignedOff={refresh} />
              <CustomerFile claim={claim} />
              <AgentSteps steps={claim.steps} />
            </div>
            <aside>
              {policy && <PolicyPanel policy={policy} />}
              <AgentCheck
                claim={claim}
                evaluation={evaluations.find((e) => e.claimId === claimId)}
              />
              <SectionsRead steps={claim.steps} />
            </aside>
          </div>
        </>
      ) : (
        <section className="panel">
          <p>{failed ? "Could not load claim." : "Loading claim..."}</p>
        </section>
      )}
      {claim && failed && (
        <p role="alert" className="error-text">
          Could not load the policy.
        </p>
      )}
    </>
  );
}
