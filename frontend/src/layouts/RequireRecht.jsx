import { useContext } from 'react'
import { Outlet } from 'react-router-dom'
import SessionContext from '../features/auth/SessionContext'
import { GeenToegang } from '../components/StatusMelding'

export default function RequireRecht({ recht, beheerder = false }) {
  const gebruiker = useContext(SessionContext)
  const toegestaan = beheerder ? gebruiker?.magGebruikersBeheren : gebruiker?.rechten?.includes(recht)

  // #49 / UU4a: dezelfde melding als overal in de app, met een knop terug naar het dashboard
  return toegestaan ? <Outlet /> : <GeenToegang />
}
