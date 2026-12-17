import { Link } from 'react-router-dom'

import styles from './StatusMelding.module.css'

export const DASHBOARD_PAD = '/overview'

// Teksten uit US-04 (UU4a en UU4b)
export const TEKST_GEEN_TOEGANG = 'U bent niet geautoriseerd om deze pagina te bekijken.'
export const TEKST_LAADFOUT = 'Er is een fout opgetreden bij het laden van de pagina. Controleer uw verbinding en probeer het opnieuw.'

// Basiskaart voor meldingen binnen de app. Dezelfde vormgeving overal (US-16).
export function StatusMelding({ code, titel, tekst, detail, compact = false, rol = 'status', children }) {
  return (
    <section className={`${styles.kaart}${compact ? ` ${styles.compact}` : ''}`} role={rol} aria-live={rol === 'alert' ? 'assertive' : 'polite'}>
      {code && <span className={styles.code}>{code}</span>}
      <h2 className={styles.titel}>{titel}</h2>
      <p className={styles.tekst}>{tekst}</p>
      {detail && <p className={styles.detail}>{detail}</p>}
      {children && <div className={styles.acties}>{children}</div>}
    </section>
  )
}

// #120 / UU4a: de gebruiker opent een pagina waar zijn rol geen recht op geeft.
// Te gebruiken door de routecontrole (#119): <Route element={magHet ? <Pagina /> : <GeenToegang />} />
export function GeenToegang() {
  return (
    <StatusMelding code="403" titel="Geen toegang" tekst={TEKST_GEEN_TOEGANG} rol="alert">
      <Link className={styles.knop} to={DASHBOARD_PAD}>Terug naar dashboard</Link>
    </StatusMelding>
  )
}

// Onbekende URL binnen de app, bijvoorbeeld een oude link of een typefout
export function NietGevonden() {
  return (
    <StatusMelding code="404" titel="Pagina niet gevonden" tekst="Deze pagina bestaat niet (meer). Controleer het adres of ga terug naar het dashboard.">
      <Link className={styles.knop} to={DASHBOARD_PAD}>Terug naar dashboard</Link>
    </StatusMelding>
  )
}

// Een opgevraagd item (gebruiker, ticket, case) bestaat niet (meer); met een knop terug naar het overzicht
export function ItemNietGevonden({ titel, tekst, terugPad, terugTekst }) {
  return (
    <StatusMelding code="404" titel={titel} tekst={tekst}>
      <Link className={styles.knop} to={terugPad}>{terugTekst}</Link>
    </StatusMelding>
  )
}

// #121 / UU4b: gegevens of een onderdeel van de pagina konden niet worden geladen.
// onOpnieuw laadt alleen dit onderdeel opnieuw; detail is de technische melding (optioneel).
export function Laadfout({ onOpnieuw, detail, compact = false }) {
  return (
    <StatusMelding titel="Laden mislukt" tekst={TEKST_LAADFOUT} detail={detail} compact={compact} rol="alert">
      <button type="button" className={styles.knop} onClick={onOpnieuw}>Opnieuw proberen</button>
    </StatusMelding>
  )
}
