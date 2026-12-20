import { useEffect, useState } from "react";
import { getInstructions } from "../api/client";

export function InstructionsPage() {
  const [queue, setQueue] = useState("");
  const [claim, setClaim] = useState("");
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    Promise.all([getInstructions("queue"), getInstructions("claim")])
      .then(([queueText, claimText]) => {
        setQueue(queueText);
        setClaim(claimText);
      })
      .catch(() => setError("Could not load agent instructions."));
  }, []);

  if (error) {
    return (
      <section className="panel">
        <p>{error}</p>
      </section>
    );
  }

  return (
    <>
      <section className="panel">
        <h2>Agent instructions</h2>
        <p className="muted">
          Read only. The agent follows the first part to run the queue, and each
          of its helpers follows the second part to work one claim.
        </p>
      </section>
      <section className="panel" aria-label="Running the queue">
        <pre className="instructions-body" data-testid="queue-instructions">
          {queue}
        </pre>
      </section>
      <section className="panel" aria-label="Working a claim">
        <pre className="instructions-body" data-testid="claim-instructions">
          {claim}
        </pre>
      </section>
    </>
  );
}
