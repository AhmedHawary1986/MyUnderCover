import { useEffect, useState } from "react";
import { NavLink, Route, Routes } from "react-router-dom";
import { ClaimPage } from "./pages/ClaimPage";
import { InstructionsPage } from "./pages/InstructionsPage";
import { QueuePage } from "./pages/QueuePage";

export function App() {
  const [darkMode, setDarkMode] = useState(false);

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
          <Route path="/" element={<QueuePage />} />
          <Route path="/claims/:claimId" element={<ClaimPage />} />
          <Route path="/instructions" element={<InstructionsPage />} />
        </Routes>
      </main>
    </div>
  );
}
