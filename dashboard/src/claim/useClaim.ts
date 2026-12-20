import { useCallback, useEffect, useState } from "react";
import { getClaim, getPolicy } from "../api/client";
import type { ClaimDetail, PolicyDetail } from "../api/types";
import { usePolling } from "../usePolling";

const SETTLING_MS = 60_000;

// A waiting claim can be picked up at any time, and the agent still pays after it records the decision.
function agentMayBeWorking(claim: ClaimDetail): boolean {
  return (
    claim.status === "waiting" ||
    claim.status === "in_progress" ||
    (claim.decision !== null &&
      Date.now() - Date.parse(claim.decision.decidedAt) < SETTLING_MS)
  );
}

// Loads a claim and its policy, and keeps the claim fresh while the agent may be working on it.
export function useClaim(claimId: string) {
  const [claim, setClaim] = useState<ClaimDetail | null>(null);
  const [policy, setPolicy] = useState<PolicyDetail | null>(null);
  const [failed, setFailed] = useState(false);

  useEffect(() => {
    getClaim(claimId)
      .then((loaded) => {
        setClaim(loaded);
        return getPolicy(loaded.policyId).then(setPolicy);
      })
      .catch(() => setFailed(true));
  }, [claimId]);

  // A failed refresh keeps what is on the page, and the next one tries again.
  const refresh = useCallback(() => {
    getClaim(claimId)
      .then(setClaim)
      .catch(() => undefined);
  }, [claimId]);
  usePolling(refresh, claim !== null && agentMayBeWorking(claim));

  return { claim, policy, failed, refresh };
}
