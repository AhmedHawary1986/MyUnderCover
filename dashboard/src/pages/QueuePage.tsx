import { useCallback, useEffect, useState } from "react";
import { getCurrentRun, listClaims } from "../api/client";
import type {
  ClaimEvaluation,
  ClaimQueueItem,
  ClaimStatus,
  CurrentRun,
} from "../api/types";
import { ClaimsTable } from "../components/ClaimsTable";
import { RunPanel } from "../components/RunPanel";
import { StatusFilter } from "../components/StatusFilter";
import { usePolling } from "../usePolling";

interface Queue {
  claims: ClaimQueueItem[];
  run: CurrentRun | null;
}

export function QueuePage({
  evaluations,
  onRefresh,
}: {
  evaluations: ClaimEvaluation[];
  onRefresh: () => void;
}) {
  const [queue, setQueue] = useState<Queue | null>(null);
  const [failed, setFailed] = useState(false);
  const [status, setStatus] = useState<ClaimStatus | null>(null);

  const load = useCallback(() => {
    Promise.all([listClaims(), getCurrentRun()])
      .then(([claims, run]) => {
        setQueue({ claims, run });
        setFailed(false);
      })
      .catch(() => setFailed(true));
  }, []);
  useEffect(load, [load]);

  const refresh = useCallback(() => {
    load();
    onRefresh();
  }, [load, onRefresh]);
  usePolling(refresh);

  if (!queue) {
    return (
      <section className="panel">
        <p>{failed ? "Could not load claims queue." : "Loading queue..."}</p>
      </section>
    );
  }

  const shown = queue.claims.filter((c) => !status || c.status === status);
  return (
    <>
      {failed && (
        <p role="alert" className="error-text">
          Could not refresh the queue. Trying again.
        </p>
      )}
      <RunPanel run={queue.run} />
      <section className="panel" aria-label="Claims queue">
        <div className="panel-heading">
          <h2>Claims queue</h2>
          <StatusFilter
            claims={queue.claims}
            selected={status}
            onSelect={setStatus}
          />
        </div>
        <ClaimsTable claims={shown} evaluations={evaluations} />
        {shown.length === 0 && (
          <p className="muted">No claims in this state.</p>
        )}
      </section>
    </>
  );
}
