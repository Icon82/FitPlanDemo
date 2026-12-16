import { useMemo, useState } from 'react'
import { api } from '../api'
import { Card, ErrorBox, Loading, Modal, useApi } from '../components/ui'
import { categoryLabel, muscleLabel, n0, n1 } from '../labels'
import type { Exercise, Food, FoodCategory, MuscleGroup } from '../types'

export function FoodsPage() {
  const [q, setQ] = useState('')
  const [cat, setCat] = useState<FoodCategory | ''>('')
  const { data, reload } = useApi<Food[]>(`/foods?${new URLSearchParams({ ...(q ? { q } : {}), ...(cat ? { category: cat } : {}) })}`)
  const [adding, setAdding] = useState(false)
  return (
    <div className="stack">
      <div className="page-head">
        <div><h1>Banca dati alimenti</h1><p className="muted">Valori per 100 g. Gli alimenti dello studio sono visibili solo ai tuoi clienti.</p></div>
        <button className="btn primary" onClick={() => setAdding(true)}>+ Alimento dello studio</button>
      </div>
      <Card>
        <div className="filters">
          <input type="search" placeholder="Cerca…" value={q} onChange={e => setQ(e.target.value)} aria-label="Cerca alimento" />
          <select value={cat} onChange={e => setCat(e.target.value as FoodCategory | '')} aria-label="Categoria">
            <option value="">Tutte le categorie</option>
            {Object.entries(categoryLabel).map(([k, v]) => <option key={k} value={k}>{v}</option>)}
          </select>
        </div>
        {!data ? <Loading /> : (
          <div className="table-wrap">
            <table>
              <thead><tr><th>Alimento</th><th>Categoria</th><th className="num">Kcal</th><th className="num">Proteine</th><th className="num">Carboidrati</th><th className="num">Grassi</th><th className="num">Fibre</th></tr></thead>
              <tbody>
                {data.map(f => (
                  <tr key={f.id}>
                    <td>{f.name}{f.isCustom && <span className="tag">dello studio</span>}</td>
                    <td className="muted">{categoryLabel[f.category]}</td>
                    <td className="num">{n0(f.kcal)}</td><td className="num">{n1(f.protein)} g</td><td className="num">{n1(f.carbs)} g</td>
                    <td className="num">{n1(f.fat)} g</td><td className="num">{n1(f.fiber)} g</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </Card>
      {adding && <NewFoodModal onClose={() => setAdding(false)} onSaved={() => { setAdding(false); reload() }} />}
    </div>
  )
}

function NewFoodModal({ onClose, onSaved }: { onClose: () => void; onSaved: () => void }) {
  const [f, setF] = useState({ name: '', category: 'Other' as FoodCategory, kcal: '', protein: '', carbs: '', fat: '', fiber: '0' })
  const [error, setError] = useState<string | null>(null)
  const set = (k: keyof typeof f) => (e: React.ChangeEvent<HTMLInputElement | HTMLSelectElement>) => setF({ ...f, [k]: e.target.value })
  const n = (s: string) => Number(s.replace(',', '.'))
  const computed = n(f.protein) * 4 + n(f.carbs) * 4 + n(f.fat) * 9
  async function submit(e: React.FormEvent) {
    e.preventDefault()
    try {
      await api('/foods', { method: 'POST', body: { name: f.name, category: f.category, kcal: n(f.kcal), protein: n(f.protein), carbs: n(f.carbs), fat: n(f.fat), fiber: n(f.fiber) } })
      onSaved()
    } catch (err) { setError((err as Error).message) }
  }
  return (
    <Modal title="Nuovo alimento dello studio" onClose={onClose}>
      <form className="form" onSubmit={submit}>
        <div className="row">
          <label className="grow">Nome<input value={f.name} onChange={set('name')} required maxLength={120} /></label>
          <label>Categoria<select value={f.category} onChange={set('category')}>{Object.entries(categoryLabel).map(([k, v]) => <option key={k} value={k}>{v}</option>)}</select></label>
        </div>
        <div className="row">
          <label>Kcal<input inputMode="decimal" value={f.kcal} onChange={set('kcal')} required /></label>
          <label>Proteine (g)<input inputMode="decimal" value={f.protein} onChange={set('protein')} required /></label>
          <label>Carboidrati (g)<input inputMode="decimal" value={f.carbs} onChange={set('carbs')} required /></label>
          <label>Grassi (g)<input inputMode="decimal" value={f.fat} onChange={set('fat')} required /></label>
          <label>Fibre (g)<input inputMode="decimal" value={f.fiber} onChange={set('fiber')} /></label>
        </div>
        {computed > 0 && f.kcal && Math.abs(computed - n(f.kcal)) > n(f.kcal) * 0.15 && (
          <p className="note">Dai macronutrienti risultano circa {n0(computed)} kcal: controlla i valori.</p>
        )}
        <ErrorBox message={error} />
        <div className="form-actions"><button className="btn primary">Salva</button></div>
      </form>
    </Modal>
  )
}

export function ExercisesPage() {
  const { data, reload } = useApi<Exercise[]>('/exercises')
  const [adding, setAdding] = useState(false)
  const groups = useMemo(() => Object.entries(Object.groupBy(data ?? [], e => e.muscleGroup)) as [MuscleGroup, Exercise[]][], [data])
  return (
    <div className="stack">
      <div className="page-head">
        <div><h1>Esercizi</h1><p className="muted">La libreria da cui si compongono le schede.</p></div>
        <button className="btn primary" onClick={() => setAdding(true)}>+ Esercizio dello studio</button>
      </div>
      {!data ? <Loading /> : (
        <div className="grid-3">
          {groups.map(([g, list]) => (
            <Card key={g} title={muscleLabel[g]}>
              <ul className="list compact">
                {list.map(e => <li key={e.id}><span>{e.name}{e.isCustom && <span className="tag">dello studio</span>}</span><span className="muted small">{e.equipment}</span></li>)}
              </ul>
            </Card>
          ))}
        </div>
      )}
      {adding && <NewExerciseModal onClose={() => setAdding(false)} onSaved={() => { setAdding(false); reload() }} />}
    </div>
  )
}

function NewExerciseModal({ onClose, onSaved }: { onClose: () => void; onSaved: () => void }) {
  const [name, setName] = useState('')
  const [group, setGroup] = useState<MuscleGroup>('FullBody')
  const [equipment, setEquipment] = useState('Corpo libero')
  const [error, setError] = useState<string | null>(null)
  async function submit(e: React.FormEvent) {
    e.preventDefault()
    try { await api('/exercises', { method: 'POST', body: { name, muscleGroup: group, equipment } }); onSaved() } catch (err) { setError((err as Error).message) }
  }
  return (
    <Modal title="Nuovo esercizio" onClose={onClose}>
      <form className="form" onSubmit={submit}>
        <label>Nome<input value={name} onChange={e => setName(e.target.value)} required maxLength={120} /></label>
        <div className="row">
          <label>Gruppo muscolare<select value={group} onChange={e => setGroup(e.target.value as MuscleGroup)}>{Object.entries(muscleLabel).map(([k, v]) => <option key={k} value={k}>{v}</option>)}</select></label>
          <label className="grow">Attrezzatura<input value={equipment} onChange={e => setEquipment(e.target.value)} required maxLength={60} /></label>
        </div>
        <ErrorBox message={error} />
        <div className="form-actions"><button className="btn primary">Salva</button></div>
      </form>
    </Modal>
  )
}
