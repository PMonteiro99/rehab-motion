import { CartesianGrid, Line, LineChart, ReferenceArea, ReferenceLine, ResponsiveContainer, Tooltip, XAxis, YAxis } from "recharts";
import { num } from "../format.js";

function Tip({ active, payload, reps }) {
  if (!active || !payload?.length) return null;
  const d = payload[0].payload;
  const rep = reps.find((r) => d.t >= r.t_start && d.t <= r.t_end);
  return (
    <div className="tooltip">
      <div className="muted small">t = {num(d.t, 1, " s")}</div>
      <div><strong>{num(d.a, 0, "°")}</strong></div>
      {rep && <div className="small">Repetição {rep.n} · {rep.valid ? "✓ válida" : "✕ inválida"}</div>}
    </div>
  );
}

export default function AngleChart({ serie, reps, rest, target }) {
  if (!serie?.t?.length)
    return <p className="muted small">Esta sessão foi analisada antes de a curva ser guardada. Reenvie-a para ver o gráfico.</p>;

  const data = serie.t.map((t, i) => ({ t, a: serie.angulo[i] }));

  return (
    <div className="chart" role="img" aria-label="Ângulo da articulação ao longo da sessão, com as repetições assinaladas (tabela abaixo)">
      <ResponsiveContainer width="100%" height={320}>
        <LineChart data={data} margin={{ top: 16, right: 72, bottom: 8, left: 0 }}>
          <CartesianGrid stroke="var(--chart-grid)" vertical={false} />
          {reps.map((r) => (
            <ReferenceArea key={r.n} x1={r.t_start} x2={r.t_end} ifOverflow="hidden"
              fill={r.valid ? "var(--good-tint)" : "var(--bad-tint)"} fillOpacity={1} stroke="none"
              label={{ value: `${r.n}${r.valid ? "" : " ✕"}`, position: "insideTop", fill: "var(--ink-2)", fontSize: 11, fontFamily: "var(--font)" }} />
          ))}
          <XAxis dataKey="t" type="number" domain={["dataMin", "dataMax"]} unit=" s" tickCount={8}
                 tick={{ fill: "var(--ink-2)", fontSize: 12, fontFamily: "var(--font)" }} axisLine={{ stroke: "var(--chart-axis)" }} tickLine={false}
                 tickFormatter={(v) => Math.round(v)} />
          <YAxis unit="°" domain={[0, 180]} ticks={[0, 45, 90, 135, 180]}
                 tick={{ fill: "var(--ink-2)", fontSize: 12, fontFamily: "var(--font)" }} axisLine={false} tickLine={false} width={44} />
          {rest != null && <ReferenceLine y={rest} stroke="var(--ink-2)" strokeDasharray="4 4"
            label={{ value: `Repouso ${num(rest, 0, "°")}`, position: "right", fill: "var(--ink-2)", fontSize: 11, fontFamily: "var(--font)" }} />}
          {target != null && <ReferenceLine y={target} stroke="var(--ink-2)" strokeDasharray="4 4"
            label={{ value: `Alvo ${num(target, 0, "°")}`, position: "right", fill: "var(--ink-2)", fontSize: 11, fontFamily: "var(--font)" }} />}
          <Tooltip content={<Tip reps={reps} />} cursor={{ stroke: "var(--ink-2)", strokeWidth: 1 }} />
          <Line type="monotone" dataKey="a" stroke="var(--chart-line)" strokeWidth={2} dot={false}
                activeDot={{ r: 5, stroke: "var(--surface)", strokeWidth: 2 }} isAnimationActive={false} />
        </LineChart>
      </ResponsiveContainer>
      <div className="chart-key small muted">
        <span><i className="swatch good" /> repetição válida</span>
        <span><i className="swatch bad" /> repetição inválida (✕)</span>
        <span><i className="swatch dash" /> limiares do exercício</span>
      </div>
    </div>
  );
}
