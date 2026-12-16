import { useState } from 'react'
import { api } from '../api'
import { LineChart } from '../components/Charts'
import { Card, Empty, ErrorBox, Loading, Modal, useApi } from '../components/ui'
import { fmtDateFull, isoToday, n1, signed } from '../labels'
import type { ClientDetail, Measurement } from '../types'

/** Misure e grafici di peso e circonferenza vita. Il cliente può registrare il proprio peso. */
export function ProgressSection({ client }: { client: ClientDetail }) {
  const { data, error, loading, reload } = useApi<Measurement[]>(`/clients/${client.id}/measurements`)
  const [adding, setAdding] = useState(false)
  if (loading && !data) return <Loading />
  if (!data) return <ErrorBox message={error} />
  const first = data[0], last = data[data.length - 1]
  const waist = data.filter(m => m.waistCm !== null)
  const fat = data.filter(m => m.bodyFatPct !== null)

  async function remove(m: Measurement) {
    if (!confirm(`Eliminare la misura del ${fmtDateFull(m.date)}?`)) return
    try { await api(`/clients/${client.id}/measurements/${m.id}`, { method: 'DELETE' }); reload() } catch (e) { alert((e as Error).message) }
  }

  return (
    <div className="stack">
      <div className="grid-2">
        <Card title="Peso" actions={<button className="btn" onClick={() => setAdding(true)}>+ Nuova misura</button>}>
          {last && (
            <p className="headline">
              {n1(last.weightKg)} kg
              {first && first !== last && <span className="delta">{signed(last.weightKg - first.weightKg, 'kg')} dall'inizio</span>}
            </p>
          )}
          <LineChart label="Andamento del peso" unit="kg"
            series={[{ name: 'Peso', color: 'var(--series-1)', points: data.map(m => ({ date: m.date, value: m.weightKg })) }]}
            reference={client.targetWeightKg ? { label: 'Obiettivo', value: client.targetWeightKg } : undefined} />
        </Card>
        <Card title="Circonferenza vita">
          {waist.length > 0 ? (
            <>
              <p className="headline">
                {n1(waist[waist.length - 1].waistCm!)} cm
                {waist.length > 1 && <span className="delta">{signed(waist[waist.length - 1].waistCm! - waist[0].waistCm!, 'cm')} dall'inizio</span>}
              </p>
              <LineChart label="Andamento della circonferenza vita" unit="cm"
                series={[{ name: 'Vita', color: 'var(--series-1)', points: waist.map(m => ({ date: m.date, value: m.waistCm! })) }]} />
            </>
          ) : <Empty>Nessuna circonferenza registrata</Empty>}
        </Card>
      </div>
      {fat.length > 1 && (
        <Card title="Massa grassa (plicometria)">
          <LineChart label="Andamento della massa grassa" unit="%"
            series={[{ name: 'Massa grassa', color: 'var(--series-1)', points: fat.map(m => ({ date: m.date, value: m.bodyFatPct! })) }]} />
        </Card>
      )}
      <Card title="Tutte le misure">
        <div className="table-wrap">
          <table>
            <thead><tr><th>Data</th><th className="num">Peso</th><th className="num">BMI</th><th className="num">Vita</th><th className="num">Fianchi</th><th className="num">Massa grassa</th><th>Note</th><th /></tr></thead>
            <tbody>
              {[...data].reverse().map(m => (
                <tr key={m.id}>
                  <td>{fmtDateFull(m.date)}</td>
                  <td className="num">{n1(m.weightKg)} kg</td>
                  <td className="num">{n1(m.bmi)}</td>
                  <td className="num">{m.waistCm ? `${n1(m.waistCm)} cm` : '—'}</td>
                  <td className="num">{m.hipCm ? `${n1(m.hipCm)} cm` : '—'}</td>
                  <td className="num">{m.bodyFatPct ? `${n1(m.bodyFatPct)}%` : '—'}</td>
                  <td className="muted">{m.notes}</td>
                  <td className="num">{data.length > 1 && <button className="link danger" onClick={() => remove(m)}>Elimina</button>}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </Card>
      {adding && <MeasurementForm clientId={client.id} last={last} onClose={() => setAdding(false)} onSaved={() => { setAdding(false); reload() }} />}
    </div>
  )
}

function MeasurementForm({ clientId, last, onClose, onSaved }: { clientId: number; last?: Measurement; onClose: () => void; onSaved: () => void }) {
  const [f, setF] = useState({ date: isoToday(), weightKg: last ? String(last.weightKg) : '', waistCm: '', hipCm: '', bodyFatPct: '', notes: '' })
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)
  const num = (s: string) => (s.trim() === '' ? null : Number(s.replace(',', '.')))
  const set = (k: keyof typeof f) => (e: React.ChangeEvent<HTMLInputElement>) => setF({ ...f, [k]: e.target.value })

  async function submit(e: React.FormEvent) {
    e.preventDefault()
    setBusy(true)
    try {
      await api(`/clients/${clientId}/measurements`, {
        method: 'POST',
        body: { date: f.date, weightKg: num(f.weightKg), waistCm: num(f.waistCm), hipCm: num(f.hipCm), bodyFatPct: num(f.bodyFatPct), notes: f.notes || null },
      })
      onSaved()
    } catch (err) { setError((err as Error).message) } finally { setBusy(false) }
  }

  return (
    <Modal title="Nuova misura" onClose={onClose}>
      <form onSubmit={submit} className="form">
        <div className="row">
          <label>Data<input type="date" value={f.date} max={isoToday()} onChange={set('date')} required /></label>
          <label>Peso (kg)<input inputMode="decimal" value={f.weightKg} onChange={set('weightKg')} required /></label>
        </div>
        <div className="row">
          <label>Vita (cm)<input inputMode="decimal" value={f.waistCm} onChange={set('waistCm')} /></label>
          <label>Fianchi (cm)<input inputMode="decimal" value={f.hipCm} onChange={set('hipCm')} /></label>
          <label>Massa grassa (%)<input inputMode="decimal" value={f.bodyFatPct} onChange={set('bodyFatPct')} /></label>
        </div>
        <label>Note<input value={f.notes} maxLength={500} onChange={set('notes')} /></label>
        <p className="muted small">Una misura per giorno: se esiste già, viene aggiornata.</p>
        <ErrorBox message={error} />
        <div className="form-actions">
          <button type="button" className="btn ghost" onClick={onClose}>Annulla</button>
          <button className="btn primary" disabled={busy}>Salva</button>
        </div>
      </form>
    </Modal>
  )
}
