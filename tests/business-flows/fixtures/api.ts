// Thin client for the BotZone API: CSRF, login, reads and idempotent commands.
// Admin actors log in with clientType "winforms" (as src/BotZone.Admin.WinForms/ApiClient.cs does), customers with "web".
import { request, type APIRequestContext, expect } from '@playwright/test';
import { randomUUID } from 'node:crypto';
import { readEnv, staffPassword } from './env';

export const STAFF = {
  owner: 'owner@botzone.local',
  order: 'nv01@botzone.local',
  order2: 'nv02@botzone.local',
  warehouse: 'warehouse@botzone.local',
  content: 'content@botzone.local',
} as const;
export type StaffRole = keyof typeof STAFF;

export class ApiError extends Error {
  constructor(public status: number, public body: any, where: string) {
    super(`${where} → ${status} ${JSON.stringify(body)}`);
  }
}

export class Actor {
  constructor(public http: APIRequestContext, public email: string | null, public lang: 'vi' | 'en' = 'en') {}

  private async csrf() {
    return (await (await this.http.get('/api/auth/csrf')).json()).token as string;
  }
  private headers(token?: string) {
    return { 'Accept-Language': this.lang, ...(token ? { 'X-CSRF-TOKEN': token } : {}) };
  }
  async raw(method: 'GET' | 'POST', url: string, data?: unknown) {
    const token = method === 'POST' ? await this.csrf() : undefined;
    const response = method === 'GET'
      ? await this.http.get(url, { headers: this.headers() })
      : await this.http.post(url, { data, headers: this.headers(token) });
    const text = await response.text();
    let body: any = text;
    try { body = JSON.parse(text); } catch { /* non-JSON */ }
    return { status: response.status(), body };
  }
  async get<T = any>(url: string, expected = 200): Promise<T> {
    const r = await this.raw('GET', url);
    if (r.status !== expected) throw new ApiError(r.status, r.body, `GET ${url}`);
    return r.body;
  }
  async post<T = any>(url: string, data: unknown, expected = 200): Promise<T> {
    const r = await this.raw('POST', url, data);
    if (r.status !== expected) throw new ApiError(r.status, r.body, `POST ${url}`);
    return r.body;
  }
  /** Sends a command with an idempotency key. Pass the same key to simulate a retry after a lost reply. */
  async command<T = any>(command: string, input: unknown, opts: { key?: string; expected?: number } = {}): Promise<T> {
    return this.post<T>('/api/commands', { command, input, key: opts.key ?? randomUUID() }, opts.expected ?? 200);
  }
  /** Like command but returns status + body, for negative cases. */
  async tryCommand(command: string, input: unknown, key = randomUUID()) {
    return this.raw('POST', '/api/commands', { command, input, key });
  }
  /** Uploads a file to /api/media as a multipart form (private evidence needs referenceType and referenceId). */
  async upload(file: { name: string; mimeType: string; buffer: Buffer }, fields: Record<string, string>) {
    const token = await this.csrf();
    const response = await this.http.post('/api/media', { multipart: { file, ...fields }, headers: this.headers(token) });
    const text = await response.text();
    let body: any = text;
    try { body = JSON.parse(text); } catch { /* non-JSON */ }
    return { status: response.status(), body };
  }
  async dispose() { await this.http.dispose(); }
}

/** A client against the API directly (staff work) or via the storefront proxy (customer work). */
export async function newActor(opts: { email?: string; password?: string; clientType?: 'web' | 'winforms'; via?: 'api' | 'web'; lang?: 'vi' | 'en' } = {}) {
  const env = readEnv();
  const baseURL = opts.via === 'web' ? env.webUrl : env.apiUrl;
  const actor = new Actor(await request.newContext({ baseURL }), opts.email ?? null, opts.lang ?? 'en');
  if (opts.email) {
    await actor.post('/api/auth/login', { email: opts.email, password: opts.password ?? staffPassword, clientType: opts.clientType ?? 'winforms' });
  }
  return actor;
}

export const staff = (role: StaffRole) => newActor({ email: STAFF[role], clientType: 'winforms' });

export async function expectRejected(p: Promise<unknown>, status: number, code?: string) {
  try { await p; } catch (e) {
    if (!(e instanceof ApiError)) throw e;
    expect(e.status, JSON.stringify(e.body)).toBe(status);
    if (code) expect(e.body?.error?.code).toBe(code);
    return e.body;
  }
  throw new Error(`Expected rejection ${status}${code ? ' ' + code : ''} but the call succeeded`);
}
