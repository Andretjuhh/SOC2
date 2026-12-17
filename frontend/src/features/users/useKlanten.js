import { useState, useEffect } from 'react'
import { fetchKlanten } from './api/usersApi'

export default function useKlanten() {
  const [klanten, setKlanten] = useState([])
  const [isLaden, setIsLaden] = useState(true)
  const [fout, setFout] = useState('')
  const [poging, setPoging] = useState(0)

  useEffect(() => {
    let ignore = false
    setIsLaden(true)
    setFout('')

    fetchKlanten()
      .then((data) => {
        if (!ignore) setKlanten(data)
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
  return { klanten, isLaden, fout, herlaad: () => setPoging((p) => p + 1) }
}
