import { useCallback, useEffect, useRef, useState } from 'react';

export type Role = 'owner' | 'manager' | 'technician' | 'reporter' | 'platform';
export type Company = { name: string; currency: string; timeZone: string };
export type Me = { id: string; name: string; email: string; role: Role; company: Company | null; trial: boolean };
export type Status = { demo: boolean; currencies: string[] };
export type AssetState = 'running' | 'down' | 'retired';
export type Criticality = 'low' | 'medium' | 'high';
export type WorkStatus = 'open' | 'inProgress' | 'waiting' | 'done' | 'cancelled';
export type Priority = 'low' | 'normal' | 'high' | 'urgent';
export type WorkKind = 'repair' | 'preventive' | 'inspection' | 'improvement';
export type Interval = 'day' | 'week' | 'month' | 'year';
export type Check = { text: string; kind: 'tick' | 'number' | 'text'; required: boolean; unit: string | null; min: number | null; max: number | null; answer: string | null };
export type Asset = { id: string; code: string; name: string; category: string; location: string; criticality: Criticality; state: AssetState; downSince: string | null; openWork: number; meterUnit: string; meterValue: number };
export type Place = { id: string; name: string; parentId: string | null; path: string; assets: number };
export type FileInput = { name: string; data: string };
export type FileView = { id: string; name: string; type: string; size: number; at: string; by: string };
export type Figures = { failures: number; downHours: number; plannedHours: number; availability: number; hoursBetweenFailures: number | null; hoursToRepair: number | null };
export type Work = { id: string; number: number; title: string; kind: WorkKind; priority: Priority; status: WorkStatus; assetId: string; assetCode: string; assetName: string; assetState: AssetState; assigneeId: string | null; assignee: string | null; dueOn: string | null; overdue: boolean; createdAt: string; doneAt: string | null; cost: number | null };
export type Entry = { id: string; kind: 'note' | 'time' | 'part' | 'partBack' | 'cost' | 'status' | 'photo'; at: string; by: string; text: string; minutes: number; partId: string | null; part: string | null; quantity: number; cost: number | null; fileId: string | null };
export type WorkDetail = { work: Work; description: string; stopsMachine: boolean; startedAt: string | null; cause: string; resolution: string; checks: Check[]; outOfRange: boolean[]; entries: Entry[]; assetLocation: string; meterUnit: string; meterValue: number };
export type Schedule = { id: string; assetId: string; assetCode: string; assetName: string; title: string; description: string; every: number | null; unit: Interval; everyMeter: number | null; meterUnit: string; lastOn: string; lastMeter: number; dueOn: string | null; leadDays: number; assigneeId: string | null; stopsMachine: boolean; active: boolean; checks: Check[] };
export type AssetDetail = { asset: Asset; locationId: string | null; maker: string; model: string; serial: string; boughtOn: string | null; price: number | null; lifeYears: number | null; notes: string; labelToken: string | null; worth: { bookValue: number; ageYears: number; costShare: number | null; considerReplacing: boolean } | null; costLastYear: number | null; lastYear: Figures; meterPerDay: number; readings: { at: string; value: number }[]; files: FileView[]; work: Work[]; schedules: Schedule[]; outages: { from: string; to: string | null; planned: boolean; work: number | null }[] };
export type Label = { id: string; code: string; name: string; location: string; token: string };
export type PublicAsset = { code: string; name: string; company: string; down: boolean };
export type Fault = { id: string; assetId: string; assetCode: string; assetName: string; text: string; reporter: string; contact: string; stopsMachine: boolean; at: string; status: 'new' | 'accepted' | 'declined'; answer: string; work: number | null; workId: string | null; repaired: boolean; photos: FileView[] };
export type Part = { id: string; code: string; name: string; unit: string; shelf: string; quantity: number; minimum: number; low: boolean; averageCost: number | null; value: number | null; active: boolean };
export type PartDetail = { part: Part; moves: { at: string; kind: 'received' | 'used' | 'returned' | 'counted'; quantity: number; after: number; work: number | null; workId: string | null; by: string }[] };
export type PartChoice = { id: string; code: string; name: string; unit: string; shelf: string; quantity: number };
export type Pack = { work: WorkDetail[]; assets: Asset[]; parts: PartChoice[]; at: string };
export type MonthCost = { month: string; repair: number; planned: number };
export type Overview = { today: string; assets: number; down: number; newFaults: number; openWork: number; overdue: number; dueThisWeek: number; lowParts: number; mine: number; availability: number; downAssets: Asset[]; next: Work[]; months: MonthCost[] | null; week: { day: string; jobs: number }[] };
export type Report = { from: string; to: string; availability: number; failures: number; downHours: number; hoursBetweenFailures: number | null; hoursToRepair: number | null; labour: number; parts: number; other: number; done: number; doneInTime: number; plannedDone: number; assets: { id: string; code: string; name: string; category: string; figures: Figures; cost: number }[]; months: MonthCost[]; causes: { cause: string; jobs: number; cost: number }[] };
export type Person = { id: string; name: string; role: Role };
export type UserRow = Person & { email: string; hourlyRate: number; active: boolean };
export type Invite = { id: string; email: string; role: Role; endsAt: string };
export type PlanName = 'free' | 'team' | 'business';
export type Plan = { plan: PlanName; now: PlanName; trialEndsOn: string | null; trialDaysLeft: number | null; askedFor: PlanName | null; assets: number; users: number; fileBytes: number; plans: { name: PlanName; assets: number | null; users: number | null; fileBytes: number; api: boolean }[] };
export type ApiKey = { id: string; name: string; prefix: string; since: string; lastUsedAt: string | null; revoked: boolean };
export type Activity = { rows: { id: string; at: string; by: string; action: string; subject: string; values: string[] }[]; older: string | null };
export type CompanyRow = { id: string; name: string; plan: PlanName; trialEndsOn: string | null; askedFor: PlanName | null; suspended: boolean; since: string; users: number; assets: number; fileBytes: number };

/** The server sends a code and values. The page turns them into a sentence in the reader's language. */
export class ApiError extends Error {
  constructor(readonly code: string, readonly values: string[] = []) { super(code); }
}

export async function call<T>(method: string, path: string, body?: unknown): Promise<T> {
  let reply: Response;
  const change = method !== 'GET';
  try {
    reply = await fetch(`/api${path}`, { method, headers: change ? { 'content-type': 'application/json' } : undefined, body: change ? JSON.stringify(body ?? {}) : undefined });
  } catch { throw new ApiError('network'); }
  if (reply.ok) {
    const text = await reply.text();
    if (change) window.dispatchEvent(new Event('data-changed'));
    return (text ? JSON.parse(text) : null) as T;
  }
  if (reply.status === 401) window.dispatchEvent(new Event('signed-out'));
  if (reply.status === 403) throw new ApiError('forbidden');
  if (reply.status === 429) throw new ApiError('tooManyTries');
  if (reply.status >= 500) throw new ApiError('unknown');
  const problem = await reply.json().catch(() => null) as { code?: string; values?: string[] } | null;
  throw new ApiError(problem?.code ?? 'unknown', problem?.values);
}

/** Loads a page's data, and again after every change made here and once a minute for the changes of others. */
export function useApi<T>(path: string | null) {
  const [state, setState] = useState<{ path: string | null; data?: T; error?: ApiError }>({ path });
  const latest = useRef(0);
  const load = useCallback(async () => {
    if (!path) return;
    const mine = ++latest.current;
    try {
      const data = await call<T>('GET', path);
      if (mine === latest.current) setState({ path, data });
    } catch (e) {
      // Keep the last good figures on screen through a short break.
      if (mine === latest.current) setState((s) => (s.path === path && s.data && (e as ApiError).code === 'network' ? s : { path, error: e as ApiError }));
    }
  }, [path]);
  useEffect(() => {
    void load();
    const again = () => { if (!document.hidden) void load(); };
    const timer = setInterval(again, 60_000);
    window.addEventListener('data-changed', again);
    return () => { clearInterval(timer); window.removeEventListener('data-changed', again); latest.current++; };
  }, [load]);
  const current = state.path === path ? state : { path, data: undefined, error: undefined };
  return { data: current.data, error: current.error, reload: load };
}

/** Pictures straight from a phone are far larger than anybody needs to see a leaking seal. */
export async function readFile(file: File): Promise<FileInput> {
  let blob: Blob = file;
  let name = file.name;
  if (file.type.startsWith('image/')) {
    const picture = await createImageBitmap(file).catch(() => null);
    if (picture) {
      const scale = Math.min(1, 1600 / Math.max(picture.width, picture.height));
      const canvas = document.createElement('canvas');
      canvas.width = Math.round(picture.width * scale); canvas.height = Math.round(picture.height * scale);
      const pen = canvas.getContext('2d')!;
      pen.fillStyle = '#fff'; pen.fillRect(0, 0, canvas.width, canvas.height);
      pen.drawImage(picture, 0, 0, canvas.width, canvas.height);
      const small = await new Promise<Blob | null>((done) => canvas.toBlob(done, 'image/jpeg', 0.82));
      if (small) { blob = small; name = `${name.replace(/\.\w+$/, '')}.jpg`; }
    }
  }
  if (blob.size > 5 * 1024 * 1024) throw new ApiError('file.size', ['5']);
  const url = await new Promise<string>((done, fail) => { const r = new FileReader(); r.onload = () => done(String(r.result)); r.onerror = () => fail(new ApiError('file.type')); r.readAsDataURL(blob); });
  return { name, data: url.slice(url.indexOf(',') + 1) };
}
