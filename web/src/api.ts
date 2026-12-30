import { useCallback, useEffect, useRef, useState } from 'react';

export type Role = 'owner' | 'quality' | 'member' | 'auditor' | 'platform';
export type Company = { name: string; currency: string; timeZone: string };
export type Me = { id: string; name: string; email: string; role: Role; company: Company | null; trial: boolean };
export type Status = { demo: boolean; currencies: string[] };
export type Due = 'fine' | 'soon' | 'overdue';
export type VersionStatus = 'draft' | 'inReview' | 'rejected' | 'approved' | 'effective' | 'replaced' | 'withdrawn';
export type FileInput = { name: string; data: string };
export type FileView = { id: string; name: string; type: string; size: number; at: string; by: string };
export type Person = { id: string; name: string; role: Role; jobTitle: string };
export type Doc = { id: string; code: string; title: string; category: string; owner: string; ownerId: string; version: string | null; status: VersionStatus | null; effectiveOn: string | null; reviewOn: string | null; review: Due; coming: VersionStatus | null; toRead: boolean };
export type Approval = { userId: string; name: string; jobTitle: string; approved: boolean | null; comment: string; at: string | null; seal: string };
export type Version = { id: string; name: string; status: VersionStatus; authorId: string; author: string; startedAt: string; changes: string; body: string; effectiveOn: string | null; endedOn: string | null; approvals: Approval[]; files: FileView[]; read: number; readers: number };
export type DocDetail = { document: Doc; reviewMonths: number; readers: string[]; versions: Version[]; reading: { userId: string; name: string; readAt: string | null; askedOn: string }[]; canEdit: boolean };
export type Source = 'internal' | 'customer' | 'supplier' | 'audit' | 'calibration';
export type Severity = 'minor' | 'major' | 'critical';
export type IssueStatus = 'open' | 'contained' | 'analysed' | 'acting' | 'checking' | 'closed';
export type Disposition = 'undecided' | 'useAsIs' | 'rework' | 'scrap' | 'return';
export type Issue = { id: string; number: number; title: string; source: Source; severity: Severity; status: IssueStatus; product: string; partner: string; owner: string | null; ownerId: string | null; dueOn: string; overdue: boolean; at: string; closedAt: string | null; cost: number; reopened: number };
export type Action = { id: string; text: string; ownerId: string; owner: string; dueOn: string; overdue: boolean; doneAt: string | null; done: string };
export type IssueDetail = { issue: Issue; description: string; quantity: number; reportedBy: string; containment: string; disposition: Disposition; whys: string[]; cause: string; checkOn: string | null; result: string; actions: Action[]; files: FileView[]; canWork: boolean };
export type Verdict = 'open' | 'fine' | 'observation' | 'minor' | 'major' | 'notApplicable';
export type Question = { topic: string; text: string; verdict: Verdict; evidence: string; issueId: string | null };
export type Audit = { id: string; number: number; title: string; scope: string; leadId: string; lead: string; plannedOn: string; overdue: boolean; doneAt: string | null; answered: number; questions: number; score: number | null; findings: number };
export type AuditDetail = { audit: Audit; questions: Question[]; issues: Record<string, number>; summary: string; canAnswer: boolean };
export type Template = { id: string; name: string; questions: Question[] };
export type Point = { reference: number; reading: number };
export type Instrument = { id: string; code: string; name: string; place: string; unit: string; tolerance: number; everyMonths: number; dueOn: string | null; due: Due; state: 'inUse' | 'blocked' | 'retired' };
export type InstrumentDetail = { instrument: Instrument; calibrations: { id: string; on: string; by: string; certificate: string; points: Point[]; passed: boolean; issueId: string | null; files: FileView[] }[] };
export type Certificate = { id: string; name: string; holder: string; number: string; issuer: string; validUntil: string; due: Due; files: FileView[] };
export type TaskKind = 'approve' | 'read' | 'act' | 'solve' | 'check' | 'audit' | 'review' | 'write' | 'calibrate' | 'certificate';
export type Overview = { today: string; tasks: { kind: TaskKind; path: string; subject: string; detail: string; dueOn: string | null; overdue: boolean }[]; documents: number; documentsOverdue: number; openIssues: number; overdueIssues: number; daysToClose: number | null; instrumentsOverdue: number; readShare: number | null; auditScore: number | null; months: { month: string; opened: number; closed: number }[]; causes: { cause: string; issues: number; cost: number }[]; costThisYear: number };
export type UserRow = Person & { email: string; active: boolean };
export type Invite = { id: string; email: string; role: Role; endsAt: string };
export type PlanName = 'free' | 'team' | 'business';
export type Plan = { plan: PlanName; now: PlanName; trialEndsOn: string | null; trialDaysLeft: number | null; askedFor: PlanName | null; documents: number; users: number; fileBytes: number; plans: { name: PlanName; documents: number | null; users: number | null; fileBytes: number; api: boolean }[] };
export type ApiKey = { id: string; name: string; prefix: string; since: string; lastUsedAt: string | null; revoked: boolean };
export type RecordPage = { rows: { id: string; number: number; at: string; by: string; action: string; subject: string; values: string[] }[]; older: number | null };
export type RecordCheck = { whole: boolean; lines: number; hash: string; brokenAt: number | null };
export type CompanyRow = { id: string; name: string; plan: PlanName; trialEndsOn: string | null; askedFor: PlanName | null; suspended: boolean; since: string; users: number; documents: number; fileBytes: number };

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

/** Pictures straight from a phone are far larger than anybody needs to see a scratch. */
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
