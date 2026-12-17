import { useEffect, useState } from 'react'
import Icon from './Icon.jsx'
import ThemaKnop from '../features/thema/ThemaKnop'

function Topbar({ query, onQueryChange }) {
  const [gebruikersnaam, setGebruikersnaam] = useState('')

  useEffect(() => {
    const controller = new AbortController()

    async function laadGebruiker() {
      try {
        const response = await fetch('/api/auth/me', {
          credentials: 'include',
          signal: controller.signal,
        })
        if (!response.ok) throw new Error('Gebruikersgegevens ophalen is niet gelukt.')
        const gebruiker = await response.json()
        setGebruikersnaam(gebruiker.naam)
      } catch (requestError) {
        if (requestError.name !== 'AbortError') setGebruikersnaam('?')
      }
    }

    laadGebruiker()
    return () => controller.abort()
  }, [])

  const naamDelen = gebruikersnaam.trim().split(/\s+/).filter(Boolean)
  const initialen = naamDelen.length > 1
    ? `${naamDelen[0][0]}${naamDelen[naamDelen.length - 1][0]}`.toUpperCase()
    : naamDelen[0]?.slice(0, 2).toUpperCase() ?? ''

  return (
    <header className="topbar">
      <div className="breadcrumbs"><span>Security</span><Icon name="chevron" size={14} /><strong>Overview</strong></div>
      <div className="topbar-actions">
        <label className="search-box">
          <Icon name="search" size={17} />
          <input
            aria-label="Search alerts"
            placeholder="Search alerts..."
            value={query}
            onChange={(event) => onQueryChange(event.target.value)}
          />
        </label>
        <ThemaKnop />
        <button className="icon-button notification-button" type="button" aria-label="Notifications">
          <Icon name="bell" />
          <span className="notification-dot" />
        </button>
        <span
          className="topbar-avatar"
          aria-label={gebruikersnaam && gebruikersnaam !== '?' ? `Account van ${gebruikersnaam}` : 'Gebruikersgegevens niet beschikbaar'}
          title={gebruikersnaam && gebruikersnaam !== '?' ? gebruikersnaam : 'Gebruikersgegevens niet beschikbaar'}
        >
          {initialen || '?'}
        </span>
      </div>
    </header>
  )
}

export default Topbar