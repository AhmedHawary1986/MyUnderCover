import { useEffect, useState } from "react";
import { getAgentInstructions } from "../api";

export function InstructionsPage() {
  const [text, setText] = useState<string>("");
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    getAgentInstructions()
      .then(setText)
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
    <section className="panel">
      <h2>Agent instructions</h2>
      <p style={{ color: "var(--ink-muted)" }}>Read only</p>
      <pre className="instructions-body" data-testid="instructions-content">
        {text}
      </pre>
    </section>
  );
}
