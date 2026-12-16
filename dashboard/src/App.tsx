import { useEffect, useState } from "react";

interface HealthResponse {
  status: string;
}

export function App() {
  const [status, setStatus] = useState<string>("checking");

  useEffect(() => {
    fetch("/api/health")
      .then((res) =>
        res.ok ? (res.json() as Promise<HealthResponse>) : Promise.reject(),
      )
      .then((data) => setStatus(data.status === "ok" ? "online" : "offline"))
      .catch(() => setStatus("offline"));
  }, []);

  return (
    <main
      style={{ fontFamily: "Instrument Sans, sans-serif", padding: "2rem" }}
    >
      <h1>UnderCover Claims</h1>
      <p data-testid="backend-status">Backend status: {status}</p>
    </main>
  );
}
