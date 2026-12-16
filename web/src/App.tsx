import { useEffect, useState } from 'react'
import { api, hasToken, setToken, setUnauthorizedHandler } from './api'
import { Loading } from './components/ui'
import { ClientHome, ClientPage, type ClientArea, type ClientTab } from './pages/Client'
import { DashboardPage } from './pages/Dashboard'
import { ExercisesPage, FoodsPage } from './pages/Library'
import { LoginPage } from './pages/Login'
import type { Me } from './types'

function useHash() {
  const [hash, setHash] = useState(location.hash.slice(1) || '/')
  useEffect(() => {
    const on = () => { setHash(location.hash.slice(1) || '/'); window.scrollTo(0, 0) }
    window.addEventListener('hashchange', on)
    return () => window.removeEventListener('hashchange', on)
  }, [])
  return hash
}

export function App() {
  const [me, setMe] = useState<Me | null>(null)
  const [checking, setChecking] = useState(hasToken())
  const hash = useHash()

  useEffect(() => {
    setUnauthorizedHandler(() => setMe(null))
    if (hasToken()) api<Me>('/auth/me').then(setMe).catch(() => setToken(null)).finally(() => setChecking(false))
  }, [])

  function logout() {
    setToken(null)
    setMe(null)
    location.hash = '#/'
  }

  if (checking) return <Loading />
  if (!me) return (
    <>
      <LoginPage onLogin={r => { setToken(r.token); setMe(r.user); location.hash = '#/' }} />
      <Disclaimer />
    </>
  )

  const parts = hash.split('/').filter(Boolean)
  const pro = me.role === 'Professional'
  const nav: [string, string][] = pro
    ? [['#/', 'Clienti'], ['#/alimenti', 'Alimenti'], ['#/esercizi', 'Esercizi']]
    : [['#/', 'Oggi'], ['#/alimentazione', 'Alimentazione'], ['#/allenamento', 'Allenamento'], ['#/progressi', 'Progressi']]
  const current = `#/${parts[0] === 'clienti' ? '' : parts[0] ?? ''}`

  let page
  if (pro) {
    if (parts[0] === 'clienti' && parts[1]) page = <ClientPage key={parts[1]} id={Number(parts[1])} tab={(parts[2] as ClientTab) ?? 'panoramica'} />
    else if (parts[0] === 'alimenti') page = <FoodsPage />
    else if (parts[0] === 'esercizi') page = <ExercisesPage />
    else page = <DashboardPage />
  } else {
    const area = (['alimentazione', 'allenamento', 'progressi'].includes(parts[0]) ? parts[0] : 'oggi') as ClientArea
    page = <ClientHome me={me} area={area} />
  }

  return (
    <div className="app">
      <header className="topbar">
        <a href="#/" className="brand"><span className="logo" aria-hidden>F</span> FitPlan <span className="muted">demo</span></a>
        <nav className="mainnav" aria-label="Navigazione principale">
          {nav.map(([href, label]) => <a key={href} href={href} className={current === href ? 'on' : ''} aria-current={current === href ? 'page' : undefined}>{label}</a>)}
        </nav>
        <div className="user">
          <span className="user-name">{me.fullName}<span className="muted small">{pro ? me.title : 'Cliente'}</span></span>
          {pro && <ResetButton />}
          <button className="btn ghost small" onClick={logout}>Esci</button>
        </div>
      </header>
      <main className="content">{page}</main>
      <Disclaimer />
    </div>
  )
}

function ResetButton() {
  const [busy, setBusy] = useState(false)
  async function reset() {
    if (!confirm('Riportare tutta la demo ai dati iniziali? Le modifiche fatte finora andranno perse.')) return
    setBusy(true)
    try {
      await api('/demo/reset', { method: 'POST' })
      location.hash = '#/'
      location.reload()
    } catch (e) { alert((e as Error).message); setBusy(false) }
  }
  return <button className="btn ghost small" disabled={busy} onClick={reset} title="Ripristina i dati della demo">Ripristina demo</button>
}

function Disclaimer() {
  return (
    <footer className="disclaimer">
      <strong>Demo con dati di fantasia.</strong> Persone, misure e piani sono inventati e i valori nutrizionali sono indicativi.
      Nulla di quanto mostrato costituisce consiglio medico, nutrizionale o sportivo. ·{' '}
      <a href="https://github.com/Icon82/FitPlanDemo" target="_blank" rel="noopener noreferrer">Codice sorgente</a> ·{' '}
      <a href="/swagger" target="_blank" rel="noopener">API</a>
    </footer>
  )
}
