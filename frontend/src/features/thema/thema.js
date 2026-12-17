// US-16: licht of donker thema. De keuze staat in localStorage; zonder keuze volgen we
// de instelling van het besturingssysteem (prefers-color-scheme).
const SLEUTEL = 'soc2-thema'

export function opgeslagenThema() {
  try {
    const waarde = localStorage.getItem(SLEUTEL)
    if (waarde === 'licht' || waarde === 'donker') return waarde
  } catch {
    // localStorage kan geblokkeerd zijn; dan gewoon de systeeminstelling
  }
  return window.matchMedia?.('(prefers-color-scheme: dark)').matches ? 'donker' : 'licht'
}

export function zetThema(thema, onthouden = true) {
  document.documentElement.dataset.theme = thema === 'donker' ? 'dark' : 'light'
  document.querySelector('meta[name="theme-color"]')
    ?.setAttribute('content', thema === 'donker' ? '#0c0e14' : '#f6f8fb')
  if (!onthouden) return
  try {
    localStorage.setItem(SLEUTEL, thema)
  } catch {
    // niet erg: de keuze geldt dan alleen voor deze sessie
  }
}
