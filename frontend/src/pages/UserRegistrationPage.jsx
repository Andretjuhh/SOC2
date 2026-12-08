import { useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { createGebruiker } from '../features/users/api/usersApi'
import GebruikerFormulier from '../features/users/GebruikerFormulier'
import useRollen from '../features/users/useRollen'
import useKlanten from '../features/users/useKlanten'

const BEGIN_FORMULIER = {
  naam: '',
  email: '',
  gebruikersnaam: '',
  wachtwoord: '',
  rol: '',
  klantId: '',
  isActief: 'true',
}

export default function UserRegistrationPage() {
  const navigate = useNavigate()
  const { rollen, isLaden: rollenLaden, fout: rollenFout } = useRollen()
  const { klanten, isLaden: klantenLaden, fout: klantenFout } = useKlanten()
  const [status, setStatus] = useState(null)
  const [isBezig, setIsBezig] = useState(false)
  const [formulierKey, setFormulierKey] = useState(0)

  async function handleSubmit(form) {
    setStatus(null)
    setIsBezig(true)
    try {
      await createGebruiker({
        naam: form.naam.trim(),
        gebruikersnaam: form.gebruikersnaam.trim(),
        email: form.email.trim(),
        wachtwoord: form.wachtwoord,
        rol: form.rol,
        isActief: form.isActief === 'true',
        klantId: form.klantId || null,
      })
      setStatus({ type: 'succes', tekst: 'Gebruiker is aangemaakt.' })
      setFormulierKey(formulierKey + 1)
    } catch (error) {
      setStatus({ type: 'fout', tekst: error.message })
    }
    setIsBezig(false)
  }

  const isLaden = rollenLaden || klantenLaden
  const laadFout = rollenFout || klantenFout

  return (
    <>
      <header className="page-heading">
        <div>
          <h1>Gebruiker registreren</h1>
        </div>
      </header>

      <section className="panel um-card um-narrow">
        {isLaden && <p className="um-role-intro">Formulier laden...</p>}
        {laadFout && <div className="form-status fout" role="alert">{laadFout}</div>}

        {!isLaden && !laadFout && (
          <GebruikerFormulier
            key={formulierKey}
            beginwaarden={BEGIN_FORMULIER}
            rollen={rollen}
            klanten={klanten}
            metWachtwoord={true}
            isBezig={isBezig}
            status={status}
            knopTekst="Gebruiker aanmaken"
            bezigTekst="Bezig met opslaan..."
            onSubmit={handleSubmit}
            onTerug={() => navigate('/usermanagement')}
          />
        )}
      </section>
    </>
  )
}
