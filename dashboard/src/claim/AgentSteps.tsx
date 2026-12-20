import type { ClaimStep } from "../api/types";
import { stepKindLabels } from "../format";

export function SectionsRead({ steps }: { steps: ClaimStep[] }) {
  const sections = new Set(
    steps.filter((s) => s.kind === "section_read").map((s) => s.text),
  );
  return (
    <section className="panel" aria-label="Sections read">
      <h3>Sections read</h3>
      {sections.size === 0 ? (
        <p className="muted">No sections read yet.</p>
      ) : (
        <ul className="section-list" data-testid="sections-read">
          {[...sections].map((section) => (
            <li key={section}>{section}</li>
          ))}
        </ul>
      )}
    </section>
  );
}

export function AgentSteps({ steps }: { steps: ClaimStep[] }) {
  const attempts = [...new Set(steps.map((s) => s.threadId))].map((threadId) =>
    steps.filter((s) => s.threadId === threadId),
  );
  return (
    <section className="panel" aria-label="Agent steps">
      <h3>Agent steps</h3>
      {attempts.length === 0 ? (
        <p className="muted">No steps recorded.</p>
      ) : (
        <div className="stack" data-testid="steps-list">
          {attempts.map((attempt, index) => (
            <Attempt
              key={attempt[0].threadId}
              number={index + 1}
              steps={attempt}
              latest={index === attempts.length - 1}
            />
          ))}
        </div>
      )}
    </section>
  );
}

function Attempt({
  number,
  steps,
  latest,
}: {
  number: number;
  steps: ClaimStep[];
  latest: boolean;
}) {
  return (
    <details className="attempt" open={latest}>
      <summary>
        <strong>Attempt {number}</strong>{" "}
        <span className="muted small">
          {steps.length} {steps.length === 1 ? "step" : "steps"}
        </span>
      </summary>
      <ol className="steps">
        {steps.map((step) => (
          <li key={step.id}>
            <span className={`step-kind step-${step.kind}`}>
              {stepKindLabels[step.kind]}
            </span>
            <span className="mono small prose">{step.text}</span>
          </li>
        ))}
      </ol>
    </details>
  );
}
