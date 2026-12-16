import { useState } from 'react'
import { api } from '../api'
import { Card, Empty, ErrorBox, Loading, Modal, Stat, useApi } from '../components/ui'
import { activityLabel, goalLabel, isoToday, n0, n1, relativeDay, sexLabel, signed } from '../labels'
import type { ActivityLevel, ClientDetail, Dashboard, Goal, Sex } from '../types'

export function DashboardPage() {
  const { data, error, reload } = useApi<Dashboard>('/dashboard')
  const [creating, setCreating] = useState(false)
  if (!data) return error ? <ErrorBox message={error} /> : <Loading />
  return (
    <div className="stack">
      <div className="page-head">
        <div>
          <h1>I tuoi clienti</h1>
          <p className="muted">Chi sta seguendo il programma e chi ha bisogno di un messaggio.</p>
        </div>
        <button className="btn primary" onClick={() => setCreating(true)}>+ Nuovo cliente</button>
      </div>
      <div className="stats">
        <Stat label="Clienti seguiti" value={data.clients} />
        <Stat label="Attivi negli ultimi 7 giorni" value={data.activeLast7Days} hint="almeno una registrazione" />
        <Stat label="Allenamenti negli ultimi 7 giorni" value={data.sessionsLast7Days} />
        <Stat label="Da seguire" value={data.needAttention} hint="con almeno un avviso" tone={data.needAttention ? 'warn' : 'good'} />
      </div>
      <div className="grid-main">
        <Card title="Clienti">
          {data.clientList.length === 0 ? <Empty>Nessun cliente</Empty> : (
            <div className="table-wrap">
              <table className="clients">
                <thead><tr><th>Cliente</th><th className="num">Peso</th><th className="num">Allenamenti 7 gg</th><th className="num">Kcal medie 7 gg</th><th>Avvisi</th></tr></thead>
                <tbody>
                  {data.clientList.map(c => (
                    <tr key={c.id} className="clickable" onClick={() => { location.hash = `#/clienti/${c.id}` }}>
                      <td>
                        <a href={`#/clienti/${c.id}`} onClick={e => e.stopPropagation()}><strong>{c.fullName}</strong></a>
                        <div className="muted small">{goalLabel[c.goal]} · {c.age} anni · {c.lastActivity ? `ultima attività ${relativeDay(c.lastActivity)}` : 'nessuna attività'}</div>
                      </td>
                      <td className="num">
                        {c.currentWeightKg ? `${n1(c.currentWeightKg)} kg` : '—'}
                        {c.weightChangeKg !== null && <div className="muted small">{signed(c.weightChangeKg, 'kg')}</div>}
                      </td>
                      <td className="num">{c.plannedSessionsPerWeek ? `${c.sessionsLast7Days} / ${c.plannedSessionsPerWeek}` : '—'}</td>
                      <td className="num">
                        {c.avgKcalLast7Days ? n0(c.avgKcalLast7Days) : '—'}
                        {c.targetKcal && <div className="muted small">obiettivo {n0(c.targetKcal)}</div>}
                      </td>
                      <td>{c.alerts.length === 0 ? <span className="badge good">In linea</span> : c.alerts.map(a => <span key={a} className="badge warn">{a}</span>)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </Card>
        <Card title="Ultime registrazioni">
          <ActivityFeed items={data.recentActivity} showName />
        </Card>
      </div>
      {creating && <NewClientModal onClose={() => setCreating(false)} onCreated={c => { setCreating(false); reload(); location.hash = `#/clienti/${c.id}` }} />}
    </div>
  )
}

export function ActivityFeed({ items, showName }: { items: Dashboard['recentActivity']; showName?: boolean }) {
  if (items.length === 0) return <Empty>Ancora nessuna registrazione</Empty>
  const icon = { workout: '🏋️', measurement: '⚖️', food: '🥗' } as const
  return (
    <ul className="feed">
      {items.map((a, i) => (
        <li key={i}>
          <span className="feed-icon" aria-hidden>{icon[a.kind]}</span>
          <div>
            {showName && <a href={`#/clienti/${a.clientId}`}>{a.clientName}</a>}
            <div className="small">{a.text}</div>
          </div>
          <span className="muted small">{relativeDay(a.date)}</span>
        </li>
      ))}
    </ul>
  )
}

export function ClientForm({ initial, onSubmit, submitLabel, withEmail }: {
  initial: { fullName: string; email: string; sex: Sex; birthDate: string; heightCm: number; activityLevel: ActivityLevel; goal: Goal; targetWeightKg: string; notes: string; weightKg: string }
  onSubmit: (v: typeof initial) => Promise<void>; submitLabel: string; withEmail: boolean
}) {
  const [f, setF] = useState(initial)
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)
  const set = (k: keyof typeof f) => (e: React.ChangeEvent<HTMLInputElement | HTMLSelectElement | HTMLTextAreaElement>) => setF({ ...f, [k]: e.target.value })
  async function submit(e: React.FormEvent) {
    e.preventDefault(); setBusy(true); setError(null)
    try { await onSubmit(f) } catch (err) { setError((err as Error).message) } finally { setBusy(false) }
  }
  return (
    <form className="form" onSubmit={submit}>
      <div className="row">
        <label className="grow">Nome e cognome<input value={f.fullName} onChange={set('fullName')} required maxLength={120} /></label>
        {withEmail && <label className="grow">Email<input type="email" value={f.email} onChange={set('email')} required maxLength={200} /></label>}
      </div>
      <div className="row">
        <label>Sesso<select value={f.sex} onChange={set('sex')}>{(['Female', 'Male'] as Sex[]).map(s => <option key={s} value={s}>{sexLabel[s]}</option>)}</select></label>
        <label>Data di nascita<input type="date" value={f.birthDate} onChange={set('birthDate')} required /></label>
        <label>Altezza (cm)<input type="number" min={120} max={230} value={f.heightCm} onChange={set('heightCm')} required /></label>
        {withEmail && <label>Peso (kg)<input inputMode="decimal" value={f.weightKg} onChange={set('weightKg')} required /></label>}
      </div>
      <div className="row">
        <label className="grow">Livello di attività<select value={f.activityLevel} onChange={set('activityLevel')}>{Object.entries(activityLabel).map(([k, v]) => <option key={k} value={k}>{v}</option>)}</select></label>
        <label>Obiettivo<select value={f.goal} onChange={set('goal')}>{Object.entries(goalLabel).map(([k, v]) => <option key={k} value={k}>{v}</option>)}</select></label>
        <label>Peso obiettivo (kg)<input inputMode="decimal" value={f.targetWeightKg} onChange={set('targetWeightKg')} /></label>
      </div>
      <label>Note (anamnesi, preferenze, allergie)<textarea rows={3} maxLength={2000} value={f.notes} onChange={set('notes')} /></label>
      <ErrorBox message={error} />
      <div className="form-actions"><button className="btn primary" disabled={busy}>{submitLabel}</button></div>
    </form>
  )
}

const num = (s: string) => (s.trim() === '' ? null : Number(s.replace(',', '.')))

function NewClientModal({ onClose, onCreated }: { onClose: () => void; onCreated: (c: ClientDetail) => void }) {
  const birth = `${Number(isoToday().slice(0, 4)) - 35}-01-01`
  return (
    <Modal title="Nuovo cliente" onClose={onClose} wide>
      <p className="muted small">In un'installazione reale il cliente riceverebbe un invito via email per scegliere la password. Nella demo non viene inviato nulla.</p>
      <ClientForm withEmail submitLabel="Crea cliente"
        initial={{ fullName: '', email: '', sex: 'Female', birthDate: birth, heightCm: 168, activityLevel: 'Moderate', goal: 'LoseWeight', targetWeightKg: '', notes: '', weightKg: '' }}
        onSubmit={async f => onCreated(await api<ClientDetail>('/clients', { method: 'POST', body: {
          email: f.email, fullName: f.fullName, sex: f.sex, birthDate: f.birthDate, heightCm: Number(f.heightCm), activityLevel: f.activityLevel,
          goal: f.goal, initialWeightKg: num(f.weightKg), targetWeightKg: num(f.targetWeightKg), notes: f.notes || null,
        } }))} />
    </Modal>
  )
}

export function EditClientModal({ client, onClose, onSaved }: { client: ClientDetail; onClose: () => void; onSaved: (c: ClientDetail) => void }) {
  return (
    <Modal title="Profilo del cliente" onClose={onClose} wide>
      <ClientForm withEmail={false} submitLabel="Salva"
        initial={{ fullName: client.fullName, email: client.email, sex: client.sex, birthDate: client.birthDate, heightCm: client.heightCm,
          activityLevel: client.activityLevel, goal: client.goal, targetWeightKg: client.targetWeightKg?.toString() ?? '', notes: client.notes ?? '', weightKg: '' }}
        onSubmit={async f => onSaved(await api<ClientDetail>(`/clients/${client.id}`, { method: 'PUT', body: {
          fullName: f.fullName, sex: f.sex, birthDate: f.birthDate, heightCm: Number(f.heightCm), activityLevel: f.activityLevel, goal: f.goal,
          targetWeightKg: num(f.targetWeightKg), notes: f.notes || null,
        } }))} />
    </Modal>
  )
}
