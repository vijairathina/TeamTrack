import type { EmployeeLiveStatus } from '../types/api';

const STATUS_MAP: Record<EmployeeLiveStatus, { label: string; classes: string; dot: string }> = {
  1: {
    label: 'Online',
    classes: 'bg-emerald-500/15 text-emerald-600 dark:text-emerald-400 border-emerald-500/30',
    dot: 'bg-emerald-500'
  },
  2: {
    label: 'Idle',
    classes: 'bg-amber-500/15 text-amber-600 dark:text-amber-400 border-amber-500/30',
    dot: 'bg-amber-500'
  },
  3: {
    label: 'Locked',
    classes: 'bg-sky-500/15 text-sky-600 dark:text-sky-400 border-sky-500/30',
    dot: 'bg-sky-500'
  },
  0: {
    label: 'Offline',
    classes: 'bg-slate-500/15 text-slate-600 dark:text-slate-400 border-slate-500/30',
    dot: 'bg-slate-400'
  }
};

export function StatusBadge({ status }: { status: EmployeeLiveStatus }) {
  const cfg = STATUS_MAP[status] ?? STATUS_MAP[0];
  return (
    <span className={`inline-flex items-center gap-1.5 rounded-full border px-2.5 py-0.5 text-xs font-medium ${cfg.classes}`}>
      <span className={`h-1.5 w-1.5 rounded-full ${cfg.dot}`} />
      {cfg.label}
    </span>
  );
}
