import { useCallback, useEffect, useState } from "react";
import { NavLink, Route, Routes, useLocation } from "react-router-dom";
import { type ClaimEvaluation, listEvaluations } from "./api";
import { ClaimPage } from "./pages/ClaimPage";
import { InstructionsPage } from "./pages/InstructionsPage";
import { QueuePage } from "./pages/QueuePage";

export function App() {
  const { pathname } = useLocation();
  const [darkMode, setDarkMode] = useState(false);
  const [evaluations, setEvaluations] = useState<ClaimEvaluation[]>([]);

  const refreshEvaluations = useCallback(() => {
    listEvaluations()
      .then(setEvaluations)
      .catch(() => undefined);
  }, []);

  useEffect(refreshEvaluations, [pathname, refreshEvaluations]);

  useEffect(() => {
    document.documentElement.setAttribute(
      "data-theme",
      darkMode ? "dark" : "light",
    );
  }, [darkMode]);

  return (
    <div className="shell">
      <header className="topbar">
        <div className="brand">
          <h1 className="brand-title">UnderCover Claims</h1>
          <span className="brand-tag">Travel insurance operations</span>
        </div>
        <div className="score" data-testid="score">
          <span className="badge badge-correct">
            Correct claims: {evaluations.filter((e) => e.correct).length}
          </span>
          <span className="badge badge-incorrect">
            Wrong claims:{" "}
            {evaluations.filter((e) => e.correct === false).length}
          </span>
        </div>
        <nav className="nav">
          <NavLink
            to="/"
            end
            className={({ isActive }) =>
              isActive ? "nav-link active" : "nav-link"
            }
          >
            Queue
          </NavLink>
          <NavLink
            to="/instructions"
            className={({ isActive }) =>
              isActive ? "nav-link active" : "nav-link"
            }
          >
            Instructions
          </NavLink>
          <button
            type="button"
            className="btn btn-secondary"
            onClick={() => setDarkMode((prev) => !prev)}
          >
            {darkMode ? "Light mode" : "Dark mode"}
          </button>
        </nav>
      </header>

      <main>
        <Routes>
          <Route
            path="/"
            element={
              <QueuePage
                evaluations={evaluations}
                onRefresh={refreshEvaluations}
              />
            }
          />
          <Route
            path="/claims/:claimId"
            element={
              <ClaimPage
                evaluations={evaluations}
                onDecided={refreshEvaluations}
              />
            }
          />
          <Route path="/instructions" element={<InstructionsPage />} />
        </Routes>
      </main>
    </div>
  );
}
