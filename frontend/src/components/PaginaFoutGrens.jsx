import { Component } from 'react'
import { useLocation } from 'react-router-dom'

import { Laadfout } from './StatusMelding'

// Vangt fouten op die tijdens het tonen van een pagina ontstaan (een crash of een onderdeel dat niet
// geladen kan worden) en toont dan dezelfde Laadfout, in plaats van een wit scherm.
class FoutGrens extends Component {
  constructor(props) {
    super(props)
    this.state = { fout: null }
  }

  static getDerivedStateFromError(fout) {
    return { fout }
  }

  componentDidCatch(fout, info) {
    console.error('Pagina kon niet worden getoond:', fout, info.componentStack)
  }

  render() {
    if (!this.state.fout) return this.props.children

    // Kon een stuk code niet worden opgehaald (bijv. na een nieuwe versie of zonder verbinding)? Dan helpt alleen herladen.
    const codeOntbreekt = /dynamically imported module|Loading chunk|Failed to fetch/i.test(this.state.fout.message ?? '')
    return (
      <Laadfout
        detail={this.state.fout.message}
        onOpnieuw={() => (codeOntbreekt ? window.location.reload() : this.setState({ fout: null }))}
      />
    )
  }
}

// Bij navigatie naar een andere pagina begint de foutgrens opnieuw (key = pad)
function PaginaFoutGrens({ children }) {
  const { pathname } = useLocation()
  return <FoutGrens key={pathname}>{children}</FoutGrens>
}

export default PaginaFoutGrens
