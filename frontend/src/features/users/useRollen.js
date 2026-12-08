import { useState, useEffect } from 'react'
import { fetchRollen } from './api/usersApi'

export default function useRollen() {
  const [rollen, setRollen] = useState([])
  const [isLaden, setIsLaden] = useState(true)
  const [fout, setFout] = useState('')

  useEffect(() => {
    let ignore = false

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
  }, [])

  return { rollen, isLaden, fout }
}
