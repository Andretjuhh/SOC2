import SessionContext from '../auth/SessionContext'
import { useEffect, useState, useContext } from 'react'
import { Link } from 'react-router-dom'

import { fetchTicketHistorie } from './api/ticketsApi'
import TicketBewerken from './TicketBewerken'
import Venster from './Venster'
import { PRIORITEIT_STIJL, categorieLabel, formatDatumTijd, initialen, statusLabel } from './ticketLabels'
import styles from './TicketPage.module.css'
import { Laadfout } from '../../components/StatusMelding'

// Historie-regels die de backend zelf toevoegt (automatische statuscorrectie) hebben geen gebruiker
const SYSTEEM_ID = '00000000-0000-0000-0000-000000000000'

function useTicketHistorie(ticketId, laatstGewijzigdOp) {
  const [historie, setHistorie] = useState([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')
  const [poging, setPoging] = useState(0)

  useEffect(() => {
    const controller = new AbortController()
    setLoading(true)

    fetchTicketHistorie(ticketId, controller.signal)
      .then((data) => { setHistorie(data); setError('') })
      .catch((requestError) => { if (requestError.name !== 'AbortError') setError(requestError.message) })
      .finally(() => { if (!controller.signal.aborted) setLoading(false) })

    return () => controller.abort()
  }, [ticketId, laatstGewijzigdOp, poging])

  return { historie, loading, error, herlaad: () => setPoging((p) => p + 1) }
}

function Gegeven({ label, children }) {
  return (
    <div className={styles.gegeven}>
      <dt>{label}</dt>
      <dd>{children}</dd>
    </div>
  )
}

function TicketDetailPanel({ ticket, onClose, onGewijzigd, ingebed = false, vast = false }) {
  const gebruiker = useContext(SessionContext)
  const magSchrijven = gebruiker?.rechten?.includes('tickets.schrijven')
  const { historie, loading, error, herlaad: herlaadHistorie } = useTicketHistorie(ticket.ticketID, ticket.laatstGewijzigdOp)



  return (
    <Venster ingebed={ingebed} vast={vast} labelId="ticket-detail-titel" onClose={onClose}>
      <div className={styles.detailInhoud}>
      <header className={styles.detailHeader}>
        <div>
          <span className={styles.nummer}>{ticket.ticketNummer}</span>
          <h2 id="ticket-detail-titel">{ticket.titel}</h2>
        </div>
        {!vast && <button type="button" className={styles.sluit} onClick={onClose} aria-label="Details sluiten">×</button>}
      </header>

      <div className={styles.badges}>
        <span className={`${styles.status} ${styles[`status${ticket.status}`]}`}>{statusLabel(ticket.status)}</span>
        <span className={`severity-badge ${PRIORITEIT_STIJL[ticket.prioriteit]}`}>
          <i className={`severity-dot ${PRIORITEIT_STIJL[ticket.prioriteit]}-dot`} />{ticket.prioriteit}
        </span>
        <span className={styles.categorie}>{categorieLabel(ticket.categorie)}</span>
        {ticket.caseNummer && (
          <Link className={styles.caseBadge} to={`/cases?case=${ticket.caseID}`}>
            Geëscaleerd naar {ticket.caseNummer}
          </Link>
        )}
      </div>

      <dl className={styles.gegevens}>
        {ticket.klantNaam && <Gegeven label="Klant">{ticket.klantNaam}</Gegeven>}
        <Gegeven label="Geclaimd door">
          <span className={styles.persoon}>
            <span className={styles.avatar} aria-hidden="true">{initialen(ticket.aangemaaktDoorNaam)}</span>
            <span className={styles.persoonNamen}>
              {ticket.aangemaaktDoorNaam}
              <span className={styles.gebruikersnaam}>@{ticket.aangemaaktDoorGebruikersnaam}</span>
            </span>
          </span>
        </Gegeven>
        <Gegeven label="Aangemaakt">{formatDatumTijd(ticket.aangemaaktOp)}</Gegeven>
        <Gegeven label="Laatst gewijzigd">{formatDatumTijd(ticket.laatstGewijzigdOp)}</Gegeven>
        <Gegeven label="Afgerond">{formatDatumTijd(ticket.afgerondOp)}</Gegeven>
      </dl>

      {/* Bij een open ticket staat de beschrijving in het bewerkformulier hieronder */}
      {(ticket.status === 'Afgerond' || !magSchrijven) && (
        <section className={styles.sectie}>
          <h3>Beschrijving</h3>
          <p className={styles.tekst}>{ticket.beschrijving}</p>
        </section>
      )}

      {ticket.oplossing && (
        <section className={styles.sectie}>
          <h3>Oplossing</h3>
          <p className={styles.tekst}>{ticket.oplossing}</p>
        </section>
      )}

      {magSchrijven ? <TicketBewerken ticket={ticket} onGewijzigd={onGewijzigd} /> : <p>Alleen bekijken: je hebt geen rechten om tickets te wijzigen.</p>}

      <section className={styles.sectie}>
        <h3>Historie</h3>
        {loading && <p className={styles.leeg}>Historie laden…</p>}
        {!loading && error && <Laadfout compact detail={error} onOpnieuw={herlaadHistorie} />}
        {!loading && !error && historie.length === 0 && <p className={styles.leeg}>Nog geen historie.</p>}
        {!loading && !error && historie.length > 0 && (
          <ol className={styles.tijdlijn}>
            {historie.map((regel, index) => (
              <li key={`${regel.tijdstip}-${index}`}>
                <div className={styles.tijdlijnKop}>
                  <strong>{regel.actie}</strong>
                  <time dateTime={regel.tijdstip}>{formatDatumTijd(regel.tijdstip)}</time>
                </div>
                <p>{regel.omschrijving}</p>
                <span className={styles.door}>
                  {regel.gebruikerID === SYSTEEM_ID ? 'door het systeem' : (
                    <>
                      door {regel.gebruikerNaam ?? 'onbekend'}
                      {regel.gebruikersnaam && <span className={styles.gebruikersnaam}> @{regel.gebruikersnaam}</span>}
                    </>
                  )}
                </span>
              </li>
            ))}
          </ol>
        )}
      </section>
      </div>
    </Venster>
  )
}

export default TicketDetailPanel
