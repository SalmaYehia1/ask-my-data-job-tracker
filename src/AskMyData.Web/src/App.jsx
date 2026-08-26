import { Routes, Route, NavLink } from "react-router-dom";
import JobsList from "./pages/JobsList";
import JobDetail from "./pages/JobDetail";
import AddJobPage from "./pages/AddJobPage";
import ResumeMatchmaker from "./components/ResumeMatchmaker"; 
import "./App.css";

function navLinkStyle({ isActive }) {
  return {
    padding: "8px 16px",
    borderRadius: "8px",
    textDecoration: "none",
    fontWeight: 600,
    fontSize: "14px",
    color: isActive ? "#fff" : "#1E293B",
    background: isActive ? "#0F172A" : "transparent",
  };
}

export default function App() {
  return (
    <div className="wrap">
      <header>
        <p className="eyebrow">AskMyData — RAG Job Tracker</p>
        <h1>Job Applications</h1>
      </header>

      <nav style={{ display: "flex", gap: "8px", marginBottom: "24px", flexWrap: "wrap" }}>
        <NavLink to="/" end style={navLinkStyle}>Browse Jobs</NavLink>
        <NavLink to="/add" style={navLinkStyle}>Add Job</NavLink>
        <NavLink to="/match" style={navLinkStyle}>Match Resume</NavLink> 
      </nav>

      <Routes>
        <Route path="/" element={<JobsList />} />
        <Route path="/jobs/:id" element={<JobDetail />} />
        <Route path="/add" element={<AddJobPage />} />
        <Route path="/match" element={<ResumeMatchmaker />} /> 
      </Routes>
    </div>
  );
}