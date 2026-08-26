import { useState } from "react";
import { extractJobData, saveJobData } from "./services/api";
import ResultCard from "./components/ResultCard";
import "./App.css";

export default function App() {
  const [rawText, setRawText] = useState("");
  const [postingUrl, setPostingUrl] = useState("");
  const [status, setStatus] = useState("");
  const [statusErr, setStatusErr] = useState(false);
  const [result, setResult] = useState(null);
  const [errorMsg, setErrorMsg] = useState(null);
  const [loading, setLoading] = useState(false);
  const [saving, setSaving] = useState(false);
  const [saveSuccess, setSaveSuccess] = useState(false);

  // Chatbot states
  const [chatPrompt, setChatPrompt] = useState("");
  const [chatReply, setChatReply] = useState("");
  const [chatting, setChatting] = useState(false);

  async function handleExtract() {
    const text = rawText.trim();
    if (!text) {
      setStatus("Please paste a job description first.");
      setStatusErr(true);
      return;
    }
    setStatusErr(false);
    setStatus("Extracting data with Gemini AI…");
    setLoading(true);
    setResult(null);
    setErrorMsg(null);
    setSaveSuccess(false);
    try {
      const data = await extractJobData(text, postingUrl);
      setStatus("Extraction successful.");
      setResult(data);
    } catch (err) {
      setStatus("Extraction failed.");
      setStatusErr(true);
      setErrorMsg(err.message || "Something went wrong.");
    } finally {
      setLoading(false);
    }
  }

  async function handleSave() {
    const text = rawText.trim();
    if (!text) return;
    setSaving(true);
    setSaveSuccess(false);
    setErrorMsg(null);
    try {
      await saveJobData({ rawText: text, postingUrl });
      setSaveSuccess(true);
      setStatus("Saved successfully to PostgreSQL and Qdrant!");
      setStatusErr(false);
    } catch (err) {
      setStatusErr(true);
      setErrorMsg(err.message || "Could not save record.");
    } finally {
      setSaving(false);
    }
  }

  async function handleChatMatch(e) {
    e.preventDefault();
    if (!chatPrompt.trim()) return;

    setChatting(true);
    setChatReply("");
    try {
      const response = await fetch("/api/jobapplications/chat-match", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ prompt: chatPrompt }),
      });
      const data = await response.json();
      setChatReply(data.response || data.error);
    } catch (err) {
      setChatReply("Failed to connect to AI assistant.");
    } finally {
      setChatting(false);
    }
  }

  return (
    <div className="wrap">
      <header>
        <p className="eyebrow">AskMyData — RAG Job Tracker</p>
        <h1>Extract & Index Job Postings</h1>
        <p className="sub">
          Paste a raw job description below to preview AI extraction, then index it into PostgreSQL and Qdrant[cite: 8].
        </p>
      </header>

      {/* Optional Link Input */}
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
              width: "100%",
              padding: "10px",
              borderRadius: "6px",
              border: "1px solid #CBD5E1",
              background: "#F8FAFC",
              color: "#1E293B",
              fontSize: "14px",
              boxSizing: "border-box",
              outline: "none"
            }}
          />
        </div>
      </div>

      {/* Raw Text Input */}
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
        <button className="extract" onClick={handleExtract} disabled={loading}>
          {loading ? "Extracting..." : "Extract Preview"}
        </button>
        <span className={statusErr ? "status err" : "status"}>{status}</span>
      </div>

      {/* Extraction Preview Result Panel */}
      <div className={result || errorMsg ? "result show" : "result"}>
        {result && (
          <>
            <div className="result-header" style={{ display: "flex", justifyContent: "space-between", alignItems: "center", marginBottom: "14px" }}>
              <p className="result-label" style={{ margin: 0 }}>Organized Preview</p>
              <button 
                onClick={handleSave} 
                disabled={saving}
                style={{
                  background: "#0F172A",
                  color: "#fff",
                  border: "none",
                  borderRadius: "8px",
                  padding: "8px 16px",
                  fontWeight: 600,
                  cursor: "pointer"
                }}
              >
                {saving ? "Saving..." : "Save to Database"}
              </button>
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

      {/* AI Career Assistant Chatbot Panel */}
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
      </div>
    </div>
  );
}