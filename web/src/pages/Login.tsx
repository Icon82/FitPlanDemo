import { useState } from 'react'
import { login } from '../api'
import { ErrorBox } from '../components/ui'
import type { LoginResponse } from '../types'

const profiles = [
  { email: 'coach@demo.it', name: 'Valentina Greco', role: 'Professionista', text: 'Nutrizionista e personal trainer: segue sei clienti, prepara piani alimentari e schede, controlla i progressi.' },
  { email: 'cliente@demo.it', name: 'Luca Moretti', role: 'Cliente', text: 'Segue il piano di Valentina: registra pasti, allenamenti e peso, vede i propri grafici.' },
]

export function LoginPage({ onLogin }: { onLogin: (r: LoginResponse) => void }) {
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  async function go(e: string, p: string) {
    setBusy(true); setError(null)
    try { onLogin(await login(e, p)) } catch (err) { setError((err as Error).message) } finally { setBusy(false) }
  }

  return (
    <div className="login">
      <div className="login-intro">
        <div className="brand big"><span className="logo" aria-hidden>F</span> FitPlan <span className="muted">demo</span></div>
        <h1>Il gestionale per nutrizionisti e personal trainer</h1>
        <p>Piani alimentari con calcolo automatico di calorie e macronutrienti, schede di allenamento con lo storico dei carichi,
          misure e progressi in grafico. Il professionista prepara i piani, il cliente li segue e registra quello che fa.</p>
        <ul className="ticks">
          <li>Fabbisogno stimato (Mifflin-St Jeor o Katch-McArdle) che sale nei giorni di allenamento</li>
          <li>Diario alimentare con "come da piano" in un clic</li>
          <li>Registro degli allenamenti precompilato con i carichi dell'ultima volta</li>
          <li>Dashboard con gli avvisi sui clienti da seguire</li>
        </ul>
      </div>
      <div className="login-box">
        <h2>Entra con un profilo demo</h2>
        <div className="profiles">
          {profiles.map(p => (
            <button key={p.email} className="profile" disabled={busy} onClick={() => go(p.email, 'Demo123!')}>
              <span className="profile-role">{p.role}</span>
              <strong>{p.name}</strong>
              <span className="muted small">{p.text}</span>
            </button>
          ))}
        </div>
        <details>
          <summary>Accedi con email e password</summary>
          <form className="form" onSubmit={e => { e.preventDefault(); go(email, password) }}>
            <label>Email<input type="email" value={email} onChange={e => setEmail(e.target.value)} autoComplete="username" required /></label>
            <label>Password<input type="password" value={password} onChange={e => setPassword(e.target.value)} autoComplete="current-password" required /></label>
            <button className="btn primary" disabled={busy}>Accedi</button>
            <p className="muted small">Tutti i profili demo usano la password <code>Demo123!</code>. Altri clienti: sara.conti@demo.it, giorgio.esposito@demo.it; un secondo professionista: marco.rinaldi@demo.it.</p>
          </form>
        </details>
        <ErrorBox message={error} />
        <p className="muted small">Dati di fantasia, ripristinati ogni notte alle 03:00. Le informazioni mostrate non costituiscono consiglio medico o nutrizionale.</p>
      </div>
    </div>
  )
}
