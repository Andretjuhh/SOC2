import assert from 'node:assert/strict'
import { after, test } from 'node:test'
import { createElement as element } from 'react'
import { renderToStaticMarkup } from 'react-dom/server'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { createServer } from 'vite'

// Vite laadt dezelfde JSX-component die de echte routes beschermt.
const server = await createServer({ server: { middlewareMode: true, watch: null } })
after(() => server.close())
const { default: RequireRecht } = await server.ssrLoadModule('/src/layouts/RequireRecht.jsx')
const { default: SessionContext } = await server.ssrLoadModule('/src/features/auth/SessionContext.js')
const { TEKST_GEEN_TOEGANG } = await server.ssrLoadModule('/src/components/StatusMelding.jsx')

for (const [rol, rechten, beheerder] of [
  ['Geen toegang', [], false],
  ['Klant', ['alerts.lezen', 'tickets.lezen'], false],
  ['SOC-analist', ['alerts.lezen', 'tickets.lezen', 'tickets.schrijven'], false],
  ['Beheerder', ['alerts.lezen', 'tickets.lezen', 'tickets.schrijven'], true],
]) {
  test(`directe URL: ${rol} krijgt alleen toegestane pagina's`, () => {
    for (const [url, controle, toegestaan] of [
      ['/alerts', { recht: 'alerts.lezen' }, rechten.includes('alerts.lezen')],
      ['/tickets', { recht: 'tickets.lezen' }, rechten.includes('tickets.lezen')],
      ['/cases', { recht: 'tickets.lezen' }, rechten.includes('tickets.lezen')],
      ['/gebruikers', { beheerder: true }, beheerder],
      ['/usermanagement/register', { beheerder: true }, beheerder],
      ['/usermanagement/123/edit', { beheerder: true }, beheerder],
    ]) {
      const html = renderToStaticMarkup(element(SessionContext.Provider,
        { value: { rechten, magGebruikersBeheren: beheerder } },
        element(MemoryRouter, { initialEntries: [url] },
          element(Routes, null, element(Route, { element: element(RequireRecht, controle) },
            element(Route, { path: url, element: element('h1', null, 'Toegestaan') }))))))
      assert.equal(html.includes('Toegestaan'), toegestaan, url)
      assert.equal(html.includes(TEKST_GEEN_TOEGANG), !toegestaan, url)
    }
  })
}
