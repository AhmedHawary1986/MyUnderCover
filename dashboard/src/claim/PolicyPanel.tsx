import type { PolicyDetail } from "../api/types";
import { Facts } from "../components/Facts";
import { formatDate, formatUsd } from "../format";

export function PolicyPanel({ policy }: { policy: PolicyDetail }) {
  const { plan, trip, addOns } = policy;
  return (
    <section className="panel">
      <h3>Policy</h3>
      <Facts
        facts={[
          { label: "Plan", value: plan.name },
          {
            label: "Policy number",
            value: <span className="mono">{policy.policyId}</span>,
          },
          { label: "Destination", value: trip.destination },
          {
            label: "Trip",
            value: `${formatDate(trip.departsOn)} to ${formatDate(trip.returnsOn)}`,
          },
          {
            label: "Deductible",
            value: <span className="mono">{formatUsd(plan.deductible)}</span>,
          },
          {
            label: "Per-item limit",
            value: <span className="mono">{formatUsd(plan.perItemLimit)}</span>,
          },
          {
            label: "Add-ons",
            value: addOns.map((addOn) => addOn.name).join(", ") || "None",
          },
        ]}
      />
    </section>
  );
}
