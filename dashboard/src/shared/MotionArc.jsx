// RehabMotion · componentes visuais partilhados (cópia igual em dashboard/ e patient-ui/).
// Fonte de verdade: design/MotionArc.jsx. Depois de alterar, correr: node design/sync.mjs

// Direção do segmento fixo por articulação (graus, 0 = direita, sentido anti-horário).
// Cotovelo: braço na horizontal; ombro/anca/joelho: segmento fixo a apontar para baixo.
const FIXED_DIR = { Elbow: 180, Shoulder: -90, Hip: -90, Knee: -90 };

function fixedDir(joint = "") {
  const k = Object.keys(FIXED_DIR).find((key) => joint.includes(key));
  return k ? FIXED_DIR[k] : 180;
}

const rad = (d) => (d * Math.PI) / 180;
const pt = (cx, cy, deg, r) => [cx + r * Math.cos(rad(deg)), cy - r * Math.sin(rad(deg))];
const f = (n) => n.toFixed(1);

// Diagrama do movimento: segmento fixo, posição inicial (tracejada), posição alvo e o arco entre as duas.
export function MotionArc({ joint, start, target, size = 96, className = "", title }) {
  const s = Number(start), t = Number(target);
  if (!Number.isFinite(s) || !Number.isFinite(t)) return null;

  const cx = 60, cy = 60, len = 52, rArc = 30;
  const d0 = fixedDir(joint);
  const a1 = d0 - s;             // direção do segmento móvel no início
  const a2 = d0 - t;             // ... no alvo
  const [fx, fy] = pt(cx, cy, d0, len);
  const [sx, sy] = pt(cx, cy, a1, len);
  const [tx, ty] = pt(cx, cy, a2, len);
  const [p1x, p1y] = pt(cx, cy, a1, rArc);
  const [p2x, p2y] = pt(cx, cy, a2, rArc);
  const delta = a2 - a1;
  const large = Math.abs(delta) > 180 ? 1 : 0;
  const sweep = delta > 0 ? 0 : 1;   // y do SVG cresce para baixo
  // ponta de seta tangente ao arco, no alvo
  const tan = a2 + (delta > 0 ? 90 : -90);
  const [h1x, h1y] = [p2x, p2y];
  const back = (deg) => pt(p2x, p2y, deg, 7);
  const [b1x, b1y] = back(tan + 180 - 28);
  const [b2x, b2y] = back(tan + 180 + 28);

  return (
    <svg className={`motion-arc ${className}`} width={size} height={size} viewBox="0 0 120 120"
         role="img" aria-label={title || `Movimento de ${s}° até ${t}°`}>
      <line x1={cx} y1={cy} x2={f(fx)} y2={f(fy)} className="ma-fixed" />
      <line x1={cx} y1={cy} x2={f(sx)} y2={f(sy)} className="ma-start" />
      <path d={`M ${f(p1x)} ${f(p1y)} A ${rArc} ${rArc} 0 ${large} ${sweep} ${f(p2x)} ${f(p2y)}`} className="ma-arc" />
      <path d={`M ${f(b1x)} ${f(b1y)} L ${f(h1x)} ${f(h1y)} L ${f(b2x)} ${f(b2y)}`} className="ma-arc" />
      <line x1={cx} y1={cy} x2={f(tx)} y2={f(ty)} className="ma-target" />
      <circle cx={cx} cy={cy} r="5.5" className="ma-pivot" />
    </svg>
  );
}

// Marca: o mesmo diagrama, reduzido (cotovelo de 165° para 70°).
export function BrandMark({ size = 30 }) {
  return (
    <svg width={size} height={size} viewBox="0 0 32 32" aria-hidden="true" className="brand-mark">
      <rect width="32" height="32" rx="8" fill="var(--ink)" />
      <path d="M6 20 H16" stroke="#fff" strokeWidth="2.6" strokeLinecap="round" />
      <path d="M16 20 L21.8 9.8" stroke="var(--mint)" strokeWidth="2.6" strokeLinecap="round" />
      <path d="M24.5 20 A8.5 8.5 0 0 0 20.2 12.6" fill="none" stroke="var(--mint)" strokeWidth="1.6" strokeLinecap="round" strokeDasharray="0.1 3" />
      <circle cx="16" cy="20" r="2.4" fill="#fff" />
    </svg>
  );
}

export function Brand({ role, as: Tag = "span", ...rest }) {
  return (
    <Tag className="rm-brand" {...rest}>
      <BrandMark />
      <span>RehabMotion</span>
      {role && <span className="rm-brand-role">{role}</span>}
    </Tag>
  );
}
