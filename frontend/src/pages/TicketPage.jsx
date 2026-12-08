import SessionContext from '../features/auth/SessionContext'
import { useMemo, useState, useContext } from 'react'
import { useSearchParams } from 'react-router-dom'

import CreateTicketDialog from '../features/tickets/CreateTicketDialog'
import TicketDetailPanel from '../features/tickets/TicketDetailPanel'
import useTickets from '../features/tickets/useTickets'
import {
  PRIORITEIT_STIJL, STATUSSEN, categorieLabel, formatDatumTijd, initialen, statusLabel,
} from '../features/tickets/ticketLabels'
import styles from '../features/tickets/TicketPage.module.css'
import { Laadfout } from '../components/StatusMelding'

const ALLE = 'Alle'

function TicketPage() {
  const gebruiker = useContext(SessionContext)
  const magSchrijven = gebruiker?.rechten?.includes('tickets.schrijven')
  const { tickets, loading, error, herlaad } = useTickets()
  const [statusFilter, setStatusFilter] = useState(ALLE)
  const [zoekterm, setZoekterm] = useState('')
  const [klantFilter, setKlantFilter] = useState(ALLE)
  // Het geopende ticket staat in de URL (?ticket=5), zodat een case er direct naartoe kan linken
  const [zoekParams, setZoekParams] = useSearchParams()
  const geselecteerdId = Number(zoekParams.get('ticket')) || null
  const setGeselecteerdId = (ticketId) => setZoekParams(ticketId ? { ticket: String(ticketId) } : {})
  const [nieuwOpen, setNieuwOpen] = useState(false)
  const [succes, setSucces] = useState('')

  // US-05: een analist met meerdere klanten kan op klant filteren. De backend geeft alleen
  // tickets van de eigen klanten terug, dus de keuzes komen uit de tickets zelf.
  const klanten = useMemo(() => {
    const perId = new Map()
    tickets.forEach((ticket) => { if (ticket.klantID) perId.set(ticket.klantID, ticket.klantNaam) })
    return [...perId].map(([id, naam]) => ({ id, naam })).sort((a, b) => a.naam.localeCompare(b.naam))
  }, [tickets])
  const meerdereKlanten = klanten.length > 1

  const perKlant = useMemo(
    () => (klantFilter === ALLE ? tickets : tickets.filter((ticket) => ticket.klantID === klantFilter)),
    [tickets, klantFilter],
  )

  const aantalPerStatus = useMemo(() => {
    const aantallen = Object.fromEntries(STATUSSEN.map((status) => [status.value, 0]))
    perKlant.forEach((ticket) => { aantallen[ticket.status] = (aantallen[ticket.status] ?? 0) + 1 })
    return aantallen
  }, [perKlant])

  const gefilterd = useMemo(() => {
    const term = zoekterm.trim().toLowerCase()
    return perKlant.filter((ticket) => {
      const statusKlopt = statusFilter === ALLE || ticket.status === statusFilter
      const zoekKlopt = !term || [ticket.ticketNummer, ticket.titel, ticket.aangemaaktDoorNaam, ticket.aangemaaktDoorGebruikersnaam, ticket.beschrijving, ticket.caseNummer ?? '', ticket.klantNaam ?? '']
        .join(' ').toLowerCase().includes(term)
      return statusKlopt && zoekKlopt
    })
  }, [perKlant, statusFilter, zoekterm])

  const geselecteerd = tickets.find((ticket) => ticket.ticketID === geselecteerdId) ?? null

  function handleNieuwAangemaakt(ticket) {
    setNieuwOpen(false)
    setSucces(`Ticket ${ticket.ticketNummer} is aangemaakt met status Open.`)
    herlaad()
  }

  function selecteerMetToets(event, ticketId) {
    if (event.key === 'Enter' || event.key === ' ') {
      event.preventDefault()
      setGeselecteerdId(ticketId)
    }
  }

  return (
    <section className={styles.pagina} id="ticket-page">
      <header className={styles.kop}>
        <div>
          <h1>Tickets</h1>
          <p>Tickets ontstaan meestal door een alert te claimen. Voor een melding zonder alert maak je hier handmatig een ticket aan.</p>
        </div>
        <div className={styles.kopKnoppen}>
          <button type="button" className={styles.knop} onClick={herlaad} disabled={loading}>
            {loading ? 'Laden…' : 'Vernieuwen'}
          </button>
          {magSchrijven && <button type="button" className={`${styles.knop} ${styles.knopNieuw}`} onClick={() => { setSucces(''); setNieuwOpen(true) }}>
            + Nieuw ticket
          </button>}
        </div>
      </header>

      {succes && (
        <p className={styles.succes} role="status">
          {succes}
          <button type="button" className={styles.melderSluit} onClick={() => setSucces('')} aria-label="Melding sluiten">×</button>
        </p>
      )}

      <div className={styles.indeling}>
        <section className={`panel ${styles.lijst}`}>
          <div className={styles.werkbalk}>
            <div className="alert-filters" aria-label="Filter tickets op status">
              {[{ value: ALLE, label: 'Alle' }, ...STATUSSEN].map((optie) => (
                <button
                  key={optie.value}
                  type="button"
                  className={`filter-chip${statusFilter === optie.value ? ' selected' : ''}`}
                  aria-pressed={statusFilter === optie.value}
                  onClick={() => setStatusFilter(optie.value)}
                >
                  {optie.label}
                  <span className={styles.aantal}>
                    {optie.value === ALLE ? perKlant.length : aantalPerStatus[optie.value]}
                  </span>
                </button>
              ))}
            </div>
            {meerdereKlanten && (
              <select
                className={styles.klantFilter}
                aria-label="Filter tickets op klant"
                value={klantFilter}
                onChange={(event) => setKlantFilter(event.target.value)}
              >
                <option value={ALLE}>Alle klanten</option>
                {klanten.map((klant) => <option key={klant.id} value={klant.id}>{klant.naam}</option>)}
              </select>
            )}
            <input
              className={styles.zoek}
              type="search"
              placeholder="Zoek op nummer, titel of analist"
              aria-label="Tickets zoeken"
              value={zoekterm}
              onChange={(event) => setZoekterm(event.target.value)}
            />
          </div>

          <div className="table-scroll">
            <table className="alerts-table">
              <thead>
                <tr><th>TICKET</th><th>TITEL</th><th>PRIORITEIT</th><th>CATEGORIE</th><th>STATUS</th><th>GECLAIMD DOOR</th><th>AANGEMAAKT</th></tr>
              </thead>
              <tbody>
                {!loading && !error && gefilterd.map((ticket) => (
                  <tr
                    key={ticket.ticketID}
                    className={`${styles.rij}${ticket.ticketID === geselecteerdId ? ` ${styles.actief}` : ''}`}
                    onClick={() => setGeselecteerdId(ticket.ticketID)}
                    onKeyDown={(event) => selecteerMetToets(event, ticket.ticketID)}
                    tabIndex={0}
                    aria-selected={ticket.ticketID === geselecteerdId}
                  >
                    <td className={styles.nummer}>
                      {ticket.ticketNummer}
                      {meerdereKlanten && <span className={styles.klantNaam}>{ticket.klantNaam}</span>}
                    </td>
                    <td className="event-name-cell">
                      <span className={`event-marker ${PRIORITEIT_STIJL[ticket.prioriteit]}`} />
                      <strong>{ticket.titel}</strong>
                    </td>
                    <td>
                      <span className={`severity-badge ${PRIORITEIT_STIJL[ticket.prioriteit]}`}>
                        <i className={`severity-dot ${PRIORITEIT_STIJL[ticket.prioriteit]}-dot`} />{ticket.prioriteit}
                      </span>
                    </td>
                    <td>{categorieLabel(ticket.categorie)}</td>
                    <td>
                      <span className={`${styles.status} ${styles[`status${ticket.status}`]}`}>{statusLabel(ticket.status)}</span>
                      {ticket.caseNummer && <span className={styles.caseKlein}>→ {ticket.caseNummer}</span>}
                    </td>
                    <td>
                      <span className={styles.persoon}>
                        <span className={styles.avatar} aria-hidden="true">{initialen(ticket.aangemaaktDoorNaam)}</span>
                        <span className={styles.persoonNamen}>
                          {ticket.aangemaaktDoorNaam}
                          <span className={styles.gebruikersnaam}>@{ticket.aangemaaktDoorGebruikersnaam}</span>
                        </span>
                      </span>
                    </td>
                    <td className="time-cell">{formatDatumTijd(ticket.aangemaaktOp)}</td>
                  </tr>
                ))}
                {loading && <tr><td className="empty-state" colSpan="7">Tickets laden…</td></tr>}
                {!loading && error && <tr><td colSpan="7"><Laadfout compact detail={error} onOpnieuw={herlaad} /></td></tr>}
                {!loading && !error && gefilterd.length === 0 && (
                  <tr>
                    <td className="empty-state" colSpan="7">
                      {tickets.length === 0
                        ? 'Nog geen tickets. Claim een alert op de Alerts-pagina om een ticket aan te maken.'
                        : 'Geen tickets gevonden met deze filters.'}
                    </td>
                  </tr>
                )}
              </tbody>
            </table>
          </div>
          <div className="table-footer"><span>{gefilterd.length} van {tickets.length} tickets</span></div>
        </section>

        {geselecteerd && (
          <TicketDetailPanel
            key={geselecteerd.ticketID}
            ticket={geselecteerd}
            onClose={() => setGeselecteerdId(null)}
            onGewijzigd={herlaad}
          />
        )}

        {nieuwOpen && (
          <CreateTicketDialog
            onClose={() => setNieuwOpen(false)}
            onCreated={handleNieuwAangemaakt}
          />
        )}
      </div>
    </section>
  )
}

export default TicketPage
