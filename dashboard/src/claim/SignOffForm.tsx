import { type FormEvent, useEffect, useState } from "react";
import { listHandlers, signOffClaim } from "../api/client";
import type { HandlerInfo } from "../api/types";

export function SignOffForm({
  claimId,
  onSignedOff,
}: {
  claimId: string;
  onSignedOff: () => void;
}) {
  const [handlers, setHandlers] = useState<HandlerInfo[]>([]);
  const [handlerId, setHandlerId] = useState("");
  const [signingOff, setSigningOff] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    listHandlers()
      .then((all) => {
        const allowed = all.filter((h) => h.canApproveOverLimit);
        setHandlers(allowed);
        setHandlerId(allowed[0]?.handlerId ?? "");
      })
      .catch(() => setError("Could not load the handlers."));
  }, []);

  async function signOff(event: FormEvent) {
    event.preventDefault();
    setSigningOff(true);
    setError(null);
    try {
      await signOffClaim(claimId, handlerId);
      onSignedOff();
    } catch (reason) {
      setError(reason instanceof Error ? reason.message : String(reason));
    } finally {
      setSigningOff(false);
    }
  }

  return (
    <form
      className="card signoff-form"
      onSubmit={(event) => void signOff(event)}
    >
      <p className="signoff-note">This payout is paid once it is signed off.</p>
      <select
        aria-label="Handler"
        className="select"
        value={handlerId}
        onChange={(event) => setHandlerId(event.target.value)}
      >
        {handlers.map((handler) => (
          <option key={handler.handlerId} value={handler.handlerId}>
            {handler.name}
          </option>
        ))}
      </select>
      <button type="submit" className="btn" disabled={signingOff || !handlerId}>
        Sign off
      </button>
      {error && (
        <p role="alert" className="error-text">
          {error}
        </p>
      )}
    </form>
  );
}
