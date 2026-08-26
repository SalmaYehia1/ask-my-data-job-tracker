export async function extractAndSaveJob(rawText, postingUrl) {
    const res = await fetch("/api/jobapplications", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ rawText, postingUrl })
    });
    if (!res.ok) {
        const err = await res.text();
        throw new Error(err || "Failed to extract and save job application.");
    }
    return await res.json();
}

export async function getJobs(search = "", keyword = "") {
    const params = new URLSearchParams();
    if (search) params.set("q", search);
    if (keyword) params.set("keyword", keyword);
    const res = await fetch(`/api/jobapplications?${params.toString()}`);
    if (!res.ok) throw new Error("Failed to fetch jobs.");
    return await res.json();
}

export async function getJobById(id) {
    const res = await fetch(`/api/jobapplications/${id}`);
    if (!res.ok) throw new Error("Job not found.");
    return await res.json();
}

export async function getKeywords() {
    const res = await fetch("/api/jobapplications/keywords");
    if (!res.ok) throw new Error("Failed to fetch keywords.");
    return await res.json();
}
export async function deleteJob(id) {
    const res = await fetch(`/api/jobapplications/${id}`, { method: "DELETE" });
    if (!res.ok && res.status !== 204) {
        throw new Error("Failed to delete job.");
    }
}
export async function matchResume(file) {
    const formData = new FormData();
    formData.append("file", file); 

    const response = await fetch("/api/jobapplications/match-resume", {
        method: "POST",
        body: formData,
    });

    if (!response.ok) {
        const errText = await response.text();
        throw new Error(errText || "Failed to process resume");
    }

    return response.json();
}

export async function chatMatch(prompt) {
    const res = await fetch("/api/jobapplications/chat-match", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ prompt }),
    });
    const data = await res.json();
    if (!res.ok) throw new Error(data.error || "Chat failed.");
    return data;
}