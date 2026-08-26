import { useState, useEffect } from "react";
import { useParams, useNavigate } from "react-router-dom";
import { getJobById, deleteJob } from "../services/api";

export default function JobDetail() {
  const { id } = useParams();
  const navigate = useNavigate();
  
  // All state hooks must be inside the component
  const [job, setJob] = useState(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState(null);
  const [deleting, setDeleting] = useState(false);

  // Handler must be inside so it can access 'job' and 'navigate'
  async function handleDelete() {
    if (!window.confirm("Delete this job application? This can't be undone.")) return;
    setDeleting(true);
    try {
      await deleteJob(job.id);
      navigate("/"); // Redirects back to the jobs list after deleting
    } catch (err) {
      alert(err.message || "Failed to delete job.");
      setDeleting(false);
    }
  }

  useEffect(() => {
    getJobById(id)
      .then(setJob)
      .catch((err) => setError(err.message))
      .finally(() => setLoading(false));
  }, [id]);

  if (loading) return <p style={{ color: "#64748B" }}>Loading…</p>;
  if (error) return <p style={{ color: "#DC2626" }}>{error}</p>;
  if (!job) return null;

  return (
    <div style={{ textAlign: "left" }}>
      <button
        onClick={() => navigate(-1)}
        style={{ 
          background: "none", border: "none", color: "#2563EB", 
          cursor: "pointer", fontSize: "14px", marginBottom: "16px", padding: 0 
        }}
      >
        ← Back to jobs
      </button>

      <div style={{ background: "#fff", border: "1px solid #E5E7EB", borderRadius: "12px", padding: "28px" }}>
        <div style={{ display: "flex", justifyContent: "space-between", alignItems: "flex-start", gap: "16px", marginBottom: "16px", flexWrap: "wrap" }}>
          <div>
            <h2 style={{ margin: "0 0 4px 0", color: "#0F172A" }}>{job.roleTitle}</h2>
            <p style={{ margin: 0, fontSize: "15px", color: "#64748B" }}>{job.company}</p>
          </div>
          <div style={{ display: "flex", gap: "8px", flexWrap: "wrap" }}>
            <button
              onClick={() => job.postingUrl && window.open(job.postingUrl, "_blank", "noopener,noreferrer")}
              disabled={!job.postingUrl}
              style={{
                background: job.postingUrl ? "#0F172A" : "#E5E7EB",
                color: job.postingUrl ? "#fff" : "#9CA3AF",
                border: "none", borderRadius: "8px", padding: "10px 20px",
                fontWeight: 600, fontSize: "14px", cursor: job.postingUrl ? "pointer" : "not-allowed",
                whiteSpace: "nowrap", transition: "background 0.15s",
              }}
              onMouseEnter={(e) => job.postingUrl && (e.currentTarget.style.background = "#1E293B")}
              onMouseLeave={(e) => job.postingUrl && (e.currentTarget.style.background = "#0F172A")}
            >
              Apply Now
            </button>
            <button
              onClick={handleDelete}
              disabled={deleting}
              style={{
                background: "#fff", color: "#DC2626", border: "1px solid #FCA5A5",
                borderRadius: "8px", padding: "10px 20px", fontWeight: 600, fontSize: "14px",
                cursor: deleting ? "not-allowed" : "pointer", whiteSpace: "nowrap", transition: "background 0.15s",
              }}
              onMouseEnter={(e) => !deleting && (e.currentTarget.style.background = "#FEF2F2")}
              onMouseLeave={(e) => !deleting && (e.currentTarget.style.background = "#fff")}
            >
              {deleting ? "Deleting..." : "Delete"}
            </button>
          </div>
        </div>

        {job.salaryRange && (
          <p style={{ fontSize: "14px", color: "#059669", fontWeight: 600, marginBottom: "16px" }}>{job.salaryRange}</p>
        )}

        {job.keywords?.length > 0 && (
          <div style={{ display: "flex", flexWrap: "wrap", gap: "6px", marginBottom: "20px" }}>
            {job.keywords.map((k) => (
              <span key={k.id} style={{
                background: "#F3F4F6", color: "#374151", fontSize: "12px",
                padding: "4px 10px", borderRadius: "6px", fontWeight: 500, border: "1px solid #E5E7EB"
              }}>{k.name}</span>
            ))}
          </div>
        )}

        <p style={{ fontSize: "11px", textTransform: "uppercase", letterSpacing: "0.05em", color: "#6B7280", marginBottom: "8px", fontWeight: 600 }}>Description</p>
        <p style={{ whiteSpace: "pre-wrap", fontSize: "14px", color: "#1F2937", lineHeight: "1.6" }}>{job.description}</p>
      </div>
    </div>
  );
}