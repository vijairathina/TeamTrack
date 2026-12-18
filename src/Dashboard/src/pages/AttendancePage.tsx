import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { api, formatDuration, formatLocalTime } from '../api/client';
import type { AttendanceRecord, Team } from '../types/api';

export function AttendancePage() {
  const today = new Date().toISOString().slice(0, 10);
  const weekAgo = new Date(Date.now() - 7 * 86400000).toISOString().slice(0, 10);

  const [fromDate, setFromDate] = useState(weekAgo);
  const [toDate, setToDate] = useState(today);
  const [teamId, setTeamId] = useState('');
  const [teams, setTeams] = useState<Team[]>([]);
  const [records, setRecords] = useState<AttendanceRecord[]>([]);

  useEffect(() => {
    api.getTeams().then(setTeams).catch(() => {});
  }, []);

  useEffect(() => {
    api.getAttendance({ fromDate, toDate, teamId: teamId || undefined }).then(setRecords).catch(() => {});
  }, [fromDate, toDate, teamId]);

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold tracking-tight">Attendance Management</h1>
          <p className="text-sm text-slate-500 dark:text-slate-400">
            Distinguishes total logged-in session time from actual active computer time, idle time, and breaks.
          </p>
        </div>

        <div className="flex flex-wrap gap-3">
          <input type="date" value={fromDate} onChange={(e) => setFromDate(e.target.value)} className="glass-input" />
          <input type="date" value={toDate} onChange={(e) => setToDate(e.target.value)} className="glass-input" />
          <select value={teamId} onChange={(e) => setTeamId(e.target.value)} className="glass-input">
            <option value="">All Teams</option>
            {teams.map((t) => (
              <option key={t.id} value={t.id}>
                {t.name}
              </option>
            ))}
          </select>
        </div>
      </div>

      <div className="glass-panel overflow-x-auto">
        <table className="w-full text-sm text-left">
          <thead className="border-b border-slate-200 dark:border-slate-800 text-xs uppercase text-slate-500">
            <tr>
              <th className="px-4 py-3">Date</th>
              <th className="px-4 py-3">Employee</th>
              <th className="px-4 py-3">First Login</th>
              <th className="px-4 py-3">Last Logout</th>
              <th className="px-4 py-3">Session</th>
              <th className="px-4 py-3">Active</th>
              <th className="px-4 py-3">Idle</th>
              <th className="px-4 py-3">Break / Locked</th>
              <th className="px-4 py-3">State</th>
            </tr>
          </thead>
          <tbody className="divide-y divide-slate-200/60 dark:divide-slate-800/60">
            {records.map((r) => (
              <tr key={r.sessionId} className="hover:bg-slate-100/50 dark:hover:bg-slate-800/40">
                <td className="px-4 py-3 font-medium">{r.workDate}</td>
                <td className="px-4 py-3">
                  <Link to={`/employees/${r.employeeId}`} className="font-semibold text-sky-600 dark:text-sky-400 hover:underline">
                    {r.employeeName}
                  </Link>
                  <div className="text-xs text-slate-500">{r.employeeCode} · {r.deviceName}</div>
                </td>
                <td className="px-4 py-3">{formatLocalTime(r.firstLoginUtc)}</td>
                <td className="px-4 py-3">{r.lastLogoutUtc ? formatLocalTime(r.lastLogoutUtc) : 'Active'}</td>
                <td className="px-4 py-3 font-medium">{formatDuration(r.totalSessionSeconds)}</td>
                <td className="px-4 py-3 text-emerald-600 dark:text-emerald-400 font-semibold">
                  {formatDuration(r.totalActiveSeconds)}
                </td>
                <td className="px-4 py-3 text-amber-600 dark:text-amber-400">{formatDuration(r.totalIdleSeconds)}</td>
                <td className="px-4 py-3 text-sky-600 dark:text-sky-400">{formatDuration(r.breakSeconds)}</td>
                <td className="px-4 py-3 text-xs">
                  {r.status === 0 ? 'Active' : r.status === 1 ? 'Completed' : 'Closed (Timeout)'}
                </td>
              </tr>
            ))}
            {records.length === 0 && (
              <tr>
                <td colSpan={9} className="px-4 py-8 text-center text-slate-500">
                  No attendance records for the selected range.
                </td>
              </tr>
            )}
          </tbody>
        </table>
      </div>
    </div>
  );
}
