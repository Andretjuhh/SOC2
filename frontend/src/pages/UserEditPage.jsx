import { useState, useEffect } from 'react'
import { useNavigate, useParams } from 'react-router-dom'
import { fetchGebruikers, updateGebruiker } from '../features/users/api/usersApi'
import GebruikerFormulier from '../features/users/GebruikerFormulier'
import useRollen from '../features/users/useRollen'
import useKlanten from '../features/users/useKlanten'
import { ItemNietGevonden, Laadfout } from '../components/StatusMelding'

export default function UserEditPage() {
  const { id } = useParams()
  const navigate = useNavigate()
  const { rollen, isLaden: rollenLaden, fout: rollenFout, herlaad: herlaadRollen } = useRollen()
  const { klanten, isLaden: klantenLaden, fout: klantenFout, herlaad: herlaadKlanten } = useKlanten()
  const [gebruiker, setGebruiker] = useState(null)
  const [status, setStatus] = useState(null)
  const [isLaden, setIsLaden] = useState(true)
  const [isBezig, setIsBezig] = useState(false)
  // #49: laden van de gebruiker apart van opslaan, zodat een laadfout een knop Opnieuw proberen krijgt
  const [laadStatus, setLaadStatus] = useState(null)
  const [poging, setPoging] = useState(0)

  useEffect(() => {
    let ignore = false
    setIsLaden(true)
    setLaadStatus(null)

    fetchGebruikers()
      .then((gebruikers) => {
        if (ignore) return
        const gevonden = gebruikers.find((g) => g.id === id)
        if (gevonden) {
          setGebruiker(gevonden)
        } else {
          setLaadStatus('niet-gevonden')
        }
      })
      .catch((error) => {
        if (!ignore) setLaadStatus(error.message)
      })
      .finally(() => {
        if (!ignore) setIsLaden(false)
      })

    return () => {
      ignore = true
    }
  }, [id, poging])

  async function handleSubmit(form) {
    const nieuw = {
      naam: form.naam.trim(),
      gebruikersnaam: form.gebruikersnaam.trim(),
      email: form.email.trim(),
      isActief: form.isActief === 'true',
      rol: form.rol,
      klantId: form.klantId || null,
      // US-05: alle klanten van deze gebruiker. Alleen een analist heeft extra klanten.
      klantIds: [
        ...(form.klantId ? [form.klantId] : []),
        ...(form.rol === 'SOC-analist' && form.extraKlanten ? form.extraKlanten.split(',') : []),
      ],
    }

    setStatus(null)
    setIsBezig(true)
    try {
      const data = await updateGebruiker(gebruiker.id, {
        ...nieuw,
        concurrencyStamp: gebruiker.concurrencyStamp,
      })
      setGebruiker({
        ...gebruiker,
        ...nieuw,
        concurrencyStamp: data ? data.concurrencyStamp : gebruiker.concurrencyStamp,
      })
      setStatus({ type: 'succes', tekst: 'De gegevens zijn opgeslagen.' })
    } catch (error) {
      setStatus({ type: 'fout', tekst: error.message })
    }
    setIsBezig(false)
  }

  const klaarMetLaden = !isLaden && !rollenLaden && !klantenLaden
  const laadFout = rollenFout || klantenFout

  return (
    <>
      <header className="page-heading">
        <div>
          <h1>Gebruiker bewerken</h1>
        </div>
      </header>

      <section className="panel um-card um-narrow">
        {!klaarMetLaden && <p className="um-role-intro">Gebruiker laden...</p>}
        {laadFout && (
          <Laadfout compact detail={laadFout} onOpnieuw={() => { if (rollenFout) herlaadRollen(); if (klantenFout) herlaadKlanten() }} />
        )}

        {klaarMetLaden && laadStatus === 'niet-gevonden' && (
          <ItemNietGevonden
            titel="Gebruiker niet gevonden"
            tekst="Deze gebruiker bestaat niet (meer). Misschien is het account verwijderd of klopt de link niet."
            terugPad="/usermanagement"
            terugTekst="Terug naar gebruikersbeheer"
          />
        )}
        {klaarMetLaden && laadStatus && laadStatus !== 'niet-gevonden' && (
          <Laadfout compact detail={laadStatus} onOpnieuw={() => setPoging((p) => p + 1)} />
        )}

        {klaarMetLaden && gebruiker && !laadFout && (
          <GebruikerFormulier
            key={gebruiker.id}
            beginwaarden={{
              naam: gebruiker.naam,
              email: gebruiker.email,
              gebruikersnaam: gebruiker.gebruikersnaam,
              rol: gebruiker.rol,
              klantId: gebruiker.klantId || '',
              extraKlanten: (gebruiker.klantIds || [])
                .filter((klantId) => klantId !== gebruiker.klantId)
                .sort()
                .join(','),
              isActief: gebruiker.isActief ? 'true' : 'false',
            }}
            rollen={rollen}
            klanten={klanten}
            metStatus={true}
            alleenBijWijziging={true}
            isBezig={isBezig}
            status={status}
            knopTekst="Opslaan"
            bezigTekst="Bezig met opslaan..."
            onSubmit={handleSubmit}
            onTerug={() => navigate('/usermanagement')}
          />
        )}
      </section>
    </>
  )
}
