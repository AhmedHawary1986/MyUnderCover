import type { ClaimQueueItem, ClaimStatus } from "../api/types";
import { claimStatusLabels } from "../format";

const statuses = Object.keys(claimStatusLabels) as ClaimStatus[];

// Doubles as an overview: each button shows how many claims are in that state.
export function StatusFilter({
  claims,
  selected,
  onSelect,
}: {
  claims: ClaimQueueItem[];
  selected: ClaimStatus | null;
  onSelect: (status: ClaimStatus | null) => void;
}) {
  const options = [
    { status: null, label: "All", count: claims.length },
    ...statuses.map((status) => ({
      status,
      label: claimStatusLabels[status],
      count: claims.filter((c) => c.status === status).length,
    })),
  ];
  return (
    <div className="filters" role="group" aria-label="Filter by status">
      {options.map(({ status, label, count }) => (
        <button
          key={label}
          type="button"
          className="filter"
          aria-pressed={selected === status}
          onClick={() => onSelect(status)}
        >
          {label} <span className="mono">{count}</span>
        </button>
      ))}
    </div>
  );
}
