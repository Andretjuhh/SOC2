function AlertDateRangeSelector() {
  return (
    <select className="date-range" aria-label="Date range">
      <option value="last-24-hours">Last 24 hours</option>
      <option value="last-48-hours">Last 48 hours</option>
      <option value="last-7-days">Last 7 days</option>
      <option value="last-30-days">Last 30 days</option>
    </select>
  )
}

export default AlertDateRangeSelector
