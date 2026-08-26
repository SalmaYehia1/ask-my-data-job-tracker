export default function Field({ label, value, mono, missing }) {
  return (
    <div className="field">
      <p className="field-label">{label}</p>
      {missing ? (
        <p className="field-value missing">Not mentioned</p>
      ) : (
        <p className={mono ? 'field-value desc' : 'field-value'}>{value}</p>
      )}
    </div>
  );
}
