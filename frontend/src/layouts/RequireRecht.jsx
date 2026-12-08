import { useContext } from 'react'
import { Outlet } from 'react-router-dom'
import SessionContext from '../features/auth/SessionContext'

export default function RequireRecht({ recht, beheerder = false }) {
  const gebruiker = useContext(SessionContext)
  const toegestaan = beheerder ? gebruiker?.magGebruikersBeheren : gebruiker?.rechten?.includes(recht)

  return toegestaan ? <Outlet /> : <p role="alert">Je hebt geen rechten voor deze pagina.</p>
}
