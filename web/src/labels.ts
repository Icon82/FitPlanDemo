import type { ActivityLevel, FoodCategory, Goal, MealType, MuscleGroup, Sex } from './types'

export const goalLabel: Record<Goal, string> = { LoseWeight: 'Dimagrimento', Maintain: 'Mantenimento', GainMuscle: 'Aumento massa muscolare' }
export const sexLabel: Record<Sex, string> = { Female: 'Donna', Male: 'Uomo' }
export const activityLabel: Record<ActivityLevel, string> = {
  Sedentary: 'Sedentario', Light: 'Leggero (1-2 allenamenti)', Moderate: 'Moderato (3-4 allenamenti)',
  Active: 'Attivo (5-6 allenamenti)', VeryActive: 'Molto attivo (lavoro fisico o doppi allenamenti)',
}
export const mealLabel: Record<MealType, string> = {
  Breakfast: 'Colazione', MorningSnack: 'Spuntino', Lunch: 'Pranzo', AfternoonSnack: 'Merenda', Dinner: 'Cena',
}
export const meals: MealType[] = ['Breakfast', 'MorningSnack', 'Lunch', 'AfternoonSnack', 'Dinner']
export const categoryLabel: Record<FoodCategory, string> = {
  Grains: 'Cereali e tuberi', Protein: 'Carne, pesce e uova', Dairy: 'Latte e derivati', Legumes: 'Legumi',
  Vegetables: 'Verdura', Fruit: 'Frutta', Fats: 'Grassi e frutta secca', Other: 'Altro',
}
export const muscleLabel: Record<MuscleGroup, string> = {
  Chest: 'Petto', Back: 'Dorso', Legs: 'Gambe', Glutes: 'Glutei', Shoulders: 'Spalle', Arms: 'Braccia',
  Core: 'Core', FullBody: 'Total body', Cardio: 'Cardio',
}

const nf1 = new Intl.NumberFormat('it-IT', { maximumFractionDigits: 1 })
const nf0 = new Intl.NumberFormat('it-IT', { maximumFractionDigits: 0 })
export const n1 = (v: number) => nf1.format(v)
export const n0 = (v: number) => nf0.format(v)
export const signed = (v: number, unit: string) => `${v > 0 ? '+' : v < 0 ? '−' : '±'}${n1(Math.abs(v))} ${unit}`

export function parseDate(iso: string) {
  const [y, m, d] = iso.split('-').map(Number)
  return new Date(y, m - 1, d)
}
export const fmtDate = (iso: string) => parseDate(iso).toLocaleDateString('it-IT', { day: 'numeric', month: 'short' })
export const fmtDateLong = (iso: string) => parseDate(iso).toLocaleDateString('it-IT', { weekday: 'long', day: 'numeric', month: 'long' })
export const fmtDateFull = (iso: string) => parseDate(iso).toLocaleDateString('it-IT', { day: 'numeric', month: 'long', year: 'numeric' })

export function isoToday() {
  const d = new Date()
  return toIso(d)
}
export function toIso(d: Date) {
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`
}
export function addDays(iso: string, days: number) {
  const d = parseDate(iso)
  d.setDate(d.getDate() + days)
  return toIso(d)
}
export function daysAgo(iso: string) {
  return Math.round((parseDate(isoToday()).getTime() - parseDate(iso).getTime()) / 86400000)
}
export function relativeDay(iso: string) {
  const n = daysAgo(iso)
  if (n === 0) return 'oggi'
  if (n === 1) return 'ieri'
  return `${n} giorni fa`
}
