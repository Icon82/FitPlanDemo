import { useCallback, useEffect, useState, type ReactNode } from 'react'
import { api } from '../api'
import { categoryLabel, n0 } from '../labels'
import type { Food } from '../types'

/** Carica dati dall'API e li ricarica quando cambiano le dipendenze o si chiama reload(). */
export function useApi<T>(path: string | null) {
  const [data, setData] = useState<T | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [loading, setLoading] = useState(true)
  const [tick, setTick] = useState(0)
  useEffect(() => {
    if (!path) return
    let alive = true
    setLoading(true)
    api<T>(path)
      .then(d => { if (alive) { setData(d ?? null); setError(null) } })
      .catch(e => { if (alive) setError(e.message) })
      .finally(() => { if (alive) setLoading(false) })
    return () => { alive = false }
  }, [path, tick])
  const reload = useCallback(() => setTick(t => t + 1), [])
  return { data, error, loading, reload, setData }
}

export function Card({ title, actions, children, className = '' }: { title?: ReactNode; actions?: ReactNode; children: ReactNode; className?: string }) {
  return (
    <section className={`card ${className}`}>
      {(title || actions) && (
        <header className="card-head">
          {title && <h2>{title}</h2>}
          {actions && <div className="card-actions">{actions}</div>}
        </header>
      )}
      {children}
    </section>
  )
}

export function Stat({ label, value, hint, tone }: { label: string; value: ReactNode; hint?: ReactNode; tone?: 'good' | 'warn' }) {
  return (
    <div className={`stat ${tone ?? ''}`}>
      <span className="stat-label">{label}</span>
      <span className="stat-value">{value}</span>
      {hint && <span className="stat-hint">{hint}</span>}
    </div>
  )
}

export function Loading() {
  return <div className="loading" role="status">Caricamento…</div>
}

export function ErrorBox({ message }: { message: string | null }) {
  return message ? <div className="error" role="alert">{message}</div> : null
}

export function Empty({ children }: { children: ReactNode }) {
  return <div className="empty">{children}</div>
}

export function Modal({ title, onClose, children, wide }: { title: string; onClose: () => void; children: ReactNode; wide?: boolean }) {
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => { if (e.key === 'Escape') onClose() }
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  }, [onClose])
  return (
    <div className="modal-backdrop" onMouseDown={e => { if (e.target === e.currentTarget) onClose() }}>
      <div className={`modal ${wide ? 'wide' : ''}`} role="dialog" aria-modal="true" aria-label={title}>
        <header className="modal-head">
          <h2>{title}</h2>
          <button className="icon-btn" onClick={onClose} aria-label="Chiudi">×</button>
        </header>
        {children}
      </div>
    </div>
  )
}

/** Ricerca nella banca dati alimenti: mostra i valori per 100 g per scegliere con cognizione. */
export function FoodSearch({ onPick, autoFocus }: { onPick: (f: Food) => void; autoFocus?: boolean }) {
  const [q, setQ] = useState('')
  const [debounced, setDebounced] = useState('')
  useEffect(() => {
    const t = setTimeout(() => setDebounced(q), 200)
    return () => clearTimeout(t)
  }, [q])
  const { data } = useApi<Food[]>(`/foods${debounced ? `?q=${encodeURIComponent(debounced)}` : ''}`)
  return (
    <div className="food-search">
      <input type="search" placeholder="Cerca un alimento (es. riso, yogurt, pollo)…" value={q} onChange={e => setQ(e.target.value)}
        autoFocus={autoFocus} aria-label="Cerca un alimento" />
      <ul className="food-results">
        {(data ?? []).slice(0, 40).map(f => (
          <li key={f.id}>
            <button type="button" onClick={() => onPick(f)}>
              <span className="food-name">{f.name}{f.isCustom && <span className="tag">dello studio</span>}</span>
              <span className="muted small">{categoryLabel[f.category]} · {n0(f.kcal)} kcal · P {f.protein} · C {f.carbs} · G {f.fat} per 100 g</span>
            </button>
          </li>
        ))}
        {data && data.length === 0 && <li className="muted small pad">Nessun alimento trovato</li>}
      </ul>
    </div>
  )
}

export function MacroLine({ kcal, protein, carbs, fat }: { kcal: number; protein: number; carbs: number; fat: number }) {
  return (
    <span className="macro-line">
      <strong>{n0(kcal)} kcal</strong>
      <span>P {n0(protein)} g</span><span>C {n0(carbs)} g</span><span>G {n0(fat)} g</span>
    </span>
  )
}
