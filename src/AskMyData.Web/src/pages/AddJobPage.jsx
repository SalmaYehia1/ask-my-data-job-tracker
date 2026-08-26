import { useState } from "react";
import { extractAndSaveJob, chatMatch } from "../services/api";
import ResultCard from "../components/ResultCard";
import JobCard from "../components/JobCard";

export default function AddJobPage() {
  const [rawText, setRawText] = useState("");
  const [postingUrl, setPostingUrl] = useState("");
  const [status, setStatus] = useState("");
  const [statusErr, setStatusErr] = useState(false);
  const [result, setResult] = useState(null);
  const [errorMsg, setErrorMsg] = useState(null);
  const [loading, setLoading] = useState(false);
  const [saveSuccess, setSaveSuccess] = useState(false);

  const [chatPrompt, setChatPrompt] = useState("");
  const [chatReply, setChatReply] = useState("");
  const [matchedJobs, setMatchedJobs] = useState([]);
  const [chatting, setChatting] = useState(false);

  async function handleExtractAndSave() {
    const text = rawText.trim();
    if (!text) {
      setStatus("Please paste a job description first.");
      setStatusErr(true);
      return;
    }
    setStatusErr(false);
    setStatus("Extracting and saving with Gemini AI…");
    setLoading(true);
    setResult(null);
    setErrorMsg(null);
    setSaveSuccess(false);
    try {
      const data = await extractAndSaveJob(text, postingUrl);
      setStatus("Extracted and saved successfully!");
      setResult(data);
      setSaveSuccess(true);
    } catch (err) {
      setStatus("Extraction/save failed.");
      setStatusErr(true);
      setErrorMsg(err.message || "Something went wrong.");
    } finally {
      setLoading(false);
    }
  }

  function handleClearForm() {
    setRawText("");
    setPostingUrl("");
    setResult(null);
    setErrorMsg(null);
    setSaveSuccess(false);
    setStatus("");
    setStatusErr(false);
  }

  async function handleChatMatch(e) {
    e.preventDefault();
    if (!chatPrompt.trim()) return;

    setChatting(true);
    setChatReply("");
    setMatchedJobs([]);
    try {
      const data = await chatMatch(chatPrompt);
      setChatReply(data.response || data.error);
      setMatchedJobs(data.jobs || []);
    } catch (err) {
      setChatReply(err.message || "Failed to connect to AI assistant.");
    } finally {
      setChatting(false);
    }
  }

  return (
    <>
      <p className="sub" style={{ marginBottom: "16px" }}>
        Paste a raw job description below — it'll be extracted and saved into PostgreSQL and Qdrant in one step.
      </p>

      <div className="paste-panel" style={{ marginBottom: "16px" }}>
        <div className="paste-panel-head">
          <span>Job Posting Link (Optional)</span>
        </div>
        <div style={{ padding: "12px" }}>
          <input
            type="url"
            value={postingUrl}
            onChange={(e) => setPostingUrl(e.target.value)}
            placeholder="https://example.com/job-posting"
            style={{
              width: "100%", padding: "10px", borderRadius: "6px",
              border: "1px solid #CBD5E1", background: "#F8FAFC",
              color: "#1E293B", fontSize: "14px", boxSizing: "border-box", outline: "none"
            }}
          />
        </div>
      </div>

      <div className="paste-panel">
        <div className="paste-panel-head">
          <span>Raw Job Text</span>
          <span>{rawText.length} characters</span>
        </div>
        <textarea
          value={rawText}
          onChange={(e) => setRawText(e.target.value)}
          placeholder="Paste job description here..."
        />
      </div>

      <div className="actions">
        <button className="extract" onClick={handleExtractAndSave} disabled={loading}>
          {loading ? "Extracting & Saving..." : "Extract & Save"}
        </button>
        {(rawText || result || errorMsg) && !loading && (
          <button
            onClick={handleClearForm}
            style={{
              background: "none", border: "1px solid #CBD5E1", color: "#64748B",
              borderRadius: "8px", padding: "10px 16px", fontWeight: 600, fontSize: "14px",
              cursor: "pointer",
            }}
          >
            Clear
          </button>
        )}
        <span className={statusErr ? "status err" : "status"}>{status}</span>
      </div>

      <div className={result || errorMsg ? "result show" : "result"}>
        {result && (
          <>
            <div className="result-header" style={{ marginBottom: "14px" }}>
              <p className="result-label" style={{ margin: 0 }}>Saved Record</p>
            </div>
            {saveSuccess && (
              <div style={{ background: "#F1F5F9", color: "#0F172A", padding: "10px 14px", borderRadius: "8px", marginBottom: "14px", fontSize: "14px", fontWeight: 500, border: "1px solid #CBD5E1" }}>
                ✓ Successfully saved to PostgreSQL and indexed in Qdrant!
              </div>
            )}
            <ResultCard result={result} />
          </>
        )}
        {errorMsg && (
          <div className="error-card">
            <p className="error-label">Error</p>
            <p>{errorMsg}</p>
          </div>
        )}
      </div>

      <div className="paste-panel" style={{ marginTop: "32px", padding: "16px", textAlign: "left" }}>
        <h3 style={{ margin: "0 0 8px 0", color: "#1E293B" }}>AI Career Assistant (RAG Matchmaker)</h3>
        <p style={{ fontSize: "13px", color: "#64748B", marginBottom: "12px" }}>
          Describe your expertise or paste your tech stack below, and the assistant will scan your saved jobs to find your best match.
        </p>
        <form onSubmit={handleChatMatch}>
          <textarea
            value={chatPrompt}
            onChange={(e) => setChatPrompt(e.target.value)}
            placeholder="e.g., I have 3 years of experience in Android, Kotlin, and Jetpack Compose. Which saved job fits me best?"
            style={{ height: "100px", marginBottom: "8px", width: "100%", padding: "12px", borderRadius: "6px", border: "1px solid #CBD5E1", boxSizing: "border-box" }}
          />
          <button type="submit" className="extract" disabled={chatting}>
            {chatting ? "Analyzing saved jobs..." : "Ask AI Matchmaker"}
          </button>
        </form>
        {chatReply && (
          <div style={{ marginTop: "16px", background: "#F1F5F9", color: "#1E293B", padding: "16px", borderRadius: "8px", whiteSpace: "pre-wrap", fontSize: "14px", border: "1px solid #CBD5E1" }}>
            {chatReply}
          </div>
        )}
        {matchedJobs.length > 0 && (
          <div style={{ marginTop: "16px" }}>
            <p style={{ fontSize: "11px", textTransform: "uppercase", letterSpacing: "0.05em", color: "#6B7280", marginBottom: "10px", fontWeight: 600 }}>
              {matchedJobs.length} Match{matchedJobs.length === 1 ? "" : "es"}
            </p>
            <div style={{ display: "grid", gap: "12px" }}>
              {matchedJobs.map((job) => (
                <JobCard key={job.id} job={job} />
              ))}
            </div>
          </div>
        )}
      </div>
    </>
  );
}