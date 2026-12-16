import { useEffect, useState } from 'react'
import { api } from '../api'
import { LineChart } from '../components/Charts'
import { Card, Empty, ErrorBox, Loading, Modal, useApi } from '../components/ui'
import { fmtDate, fmtDateFull, isoToday, muscleLabel, n0, n1, relativeDay } from '../labels'
import type { ClientDetail, Exercise, ExerciseProgress, Session, WorkoutDay, WorkoutPlan, WorkoutPlanSummary } from '../types'

export function WorkoutPlanSection({ client, canEdit }: { client: ClientDetail; canEdit: boolean }) {
  const active = useApi<WorkoutPlan>(`/clients/${client.id}/workout-plans/active`)
  const history = useApi<WorkoutPlanSummary[]>(`/clients/${client.id}/workout-plans`)
  const sessions = useApi<Session[]>(`/clients/${client.id}/sessions?take=30`)
  const [editing, setEditing] = useState<{ plan: WorkoutPlan | null; asNew: boolean } | null>(null)
  const [logging, setLogging] = useState<WorkoutDay | null | 'free'>(null)
  const [dayIdx, setDayIdx] = useState(0)
  const plan = active.data

  function reloadAll() { active.reload(); history.reload(); sessions.reload() }

  if (active.loading && !active.data) return <Loading />
  const day = plan?.days[Math.min(dayIdx, plan.days.length - 1)]
  // Giorno suggerito: quello dopo l'ultimo allenamento registrato della scheda.
  const lastDayId = sessions.data?.find(s => s.workoutDayId !== null)?.workoutDayId
  const nextIdx = plan && lastDayId ? (plan.days.findIndex(d => d.id === lastDayId) + 1) % plan.days.length : 0

  return (
    <div className="stack">
      {plan && day ? (
        <Card title={<>{plan.name} <span className="badge good">attiva</span></>} actions={
          <>
            {canEdit && <button className="btn ghost" onClick={() => setEditing({ plan, asNew: true })}>Nuova scheda</button>}
            {canEdit && <button className="btn" onClick={() => setEditing({ plan, asNew: false })}>Modifica</button>}
            <button className="btn primary" onClick={() => setLogging(day)}>Registra allenamento</button>
          </>
        }>
          <p className="muted small">Dal {fmtDateFull(plan.startDate)} · {plan.weeksDuration} settimane · {plan.days.length} sedute a settimana</p>
          <div className="tabs small" role="tablist">
            {plan.days.map((d, i) => (
              <button key={d.id} role="tab" aria-selected={i === dayIdx} className={i === dayIdx ? 'on' : ''} onClick={() => setDayIdx(i)}>
                {d.name}{i === nextIdx && <span className="tag">prossimo</span>}
              </button>
            ))}
          </div>
          <div className="table-wrap">
            <table>
              <thead><tr><th>Esercizio</th><th className="num">Serie × ripetizioni</th><th className="num">Carico</th><th className="num">Recupero</th><th>Ultima volta</th></tr></thead>
              <tbody>
                {day.exercises.map(x => (
                  <tr key={x.id}>
                    <td><strong>{x.exercise.name}</strong><div className="muted small">{muscleLabel[x.exercise.muscleGroup]} · {x.exercise.equipment}{x.notes && ` · ${x.notes}`}</div></td>
                    <td className="num">{x.sets} × {x.reps}</td>
                    <td className="num">{x.targetKg ? `${n1(x.targetKg)} kg` : '—'}</td>
                    <td className="num">{x.restSeconds ? `${x.restSeconds} s` : '—'}</td>
                    <td className="small">{x.last ? <>{x.last.weightKg ? `${n1(x.last.weightKg)} kg × ${x.last.reps}` : `${x.last.reps} rip.`} <span className="muted">({relativeDay(x.last.date)})</span></> : <span className="muted">—</span>}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          {plan.notes && <p className="note">{plan.notes}</p>}
        </Card>
      ) : (
        <Card title="Scheda di allenamento">
          <Empty>
            Nessuna scheda attiva.
            {canEdit && <> <button className="btn primary" onClick={() => setEditing({ plan: null, asNew: true })}>Crea la prima scheda</button></>}
          </Empty>
        </Card>
      )}

      <div className="grid-2">
        <Card title="Allenamenti svolti" actions={<button className="btn small ghost" onClick={() => setLogging('free')}>+ Allenamento libero</button>}>
          {!sessions.data ? <Loading /> : sessions.data.length === 0 ? <Empty>Nessun allenamento registrato</Empty> : (
            <SessionList sessions={sessions.data} onDelete={async id => { await api(`/clients/${client.id}/sessions/${id}`, { method: 'DELETE' }); sessions.reload() }} />
          )}
        </Card>
        <ExerciseProgressCard clientId={client.id} preferred={plan?.days[0]?.exercises.find(x => x.targetKg)?.exercise.id} key={sessions.data?.length} />
      </div>

      {history.data && history.data.length > 1 && (
        <Card title="Schede precedenti">
          <ul className="list">
            {history.data.filter(h => !h.isActive).map(h => (
              <li key={h.id}>
                <span>{h.name}</span>
                <span className="muted small">dal {fmtDateFull(h.startDate)} · {h.days} giorni · {h.weeksDuration} settimane</span>
                {canEdit && <button className="link" onClick={async () => { await api(`/clients/${client.id}/workout-plans/${h.id}/activate`, { method: 'POST' }); reloadAll() }}>Riattiva</button>}
              </li>
            ))}
          </ul>
        </Card>
      )}

      {editing && <WorkoutPlanEditor clientId={client.id} plan={editing.plan} asNew={editing.asNew} onClose={() => setEditing(null)} onSaved={() => { setEditing(null); reloadAll() }} />}
      {logging && <LogSessionModal clientId={client.id} day={logging === 'free' ? null : logging} onClose={() => setLogging(null)} onSaved={() => { setLogging(null); reloadAll() }} />}
    </div>
  )
}

function SessionList({ sessions, onDelete }: { sessions: Session[]; onDelete: (id: number) => Promise<void> }) {
  const [open, setOpen] = useState<number | null>(null)
  const [all, setAll] = useState(false)
  return (
    <>
    <ul className="sessions">
      {(all ? sessions : sessions.slice(0, 8)).map(s => (
        <li key={s.id}>
          <button className="session-head" onClick={() => setOpen(open === s.id ? null : s.id)} aria-expanded={open === s.id}>
            <span className="session-date">{fmtDate(s.date)}</span>
            <span className="grow">{s.title}</span>
            <span className="muted small">{s.durationMinutes ? `${s.durationMinutes} min` : ''}{s.rpe ? ` · fatica ${s.rpe}/10` : ''}{s.volumeKg ? ` · ${n0(s.volumeKg)} kg sollevati` : ''}</span>
          </button>
          {open === s.id && (
            <div className="session-body">
              {Object.entries(Object.groupBy(s.sets, x => x.exerciseName)).map(([name, sets]) => (
                <div key={name} className="small"><strong>{name}</strong>: {sets!.map(x => x.weightKg ? `${n1(x.weightKg)}×${x.reps}` : `${x.reps}`).join(', ')}</div>
              ))}
              {s.notes && <p className="note">{s.notes}</p>}
              <button className="link danger" onClick={() => { if (confirm('Eliminare questo allenamento?')) onDelete(s.id) }}>Elimina</button>
            </div>
          )}
        </li>
      ))}
    </ul>
    {!all && sessions.length > 8 && <button className="link small" onClick={() => setAll(true)}>Mostra tutti ({sessions.length})</button>}
    </>
  )
}

function ExerciseProgressCard({ clientId, preferred }: { clientId: number; preferred?: number }) {
  const list = useApi<Exercise[]>(`/clients/${clientId}/progress/exercises`)
  const [exId, setExId] = useState<number | null>(null)
  useEffect(() => {
    if (list.data?.length && exId === null) setExId(list.data.find(e => e.id === preferred)?.id ?? list.data[0].id)
  }, [list.data, exId, preferred])
  const prog = useApi<ExerciseProgress>(exId ? `/clients/${clientId}/progress/exercises/${exId}` : null)
  return (
    <Card title="Progressi sui carichi" actions={list.data && list.data.length > 0 && (
      <select value={exId ?? ''} onChange={e => setExId(Number(e.target.value))} aria-label="Esercizio">
        {list.data.map(e => <option key={e.id} value={e.id}>{e.name}</option>)}
      </select>
    )}>
      {!list.data ? <Loading /> : list.data.length === 0 ? <Empty>I grafici compaiono dopo due allenamenti con carichi registrati.</Empty>
        : prog.data && prog.data.exercise.id === exId && (
          <>
            {prog.data.points.length > 1 && (() => {
              const f = prog.data.points[0], l = prog.data.points[prog.data.points.length - 1]
              return <p className="headline">{n1(l.bestWeightKg)} kg <span className="delta">{f.bestWeightKg ? `${l.bestWeightKg >= f.bestWeightKg ? '+' : ''}${n0((l.bestWeightKg / f.bestWeightKg - 1) * 100)}% dal ${fmtDate(f.date)}` : ''}</span></p>
            })()}
            <LineChart label={`Carico migliore e massimale stimato: ${prog.data.exercise.name}`} unit="kg" series={[
              { name: 'Carico migliore', color: 'var(--series-1)', points: prog.data.points.map(p => ({ date: p.date, value: p.bestWeightKg })) },
              { name: 'Massimale stimato (1RM)', color: 'var(--series-2)', points: prog.data.points.map(p => ({ date: p.date, value: p.estimatedOneRepMax })) },
            ]} />
            <p className="muted small">Massimale stimato con la formula di Epley sulla serie migliore di ogni seduta.</p>
          </>
        )}
    </Card>
  )
}

// ---------- Registrazione di un allenamento ----------

interface SetRow { key: number; exercise: Exercise; reps: number; weightKg: number }
let rowSeq = 1

function LogSessionModal({ clientId, day, onClose, onSaved }: { clientId: number; day: WorkoutDay | null; onClose: () => void; onSaved: () => void }) {
  const exercises = useApi<Exercise[]>('/exercises')
  const [date, setDate] = useState(isoToday())
  const [title, setTitle] = useState(day ? '' : 'Allenamento libero')
  const [duration, setDuration] = useState(60)
  const [rpe, setRpe] = useState(7)
  const [notes, setNotes] = useState('')
  // Precompila serie e carichi dall'ultima volta (o dal carico della scheda): il cliente corregge solo cosa cambia.
  const [rows, setRows] = useState<SetRow[]>(() => day ? day.exercises.flatMap(x => Array.from({ length: x.sets }, () => ({
    key: rowSeq++, exercise: x.exercise,
    reps: x.last?.reps ?? (parseInt(x.reps) || 10),
    weightKg: x.last?.weightKg ?? x.targetKg ?? 0,
  }))) : [])
  const [pick, setPick] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  function update(key: number, patch: Partial<SetRow>) { setRows(rows.map(r => r.key === key ? { ...r, ...patch } : r)) }
  function addSet(ex: Exercise) {
    const prev = [...rows].reverse().find(r => r.exercise.id === ex.id)
    setRows([...rows, { key: rowSeq++, exercise: ex, reps: prev?.reps ?? 10, weightKg: prev?.weightKg ?? 0 }])
  }

  async function save() {
    setBusy(true); setError(null)
    try {
      await api(`/clients/${clientId}/sessions`, { method: 'POST', body: {
        date, workoutDayId: day?.id ?? null, title: title || null, durationMinutes: duration, rpe, notes: notes || null,
        sets: rows.map(r => ({ exerciseId: r.exercise.id, reps: r.reps, weightKg: r.weightKg })),
      } })
      onSaved()
    } catch (e) { setError((e as Error).message) } finally { setBusy(false) }
  }

  const groups = rows.reduce<{ exercise: Exercise; rows: SetRow[] }[]>((acc, r) => {
    const g = acc.find(x => x.exercise.id === r.exercise.id)
    if (g) g.rows.push(r); else acc.push({ exercise: r.exercise, rows: [r] })
    return acc
  }, [])

  return (
    <Modal title={day ? `Registra: ${day.name}` : 'Allenamento libero'} onClose={onClose} wide>
      <div className="form">
        <div className="row">
          <label>Data<input type="date" value={date} max={isoToday()} onChange={e => setDate(e.target.value)} /></label>
          <label className="grow">Titolo<input value={title} placeholder={day?.name} maxLength={80} onChange={e => setTitle(e.target.value)} /></label>
          <label>Durata (min)<input type="number" min={1} max={600} value={duration} onChange={e => setDuration(Number(e.target.value))} /></label>
          <label>Fatica (1-10)<input type="number" min={1} max={10} value={rpe} onChange={e => setRpe(Number(e.target.value))} /></label>
        </div>
        {groups.map(g => (
          <div key={g.exercise.id} className="log-ex">
            <div className="edit-meal-head">
              <h3>{g.exercise.name}</h3>
              <button type="button" className="btn small ghost" onClick={() => addSet(g.exercise)}>+ Serie</button>
            </div>
            {g.rows.map((r, i) => (
              <div key={r.key} className="set-row">
                <span className="muted small">Serie {i + 1}</span>
                <label className="inline"><input type="number" min={0} max={500} step={0.5} value={r.weightKg} onChange={e => update(r.key, { weightKg: Number(e.target.value) })} /> kg</label>
                <label className="inline"><input type="number" min={0} max={100} value={r.reps} onChange={e => update(r.key, { reps: Number(e.target.value) })} /> rip.</label>
                <button type="button" className="icon-btn" aria-label="Togli serie" onClick={() => setRows(rows.filter(x => x.key !== r.key))}>×</button>
              </div>
            ))}
          </div>
        ))}
        <div className="row">
          <label className="grow">Aggiungi un esercizio
            <select value={pick} onChange={e => { const ex = exercises.data?.find(x => x.id === Number(e.target.value)); if (ex) addSet(ex); setPick('') }}>
              <option value="">Scegli…</option>
              {exercises.data?.map(e => <option key={e.id} value={e.id}>{e.name} ({muscleLabel[e.muscleGroup]})</option>)}
            </select>
          </label>
        </div>
        <label>Note<textarea rows={2} maxLength={1000} value={notes} onChange={e => setNotes(e.target.value)} placeholder="Sensazioni, fastidi, cosa cambiare la prossima volta" /></label>
        <ErrorBox message={error} />
        <div className="form-actions">
          <button type="button" className="btn ghost" onClick={onClose}>Annulla</button>
          <button type="button" className="btn primary" disabled={busy || rows.length === 0} onClick={save}>Salva allenamento</button>
        </div>
      </div>
    </Modal>
  )
}

// ---------- Editor della scheda ----------

interface EditEx { key: number; exerciseId: number; sets: number; reps: string; restSeconds: number; targetKg: string; notes: string }
interface EditDay { key: number; name: string; exercises: EditEx[] }

function WorkoutPlanEditor({ clientId, plan, asNew, onClose, onSaved }: { clientId: number; plan: WorkoutPlan | null; asNew: boolean; onClose: () => void; onSaved: () => void }) {
  const exercises = useApi<Exercise[]>('/exercises')
  const [name, setName] = useState(plan ? (asNew ? `${plan.name} (nuova)` : plan.name) : 'Scheda di allenamento')
  const [startDate, setStartDate] = useState(asNew ? isoToday() : plan?.startDate ?? isoToday())
  const [weeks, setWeeks] = useState(plan?.weeksDuration ?? 8)
  const [notes, setNotes] = useState(plan?.notes ?? '')
  const [days, setDays] = useState<EditDay[]>(plan?.days.map(d => ({
    key: rowSeq++, name: d.name, exercises: d.exercises.map(x => ({
      key: rowSeq++, exerciseId: x.exercise.id, sets: x.sets, reps: x.reps, restSeconds: x.restSeconds, targetKg: x.targetKg?.toString() ?? '', notes: x.notes ?? '',
    })),
  })) ?? [{ key: rowSeq++, name: 'A', exercises: [] }])
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  const setDay = (key: number, patch: Partial<EditDay>) => setDays(days.map(d => d.key === key ? { ...d, ...patch } : d))
  const setEx = (day: EditDay, key: number, patch: Partial<EditEx>) => setDay(day.key, { exercises: day.exercises.map(x => x.key === key ? { ...x, ...patch } : x) })

  async function save() {
    setBusy(true); setError(null)
    const body = { name, startDate, weeksDuration: weeks, notes: notes || null, days: days.map(d => ({
      name: d.name, exercises: d.exercises.map(x => ({ exerciseId: x.exerciseId, sets: x.sets, reps: x.reps, restSeconds: x.restSeconds,
        targetKg: x.targetKg.trim() === '' ? null : Number(x.targetKg.replace(',', '.')), notes: x.notes || null })),
    })) }
    try {
      if (asNew || !plan) await api(`/clients/${clientId}/workout-plans`, { method: 'POST', body })
      else await api(`/clients/${clientId}/workout-plans/${plan.id}`, { method: 'PUT', body })
      onSaved()
    } catch (e) { setError((e as Error).message) } finally { setBusy(false) }
  }

  return (
    <Modal title={asNew ? 'Nuova scheda' : 'Modifica scheda'} onClose={onClose} wide>
      <div className="form">
        <div className="row">
          <label className="grow">Nome<input value={name} maxLength={120} onChange={e => setName(e.target.value)} /></label>
          <label>Dal<input type="date" value={startDate} onChange={e => setStartDate(e.target.value)} /></label>
          <label>Settimane<input type="number" min={1} max={52} value={weeks} onChange={e => setWeeks(Number(e.target.value))} /></label>
        </div>
        {days.map((d, di) => (
          <fieldset key={d.key} className="edit-day">
            <legend>
              <input value={d.name} maxLength={80} onChange={e => setDay(d.key, { name: e.target.value })} aria-label={`Nome del giorno ${di + 1}`} />
              {days.length > 1 && <button type="button" className="link danger" onClick={() => setDays(days.filter(x => x.key !== d.key))}>Togli giorno</button>}
            </legend>
            {d.exercises.map(x => (
              <div key={x.key} className="edit-ex">
                <select value={x.exerciseId} onChange={e => setEx(d, x.key, { exerciseId: Number(e.target.value) })} aria-label="Esercizio">
                  {exercises.data?.map(e => <option key={e.id} value={e.id}>{e.name}</option>)}
                </select>
                <label className="inline"><input type="number" min={1} max={10} value={x.sets} onChange={e => setEx(d, x.key, { sets: Number(e.target.value) })} /> serie</label>
                <label className="inline"><input value={x.reps} maxLength={20} onChange={e => setEx(d, x.key, { reps: e.target.value })} className="w-sm" /> rip.</label>
                <label className="inline"><input inputMode="decimal" value={x.targetKg} onChange={e => setEx(d, x.key, { targetKg: e.target.value })} className="w-sm" /> kg</label>
                <label className="inline"><input type="number" min={0} max={600} step={15} value={x.restSeconds} onChange={e => setEx(d, x.key, { restSeconds: Number(e.target.value) })} /> s</label>
                <button type="button" className="icon-btn" aria-label="Togli esercizio" onClick={() => setDay(d.key, { exercises: d.exercises.filter(y => y.key !== x.key) })}>×</button>
              </div>
            ))}
            <button type="button" className="btn small ghost" disabled={!exercises.data || d.exercises.length >= 15}
              onClick={() => setDay(d.key, { exercises: [...d.exercises, { key: rowSeq++, exerciseId: exercises.data![0].id, sets: 3, reps: '10', restSeconds: 90, targetKg: '', notes: '' }] })}>
              + Esercizio
            </button>
          </fieldset>
        ))}
        {days.length < 7 && <button type="button" className="btn ghost" onClick={() => setDays([...days, { key: rowSeq++, name: String.fromCharCode(65 + days.length), exercises: [] }])}>+ Giorno</button>}
        <label>Note<textarea rows={2} maxLength={2000} value={notes} onChange={e => setNotes(e.target.value)} /></label>
        <ErrorBox message={error} />
        <div className="form-actions">
          <button type="button" className="btn ghost" onClick={onClose}>Annulla</button>
          <button type="button" className="btn primary" disabled={busy} onClick={save}>{asNew ? 'Crea e rendi attiva' : 'Salva'}</button>
        </div>
      </div>
    </Modal>
  )
}
