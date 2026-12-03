import styles from './SlaTimeRemaining.module.css'

function SlaTimeRemaining({ label, stage, state }) {
  return (
    <span className={`${styles.countdown} ${styles[state]}`}>
      <strong>{label}</strong>
      {stage && <span className={styles.stage}>{stage}</span>}
    </span>
  )
}

export default SlaTimeRemaining
