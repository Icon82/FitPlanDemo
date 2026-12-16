import { useState } from 'react'
import { Card, ErrorBox, Loading, Stat, useApi } from '../components/ui'
import { activityLabel, fmtDateFull, goalLabel, n0, n1, sexLabel, signed } from '../labels'
import type { ClientDetail, Me, Overview } from '../types'
import { ActivityFeed, EditClientModal } from './Dashboard'
import { FoodDiary, MealPlanSection, NutritionTrendCard } from './Nutrition'
import { ProgressSection } from './Progress'
import { WorkoutPlanSection } from './Training'

export type ClientTab = 'panoramica' | 'alimentazione' | 'diario' | 'allenamento' | 'progressi'

/** Scheda del cliente vista dal professionista: stesse sezioni che vede il cliente, più profilo e modifica dei piani. */
export function ClientPage({ id, tab }: { id: number; tab: ClientTab }) {
  const { data: client, error, setData } = useApi<ClientDetail>(`/clients/${id}`)
  const [editing, setEditing] = useState(false)
  if (!client) return error ? <ErrorBox message={error} /> : <Loading />
  const tabs: [ClientTab, string][] = [['panoramica', 'Panoramica'], ['alimentazione', 'Piano alimentare'], ['diario', 'Diario'], ['allenamento', 'Allenamento'], ['progressi', 'Misure e progressi']]
  return (
    <div className="stack">
      <a href="#/" className="back">‹ Tutti i clienti</a>
      <div className="page-head">
        <div>
          <h1>{client.fullName}</h1>
          <p className="muted">{goalLabel[client.goal]} · {client.age} anni · {client.heightCm} cm · in carico dal {fmtDateFull(client.startDate)}</p>
        </div>
        <button className="btn" onClick={() => setEditing(true)}>Modifica profilo</button>
      </div>
      <nav className="tabs" aria-label="Sezioni del cliente">
        {tabs.map(([t, label]) => <a key={t} href={`#/clienti/${id}/${t}`} className={tab === t ? 'on' : ''} aria-current={tab === t ? 'page' : undefined}>{label}</a>)}
      </nav>
      {tab === 'panoramica' && <OverviewPanel client={client} professional />}
      {tab === 'alimentazione' && <><MealPlanSection client={client} canEdit /><NutritionTrendCard clientId={id} /></>}
      {tab === 'diario' && <FoodDiary clientId={id} canCopy={false} />}
      {tab === 'allenamento' && <WorkoutPlanSection client={client} canEdit />}
      {tab === 'progressi' && <ProgressSection client={client} />}
      {editing && <EditClientModal client={client} onClose={() => setEditing(false)} onSaved={c => { setData(c); setEditing(false) }} />}
    </div>
  )
}

export function OverviewPanel({ client, professional, children }: { client: ClientDetail; professional?: boolean; children?: React.ReactNode }) {
  const { data: o } = useApi<Overview>(`/clients/${client.id}/overview`)
  const est = client.estimate
  if (!o) return <Loading />
  return (
    <div className="stack">
      <div className="stats">
        <Stat label="Peso attuale" value={o.latest ? `${n1(o.latest.weightKg)} kg` : '—'}
          hint={o.weightChangeKg !== null ? `${signed(o.weightChangeKg, 'kg')} dall'inizio` : undefined}
          tone={o.weightChangeKg !== null && (client.goal === 'LoseWeight' ? o.weightChangeKg < 0 : client.goal === 'GainMuscle' ? o.weightChangeKg > 0 : Math.abs(o.weightChangeKg) < 1.5) ? 'good' : undefined} />
        <Stat label="Circonferenza vita" value={o.latest?.waistCm ? `${n1(o.latest.waistCm)} cm` : '—'}
          hint={o.waistChangeCm !== null ? `${signed(o.waistChangeCm, 'cm')} dall'inizio` : undefined} />
        <Stat label="Allenamenti ultimi 7 giorni" value={o.plannedSessionsPerWeek ? `${o.sessionsLast7Days} di ${o.plannedSessionsPerWeek}` : o.sessionsLast7Days}
          hint={`${o.sessionsLast28Days} nelle ultime 4 settimane`} tone={o.plannedSessionsPerWeek && o.sessionsLast7Days >= o.plannedSessionsPerWeek ? 'good' : undefined} />
        <Stat label="Diario alimentare" value={`${o.loggedDaysLast7Days} giorni su 7`}
          hint={o.avgKcalLast7Days ? `media ${n0(o.avgKcalLast7Days)} kcal${o.targets ? ` su ${n0(o.targets.kcal)}` : ''}` : undefined} />
      </div>
      {children}
      <div className="grid-2">
        <Card title="Fabbisogno stimato">
          {est ? (
            <>
              <dl className="facts">
                <dt>Metabolismo basale</dt><dd>{n0(est.bmr)} kcal</dd>
                <dt>Con l'attività quotidiana (× {est.activityFactor.toLocaleString('it-IT')})</dt><dd>{n0(est.tdee)} kcal</dd>
                <dt>Obiettivo per {goalLabel[client.goal].toLowerCase()}</dt><dd><strong>{n0(est.targetKcal)} kcal</strong></dd>
                <dt>Ripartizione suggerita</dt><dd>P {est.proteinG} g · C {est.carbsG} g · G {est.fatG} g</dd>
                <dt>BMI</dt><dd>{n1(est.bmi)}</dd>
              </dl>
              <p className="muted small">{est.method}, peso del {fmtDateFull(client.latestMeasurement!.date)}. Nei giorni di allenamento si aggiunge il dispendio della seduta. È una stima di partenza: {professional ? 'il piano può discostarsene.' : 'il tuo piano è deciso dal professionista.'}</p>
            </>
          ) : <p className="muted">Serve almeno una misura del peso.</p>}
        </Card>
        <Card title="Profilo">
          <dl className="facts">
            <dt>Sesso</dt><dd>{sexLabel[client.sex]}</dd>
            <dt>Attività</dt><dd>{activityLabel[client.activityLevel]}</dd>
            {client.targetWeightKg && <><dt>Peso obiettivo</dt><dd>{n1(client.targetWeightKg)} kg</dd></>}
            <dt>Piano alimentare</dt><dd>{o.activeMealPlan ?? '—'}</dd>
            <dt>Scheda</dt><dd>{o.activeWorkoutPlan ?? '—'}</dd>
            <dt>Professionista</dt><dd>{client.professional.fullName}{client.professional.title && <span className="muted small"> · {client.professional.title}</span>}</dd>
          </dl>
          {professional && client.notes && <p className="note">{client.notes}</p>}
        </Card>
      </div>
      <Card title="Ultime registrazioni"><ActivityFeed items={o.recentActivity} /></Card>
    </div>
  )
}

export type ClientArea = 'oggi' | 'alimentazione' | 'allenamento' | 'progressi'

/** Area del cliente: vede i propri piani (senza poterli modificare) e registra pasti, allenamenti e misure. */
export function ClientHome({ me, area }: { me: Me; area: ClientArea }) {
  const { data: client, error } = useApi<ClientDetail>(`/clients/${me.clientId}`)
  if (!client) return error ? <ErrorBox message={error} /> : <Loading />
  return (
    <div className="stack">
      {area === 'oggi' && (
        <>
          <div className="page-head"><div><h1>Ciao {client.fullName.split(' ')[0]}</h1><p className="muted">Il tuo percorso con {client.professional.fullName}.</p></div></div>
          <OverviewPanel client={client}>
            <FoodDiary clientId={client.id} />
          </OverviewPanel>
        </>
      )}
      {area === 'alimentazione' && <><MealPlanSection client={client} canEdit={false} /><NutritionTrendCard clientId={client.id} /></>}
      {area === 'allenamento' && <WorkoutPlanSection client={client} canEdit={false} />}
      {area === 'progressi' && <ProgressSection client={client} />}
    </div>
  )
}
