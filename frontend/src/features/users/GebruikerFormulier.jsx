import { useState } from 'react'
import { valideer } from './valideer'
import Veld from './Veld'

export default function GebruikerFormulier({
  beginwaarden,
  rollen,
  klanten,
  metWachtwoord = false,
  metStatus = false,
  alleenBijWijziging = false,
  isBezig,
  status,
  knopTekst,
  bezigTekst,
  onSubmit,
  onTerug,
}) {
  const [form, setForm] = useState(beginwaarden)
  const [errors, setErrors] = useState({})
  const [toonWachtwoord, setToonWachtwoord] = useState(false)

  const isGewijzigd = Object.keys(beginwaarden).some(
    (naam) => form[naam].trim() !== beginwaarden[naam]
  )
  const rolBestaat = rollen.some((rol) => rol.naam === form.rol)
  const klantBestaat = klanten.some((klant) => klant.id === form.klantId)

  function handleChange(e) {
    setForm({ ...form, [e.target.name]: e.target.value })
    setErrors({ ...errors, [e.target.name]: '' })
  }

  // US-05: extra klanten voor een SOC-analist. Opgeslagen als komma-gescheiden tekst,
  // zodat de wijzigingscontrole hierboven (trim + vergelijken) gewoon blijft werken.
  const metExtraKlanten = 'extraKlanten' in form && form.rol === 'SOC-analist'
  const extraKlanten = form.extraKlanten ? form.extraKlanten.split(',') : []

  function toggleExtraKlant(klantId) {
    const nieuw = extraKlanten.includes(klantId)
      ? extraKlanten.filter((id) => id !== klantId)
      : [...extraKlanten, klantId]
    setForm({ ...form, extraKlanten: nieuw.sort().join(',') })
    setErrors({ ...errors, klantIds: '' })
  }

  function handleSubmit(e) {
    e.preventDefault()

    const fouten = valideer(form, metWachtwoord)
    setErrors(fouten)
    if (Object.keys(fouten).length > 0) return

    onSubmit(form)
  }

  return (
    <form className="stack-form" onSubmit={handleSubmit} noValidate>
      <div
        id="form-status"
        aria-live="polite"
        className={status ? 'form-status ' + status.type : 'form-status'}
      >
        {status?.tekst}
      </div>

      <Veld id="naam" label="Naam" fout={errors.naam}>
        <input
          id="naam"
          name="naam"
          value={form.naam}
          onChange={handleChange}
          autoComplete="name"
          aria-describedby="naam-fout"
          aria-invalid={errors.naam ? 'true' : 'false'}
        />
      </Veld>

      <Veld id="email" label="E-mail" fout={errors.email}>
        <input
          id="email"
          name="email"
          type="email"
          value={form.email}
          onChange={handleChange}
          autoComplete="email"
          aria-describedby="email-fout"
          aria-invalid={errors.email ? 'true' : 'false'}
        />
      </Veld>

      <Veld id="gebruikersnaam" label="Gebruikersnaam" fout={errors.gebruikersnaam}>
        <input
          id="gebruikersnaam"
          name="gebruikersnaam"
          value={form.gebruikersnaam}
          onChange={handleChange}
          autoComplete="username"
          aria-describedby="gebruikersnaam-fout"
          aria-invalid={errors.gebruikersnaam ? 'true' : 'false'}
        />
      </Veld>

      {metWachtwoord && (
        <Veld id="wachtwoord" label="Wachtwoord" fout={errors.wachtwoord}>
          <input
            id="wachtwoord"
            name="wachtwoord"
            type={toonWachtwoord ? 'text' : 'password'}
            value={form.wachtwoord}
            onChange={handleChange}
            autoComplete="new-password"
            aria-describedby="wachtwoord-fout"
            aria-invalid={errors.wachtwoord ? 'true' : 'false'}
          />
          <label className="um-checkbox">
            <input
              type="checkbox"
              checked={toonWachtwoord}
              onChange={(e) => setToonWachtwoord(e.target.checked)}
            />
            Toon wachtwoord
          </label>
        </Veld>
      )}

      <Veld id="rol" label="Rol" fout={errors.rol}>
        <select
          id="rol"
          name="rol"
          value={form.rol}
          onChange={handleChange}
          aria-describedby="rol-fout"
          aria-invalid={errors.rol ? 'true' : 'false'}
        >
          {form.rol === '' && <option value="">Selecteer rol</option>}
          {form.rol !== '' && !rolBestaat && <option value={form.rol}>{form.rol}</option>}
          {rollen.map((rol) => (
            <option key={rol.id} value={rol.naam}>
              {rol.naam}
            </option>
          ))}
        </select>
      </Veld>

      <Veld id="klantId" label="Klant" fout={errors.klantId}>
        <select
          id="klantId"
          name="klantId"
          value={form.klantId}
          onChange={handleChange}
          aria-describedby="klantId-fout"
          aria-invalid={errors.klantId ? 'true' : 'false'}
        >
          <option value="">Geen klant</option>
          {form.klantId !== '' && !klantBestaat && <option value={form.klantId}>Onbekende klant</option>}
          {klanten.map((klant) => (
            <option key={klant.id} value={klant.id}>
              {klant.naam}
            </option>
          ))}
        </select>
      </Veld>

      {metExtraKlanten && (
        <Veld id="extraKlanten" label="Extra klanten" fout={errors.klantIds}>
          <p className="um-role-intro">
            Een analist kan voor meerdere klanten werken. Hij ziet dan alleen de alerts, tickets en cases van deze klanten.
          </p>
          <div className="um-klantkeuze" role="group" aria-label="Extra klanten">
            {klanten.filter((klant) => klant.id !== form.klantId).map((klant) => (
              <label key={klant.id} className="um-checkbox">
                <input
                  type="checkbox"
                  checked={extraKlanten.includes(klant.id)}
                  onChange={() => toggleExtraKlant(klant.id)}
                />
                {klant.naam}
              </label>
            ))}
            {klanten.length <= 1 && <span className="um-role-intro">Er zijn geen andere actieve klanten.</span>}
          </div>
        </Veld>
      )}

      {metStatus && (
        <Veld id="isActief" label="Status">
          <select id="isActief" name="isActief" value={form.isActief} onChange={handleChange}>
            <option value="true">Actief</option>
            <option value="false">Inactief</option>
          </select>
        </Veld>
      )}

      <div className="um-footer">
        <button
          type="submit"
          className="btn primary"
          disabled={isBezig || (alleenBijWijziging && !isGewijzigd)}
        >
          {isBezig ? bezigTekst : knopTekst}
        </button>
        <button type="button" className="btn" onClick={onTerug}>
          Terug
        </button>
      </div>
    </form>
  )
}
