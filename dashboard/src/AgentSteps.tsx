import type { ClaimStep } from "./api";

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
  const attempts = [...new Set(steps.map((s) => s.threadId))];
  return (
    <section className="panel" aria-label="Agent steps">
      <h3>Agent steps</h3>
      {attempts.length === 0 ? (
        <p className="muted">No steps recorded.</p>
      ) : (
        <div data-testid="steps-list">
          {attempts.map((threadId, index) => (
            <div key={threadId} className="attempt">
              <h4>Attempt {index + 1}</h4>
              <ul className="step-list">
                {steps
                  .filter((s) => s.threadId === threadId)
                  .map((step) => (
                    <li key={step.id} className="step-item">
                      <div className="step-meta">
                        <span className="mono">{step.kind}</span>
                      </div>
                      <div className="mono step-text">{step.text}</div>
                    </li>
                  ))}
              </ul>
            </div>
          ))}
        </div>
      )}
    </section>
  );
}
