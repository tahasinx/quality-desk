import type { VersionStatus } from './api';
import { useWords } from './ui';

/** The rubber stamp on every version: what it is, its number, and since when. */
export function Stamp({ status, version, on }: { status: VersionStatus; version: string; on?: string | null }) {
  const w = useWords();
  return <span className={`stamp ${status}`}><b>{w.t(`version.${status}`)}</b><span>{version}{on && <>, {w.fullDay(on)}</>}</span></span>;
}
