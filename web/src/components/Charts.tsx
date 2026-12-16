import { useEffect, useId, useRef, useState, type ReactNode } from 'react'
import { fmtDate, n0, n1, parseDate } from '../labels'

// Grafici SVG senza librerie: assi discreti, linee di 2px, riferimenti tratteggiati, tooltip al passaggio del mouse.
// I colori delle serie sono variabili CSS (--series-1, --series-2) definite in styles.css.

export interface Series { name: string; color: string; points: { date: string; value: number }[] }
interface Reference { label: string; value: number }

const H = 220

/** Larghezza reale del contenitore: il grafico si ridisegna a quella misura, così i testi restano a 11px. */
function useWidth() {
  const ref = useRef<HTMLDivElement>(null)
  const [w, setW] = useState(640)
  useEffect(() => {
    if (!ref.current) return
    const ro = new ResizeObserver(([e]) => setW(Math.max(280, Math.round(e.contentRect.width))))
    ro.observe(ref.current)
    return () => ro.disconnect()
  }, [])
  return [ref, w] as const
}
const PAD = { top: 16, right: 16, bottom: 28, left: 44 }

function niceTicks(min: number, max: number, count = 4) {
  const span = max - min || 1
  const step0 = span / count
  const mag = 10 ** Math.floor(Math.log10(step0))
  const step = [1, 2, 2.5, 5, 10].map(m => m * mag).find(s => span / s <= count) ?? mag * 10
  const lo = Math.floor(min / step) * step
  const hi = Math.ceil(max / step) * step
  const ticks: number[] = []
  for (let v = lo; v <= hi + step / 2; v += step) ticks.push(Math.round(v * 100) / 100)
  return ticks
}

function Tooltip({ x, y, children }: { x: number; y: number; children: ReactNode }) {
  const left = Math.min(Math.max(x, 12), 88)
  return (
    <div className="chart-tip" style={{ left: `${left}%`, top: y }}>
      {children}
    </div>
  )
}

export function LineChart({ series, unit, reference, height = H, decimals = 1, label }: {
  series: Series[]; unit: string; reference?: Reference; height?: number; decimals?: number; label: string
}) {
  const ref = useRef<SVGSVGElement>(null)
  const [boxRef, W] = useWidth()
  const titleId = useId()
  const [hover, setHover] = useState<number | null>(null)
  const dates = [...new Set(series.flatMap(s => s.points.map(p => p.date)))].sort()
  if (dates.length < 2) return <div ref={boxRef}><p className="muted small">Servono almeno due rilevazioni per il grafico.</p></div>

  const values = series.flatMap(s => s.points.map(p => p.value)).concat(reference ? [reference.value] : [])
  const pad = (Math.max(...values) - Math.min(...values)) * 0.1 || 1
  const ticks = niceTicks(Math.min(...values) - pad, Math.max(...values) + pad)
  const yMin = ticks[0], yMax = ticks[ticks.length - 1]
  const t0 = parseDate(dates[0]).getTime(), t1 = parseDate(dates[dates.length - 1]).getTime()
  const x = (d: string) => PAD.left + ((parseDate(d).getTime() - t0) / (t1 - t0)) * (W - PAD.left - PAD.right)
  const y = (v: number) => PAD.top + (1 - (v - yMin) / (yMax - yMin)) * (height - PAD.top - PAD.bottom)
  const fmt = (v: number) => (decimals === 0 ? n0(v) : n1(v))
  const xTicks = (W < 420 ? [0, dates.length - 1] : [0, Math.floor((dates.length - 1) / 2), dates.length - 1]).map(i => dates[i])

  function onMove(e: React.MouseEvent) {
    const r = ref.current!.getBoundingClientRect()
    const px = ((e.clientX - r.left) / r.width) * W
    let best = 0
    dates.forEach((d, i) => { if (Math.abs(x(d) - px) < Math.abs(x(dates[best]) - px)) best = i })
    setHover(best)
  }

  const hd = hover !== null ? dates[hover] : null
  return (
    <figure className="chart" aria-labelledby={titleId}>
      <figcaption id={titleId} className="sr-only">{label}</figcaption>
      {series.length > 1 && (
        <div className="legend">
          {series.map(s => <span key={s.name}><i style={{ background: s.color }} />{s.name}</span>)}
        </div>
      )}
      <div className="chart-box" ref={boxRef}>
        <svg ref={ref} viewBox={`0 0 ${W} ${height}`} role="img" aria-label={label}
          onMouseMove={onMove} onMouseLeave={() => setHover(null)}>
          {ticks.map(t => (
            <g key={t}>
              <line x1={PAD.left} x2={W - PAD.right} y1={y(t)} y2={y(t)} className="grid" />
              <text x={PAD.left - 8} y={y(t)} className="axis" textAnchor="end" dominantBaseline="middle">{fmt(t)}</text>
            </g>
          ))}
          {xTicks.map((d, i) => (
            <text key={d + i} x={x(d)} y={height - 8} className="axis" textAnchor={i === 0 ? 'start' : i === xTicks.length - 1 ? 'end' : 'middle'}>{fmtDate(d)}</text>
          ))}
          {reference && (
            <g>
              <line x1={PAD.left} x2={W - PAD.right} y1={y(reference.value)} y2={y(reference.value)} className="ref-line" />
              <text x={W - PAD.right} y={y(reference.value) - 6} className="ref-label" textAnchor="end">{reference.label} {fmt(reference.value)} {unit}</text>
            </g>
          )}
          {hd && <line x1={x(hd)} x2={x(hd)} y1={PAD.top} y2={height - PAD.bottom} className="crosshair" />}
          {series.map(s => (
            <g key={s.name}>
              <polyline fill="none" stroke={s.color} strokeWidth={2} strokeLinejoin="round" strokeLinecap="round"
                points={s.points.map(p => `${x(p.date)},${y(p.value)}`).join(' ')} />
              {(() => {
                const last = s.points[s.points.length - 1]
                return <circle cx={x(last.date)} cy={y(last.value)} r={4} fill={s.color} className="dot" />
              })()}
              {hd && s.points.filter(p => p.date === hd).map(p => (
                <circle key={p.date} cx={x(p.date)} cy={y(p.value)} r={5} fill={s.color} className="dot" />
              ))}
            </g>
          ))}
        </svg>
        {hd && (
          <Tooltip x={(x(hd) / W) * 100} y={8}>
            <strong>{fmtDate(hd)}</strong>
            {series.map(s => {
              const p = s.points.find(p => p.date === hd)
              return p && <span key={s.name}><i style={{ background: s.color }} />{series.length > 1 ? `${s.name}: ` : ''}{fmt(p.value)} {unit}</span>
            })}
          </Tooltip>
        )}
      </div>
    </figure>
  )
}

/** Calorie per giorno con l'obiettivo del giorno (più alto nei giorni di allenamento) come tacca tratteggiata. */
export function KcalBars({ days, label }: {
  days: { date: string; kcal: number; targetKcal: number | null; workoutKcal: number; entries: number }[]; label: string
}) {
  const [hover, setHover] = useState<number | null>(null)
  const [boxRef, W] = useWidth()
  const height = 200
  const max = Math.max(...days.map(d => Math.max(d.kcal, d.targetKcal ?? 0)), 1000)
  const ticks = niceTicks(0, max * 1.05)
  const yMax = ticks[ticks.length - 1]
  const band = (W - PAD.left - PAD.right) / days.length
  const bw = Math.min(24, band - 6)
  const y = (v: number) => PAD.top + (1 - v / yMax) * (height - PAD.top - PAD.bottom)
  const base = y(0)
  const hd = hover !== null ? days[hover] : null
  return (
    <figure className="chart">
      <div className="legend">
        <span><i style={{ background: 'var(--series-1)' }} />Calorie assunte</span>
        <span><i className="dash" />Obiettivo del giorno</span>
      </div>
      <div className="chart-box" ref={boxRef}>
        <svg viewBox={`0 0 ${W} ${height}`} role="img" aria-label={label} onMouseLeave={() => setHover(null)}>
          {ticks.map(t => (
            <g key={t}>
              <line x1={PAD.left} x2={W - PAD.right} y1={y(t)} y2={y(t)} className="grid" />
              <text x={PAD.left - 8} y={y(t)} className="axis" textAnchor="end" dominantBaseline="middle">{n0(t)}</text>
            </g>
          ))}
          {days.map((d, i) => {
            const cx = PAD.left + band * i + band / 2
            const top = y(d.kcal)
            const h = base - top
            const r = Math.min(4, h / 2)
            return (
              <g key={d.date} onMouseEnter={() => setHover(i)}>
                <rect x={cx - band / 2} y={PAD.top} width={band} height={base - PAD.top} fill="transparent" />
                {h > 0 && (
                  <path fill="var(--series-1)" opacity={hover === null || hover === i ? 1 : 0.55}
                    d={`M${cx - bw / 2},${base} V${top + r} Q${cx - bw / 2},${top} ${cx - bw / 2 + r},${top} H${cx + bw / 2 - r} Q${cx + bw / 2},${top} ${cx + bw / 2},${top + r} V${base} Z`} />
                )}
                {d.targetKcal !== null && (
                  <line x1={cx - band / 2 + 2} x2={cx + band / 2 - 2} y1={y(d.targetKcal)} y2={y(d.targetKcal)} className="ref-line" />
                )}
                {(i % Math.ceil(days.length / Math.max(2, Math.floor(W / 90))) === 0) && (
                  <text x={cx} y={height - 8} className="axis" textAnchor="middle">{fmtDate(d.date)}</text>
                )}
              </g>
            )
          })}
          <line x1={PAD.left} x2={W - PAD.right} y1={base} y2={base} className="baseline" />
        </svg>
        {hd && (
          <Tooltip x={((PAD.left + band * hover! + band / 2) / W) * 100} y={8}>
            <strong>{fmtDate(hd.date)}</strong>
            <span>{hd.entries === 0 ? 'Diario non compilato' : `${n0(hd.kcal)} kcal assunte`}</span>
            {hd.targetKcal !== null && <span>Obiettivo {n0(hd.targetKcal)} kcal{hd.workoutKcal > 0 ? ` (+${n0(hd.workoutKcal)} allenamento)` : ''}</span>}
          </Tooltip>
        )}
      </div>
    </figure>
  )
}

/** Barra di avanzamento di un macronutriente rispetto all'obiettivo. */
export function MacroMeter({ label, value, target, unit = 'g' }: { label: string; value: number; target: number; unit?: string }) {
  const pct = target > 0 ? value / target : 0
  const state = pct > 1.1 ? 'over' : pct >= 0.9 ? 'ok' : ''
  return (
    <div className={`meter ${state}`}>
      <div className="meter-head">
        <span>{label}</span>
        <span><strong>{n0(value)}</strong> / {n0(target)} {unit}</span>
      </div>
      <div className="meter-track"><div className="meter-fill" style={{ width: `${Math.min(pct, 1) * 100}%` }} /></div>
    </div>
  )
}
