function GeneratorButton({ label, onClick, disabled, className, children }) {
  return (
    <button
      type="button"
      aria-label={label}
      onClick={onClick}
      disabled={disabled}
      className={className}
    >
      {children}
    </button>
  )
}

export default function AlertGeneratorPanel({
  generator,
  templates,
  loading,
  onReset,
  onDeleteAll,
  deletingAlerts,
  simulationClock,
  klanten = [],
}) {
  const {
    running,
    toggleRunning,
    intervalLabel,
    canSpeedUp,
    canSlowDown,
    changeSpeed,
  } = generator
  const controlsDisabled = loading || templates.length === 0

  return (
    <section className="alert-generator" aria-label="Alert generator">
      <h2>Alert generator</h2>
      <label className="alert-generator-time">
        <span>Simulation time speed</span>
        <select
          value={simulationClock.speedMultiplier}
          onChange={(event) => simulationClock.setSpeedMultiplier(Number(event.target.value))}
          aria-label="Simulation time speed"
        >
          <option value="1">1× real time</option>
          <option value="60">60×</option>
          <option value="3600">1 hour per second</option>
          <option value="8640">24 hours per 10 seconds</option>
        </select>
      </label>
      <p className="alert-generator-sim-time">
        Simulation time: {new Date(simulationClock.now).toLocaleString()}
      </p>
      {klanten.length > 0 && (
        <p className="alert-generator-sim-time">
          Klanten: {klanten.map((klant) => klant.naam).join(', ')}
          {klanten.length > 1 && ' (willekeurig verdeeld)'}
        </p>
      )}
      <div className="alert-generator-controls">
        <GeneratorButton
          label="Make alerts arrive faster"
          onClick={() => changeSpeed('faster')}
          disabled={controlsDisabled || !canSpeedUp}
        >
          −
        </GeneratorButton>
        <span
          className="alert-generator-interval"
          aria-label={`New alert every ${intervalLabel}`}
          aria-live="polite"
        >
          {intervalLabel}
        </span>
        <GeneratorButton
          label="Make alerts arrive slower"
          onClick={() => changeSpeed('slower')}
          disabled={controlsDisabled || !canSlowDown}
        >
          +
        </GeneratorButton>
        <GeneratorButton
          label={running ? 'Pause alert generator' : 'Resume alert generator'}
          onClick={toggleRunning}
          disabled={controlsDisabled}
          className="alert-generator-toggle"
        >
          {running ? 'Pause' : 'Resume'}
        </GeneratorButton>
        <GeneratorButton
          label="Reload alerts and pause generator"
          onClick={onReset}
          disabled={loading}
          className="alert-generator-reset"
        >
          Reload
        </GeneratorButton>
        {onDeleteAll && <GeneratorButton
          label="Delete all alerts from the development database"
          onClick={onDeleteAll}
          disabled={loading || deletingAlerts}
          className="alert-generator-delete"
        >
          {deletingAlerts ? 'Deleting…' : 'Delete all alerts'}
        </GeneratorButton>}
      </div>
    </section>
  )
}
