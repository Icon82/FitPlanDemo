import type { LoginResponse } from './types'

const TOKEN_KEY = 'fitplan-token'

export class ApiError extends Error {
  constructor(public status: number, message: string, public fields?: Record<string, string[]>) {
    super(message)
  }
}

let token: string | null = sessionStorage.getItem(TOKEN_KEY)
let onUnauthorized: () => void = () => {}

export function setUnauthorizedHandler(fn: () => void) {
  onUnauthorized = fn
}

export function setToken(t: string | null) {
  token = t
  // sessionStorage: il token sparisce chiudendo la scheda, niente accessi persistenti sul dispositivo.
  if (t) sessionStorage.setItem(TOKEN_KEY, t)
  else sessionStorage.removeItem(TOKEN_KEY)
}

export const hasToken = () => token !== null

export async function api<T>(path: string, init: { method?: string; body?: unknown } = {}): Promise<T> {
  const res = await fetch(`/api${path}`, {
    method: init.method ?? 'GET',
    headers: {
      ...(init.body !== undefined ? { 'Content-Type': 'application/json' } : {}),
      ...(token ? { Authorization: `Bearer ${token}` } : {}),
    },
    body: init.body !== undefined ? JSON.stringify(init.body) : undefined,
  })
  if (res.status === 401 && !path.startsWith('/auth/login')) {
    setToken(null)
    onUnauthorized()
    throw new ApiError(401, 'Sessione scaduta, accedi di nuovo')
  }
  if (res.status === 204) return undefined as T
  const data = res.headers.get('content-type')?.includes('json') ? await res.json() : null
  if (!res.ok) {
    if (res.status === 429) throw new ApiError(429, 'Troppe richieste ravvicinate: riprova tra un minuto')
    const fields = data?.errors as Record<string, string[]> | undefined
    const first = fields ? Object.values(fields)[0]?.[0] : undefined
    throw new ApiError(res.status, data?.detail ?? first ?? 'Errore imprevisto', fields)
  }
  return data as T
}

export const login = (email: string, password: string) =>
  api<LoginResponse>('/auth/login', { method: 'POST', body: { email, password } })
