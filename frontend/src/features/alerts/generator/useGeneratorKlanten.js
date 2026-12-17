import { useEffect, useState } from 'react'

// US-05: de klanten waarover de alertgenerator alerts verdeelt. We gebruiken de klantlijst van
// het alertfilter: die bevat precies de klanten waar de ingelogde gebruiker toegang toe heeft
// (beheerder: alle klanten, analist: zijn eigen klanten).
export default function useGeneratorKlanten() {
  const [klanten, setKlanten] = useState([])

  useEffect(() => {
    const controller = new AbortController()
    fetch('/api/alerts/filtered?pageSize=1', { credentials: 'include', signal: controller.signal })
      .then((response) => (response.ok ? response.json() : null))
      .then((data) => {
        if (data && Array.isArray(data.customers)) {
          setKlanten(data.customers.map((klant) => ({ id: klant.id, naam: klant.name })))
        }
      })
      .catch(() => {})
    return () => controller.abort()
  }, [])

  return klanten
}

export function kiesWillekeurigeKlant(klanten) {
  if (klanten.length === 0) return null
  return klanten[Math.floor(Math.random() * klanten.length)]
}
