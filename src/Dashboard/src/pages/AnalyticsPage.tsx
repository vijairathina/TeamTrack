import { useEffect, useState } from 'react';
import { Cell, Pie, PieChart, ResponsiveContainer, Tooltip } from 'recharts';
import { api, formatDuration } from '../api/client';
import { APP_CATEGORY_LABELS, type AppCategory, type ApplicationUsage, type CategoryBreakdown } from '../types/api';

const PIE_COLORS = ['#0ea5e9', '#10b981', '#f59e0b', '#8b5cf6', '#ec4899', '#64748b'];

export function AnalyticsPage() {
  const today = new Date().toISOString().slice(0, 10);
  const [rangeDays, setRangeDays] = useState(7);
  const [apps, setApps] = useState<ApplicationUsage[]>([]);
  const [categories, setCategories] = useState<CategoryBreakdown[]>([]);
  const [editProc, setEditProc] = useState('');
  const [editDisplay, setEditDisplay] = useState('');
  const [editCat, setEditCat] = useState<AppCategory>(1);

  const load = () => {
    const fromDate = new Date(Date.now() - (rangeDays - 1) * 86400000).toISOString().slice(0, 10);
    Promise.all([
      api.getApplications({ fromDate, toDate: today }),
      api.getCategoryBreakdown({ fromDate, toDate: today })
    ])
      .then(([a, c]) => {
        setApps(a);
        setCategories(c);
      })
      .catch(() => {});
  };

  useEffect(load, [rangeDays]);

  const handleSaveCategory = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!editProc.trim()) return;
    await api.upsertAppCategory({
      processName: editProc.trim(),
      displayName: editDisplay.trim() || editProc.trim(),
      category: editCat
    });
    setEditProc('');
    setEditDisplay('');
    load();
  };

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold tracking-tight">Application Usage Analytics</h1>
          <p className="text-sm text-slate-500 dark:text-slate-400">
            Foreground application focus breakdown and administrator-configurable category classifications.
          </p>
        </div>

        <div className="flex gap-2">
          {[
            { label: 'Daily', days: 1 },
            { label: 'Weekly', days: 7 },
            { label: 'Monthly', days: 30 }
          ].map((p) => (
            <button
              key={p.label}
              onClick={() => setRangeDays(p.days)}
              className={`px-3.5 py-2 rounded-xl text-xs font-semibold transition ${
                rangeDays === p.days
                  ? 'bg-sky-500 text-white shadow'
                  : 'glass-panel px-3.5 py-2 text-slate-600 dark:text-slate-300'
              }`}
            >
              {p.label}
            </button>
          ))}
        </div>
      </div>

      <div className="grid grid-cols-1 lg:grid-cols-3 gap-6">
        <div className="glass-panel p-6">
          <h2 className="text-base font-semibold mb-4">Category Breakdown</h2>
          <div className="h-64">
            <ResponsiveContainer width="100%" height="100%">
              <PieChart>
                <Pie data={categories} dataKey="totalSeconds" nameKey="categoryName" innerRadius={50} outerRadius={85}>
                  {categories.map((c, idx) => (
                    <Cell key={c.categoryName} fill={PIE_COLORS[idx % PIE_COLORS.length]} />
                  ))}
                </Pie>
                <Tooltip formatter={(val: number) => formatDuration(val)} />
              </PieChart>
            </ResponsiveContainer>
          </div>
          <div className="space-y-2 mt-2">
            {categories.map((c, idx) => (
              <div key={c.categoryName} className="flex items-center justify-between text-xs">
                <span className="flex items-center gap-2">
                  <span className="h-2.5 w-2.5 rounded-full" style={{ background: PIE_COLORS[idx % PIE_COLORS.length] }} />
                  {APP_CATEGORY_LABELS[c.category] ?? c.categoryName}
                </span>
                <span className="font-medium">
                  {formatDuration(c.totalSeconds)} ({c.percentage}%)
                </span>
              </div>
            ))}
          </div>
        </div>

        <div className="glass-panel p-6 lg:col-span-2">
          <h2 className="text-base font-semibold mb-4">Application-Wise Usage</h2>
          <div className="overflow-x-auto">
            <table className="w-full text-sm text-left">
              <thead className="border-b border-slate-200 dark:border-slate-800 text-xs uppercase text-slate-500">
                <tr>
                  <th className="py-2.5">Application</th>
                  <th className="py-2.5">Process</th>
                  <th className="py-2.5">Category</th>
                  <th className="py-2.5">Focused Time</th>
                  <th className="py-2.5">Employees</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-200/60 dark:divide-slate-800/60">
                {apps.map((a) => (
                  <tr key={a.processName}>
                    <td className="py-2.5 font-medium">{a.displayName}</td>
                    <td className="py-2.5 font-mono text-xs text-slate-500">{a.processName}</td>
                    <td className="py-2.5 text-xs">{APP_CATEGORY_LABELS[a.category]}</td>
                    <td className="py-2.5 font-semibold">{formatDuration(a.totalFocusedSeconds)}</td>
                    <td className="py-2.5">{a.distinctEmployees}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>

          <form onSubmit={handleSaveCategory} className="mt-6 pt-5 border-t border-slate-200 dark:border-slate-800">
            <div className="text-xs font-semibold uppercase text-slate-500 mb-3">Configure Application Classification</div>
            <div className="grid grid-cols-1 sm:grid-cols-4 gap-3">
              <input
                type="text"
                placeholder="Process (e.g. code)"
                value={editProc}
                onChange={(e) => setEditProc(e.target.value)}
                className="glass-input"
                required
              />
              <input
                type="text"
                placeholder="Display Name (e.g. VS Code)"
                value={editDisplay}
                onChange={(e) => setEditDisplay(e.target.value)}
                className="glass-input"
              />
              <select
                value={editCat}
                onChange={(e) => setEditCat(Number(e.target.value) as AppCategory)}
                className="glass-input"
              >
                {Object.entries(APP_CATEGORY_LABELS).map(([k, v]) => (
                  <option key={k} value={k}>
                    {v}
                  </option>
                ))}
              </select>
              <button type="submit" className="rounded-xl bg-sky-500 px-4 py-2 text-xs font-semibold text-white hover:bg-sky-600">
                Save Classification
              </button>
            </div>
          </form>
        </div>
      </div>
    </div>
  );
}
