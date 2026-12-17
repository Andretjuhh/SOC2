import { useState, useEffect } from 'react'
import { fetchRollen } from './api/usersApi'

export default function useRollen() {
  const [rollen, setRollen] = useState([])
  const [isLaden, setIsLaden] = useState(true)
  const [fout, setFout] = useState('')
  const [poging, setPoging] = useState(0)

  useEffect(() => {
    let ignore = false
    setIsLaden(true)
    setFout('')

    fetchRollen()
      .then((data) => {
        if (!ignore) setRollen(data)
      })
      .catch((error) => {
        if (!ignore) setFout(error.message)
      })
      .finally(() => {
        if (!ignore) setIsLaden(false)
      })

    return () => {
      ignore = true
    }
  }, [poging])

  // herlaad: na een laadfout opnieuw proberen (#49)
  return { rollen, isLaden, fout, herlaad: () => setPoging((p) => p + 1) }
}
