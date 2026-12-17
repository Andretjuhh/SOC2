import { useState, useEffect } from 'react'
import { useNavigate } from 'react-router-dom'
import { fetchGebruikers } from '../features/users/api/usersApi'
import { PERMISSIONS } from '../features/users/roles'
import useRollen from '../features/users/useRollen'
import { Laadfout } from '../components/StatusMelding'

export default function UserManagementPage() {
  const navigate = useNavigate()
  const { rollen, isLaden: rollenLaden, fout: rollenFout, herlaad: herlaadRollen } = useRollen()
  const [users, setUsers] = useState([])
  const [selectedId, setSelectedId] = useState(null)
  const [isLaden, setIsLaden] = useState(true)
  const [laadFout, setLaadFout] = useState('')
  const [poging, setPoging] = useState(0)

  useEffect(() => {
    let ignore = false
    setIsLaden(true)
    setLaadFout('')

    fetchGebruikers()
      .then((data) => {
        if (ignore) return
        setUsers(data)
        if (data.length > 0) {
          setSelectedId(data[0].id)
        }
      })
      .catch((error) => {
        if (!ignore) setLaadFout(error.message)
      })
      .finally(() => {
        if (!ignore) setIsLaden(false)
      })

    return () => {
      ignore = true
    }
  }, [poging])

  const selected = users.find((user) => user.id === selectedId)
  const selectedRol = selected ? rollen.find((rol) => rol.naam === selected.rol) : null
  const selectedRechten = selectedRol ? selectedRol.rechten : []

  function handleSelect(id) {
    setSelectedId(id)
  }

  return (
    <>
      <header className="page-heading">
        <div>
          <h1>Gebruikers en rollen</h1>
          <p>Beheer accounts en bekijk welke rechten een rol heeft.</p>
        </div>
      </header>

      <div className="um-grid">
        <section className="panel um-card">
          <div className="panel-heading">
            <h2>Gebruikers</h2>
          </div>

          {isLaden && <p className="um-role-intro">Gebruikers laden...</p>}
          {laadFout && <Laadfout compact detail={laadFout} onOpnieuw={() => setPoging((p) => p + 1)} />}
          {!isLaden && !laadFout && users.length === 0 && (
            <p className="um-role-intro">Er zijn nog geen gebruikers.</p>
          )}

          {users.length > 0 && (
            <div className="table-scroll">
              <table className="um-table">
                <thead>
                  <tr>
                    <th>Naam</th>
                    <th>Rol</th>
                    <th>Status</th>
                  </tr>
                </thead>
                <tbody>
                  {users.map((user) => (
                    <tr
                      key={user.id}
                      className={user.id === selectedId ? 'is-selected' : ''}
                      onClick={() => handleSelect(user.id)}
                      onKeyDown={(e) => {
                        if (e.key === 'Enter' || e.key === ' ') {
                          e.preventDefault()
                          handleSelect(user.id)
                        }
                      }}
                      tabIndex={0}
                      aria-current={user.id === selectedId ? 'true' : undefined}
                    >
                      <td>
                        <span className="um-name">{user.naam}</span>
                        <span className="um-email">{user.email}</span>
                      </td>
                      <td>{user.rol}</td>
                      <td>
                        <span className={user.isActief ? 'status-badge resolved' : 'status-badge'}>
                          <i />
                          {user.isActief ? 'Actief' : 'Inactief'}
                        </span>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}

          <div className="um-footer">
            <button type="button" className="btn primary" onClick={() => navigate('/usermanagement/register')}>
              Gebruiker registreren
            </button>
            <button
              type="button"
              className="btn"
              disabled={!selected}
              onClick={() => navigate('/usermanagement/' + selected.id + '/edit')}
            >
              Gebruiker bewerken
            </button>
          </div>
        </section>

        <section className="panel um-card">
          <div className="panel-heading">
            <h2>Rollen en rechten</h2>
          </div>

          {rollenLaden && <p className="um-role-intro">Rollen laden...</p>}
          {rollenFout && <Laadfout compact detail={rollenFout} onOpnieuw={herlaadRollen} />}

          {selected ? (
            <ul className="um-perms">
              {PERMISSIONS.map((permission) => {
                const allowed = selectedRechten.includes(permission.key)
                return (
                  <li key={permission.key} className={allowed ? 'allowed' : 'denied'}>
                    <span className="um-check" aria-hidden="true">{allowed ? '+' : '-'}</span>
                    {permission.label}
                    <span className="sr-only">{allowed ? ' (toegestaan)' : ' (geen toegang)'}</span>
                  </li>
                )
              })}
            </ul>
          ) : (
            <p className="um-role-intro">Selecteer een gebruiker om de rechten te bekijken.</p>
          )}
        </section>
      </div>
    </>
  )
}
