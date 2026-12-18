import { CartesianGrid, Line, LineChart, ResponsiveContainer, Tooltip, XAxis, YAxis } from "recharts";
import { fmtDate, num, sessionDate } from "../format.js";

function Tip({ active, payload }) {
  if (!active || !payload?.length) return null;
  const d = payload[0].payload;
  return (
    <div className="tooltip">
      <div className="muted small">{fmtDate(d.date)}</div>
      <div><strong>{num(d.rom, 0, "°")}</strong> ROM médio</div>
      <div className="small">{d.valid}/{d.total} repetições válidas</div>
    </div>
  );
}

export default function ProgressChart({ sessions }) {
  const data = sessions.map((s, i) => ({
    i, date: sessionDate(s), label: fmtDate(sessionDate(s), false),
    rom: s.rom_mean, valid: s.reps_valid, total: s.reps_total,
  }));
  if (data.length < 2)
    return <p className="muted small">A evolução aparece a partir da 2.ª sessão deste exercício.</p>;

  return (
    <div className="chart" role="img" aria-label="Evolução do ROM médio por sessão (tabela de sessões abaixo)">
      <ResponsiveContainer width="100%" height={260}>
        <LineChart data={data} margin={{ top: 12, right: 16, bottom: 4, left: 0 }}>
          <CartesianGrid stroke="var(--chart-grid)" vertical={false} />
          <XAxis dataKey="label" tick={{ fill: "var(--ink-2)", fontSize: 12, fontFamily: "var(--font)" }} axisLine={{ stroke: "var(--chart-axis)" }} tickLine={false} />
          <YAxis unit="°" domain={[0, "auto"]} tick={{ fill: "var(--ink-2)", fontSize: 12, fontFamily: "var(--font)" }} axisLine={false} tickLine={false} width={44} />
          <Tooltip content={<Tip />} cursor={{ stroke: "var(--ink-2)", strokeWidth: 1 }} />
          <Line type="monotone" dataKey="rom" stroke="var(--chart-line)" strokeWidth={2}
                dot={{ r: 4, fill: "var(--chart-line)", stroke: "var(--surface)", strokeWidth: 2 }}
                activeDot={{ r: 6, stroke: "var(--surface)", strokeWidth: 2 }} isAnimationActive={false} />
        </LineChart>
      </ResponsiveContainer>
    </div>
  );
}
