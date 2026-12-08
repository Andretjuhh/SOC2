function SlaTimeRemaining({ label, stage, state }) {
  return (
    <span className={`sla-countdown sla-countdown--${state}`}>
      <strong>{label}</strong>
      {stage && <span className="sla-countdown__stage">{stage}</span>}
    </span>
  )
}

export default SlaTimeRemaining
