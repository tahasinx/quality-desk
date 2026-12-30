import { CircleCheck, CircleX, type LucideIcon } from 'lucide-react';
import { cloneElement, createContext, useContext, useEffect, useId, useRef, useState, type FormEvent, type ReactElement, type ReactNode } from 'react';
import { ApiError, type Company, type Me } from './api';
import { messages, translate, type Key, type Lang } from './messages';

const locale = { en: 'en-GB', bn: 'bn-BD' } as const;

export function words(lang: Lang, company?: Company | null) {
  const timeZone = company?.timeZone;
  const digits = (most: number) => new Intl.NumberFormat(locale[lang], { maximumFractionDigits: most });
  const number = digits(1), exact = digits(4);
  const percent = new Intl.NumberFormat(locale[lang], { style: 'percent', maximumFractionDigits: 1 });
  const money = (most: number) => new Intl.NumberFormat(locale[lang], { style: 'currency', currency: company?.currency ?? 'EUR', currencyDisplay: 'narrowSymbol', minimumFractionDigits: most, maximumFractionDigits: most });
  const [cents, whole] = [money(2), money(0)];
  const n = (v: number) => number.format(v);
  // A bare date is a day on the calendar and must not slip to the day before in another time zone.
  const date = (options: Intl.DateTimeFormatOptions) => (at: string) => new Intl.DateTimeFormat(locale[lang], { ...options, timeZone: at.length === 10 ? 'UTC' : timeZone }).format(new Date(at));
  return {
    lang,
    n,
    exact: (v: number) => exact.format(v),
    percent: (v: number) => percent.format(v),
    money: (hundredths: number) => cents.format(hundredths / 100),
    round: (hundredths: number) => whole.format(hundredths / 100),
    /** Numbers in a sentence follow the language too, so Bangla text gets Bangla digits. */
    t: (key: Key, values: Record<string, string | number> = {}) => translate(lang, key, Object.fromEntries(Object.entries(values).map(([k, v]) => [k, typeof v === 'number' ? n(v) : v]))),
    day: date({ day: 'numeric', month: 'short' }),
    fullDay: date({ day: 'numeric', month: 'short', year: 'numeric' }),
    weekday: date({ weekday: 'short' }),
    month: date({ month: 'short' }),
    moment: date({ day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit', hour12: false }),
    /** 45 minutes, 5 hours, 3 days: as exact as somebody would say it. */
    span: (hours: number) => { const t = (key: Key, v: number) => translate(lang, key, { n: n(v) }); return hours < 1 ? t('time.minutes', Math.round(hours * 60)) : hours < 48 ? t('time.hours', Math.round(hours * 10) / 10) : t('time.days', Math.round(hours / 2.4) / 10); },
    error: (e: { code: string; values?: string[] }) => {
      const key = `error.${e.code}`;
      const values = Object.fromEntries((e.values ?? []).map((v, i) => [i, `status.${v}` in messages ? translate(lang, `status.${v}` as Key) : /^\d+(\.\d+)?$/.test(v) ? exact.format(Number(v)) : v]));
      return translate(lang, key in messages ? (key as Key) : 'error.unknown', values);
    },
  };
}
type Words = ReturnType<typeof words>;
type App = { w: Words; me: Me | null; setLang: (l: Lang) => void };
export const AppContext = createContext<App>(null!);
export const useWords = () => useContext(AppContext).w;
export const useMe = () => useContext(AppContext).me!;
/** The server decides. This only keeps buttons away from people they would not work for. */
export const manages = (me: Me) => me.role === 'owner' || me.role === 'manager';
export const useManages = () => manages(useMe());
export const hoursSince = (at: string) => Math.max(0, (Date.now() - Date.parse(at)) / 3_600_000);

export function Loaded<T>({ from, children }: { from: { data?: T; error?: ApiError; reload: () => void }; children: (data: T) => ReactNode }) {
  const w = useWords();
  if (from.data) return children(from.data);
  if (from.error) return <div className="empty" role="alert"><p>{w.error(from.error)}</p><button className="btn" onClick={from.reload}>{w.t('common.retry')}</button></div>;
  return <p className="empty" aria-busy="true">{w.t('common.loading')}…</p>;
}

/** Runs a change once at a time and keeps what went wrong next to the button that caused it. */
export function useAction() {
  const w = useWords();
  const [busy, setBusy] = useState(false);
  const [note, setNote] = useState<{ ok: boolean; text: string } | null>(null);
  const fail = (e: unknown) => setNote({ ok: false, text: w.error(e instanceof ApiError ? e : new ApiError('unknown')) });
  const run = async (work: () => Promise<string | void | unknown>) => {
    if (busy) return;
    setBusy(true); setNote(null);
    try { const text = await work(); if (typeof text === 'string' && text) setNote({ ok: true, text }); }
    catch (e) { fail(e); }
    finally { setBusy(false); }
  };
  return { busy, run, fail, clear: () => setNote(null), note: <p className={`note ${note?.ok ? 'good' : 'bad'}`} role="status">{note && <>{note.ok ? <CircleCheck /> : <CircleX />}{note.text}</>}</p> };
}
export const submit = (work: () => void) => (e: FormEvent) => { e.preventDefault(); work(); };

/** Ties label and hint to the control by id. A label wrapped around a dropdown would read out all of its options. */
export function Field({ label, hint, children }: { label: string; hint?: string; children: ReactElement<{ id?: string; 'aria-describedby'?: string }> }) {
  const id = useId();
  return <div className="field"><label htmlFor={id}>{label}</label>{cloneElement(children, { id, 'aria-describedby': hint ? `${id}-hint` : undefined })}{hint && <small id={`${id}-hint`}>{hint}</small>}</div>;
}
export function NumberInput({ value, onChange, ...rest }: { value: number | null; onChange: (v: number | null) => void } & Omit<React.InputHTMLAttributes<HTMLInputElement>, 'value' | 'onChange'>) {
  return <input type="number" inputMode="decimal" min={0} step="any" {...rest} value={value ?? ''} onChange={(e) => onChange(Number.isNaN(e.target.valueAsNumber) ? null : e.target.valueAsNumber)} />;
}
/** Shown and typed in whole money, kept in hundredths. */
export const MoneyInput = ({ value, onChange, ...rest }: { value: number | null; onChange: (v: number | null) => void } & Omit<React.InputHTMLAttributes<HTMLInputElement>, 'value' | 'onChange'>) =>
  <NumberInput {...rest} value={value === null ? null : value / 100} onChange={(v) => onChange(v === null ? null : Math.round(v * 100))} />;
export function Figure({ label, value, more, tone }: { label: string; value: ReactNode; more?: ReactNode; tone?: 'good' | 'bad' }) {
  return <div className="figure"><dt>{label}</dt><dd className={tone}>{value}</dd>{more && <small>{more}</small>}</div>;
}
export function Tag({ tone, icon: Icon, children }: { tone: 'good' | 'warn' | 'bad' | 'plain'; icon: LucideIcon; children: ReactNode }) {
  return <span className={`tag ${tone}`}><Icon />{children}</span>;
}
export function Head({ title, lead, children }: { title: ReactNode; lead?: ReactNode; children?: ReactNode }) {
  return <header className="head"><div><h1>{title}</h1>{lead && <p>{lead}</p>}</div>{children && <div className="actions">{children}</div>}</header>;
}
export function Dialog({ title, onClose, children, wide }: { title: string; onClose: () => void; children: ReactNode; wide?: boolean }) {
  const ref = useRef<HTMLDialogElement>(null);
  useEffect(() => { ref.current?.showModal(); }, []);
  return <dialog ref={ref} className={wide ? 'wide' : undefined} onClose={onClose} aria-label={title}><h2>{title}</h2>{children}</dialog>;
}
