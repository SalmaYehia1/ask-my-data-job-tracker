import { useRef, useState } from "react";
import { matchResume } from "../services/api";
import JobCard from "./JobCard"; 

export default function ResumeMatchmaker() {
  const fileInputRef = useRef(null);
  const [loading, setLoading] = useState(false);
  const [jobs, setJobs] = useState([]);

  const handleFileChange = async (e) => {
    const file = e.target.files[0];
    if (!file) return;

    setLoading(true);
    try {
      const result = await matchResume(file);
      setJobs(result);
    } catch (error) {
      alert(error.message);
    } finally {
      setLoading(false);
      e.target.value = null; 
    }
  };

  return (
    <div style={{ textAlign: "left" }}>
      <input 
        type="file" 
        accept="application/pdf" 
        ref={fileInputRef} 
        style={{ display: "none" }} 
        onChange={handleFileChange} 
      />
      
      <button 
        onClick={() => fileInputRef.current.click()}
        disabled={loading}
        style={{ marginBottom: "20px", padding: "10px 20px", cursor: "pointer", borderRadius: "8px" }}
      >
        {loading ? "Embedding & Searching Qdrant..." : "Upload PDF Resume"}
      </button>

      <div style={{ display: "grid", gap: "12px" }}>
        {jobs.map((job) => (
          <JobCard key={job.id} job={job} />
        ))}
      </div>
    </div>
  );
}