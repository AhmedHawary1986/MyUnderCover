import type { ModelUse } from "../api/types";

export function ModelsUsed({ models }: { models: ModelUse[] }) {
  if (models.length === 0) {
    return <span className="muted">—</span>;
  }
  return models.map(({ model, provider }) => (
    <div key={`${model} ${provider}`}>
      <div className="mono model-name">{model}</div>
      <div className="model-provider">Provider: {provider}</div>
    </div>
  ));
}
