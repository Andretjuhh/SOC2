import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { BrowserRouter } from 'react-router-dom'

import './styles/index.css'
import App from './App.jsx'
import { opgeslagenThema, zetThema } from './features/thema/thema'

// US-16: thema zetten vóór de eerste weergave, zodat de pagina niet eerst licht flitst
zetThema(opgeslagenThema(), false)

createRoot(document.getElementById('root')).render(
  <StrictMode>
    <BrowserRouter>
      <App />
    </BrowserRouter>
  </StrictMode>,
)


