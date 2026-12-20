import type { ClaimDetail } from "../api/types";
import { formatCode, formatUsd } from "../format";

export function CustomerFile({ claim }: { claim: ClaimDetail }) {
  return (
    <>
      <section className="panel">
        <h3>Customer story</h3>
        <p className="prose">{claim.story}</p>
      </section>

      <section className="panel">
        <h3>Items claimed</h3>
        <div className="table-wrap">
          <table className="data-table">
            <thead>
              <tr>
                <th>Item</th>
                <th>Category</th>
                <th className="number">Amount</th>
              </tr>
            </thead>
            <tbody>
              {claim.items.map((item) => (
                <tr key={`${item.description} ${item.amount}`}>
                  <td>{item.description}</td>
                  <td>{formatCode(item.category)}</td>
                  <td className="mono number">{formatUsd(item.amount)}</td>
                </tr>
              ))}
            </tbody>
            <tfoot>
              <tr>
                <th colSpan={2}>Total claimed</th>
                <td className="mono number">
                  {formatUsd(claim.amountClaimed)}
                </td>
              </tr>
            </tfoot>
          </table>
        </div>
      </section>

      <section className="panel">
        <h3>Documents ({claim.documents.length})</h3>
        <div className="stack">
          {claim.documents.map((document) => (
            <details key={document.name} className="card" open>
              <summary>
                <strong>{document.name}</strong>{" "}
                <span className="muted small">{formatCode(document.type)}</span>
              </summary>
              <p className="prose">{document.content}</p>
            </details>
          ))}
        </div>
      </section>
    </>
  );
}
