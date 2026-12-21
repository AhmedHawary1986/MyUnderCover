import { useEffect } from "react";

const REFRESH_MS = 2000;

export function usePolling(refresh: () => void, enabled = true) {
  useEffect(() => {
    if (!enabled) return;
    const timer = window.setInterval(refresh, REFRESH_MS);
    return () => window.clearInterval(timer);
  }, [refresh, enabled]);
}
