const backendUrl = process.env.BACKEND_URL ?? "http://localhost:5000";

const response = await fetch(`${backendUrl}/api/reseed`, { method: "POST" }).catch(() => null);
if (!response?.ok) {
  console.error(`Could not reseed at ${backendUrl}. Start the backend with "npm run dev" first.`);
  process.exit(1);
}

const { waitingClaims } = await response.json();
console.log(`${waitingClaims} claims are waiting.`);
