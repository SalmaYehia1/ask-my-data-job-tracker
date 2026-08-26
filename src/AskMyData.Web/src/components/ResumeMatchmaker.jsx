import { useRef, useState } from "react";
import { matchResume } from "../services/api";
import JobCard from "./JobCard";

export default function ResumeMatchmaker() {
  const fileInputRef = useRef(null);
  const [loading, setLoading] = useState(false);
  const [jobs, setJobs] = useState([]);
  const [fileName, setFileName] = useState("");
  const [errorMsg, setErrorMsg] = useState(null);
  const [searched, setSearched] = useState(false);

  const handleFileChange = async (e) => {
    const file = e.target.files[0];
    if (!file) return;

    setFileName(file.name);
    setErrorMsg(null);
    setLoading(true);
    try {
      const result = await matchResume(file);
      setJobs(result);
      setSearched(true);
    } catch (error) {
      setErrorMsg(error.message || "Failed to process resume.");
      setJobs([]);
    } finally {
      setLoading(false);
      e.target.value = null;
    }
  };

  return (
    <div style={{ textAlign: "left" }}>
      <p className="sub" style={{ marginBottom: "16px" }}>
        Upload a PDF resume and we'll match it against your saved job postings by meaning, not just keywords.
      </p>

      <input
        type="file"
        accept="application/pdf"
        ref={fileInputRef}
        style={{ display: "none" }}
        onChange={handleFileChange}
      />

      <div style={{ display: "flex", alignItems: "center", gap: "12px", marginBottom: "20px", flexWrap: "wrap" }}>
        <button
          className="extract"
          onClick={() => fileInputRef.current.click()}
          disabled={loading}
        >
          {loading ? "Embedding & Searching..." : "Upload PDF Resume"}
        </button>
        {fileName && !loading && (
          <span style={{ fontSize: "13px", color: "#64748B" }}>{fileName}</span>
        )}
      </div>

      {errorMsg && (
        <div className="error-card" style={{ marginBottom: "16px" }}>
          <p className="error-label">Error</p>
          <p>{errorMsg}</p>
        </div>
      )}

      {searched && !errorMsg && jobs.length === 0 && (
        <p style={{ color: "#9CA3AF", fontStyle: "italic" }}>
          No matching jobs found for this resume. Try saving more postings first.
        </p>
      )}

      {jobs.length > 0 && (
        <>
          <p style={{ color: "#9CA3AF", fontSize: "13px", marginBottom: "12px" }}>
            {jobs.length} matching job{jobs.length === 1 ? "" : "s"}
          </p>
          <div style={{ display: "grid", gap: "12px" }}>
            {jobs.map((job) => (
              <JobCard key={job.id} job={job} />
            ))}
          </div>
        </>
      )}
    </div>
  );
}
