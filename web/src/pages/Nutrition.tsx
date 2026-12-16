import { useMemo, useState } from 'react'
import { api } from '../api'
import { KcalBars, MacroMeter } from '../components/Charts'
import { Card, Empty, ErrorBox, FoodSearch, Loading, MacroLine, Modal, useApi } from '../components/ui'
import { addDays, fmtDateFull, fmtDateLong, isoToday, mealLabel, meals, n0 } from '../labels'
import type { ClientDetail, Food, FoodLogDay, MealPlan, MealPlanSummary, MealType, NutritionTrend } from '../types'

// ---------- Piano alimentare ----------

export function MealPlanSection({ client, canEdit }: { client: ClientDetail; canEdit: boolean }) {
  const active = useApi<MealPlan>(`/clients/${client.id}/meal-plans/active`)
  const history = useApi<MealPlanSummary[]>(`/clients/${client.id}/meal-plans`)
  const [editing, setEditing] = useState<{ plan: MealPlan | null; asNew: boolean } | null>(null)
  const [shown, setShown] = useState<MealPlan | null>(null)
  const plan = shown ?? active.data

  async function activate(id: number) {
    try {
      const p = await api<MealPlan>(`/clients/${client.id}/meal-plans/${id}/activate`, { method: 'POST' })
      setShown(null); active.setData(p); history.reload()
    } catch (e) { alert((e as Error).message) }
  }
  async function show(id: number) {
    setShown(id === active.data?.id ? null : await api<MealPlan>(`/clients/${client.id}/meal-plans/${id}`))
  }
  function saved(p: MealPlan) {
    setEditing(null); setShown(null); active.reload(); history.reload()
    if (!p.isActive) setShown(p)
  }

  if (active.loading && !active.data) return <Loading />
  return (
    <div className="stack">
      {plan ? (
        <Card
          title={<>{plan.name} {plan.isActive ? <span className="badge good">attivo</span> : <span className="badge">archiviato</span>}</>}
          actions={canEdit && (
            <>
              <button className="btn ghost" onClick={() => setEditing({ plan, asNew: true })}>Nuova versione</button>
              <button className="btn" onClick={() => setEditing({ plan, asNew: false })}>Modifica</button>
              {!plan.isActive && <button className="btn primary" onClick={() => activate(plan.id)}>Rendi attivo</button>}
            </>
          )}>
          <PlanView plan={plan} />
        </Card>
      ) : (
        <Card title="Piano alimentare">
          <Empty>
            Nessun piano alimentare attivo.
            {canEdit && <> <button className="btn primary" onClick={() => setEditing({ plan: null, asNew: true })}>Crea il primo piano</button></>}
          </Empty>
        </Card>
      )}
      {history.data && history.data.length > 1 && (
        <Card title="Storico dei piani">
          <ul className="list">
            {history.data.map(h => (
              <li key={h.id} className={plan?.id === h.id ? 'selected' : ''}>
                <button className="link" onClick={() => show(h.id)}>{h.name}</button>
                <span className="muted small">dal {fmtDateFull(h.startDate)} · obiettivo {n0(h.targetKcal)} kcal · piano {n0(h.totalKcal)} kcal</span>
                {h.isActive && <span className="badge good">attivo</span>}
              </li>
            ))}
          </ul>
        </Card>
      )}
      {editing && (
        <MealPlanEditor client={client} plan={editing.plan} asNew={editing.asNew} onClose={() => setEditing(null)} onSaved={saved} />
      )}
    </div>
  )
}

function PlanView({ plan }: { plan: MealPlan }) {
  return (
    <>
      <div className="meters">
        <MacroMeter label="Energia" value={plan.totals.kcal} target={plan.targets.kcal} unit="kcal" />
        <MacroMeter label="Proteine" value={plan.totals.protein} target={plan.targets.protein} />
        <MacroMeter label="Carboidrati" value={plan.totals.carbs} target={plan.targets.carbs} />
        <MacroMeter label="Grassi" value={plan.totals.fat} target={plan.targets.fat} />
      </div>
      <div className="meal-grid">
        {meals.map(m => {
          const items = plan.items.filter(i => i.meal === m)
          if (items.length === 0) return null
          const tot = plan.meals.find(x => x.meal === m)!.macros
          return (
            <div key={m} className="meal">
              <h3>{mealLabel[m]} <span className="muted small">{n0(tot.kcal)} kcal</span></h3>
              <ul>
                {items.map(i => (
                  <li key={i.id}><span>{i.food.name}</span><span className="muted">{n0(i.grams)} g</span></li>
                ))}
              </ul>
            </div>
          )
        })}
      </div>
      {plan.notes && <p className="note">{plan.notes}</p>}
    </>
  )
}

interface EditItem { key: number; meal: MealType; food: Food; grams: number }
let keySeq = 1

function MealPlanEditor({ client, plan, asNew, onClose, onSaved }: {
  client: ClientDetail; plan: MealPlan | null; asNew: boolean; onClose: () => void; onSaved: (p: MealPlan) => void
}) {
  const est = client.estimate
  const [name, setName] = useState(plan ? (asNew ? `${plan.name} (nuova versione)` : plan.name) : 'Piano alimentare')
  const [startDate, setStartDate] = useState(asNew ? isoToday() : plan?.startDate ?? isoToday())
  const [targets, setTargets] = useState(plan?.targets ?? {
    kcal: est?.targetKcal ?? 2000, protein: est?.proteinG ?? 120, carbs: est?.carbsG ?? 230, fat: est?.fatG ?? 65,
  })
  const [notes, setNotes] = useState(plan?.notes ?? '')
  const [items, setItems] = useState<EditItem[]>(plan?.items.map(i => ({ key: keySeq++, meal: i.meal, food: i.food, grams: i.grams })) ?? [])
  const [picking, setPicking] = useState<MealType | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  const totals = useMemo(() => items.reduce((a, i) => {
    const k = i.grams / 100
    return { kcal: a.kcal + i.food.kcal * k, protein: a.protein + i.food.protein * k, carbs: a.carbs + i.food.carbs * k, fat: a.fat + i.food.fat * k }
  }, { kcal: 0, protein: 0, carbs: 0, fat: 0 }), [items])

  const setT = (k: keyof typeof targets) => (e: React.ChangeEvent<HTMLInputElement>) => setTargets({ ...targets, [k]: Number(e.target.value) })

  async function save() {
    setBusy(true); setError(null)
    const body = { name, startDate, targetKcal: targets.kcal, targetProtein: targets.protein, targetCarbs: targets.carbs, targetFat: targets.fat,
      notes: notes || null, items: items.map(i => ({ meal: i.meal, foodId: i.food.id, grams: i.grams })) }
    try {
      const p = asNew || !plan
        ? await api<MealPlan>(`/clients/${client.id}/meal-plans`, { method: 'POST', body })
        : await api<MealPlan>(`/clients/${client.id}/meal-plans/${plan.id}`, { method: 'PUT', body })
      onSaved(p)
    } catch (e) { setError((e as Error).message) } finally { setBusy(false) }
  }

  return (
    <Modal title={asNew ? 'Nuovo piano alimentare' : 'Modifica piano alimentare'} onClose={onClose} wide>
      <div className="form">
        <div className="row">
          <label className="grow">Nome<input value={name} maxLength={120} onChange={e => setName(e.target.value)} /></label>
          <label>Dal<input type="date" value={startDate} onChange={e => setStartDate(e.target.value)} /></label>
        </div>
        <fieldset>
          <legend>Obiettivi giornalieri {est && <button type="button" className="link" onClick={() => setTargets({ kcal: est.targetKcal, protein: est.proteinG, carbs: est.carbsG, fat: est.fatG })}>usa la stima ({n0(est.targetKcal)} kcal)</button>}</legend>
          <div className="row">
            <label>Kcal<input type="number" min={800} max={6000} value={targets.kcal} onChange={setT('kcal')} /></label>
            <label>Proteine (g)<input type="number" min={0} max={500} value={targets.protein} onChange={setT('protein')} /></label>
            <label>Carboidrati (g)<input type="number" min={0} max={900} value={targets.carbs} onChange={setT('carbs')} /></label>
            <label>Grassi (g)<input type="number" min={0} max={400} value={targets.fat} onChange={setT('fat')} /></label>
          </div>
          <p className="muted small">Nei giorni con un allenamento registrato l'obiettivo del diario sale in automatico del dispendio stimato della seduta.</p>
        </fieldset>
        <div className="meters sticky-meters">
          <MacroMeter label="Energia" value={totals.kcal} target={targets.kcal} unit="kcal" />
          <MacroMeter label="Proteine" value={totals.protein} target={targets.protein} />
          <MacroMeter label="Carboidrati" value={totals.carbs} target={targets.carbs} />
          <MacroMeter label="Grassi" value={totals.fat} target={targets.fat} />
        </div>
        {meals.map(m => (
          <div key={m} className="edit-meal">
            <div className="edit-meal-head">
              <h3>{mealLabel[m]}</h3>
              <button type="button" className="btn small" onClick={() => setPicking(m)}>+ Alimento</button>
            </div>
            {items.filter(i => i.meal === m).map(i => (
              <div key={i.key} className="edit-item">
                <span className="grow">{i.food.name}</span>
                <span className="muted small">{n0(i.food.kcal * i.grams / 100)} kcal</span>
                <input type="number" min={1} max={2000} value={i.grams} aria-label={`Grammi di ${i.food.name}`}
                  onChange={e => setItems(items.map(x => x.key === i.key ? { ...x, grams: Number(e.target.value) } : x))} />
                <span className="muted small">g</span>
                <button type="button" className="icon-btn" aria-label={`Togli ${i.food.name}`} onClick={() => setItems(items.filter(x => x.key !== i.key))}>×</button>
              </div>
            ))}
          </div>
        ))}
        <label>Note per il cliente<textarea rows={2} maxLength={2000} value={notes} onChange={e => setNotes(e.target.value)} /></label>
        <ErrorBox message={error} />
        <div className="form-actions">
          <button type="button" className="btn ghost" onClick={onClose}>Annulla</button>
          <button type="button" className="btn primary" disabled={busy} onClick={save}>{asNew ? 'Crea e rendi attivo' : 'Salva'}</button>
        </div>
      </div>
      {picking && (
        <Modal title={`Aggiungi a ${mealLabel[picking]}`} onClose={() => setPicking(null)}>
          <FoodSearch autoFocus onPick={f => { setItems([...items, { key: keySeq++, meal: picking, food: f, grams: 100 }]); setPicking(null) }} />
        </Modal>
      )}
    </Modal>
  )
}

// ---------- Diario alimentare ----------

export function FoodDiary({ clientId, canCopy = true }: { clientId: number; canCopy?: boolean }) {
  const [date, setDate] = useState(isoToday())
  const { data, error, loading, reload, setData } = useApi<FoodLogDay>(`/clients/${clientId}/food-log?date=${date}`)
  const plan = useApi<MealPlan>(`/clients/${clientId}/meal-plans/active`)
  const [adding, setAdding] = useState<MealType | null>(null)
  const [busy, setBusy] = useState(false)
  const [msg, setMsg] = useState<string | null>(null)

  async function copy(meal: MealType) {
    setBusy(true); setMsg(null)
    try { setData(await api<FoodLogDay>(`/clients/${clientId}/food-log/copy-meal`, { method: 'POST', body: { date, meal } })) }
    catch (e) { setMsg((e as Error).message) } finally { setBusy(false) }
  }
  async function remove(id: number) {
    try { await api(`/clients/${clientId}/food-log/${id}`, { method: 'DELETE' }); reload() } catch (e) { setMsg((e as Error).message) }
  }

  const isToday = date === isoToday()
  return (
    <Card title="Diario alimentare" actions={
      <div className="day-nav">
        <button className="icon-btn" aria-label="Giorno precedente" onClick={() => setDate(addDays(date, -1))}>‹</button>
        <span>{isToday ? 'Oggi' : fmtDateLong(date)}</span>
        <button className="icon-btn" aria-label="Giorno successivo" disabled={isToday} onClick={() => setDate(addDays(date, 1))}>›</button>
      </div>
    }>
      {loading && !data ? <Loading /> : !data ? <ErrorBox message={error} /> : (
        <>
          {data.targets ? (
            <>
              <div className="meters">
                <MacroMeter label="Energia" value={data.totals.kcal} target={data.targets.kcal} unit="kcal" />
                <MacroMeter label="Proteine" value={data.totals.protein} target={data.targets.protein} />
                <MacroMeter label="Carboidrati" value={data.totals.carbs} target={data.targets.carbs} />
                <MacroMeter label="Grassi" value={data.totals.fat} target={data.targets.fat} />
              </div>
              {data.workoutKcal > 0 && (
                <p className="note training">Giorno di allenamento: obiettivo aumentato di {n0(data.workoutKcal)} kcal (soprattutto carboidrati) per la seduta registrata.</p>
              )}
            </>
          ) : <p className="muted">Totale: <MacroLine {...data.totals} /></p>}
          <ErrorBox message={msg} />
          <div className="diary">
            {meals.map(m => {
              const entries = data.entries.filter(e => e.meal === m)
              const planned = plan.data?.items.some(i => i.meal === m)
              const kcal = entries.reduce((a, e) => a + e.macros.kcal, 0)
              return (
                <div key={m} className="diary-meal">
                  <div className="diary-head">
                    <h3>{mealLabel[m]}</h3>
                    {entries.length > 0 && <span className="muted small">{n0(kcal)} kcal</span>}
                    <span className="grow" />
                    {canCopy && planned && entries.length === 0 && (
                      <button className="btn small ghost" disabled={busy} onClick={() => copy(m)}>Come da piano</button>
                    )}
                    <button className="btn small" onClick={() => setAdding(m)}>+ Aggiungi</button>
                  </div>
                  {entries.length > 0 ? (
                    <ul>
                      {entries.map(e => (
                        <li key={e.id}>
                          <span className="grow">{e.food.name}</span>
                          <span className="muted small">{n0(e.grams)} g · {n0(e.macros.kcal)} kcal</span>
                          <button className="icon-btn" aria-label={`Elimina ${e.food.name}`} onClick={() => remove(e.id)}>×</button>
                        </li>
                      ))}
                    </ul>
                  ) : <p className="muted small">Niente registrato</p>}
                </div>
              )
            })}
          </div>
        </>
      )}
      {adding && <AddFoodModal clientId={clientId} date={date} meal={adding} onClose={() => setAdding(null)} onAdded={() => { setAdding(null); reload() }} />}
    </Card>
  )
}

function AddFoodModal({ clientId, date, meal, onClose, onAdded }: { clientId: number; date: string; meal: MealType; onClose: () => void; onAdded: () => void }) {
  const [food, setFood] = useState<Food | null>(null)
  const [grams, setGrams] = useState(100)
  const [error, setError] = useState<string | null>(null)
  async function add(e: React.FormEvent) {
    e.preventDefault()
    try { await api(`/clients/${clientId}/food-log`, { method: 'POST', body: { date, meal, foodId: food!.id, grams } }); onAdded() }
    catch (err) { setError((err as Error).message) }
  }
  return (
    <Modal title={`${mealLabel[meal]} · ${fmtDateLong(date)}`} onClose={onClose}>
      {!food ? <FoodSearch autoFocus onPick={setFood} /> : (
        <form className="form" onSubmit={add}>
          <p><strong>{food.name}</strong> <button type="button" className="link" onClick={() => setFood(null)}>cambia</button></p>
          <label>Quantità (g)<input type="number" min={1} max={2000} value={grams} onChange={e => setGrams(Number(e.target.value))} autoFocus /></label>
          <p className="muted"><MacroLine kcal={food.kcal * grams / 100} protein={food.protein * grams / 100} carbs={food.carbs * grams / 100} fat={food.fat * grams / 100} /></p>
          <ErrorBox message={error} />
          <div className="form-actions"><button className="btn primary">Aggiungi</button></div>
        </form>
      )}
    </Modal>
  )
}

// ---------- Andamento ----------

export function NutritionTrendCard({ clientId }: { clientId: number }) {
  const [days, setDays] = useState(14)
  const { data } = useApi<NutritionTrend>(`/clients/${clientId}/food-log/trend?days=${days}`)
  const logged = data?.days.filter(d => d.entries > 0) ?? []
  const avg = logged.length ? logged.reduce((a, d) => a + d.kcal, 0) / logged.length : null
  const avgTarget = logged.length && logged[0].targetKcal !== null ? logged.reduce((a, d) => a + (d.targetKcal ?? 0), 0) / logged.length : null
  return (
    <Card title="Calorie giorno per giorno" actions={
      <div className="segmented" role="group" aria-label="Periodo">
        {[14, 30].map(d => <button key={d} className={days === d ? 'on' : ''} onClick={() => setDays(d)}>{d} giorni</button>)}
      </div>
    }>
      {!data ? <Loading /> : (
        <>
          <p className="muted small">
            {logged.length} giorni compilati su {data.days.length}
            {avg !== null && <> · media {n0(avg)} kcal{avgTarget ? ` su un obiettivo medio di ${n0(avgTarget)} kcal` : ''}</>}
          </p>
          <KcalBars days={data.days} label={`Calorie assunte negli ultimi ${days} giorni rispetto all'obiettivo`} />
        </>
      )}
    </Card>
  )
}
