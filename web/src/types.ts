// Tipi delle risposte dell'API (vedi Endpoints/Dtos.cs).
export type Role = 'Professional' | 'Client'
export type Sex = 'Female' | 'Male'
export type ActivityLevel = 'Sedentary' | 'Light' | 'Moderate' | 'Active' | 'VeryActive'
export type Goal = 'LoseWeight' | 'Maintain' | 'GainMuscle'
export type MealType = 'Breakfast' | 'MorningSnack' | 'Lunch' | 'AfternoonSnack' | 'Dinner'
export type FoodCategory = 'Grains' | 'Protein' | 'Dairy' | 'Legumes' | 'Vegetables' | 'Fruit' | 'Fats' | 'Other'
export type MuscleGroup = 'Chest' | 'Back' | 'Legs' | 'Glutes' | 'Shoulders' | 'Arms' | 'Core' | 'FullBody' | 'Cardio'

export interface Me { id: number; email: string; fullName: string; role: Role; title: string | null; clientId: number | null }
export interface LoginResponse { token: string; expiresAt: string; user: Me }

export interface Macros { kcal: number; protein: number; carbs: number; fat: number; fiber: number }
export interface Targets { kcal: number; protein: number; carbs: number; fat: number }

export interface Activity { date: string; clientId: number; clientName: string; kind: 'workout' | 'measurement' | 'food'; text: string }

export interface ClientListItem {
  id: number; fullName: string; email: string; goal: Goal; age: number; startDate: string
  currentWeightKg: number | null; weightChangeKg: number | null; targetWeightKg: number | null; lastActivity: string | null
  sessionsLast7Days: number; plannedSessionsPerWeek: number; loggedDaysLast7Days: number
  avgKcalLast7Days: number | null; targetKcal: number | null; alerts: string[]
}
export interface Dashboard { clients: number; activeLast7Days: number; sessionsLast7Days: number; needAttention: number; clientList: ClientListItem[]; recentActivity: Activity[] }

export interface Measurement {
  id: number; date: string; weightKg: number; waistCm: number | null; hipCm: number | null; chestCm: number | null
  armCm: number | null; bodyFatPct: number | null; notes: string | null; bmi: number
}
export interface EnergyEstimate {
  age: number; weightKg: number; bmr: number; activityFactor: number; tdee: number; targetKcal: number
  proteinG: number; carbsG: number; fatG: number; bmi: number; method: string
}
export interface ClientDetail {
  id: number; fullName: string; email: string; sex: Sex; birthDate: string; age: number; heightCm: number
  activityLevel: ActivityLevel; goal: Goal; targetWeightKg: number | null; notes: string | null; startDate: string
  professional: { id: number; fullName: string; title: string | null }
  latestMeasurement: Measurement | null; estimate: EnergyEstimate | null
}
export interface Overview {
  clientId: number; latest: Measurement | null; first: Measurement | null; weightChangeKg: number | null; waistChangeCm: number | null
  sessionsLast7Days: number; sessionsLast28Days: number; plannedSessionsPerWeek: number
  loggedDaysLast7Days: number; avgKcalLast7Days: number | null; targets: Targets | null
  activeMealPlan: string | null; activeWorkoutPlan: string | null; recentActivity: Activity[]
}

export interface Food { id: number; name: string; category: FoodCategory; kcal: number; protein: number; carbs: number; fat: number; fiber: number; isCustom: boolean }
export interface MealPlanItem { id: number; meal: MealType; food: Food; grams: number; macros: Macros }
export interface MealPlan {
  id: number; clientId: number; name: string; isActive: boolean; startDate: string; targets: Targets; notes: string | null
  updatedAt: string; items: MealPlanItem[]; meals: { meal: MealType; macros: Macros }[]; totals: Macros
}
export interface MealPlanSummary { id: number; name: string; isActive: boolean; startDate: string; targetKcal: number; totalKcal: number; updatedAt: string }

export interface FoodLogEntry { id: number; date: string; meal: MealType; food: Food; grams: number; macros: Macros }
export interface FoodLogDay { date: string; entries: FoodLogEntry[]; totals: Macros; targets: Targets | null; baseTargets: Targets | null; workoutKcal: number }
export interface NutritionDay { date: string; kcal: number; protein: number; carbs: number; fat: number; entries: number; targetKcal: number | null; workoutKcal: number }
export interface NutritionTrend { targets: Targets | null; days: NutritionDay[] }

export interface Exercise { id: number; name: string; muscleGroup: MuscleGroup; equipment: string; isCustom: boolean }
export interface WorkoutExercise {
  id: number; exercise: Exercise; sets: number; reps: string; restSeconds: number; targetKg: number | null; notes: string | null
  last: { date: string; reps: number; weightKg: number } | null
}
export interface WorkoutDay { id: number; name: string; exercises: WorkoutExercise[] }
export interface WorkoutPlan {
  id: number; clientId: number; name: string; isActive: boolean; startDate: string; weeksDuration: number; notes: string | null
  updatedAt: string; days: WorkoutDay[]
}
export interface WorkoutPlanSummary { id: number; name: string; isActive: boolean; startDate: string; weeksDuration: number; days: number; updatedAt: string }

export interface SessionSet { exerciseId: number; exerciseName: string; setNumber: number; reps: number; weightKg: number }
export interface Session {
  id: number; date: string; title: string; workoutDayId: number | null; durationMinutes: number | null; rpe: number | null
  notes: string | null; volumeKg: number; sets: SessionSet[]
}
export interface ExerciseProgress {
  exercise: Exercise
  points: { date: string; bestWeightKg: number; repsAtBest: number; estimatedOneRepMax: number; volumeKg: number }[]
}
