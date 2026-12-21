import type { ClaimDetail, ClaimEvaluation } from "../api/types";
import { EvaluationBadge } from "../components/Badges";
import { Facts } from "../components/Facts";
import { ModelsUsed } from "../components/ModelsUsed";
import {
  formatDuration,
  formatModelCost,
  formatUsd,
  outcomeLabels,
} from "../format";

export function AgentCheck({
  claim,
  evaluation,
}: {
  claim: ClaimDetail;
  evaluation: ClaimEvaluation | undefined;
}) {
  return (
    <section className="panel">
      <h3>Agent check</h3>
      <div data-testid="evaluation">
        <EvaluationBadge evaluation={evaluation} />
        {evaluation && (
          <p>
            Handler&apos;s decision:{" "}
            {outcomeLabels[evaluation.expectedDecision]} ·{" "}
            <span className="mono">{formatUsd(evaluation.expectedPayout)}</span>
          </p>
        )}
      </div>
      <Facts
        facts={[
          {
            label: "Model cost",
            value: (
              <span className="mono" data-testid="model-cost">
                {formatModelCost(claim.modelCost)}
              </span>
            ),
          },
          {
            label: "LLM time",
            value: (
              <span className="mono" data-testid="model-duration">
                {formatDuration(claim.modelDurationMs)}
              </span>
            ),
          },
          {
            label: "Model",
            value: (
              <div data-testid="models-used">
                <ModelsUsed models={claim.modelsUsed} />
              </div>
            ),
          },
        ]}
      />
    </section>
  );
}
