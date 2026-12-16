import { cleanup, render, screen, waitFor } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { App } from "./App";

afterEach(cleanup);

describe("App", () => {
  it("shows online when backend health returns ok", async () => {
    vi.stubGlobal(
      "fetch",
      vi.fn().mockResolvedValue({
        ok: true,
        json: async () => ({ status: "ok" }),
      }),
    );

    render(<App />);

    await waitFor(() => {
      expect(screen.getByTestId("backend-status").textContent).toBe(
        "Backend status: online",
      );
    });
  });

  it("shows offline when backend health fails", async () => {
    vi.stubGlobal("fetch", vi.fn().mockRejectedValue(new Error("down")));

    render(<App />);

    await waitFor(() => {
      expect(screen.getByTestId("backend-status").textContent).toBe(
        "Backend status: offline",
      );
    });
  });

  it("mounts into root element from main.tsx", async () => {
    vi.stubGlobal(
      "fetch",
      vi.fn().mockResolvedValue({
        ok: true,
        json: async () => ({ status: "ok" }),
      }),
    );
    const root = document.createElement("div");
    root.id = "root";
    document.body.appendChild(root);
    await import("./main");
    await waitFor(() => {
      expect(root.textContent).toContain("UnderCover Claims");
    });
    root.remove();
  });
});
