const SEVERITY_FILTERS = ['All events', 'Critical', 'High', 'Medium', 'Low']

function AlertSeverityFilters({ selectedSeverity, onSeverityChange }) {
  return (
    <div className="alert-filters" aria-label="Filter alerts by severity">
      {SEVERITY_FILTERS.map((severity) => (
        <button
          className={`filter-chip${selectedSeverity === severity ? ' selected' : ''}`}
          key={severity}
          onClick={() => onSeverityChange(severity)}
          type="button"
          aria-pressed={selectedSeverity === severity}
        >
          {severity === 'All events'
            ? severity
            : (
              <>
                <i className={`severity-dot ${severity.toLowerCase()}-dot`} />
                {severity}
              </>
            )}
        </button>
      ))}
    </div>
  )
}

export default AlertSeverityFilters
