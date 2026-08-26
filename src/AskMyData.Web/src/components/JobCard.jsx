import { useNavigate } from "react-router-dom";

export default function JobCard({ job }) {
  const navigate = useNavigate();

  function handleApplyClick(e) {
    e.stopPropagation(); // don't trigger the card's navigate-to-detail click
    if (job.postingUrl) {
      window.open(job.postingUrl, "_blank", "noopener,noreferrer");
    }
  }

  return (
    <div
      onClick={() => navigate(`/jobs/${job.id}`)}
      style={{
        background: "#fff",
        border: "1px solid #E5E7EB",
        borderRadius: "12px",
        padding: "20px",
        cursor: "pointer",
        transition: "box-shadow 0.15s, transform 0.15s",
        boxShadow: "0 1px 3px rgba(0,0,0,0.05)",
      }}
      onMouseEnter={(e) => {
        e.currentTarget.style.boxShadow = "0 4px 12px rgba(0,0,0,0.08)";
        e.currentTarget.style.borderColor = "#CBD5E1";
      }}
      onMouseLeave={(e) => {
        e.currentTarget.style.boxShadow = "0 1px 3px rgba(0,0,0,0.05)";
        e.currentTarget.style.borderColor = "#E5E7EB";
      }}
    >
      <div style={{ display: "flex", justifyContent: "space-between", alignItems: "flex-start", gap: "12px" }}>
        <div style={{ textAlign: "left" }}>
          <h3 style={{ margin: "0 0 4px 0", fontSize: "16px", color: "#0F172A" }}>{job.roleTitle}</h3>
          <p style={{ margin: 0, fontSize: "14px", color: "#64748B" }}>{job.company}</p>
          {job.salaryRange && (
            <p style={{ margin: "6px 0 0 0", fontSize: "13px", color: "#059669", fontWeight: 600 }}>{job.salaryRange}</p>
          )}
        </div>

        <button
          onClick={handleApplyClick}
          disabled={!job.postingUrl}
          style={{
            background: job.postingUrl ? "#0F172A" : "#E5E7EB",
            color: job.postingUrl ? "#fff" : "#9CA3AF",
            border: "none",
            borderRadius: "8px",
            padding: "8px 16px",
            fontWeight: 600,
            fontSize: "13px",
            cursor: job.postingUrl ? "pointer" : "not-allowed",
            whiteSpace: "nowrap",
          }}
        >
          Apply
        </button>
      </div>

      {job.keywords?.length > 0 && (
        <div style={{ display: "flex", flexWrap: "wrap", gap: "6px", marginTop: "12px" }}>
          {job.keywords.slice(0, 6).map((k, i) => (
            <span key={k?.id ?? k ?? i} style={{
              background: "#F3F4F6", color: "#374151", fontSize: "11px",
              padding: "3px 8px", borderRadius: "6px", fontWeight: 500, border: "1px solid #E5E7EB"
            }}>{typeof k === "string" ? k : k.name}</span>
          ))}
          {job.keywords.length > 6 && (
            <span style={{ fontSize: "11px", color: "#9CA3AF", padding: "3px 4px" }}>+{job.keywords.length - 6} more</span>
          )}
        </div>
      )}
    </div>
  );
}