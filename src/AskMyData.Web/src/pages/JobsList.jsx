import { useState, useEffect, useCallback } from "react";
import { getJobs, getKeywords, deleteJob } from "../services/api"; // Added deleteJob here
import JobCard from "../components/JobCard";

export default function JobsList() {
  const [jobs, setJobs] = useState([]);
  const [allKeywords, setAllKeywords] = useState([]);
  const [search, setSearch] = useState("");
  const [selectedKeyword, setSelectedKeyword] = useState("");
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState(null);

  const fetchJobs = useCallback(async (q, keyword) => {
    setLoading(true);
    setError(null);
    try {
      const data = await getJobs(q, keyword);
      setJobs(data);
    } catch (err) {
      setError(err.message);
    } finally {
      setLoading(false);
    }
  }, []);

  // Load filter dropdown options once
  useEffect(() => {
    getKeywords().then(setAllKeywords).catch(() => {});
  }, []);

  // Dynamic search: refetch as the user types, debounced
  useEffect(() => {
    const timeout = setTimeout(() => {
      fetchJobs(search, selectedKeyword);
    }, 300);
    return () => clearTimeout(timeout);
  }, [search, selectedKeyword, fetchJobs]);

  // Handle the deletion and immediately remove the job from the local list
  const handleDeleteJob = async (id) => {
    if (!window.confirm("Delete this job application? This can't be undone.")) return;
    
    try {
      await deleteJob(id);
      // Filter out the deleted job so it instantly vanishes from the UI
      setJobs((currentJobs) => currentJobs.filter((job) => job.id !== id));
    } catch (err) {
      alert(err.message || "Failed to delete job.");
    }
  };

  return (
    <div style={{ textAlign: "left" }}>
      <div style={{ display: "flex", gap: "12px", marginBottom: "20px", flexWrap: "wrap" }}>
        <div style={{ position: "relative", flex: "1 1 260px" }}>
          <input
            type="text"
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            placeholder="Search by role, company, or description..."
            style={{
              width: "100%", padding: "10px 36px 10px 14px", borderRadius: "8px",
              border: "1px solid #CBD5E1", fontSize: "14px", outline: "none",
              background: "#fff", color: "#1F2937", boxSizing: "border-box"
            }}
          />
          {search && (
            <button
              onClick={() => setSearch("")}
              aria-label="Clear search"
              style={{
                position: "absolute", right: "10px", top: "50%", transform: "translateY(-50%)",
                background: "none", border: "none", color: "#9CA3AF", cursor: "pointer",
                fontSize: "16px", lineHeight: 1, padding: "4px",
              }}
            >
              ×
            </button>
          )}
        </div>
        <select
          value={selectedKeyword}
          onChange={(e) => setSelectedKeyword(e.target.value)}
          style={{
            padding: "10px 14px", borderRadius: "8px", border: "1px solid #CBD5E1",
            fontSize: "14px", background: "#fff", color: "#1F2937", minWidth: "180px"
          }}
        >
          <option value="">All keywords</option>
          {allKeywords.map((k) => (
            <option key={k} value={k}>{k}</option>
          ))}
        </select>
      </div>

      {loading && <p style={{ color: "#64748B" }}>Loading jobs…</p>}
      {error && <p style={{ color: "#DC2626" }}>{error}</p>}

      {!loading && !error && jobs.length === 0 && (
        <p style={{ color: "#9CA3AF", fontStyle: "italic" }}>No jobs found. Try a different search or filter.</p>
      )}

      {!loading && !error && jobs.length > 0 && (
        <p style={{ color: "#9CA3AF", fontSize: "13px", marginBottom: "12px" }}>
          {jobs.length} job{jobs.length === 1 ? "" : "s"} found
        </p>
      )}

      <div style={{ display: "grid", gap: "12px" }}>
        {jobs.map((job) => (
          <div key={job.id} style={{ display: "flex", gap: "12px", alignItems: "center" }}>
            
            {/* The Job Card takes up the remaining flexible space */}
            <div style={{ flex: 1 }}>
              <JobCard job={job} />
            </div>
            
            {/* The Delete Button beside the Job Card */}
            <button
              onClick={() => handleDeleteJob(job.id)}
              style={{
                background: "#FEF2F2", 
                color: "#DC2626", 
                border: "1px solid #FCA5A5",
                borderRadius: "8px", 
                padding: "10px 16px", 
                fontWeight: 600, 
                fontSize: "14px",
                cursor: "pointer", 
                height: "fit-content",
                whiteSpace: "nowrap",
                transition: "background 0.15s",
              }}
              onMouseEnter={(e) => (e.currentTarget.style.background = "#FEE2E2")}
              onMouseLeave={(e) => (e.currentTarget.style.background = "#FEF2F2")}
            >
              Delete
            </button>
            
          </div>
        ))}
      </div>
    </div>
  );
}