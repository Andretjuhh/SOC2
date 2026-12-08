async function leesFoutmelding(response, standaardTekst) {
  let data = null
  try {
    data = await response.json()
  } catch (error) {  }

  if (response.status === 401) return 'Je bent niet ingelogd.'
  if (response.status === 403) return 'Je hebt geen rechten voor gebruikersbeheer.'
  if (data && data.melding) return data.melding
  if (data && data.errors) return Object.values(data.errors).flat().join(' ')
  if (data && data.title) return data.title
  return standaardTekst + ' (' + response.status + ').'
}

async function stuurVerzoek(url, opties, standaardTekst) {
  let response
  try {
    response = await fetch(url, { credentials: 'include', ...opties })
  } catch (error) {
    throw new Error('De server is niet bereikbaar. Probeer het later opnieuw.')
  }

  if (!response.ok) {
    throw new Error(await leesFoutmelding(response, standaardTekst))
  }

  try {
    return await response.json()
  } catch (error) {
    return null
  }
}

// GET /api/gebruikers
export async function fetchGebruikers() {
  const gebruikers = await stuurVerzoek('/api/gebruikers', {}, 'Gebruikers laden is mislukt')
  return gebruikers.map((gebruiker) => ({
    ...gebruiker,
    email: gebruiker.email || '',
  }))
}

// POST /api/gebruikers
export function createGebruiker(gebruiker) {
  return stuurVerzoek(
    '/api/gebruikers',
    {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(gebruiker),
    },
    'Gebruiker registreren is mislukt'
  )
}

// PUT /api/gebruikers/{id}
export function updateGebruiker(id, gegevens) {
  return stuurVerzoek(
    '/api/gebruikers/' + id,
    {
      method: 'PUT',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(gegevens),
    },
    'Opslaan is mislukt'
  )
}

// GET /api/rollen: de rollen met beschrijving en rechten
export async function fetchRollen() {
  const rollen = await stuurVerzoek('/api/rollen', {}, 'Rollen laden is mislukt')
  const resultaat = rollen.map((rol) => ({
    id: rol.id,
    naam: rol.naam,
    beschrijving: rol.beschrijving || '',
    rechten: rol.rechten || [],
  }))
  resultaat.sort((a, b) => a.rechten.length - b.rechten.length)
  return resultaat
}

// GET /api/klanten: de actieve klanten
export function fetchKlanten() {
  return stuurVerzoek('/api/klanten', {}, 'Klanten laden is mislukt')
}
