import Icon from './Icon.jsx'
import { useContext } from 'react'
import SessionContext from '../features/auth/SessionContext'
import { NavLink } from 'react-router-dom'
import useAlertData from '../features/alerts/state/useAlertData'
import duckLogo from '../assets/duck-vision-pro.svg'

function Sidebar() {
  const gebruiker = useContext(SessionContext)
  const { metrics, loading } = useAlertData()

  return (
    <aside className="sidebar">
      <div className="brand">
        <img className="brand-logo" src={duckLogo} alt="" />
        <span className="brand-name">Ducky Soc</span>
      </div>

      <div className="nav-label">SECURITY OPERATIONS</div>
      <nav className="main-nav" aria-label="Main navigation">
        {gebruiker?.magGebruikersBeheren && <NavLink className="nav-link" to="/gebruikers">Gebruikersbeheer</NavLink>}
        <NavLink className="nav-link" to="/overview"> <Icon name="grid"/> <span>Overview</span> </NavLink>
        <NavLink className="nav-link" to="/alerts"><span className="nav-icon"><Icon name="shield" /></span><span>Active alerts</span><span className="nav-count" aria-label={loading ? 'Loading active alert count' : `${metrics.activeCount} active alerts`}>{loading ? '…' : metrics.activeCount}</span></NavLink>
        <NavLink className="nav-link" to="/tickets"> <Icon name = "ticket"/> <span>Tickets</span> </NavLink>
        <NavLink className="nav-link" to="/cases"> <Icon name = "cases"/> <span>Cases</span> </NavLink>
        <NavLink className="nav-link" to="/activity"> <Icon name="activity" /> <span>Activity</span> </NavLink>
        <NavLink className="nav-link" to="/assets">  <Icon name="server" /> <span>Assets</span> </NavLink>
        <NavLink className="nav-link" to="/settings">  <Icon name="settings" /> <span>Settings</span> </NavLink>
        {gebruiker?.magGebruikersBeheren && <NavLink className="nav-link" to="/usermanagement"> <span>User Management</span> </NavLink>}
      </nav>
    </aside>
  )
}

export default Sidebar
