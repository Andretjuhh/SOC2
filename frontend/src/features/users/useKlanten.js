import { useState, useEffect } from 'react'
import { fetchKlanten } from './api/usersApi'

export default function useKlanten() {
  const [klanten, setKlanten] = useState([])
  const [isLaden, setIsLaden] = useState(true)
  const [fout, setFout] = useState('')

  useEffect(() => {
    let ignore = false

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
  }, [])

  return { klanten, isLaden, fout }
}
