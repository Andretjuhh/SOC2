export const MIN_WACHTWOORD = 15

export const ROLLEN_MET_KLANT = ['Klant', 'SOC-analist']

export function valideer(form, metWachtwoord) {
  const fouten = {}

  if (form.naam.trim().length < 2) {
    fouten.naam = 'Vul een naam in van minimaal 2 tekens.'
  }
  if (!/^\S+@\S+\.\S+$/.test(form.email.trim())) {
    fouten.email = 'Vul een geldig e-mailadres in.'
  }
  if (form.gebruikersnaam.trim().length < 4) {
    fouten.gebruikersnaam = 'Minimaal 4 tekens.'
  }
  if (metWachtwoord && form.wachtwoord.length < MIN_WACHTWOORD) {
    fouten.wachtwoord = 'Minimaal ' + MIN_WACHTWOORD + ' tekens.'
  }
  if (form.rol === '') {
    fouten.rol = 'Kies een rol.'
  }
  if (ROLLEN_MET_KLANT.includes(form.rol) && form.klantId === '') {
    fouten.klantId = 'Kies een klant voor deze rol.'
  }

  return fouten
}
