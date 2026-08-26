import React from 'react';

function Field({ label, value, mono, missing }) {
  return (
    <div style={{ marginBottom: '16px' }}>
      <p style={{ fontSize: '11px', textTransform: 'uppercase', letterSpacing: '0.05em', color: '#6B7280', marginBottom: '4px', fontWeight: 600 }}>{label}</p>
      {missing ? (
        <p style={{ color: '#9CA3AF', fontStyle: 'italic', fontSize: '14px', margin: 0 }}>Not mentioned</p>
      ) : (
        <p style={{ 
          fontSize: '14px', 
          color: '#1F2937', 
          lineHeight: '1.5', 
          margin: 0,
          whiteSpace: mono ? 'pre-wrap' : 'normal',
          fontFamily: mono ? 'ui-monospace, SFMono-Regular, Menlo, Monaco, Consolas, monospace' : 'inherit'
        }}>{value}</p>
      )}
    </div>
  );
}

export default function ResultCard({ result }) {
  return (
    <div style={{
      background: '#ffffff',
      border: '1px solid #E5E7EB',
      borderRadius: '12px',
      padding: '24px',
      boxShadow: '0 4px 6px -1px rgba(0, 0, 0, 0.05), 0 2px 4px -1px rgba(0, 0, 0, 0.03)',
      textAlign: 'left'
    }}>
      <Field label="Company" value={result.company} missing={!result.company} />
      <Field label="Role" value={result.roleTitle} missing={!result.roleTitle} />
      <Field label="Salary Range" value={result.salaryRange} missing={!result.salaryRange} />
      <Field
        label="Posting URL"
        value={<a href={result.postingUrl} target="_blank" rel="noopener noreferrer" style={{ color: '#2563EB', textDecoration: 'none' }}>{result.postingUrl}</a>}
        missing={!result.postingUrl}
      />
      <Field label="Description" value={result.description} mono missing={!result.description} />
      
      <div>
        <p style={{ fontSize: '11px', textTransform: 'uppercase', letterSpacing: '0.05em', color: '#6B7280', marginBottom: '8px', fontWeight: 600 }}>Keywords</p>
        {result.keywords?.length ? (
          <div style={{ display: 'flex', flexWrap: 'wrap', gap: '6px' }}>
            {result.keywords.map((k, i) => (
              <span key={i} style={{
                background: '#F3F4F6',
                color: '#374151',
                fontSize: '12px',
                padding: '4px 10px',
                borderRadius: '6px',
                fontWeight: 500,
                border: '1px solid #E5E7EB'
              }}>{k}</span>
            ))}
          </div>
        ) : (
          <p style={{ color: '#9CA3AF', fontStyle: 'italic', fontSize: '14px', margin: 0 }}>None found</p>
        )}
      </div>
    </div>
  );
}