import { render } from "@testing-library/react";
import { MemoryRouter } from "react-router-dom";
import { vi } from "vitest";
import { App } from "../App";

type Answer = (init?: RequestInit) => unknown;

// Answers each path with JSON, or with a Response when a test needs another status. Anything else is a 404.
export function stubApi(answers: Record<string, Answer>) {
  vi.stubGlobal(
    "fetch",
    vi.fn((url: string, init?: RequestInit) => {
      const answer =
        url in answers
          ? answers[url](init)
          : Response.json({ reason: "Not found." }, { status: 404 });
      return Promise.resolve(
        answer instanceof Response ? answer : Response.json(answer),
      );
    }),
  );
}

export function renderAt(path: string) {
  render(
    <MemoryRouter initialEntries={[path]}>
      <App />
    </MemoryRouter>,
  );
}
