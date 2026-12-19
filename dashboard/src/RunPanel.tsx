import { Link } from "react-router-dom";
import { type CurrentRun, formatRunStatus, formatTodoStatus } from "./api";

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
        <span className={`badge badge-run-${run.status}`}>
          {formatRunStatus(run.status)}
        </span>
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
            <li key={item.todoId} className="step-item todo-item">
              <div>
                {item.claimId && (
                  <Link className="mono" to={`/claims/${item.claimId}`}>
                    {item.claimId}
                  </Link>
                )}
                <div>{item.text}</div>
              </div>
              <span className={`badge badge-todo-${item.status}`}>
                {formatTodoStatus(item.status)}
              </span>
            </li>
          ))}
        </ol>
      )}
    </section>
  );
}
