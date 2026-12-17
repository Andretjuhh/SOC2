import SessionContext from '../features/auth/SessionContext'
import { useEffect, useMemo, useState, useContext } from 'react'
import { useSearchParams } from 'react-router-dom'

import CreateTicketDialog from '../features/tickets/CreateTicketDialog'
import TicketDetailPanel from '../features/tickets/TicketDetailPanel'
import useTickets from '../features/tickets/useTickets'
import {
  PRIORITEIT_STIJL, STATUSSEN, statusLabel,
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

  // Op een breed scherm staat er altijd een ticket rechts: het gekozen ticket, anders het eerste uit de lijst
  const breed = useBreedScherm()
  const getoond = geselecteerd ?? (breed ? gefilterd[0] ?? null : null)
  // Op een smal scherm staat het detail onder de lijst: scroll ernaartoe als je een ticket kiest
  useEffect(() => {
    if (!breed && geselecteerdId) {
      document.getElementById('ticket-detail-titel')?.scrollIntoView({ behavior: 'smooth', block: 'start' })
    }
  }, [breed, geselecteerdId])

  const statusOpties = [{ value: ALLE, label: 'Alle statussen', aantal: perKlant.length },
    ...STATUSSEN.map((optie) => ({ ...optie, aantal: aantalPerStatus[optie.value] }))]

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

      <div className={styles.splitWerkbalk}>
        <input
          className={styles.splitZoek}
          type="search"
          placeholder="Zoek op nummer, titel, klant of analist"
          aria-label="Tickets zoeken"
          value={zoekterm}
          onChange={(event) => setZoekterm(event.target.value)}
        />
        <select
          className={styles.filter}
          aria-label="Filter tickets op status"
          value={statusFilter}
          onChange={(event) => setStatusFilter(event.target.value)}
        >
          {statusOpties.map((optie) => (
            <option key={optie.value} value={optie.value}>{optie.label} ({optie.aantal})</option>
          ))}
        </select>
        {meerdereKlanten && (
          <select
            className={styles.filter}
            aria-label="Filter tickets op klant"
            value={klantFilter}
            onChange={(event) => setKlantFilter(event.target.value)}
          >
            <option value={ALLE}>Alle klanten</option>
            {klanten.map((klant) => <option key={klant.id} value={klant.id}>{klant.naam}</option>)}
          </select>
        )}
      </div>

      <div className={styles.splitIndeling}>
        <section className={styles.splitLijst} aria-label="Ticketlijst">
          {loading && <p className={styles.lijstLeeg}>Tickets laden…</p>}
          {!loading && error && <div className={styles.lijstLeeg}><Laadfout compact detail={error} onOpnieuw={herlaad} /></div>}
          {!loading && !error && gefilterd.length === 0 && (
            <p className={styles.lijstLeeg}>
              {tickets.length === 0
                ? 'Nog geen tickets. Claim een alert op de Alerts-pagina om een ticket aan te maken.'
                : 'Geen tickets gevonden met deze filters.'}
            </p>
          )}
          {!loading && !error && gefilterd.length > 0 && (
            <ul className={styles.items}>
              {gefilterd.map((ticket) => {
                const actief = ticket.ticketID === getoond?.ticketID
                return (
                  <li key={ticket.ticketID}>
                    <button
                      type="button"
                      className={`${styles.item}${actief ? ` ${styles.itemActief}` : ''}`}
                      aria-current={actief ? 'true' : undefined}
                      onClick={() => setGeselecteerdId(ticket.ticketID)}
                    >
                      <span className={`${styles.prioBol} ${PRIORITEIT_STIJL[ticket.prioriteit]}-dot`} aria-hidden="true" />
                      <span className={styles.itemTekst}>
                        <span className={styles.itemTitel}>{ticket.titel}</span>
                        <span className={styles.itemMeta}>
                          <span className={styles.nummer}>{ticket.ticketNummer}</span>
                          {ticket.klantNaam && <> · {ticket.klantNaam}</>}
                          {ticket.caseNummer && <> · {ticket.caseNummer}</>}
                        </span>
                      </span>
                      <span className={styles.itemRechts}>
                        <span className={`${styles.statusTekst} ${styles[`tekst${ticket.status}`]}`}>{statusLabel(ticket.status)}</span>
                        <span className={`${styles.prioTekst} ${styles[`prio${ticket.prioriteit}`]}`}>{ticket.prioriteit}</span>
                      </span>
                    </button>
                  </li>
                )
              })}
            </ul>
          )}
          <p className={styles.lijstVoet}>{gefilterd.length} van {tickets.length} tickets</p>
        </section>

        {getoond ? (
          <TicketDetailPanel
            key={getoond.ticketID}
            ticket={getoond}
            vast
            onClose={() => setGeselecteerdId(null)}
            onGewijzigd={herlaad}
          />
        ) : (
          breed && !loading && !error && (
            <section className={styles.detailLeeg}>
              <p>Kies een ticket uit de lijst om de details te zien.</p>
            </section>
          )
        )}
      </div>

      {nieuwOpen && (
        <CreateTicketDialog
          onClose={() => setNieuwOpen(false)}
          onCreated={handleNieuwAangemaakt}
        />
      )}
    </section>
  )
}

// Lijst en detail naast elkaar vanaf deze breedte; daaronder staat het detail onder de lijst
const BREED = '(min-width: 1100px)'

function useBreedScherm() {
  const [breed, setBreed] = useState(() => window.matchMedia?.(BREED).matches ?? true)
  useEffect(() => {
    const media = window.matchMedia?.(BREED)
    if (!media) return undefined
    const wijzig = (event) => setBreed(event.matches)
    media.addEventListener('change', wijzig)
    return () => media.removeEventListener('change', wijzig)
  }, [])
  return breed
}

export default TicketPage
