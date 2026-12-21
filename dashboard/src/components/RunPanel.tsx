import { Link } from "react-router-dom";
import type { CurrentRun } from "../api/types";
import { RunBadge, TodoBadge } from "./Badges";

export function RunPanel({ run }: { run: CurrentRun | null }) {
  if (!run) {
    return (
      <section className="panel" aria-label="Current run">
        <h2>Current run</h2>
        <p className="muted">
          No run yet. The to-do list appears here when the agent starts.
        </p>
      </section>
    );
  }

  const finished = run.todoItems.filter(
    (item) => item.status === "done" || item.status === "left_for_handler",
  ).length;

  return (
    <section className="panel" aria-label="Current run">
      <div className="panel-heading">
        <h2>{run.status === "running" ? "Current run" : "Latest run"}</h2>
        <RunBadge status={run.status} />
      </div>
      <p className="muted">
        <span className="mono model-name">{run.model}</span> ·{" "}
        {run.cap === null ? "Whole queue" : `Cap: ${run.cap}`} · {finished} of{" "}
        {run.todoItems.length} items finished
      </p>
      {run.summary && <p data-testid="run-summary">{run.summary}</p>}
      {run.todoItems.length === 0 ? (
        <p className="muted">The to-do list is empty.</p>
      ) : (
        <ol className="todo-list" data-testid="todo-list">
          {run.todoItems.map((item) => (
            <li key={item.todoId} className="card todo-item">
              <div>
                {item.claimId && (
                  <Link className="mono" to={`/claims/${item.claimId}`}>
                    {item.claimId}
                  </Link>
                )}
                <div>{item.text}</div>
              </div>
              <TodoBadge status={item.status} />
            </li>
          ))}
        </ol>
      )}
    </section>
  );
}
