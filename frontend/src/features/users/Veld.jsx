export default function Veld({ id, label, fout, children }) {
  return (
    <div className="field">
      <label htmlFor={id}>{label}</label>
      {children}
      <span id={id + '-fout'} className="field-error" role="alert">
        {fout}
      </span>
    </div>
  )
}
