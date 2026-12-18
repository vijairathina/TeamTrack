import { useState } from 'react';
import { Link, NavLink, Outlet, useNavigate } from 'react-router-dom';
import {
  Activity,
  BarChart3,
  Clock,
  FileSpreadsheet,
  Laptop,
  LayoutDashboard,
  LogOut,
  Moon,
  Sun
} from 'lucide-react';
import { clearAuthSession, getStoredUser } from '../api/client';

const NAV_ITEMS = [
  { to: '/', label: 'Overview', icon: LayoutDashboard },
  { to: '/live', label: 'Live Monitoring', icon: Activity },
  { to: '/attendance', label: 'Attendance', icon: Clock },
  { to: '/analytics', label: 'App Analytics', icon: BarChart3 },
  { to: '/reports', label: 'Reports', icon: FileSpreadsheet },
  { to: '/devices', label: 'Devices & Team', icon: Laptop }
];

export function Layout() {
  const [dark, setDark] = useState(() => document.documentElement.classList.contains('dark'));
  const user = getStoredUser();
  const navigate = useNavigate();

  const toggleTheme = () => {
    const next = !dark;
    setDark(next);
    document.documentElement.classList.toggle('dark', next);
  };

  const handleLogout = () => {
    clearAuthSession();
    navigate('/login');
  };

  return (
    <div className="min-h-screen flex bg-gradient-to-br from-slate-100 via-slate-50 to-sky-50 dark:from-slate-950 dark:via-slate-900 dark:to-slate-950">
      <aside className="w-64 shrink-0 border-r border-slate-200/80 dark:border-slate-800/80 bg-white/70 dark:bg-slate-950/70 backdrop-blur-xl flex flex-col">
        <div className="p-6 border-b border-slate-200/80 dark:border-slate-800/80">
          <Link to="/" className="flex items-center gap-2.5">
            <div className="h-9 w-9 rounded-xl bg-gradient-to-br from-sky-500 to-indigo-600 flex items-center justify-center text-white font-bold shadow-lg shadow-sky-500/25">
              TT
            </div>
            <div>
              <div className="font-semibold tracking-tight text-slate-900 dark:text-white">TeamTrack</div>
              <div className="text-[11px] text-slate-500 dark:text-slate-400">Enterprise Workforce</div>
            </div>
          </Link>
        </div>

        <nav className="flex-1 p-4 space-y-1">
          {NAV_ITEMS.map(({ to, label, icon: Icon }) => (
            <NavLink
              key={to}
              to={to}
              end={to === '/'}
              className={({ isActive }) =>
                `flex items-center gap-3 px-3.5 py-2.5 rounded-xl text-sm font-medium transition-all ${
                  isActive
                    ? 'bg-sky-500/15 text-sky-600 dark:text-sky-400 shadow-sm'
                    : 'text-slate-600 hover:bg-slate-200/60 dark:text-slate-400 dark:hover:bg-slate-800/60'
                }`
              }
            >
              <Icon className="h-4 w-4" />
              {label}
            </NavLink>
          ))}
        </nav>

        <div className="p-4 border-t border-slate-200/80 dark:border-slate-800/80 space-y-3">
          <button
            onClick={toggleTheme}
            className="w-full flex items-center justify-between px-3 py-2 rounded-xl text-xs font-medium bg-slate-200/60 dark:bg-slate-800/60 text-slate-700 dark:text-slate-300 hover:opacity-90"
          >
            <span>{dark ? 'Dark Theme' : 'Light Theme'}</span>
            {dark ? <Moon className="h-3.5 w-3.5" /> : <Sun className="h-3.5 w-3.5" />}
          </button>

          {user && (
            <div className="flex items-center justify-between px-2">
              <div className="truncate">
                <div className="text-xs font-semibold truncate">{user.fullName}</div>
                <div className="text-[11px] text-slate-500 truncate">{user.role}</div>
              </div>
              <button
                onClick={handleLogout}
                title="Sign out"
                className="p-1.5 rounded-lg text-slate-500 hover:text-rose-500 hover:bg-rose-500/10"
              >
                <LogOut className="h-4 w-4" />
              </button>
            </div>
          )}
        </div>
      </aside>

      <main className="flex-1 p-6 lg:p-8 overflow-y-auto">
        <Outlet />
      </main>
    </div>
  );
}
