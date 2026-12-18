// Modo demonstração do dashboard: um cliente Supabase falso, em memória, com dados de exemplo.
// Ativar com VITE_DEMO=1 (ex.: "VITE_DEMO=1 npm run dev" ou no ficheiro .env).
// Serve para rever o design e apresentar sem ligação à base de dados. Nada é gravado.

const iso = (daysAgo, hour = 10) => {
  const d = new Date(); d.setDate(d.getDate() - daysAgo); d.setHours(hour, 12, 0, 0);
  return d.toISOString();
};

function makeSession(id, patient_id, exercise, name, joint, daysAgo, rom, valid, total, reviewed) {
  const reps = [];
  const t = [], ang = [];
  const hi = 160, lo = 160 - rom;
  for (let i = 0; i < total; i++) {
    const t0 = 2 + i * 4.2;
    const ok = i < valid;
    reps.push({ n: i + 1, t_start: t0, t_peak: t0 + 1.8, t_end: t0 + 3.6, duration_s: 3.6,
      peak_angle: ok ? lo : lo + 22, rest_angle: hi, rom: ok ? rom : rom - 22, vel_max: 95 + (i % 3) * 8,
      reached_target: ok, returned_rest: true, valid: ok });
  }
  for (let k = 0; k <= 36 * 10; k++) {
    const tt = k / 10;
    const i = Math.floor((tt - 2) / 4.2), ph = ((tt - 2) % 4.2) / 3.6;
    const depth = i >= 0 && i < total ? (i < valid ? rom : rom - 22) : 0;
    const a = tt < 2 || ph > 1 || i >= total ? hi : hi - depth * Math.sin(Math.PI * ph);
    t.push(tt); ang.push(a + Math.sin(tt * 7) * 1.5);
  }
  return {
    id, uid: `demo${id}`, patient_id, exercise, exercise_name: name, joint,
    started_at: iso(daysAgo), analyzed_at: iso(daysAgo), duration_s: 38, reps_goal: 8,
    reps_total: total, reps_valid: valid, pct_valid: (valid / total) * 100, rom_mean: rom - 3, rom_max: rom + 4,
    peak_mean: lo + 2, rep_duration_mean: 3.6, frames_valid_pct: 96, fps_real: 29.4, reviewed,
    warnings: valid < total ? ["2 repetições não chegaram ao ângulo alvo."] : [],
    rest_threshold: 148, target_threshold: 70, calib_raw_rest: 171, calib_raw_flex: 52, reps_game: valid,
    specialist_notes: reviewed ? "Boa amplitude. Manter o plano." : null,
    result_json: { serie: { t, angulo: ang } }, repetitions: reps,
  };
}

const db = {
  exercises: [
    { code: "FlexaoCotovelo", name: "Flexão do cotovelo", joint: "RightElbow", default_start_angle: 175, default_target_angle: 45, default_reps: 10, active: true },
    { code: "AbducaoOmbro", name: "Abdução do ombro", joint: "RightShoulder", default_start_angle: 10, default_target_angle: 90, default_reps: 10, active: true },
  ],
  patients: [
    { id: 1, code: "P001", birth_year: 1951, weight_kg: 72.5, height_cm: 168, notes: "Pós-operatório do cotovelo direito (6 semanas).", pin_updated_at: iso(9) },
    { id: 2, code: "P002", birth_year: 1946, weight_kg: 64, height_cm: 158, notes: null, pin_updated_at: iso(3) },
    { id: 3, code: "P003", birth_year: 1968, weight_kg: 88, height_cm: 181, notes: null, pin_updated_at: null },
  ],
  prescriptions: [
    { id: 1, patient_id: 1, exercise_code: "FlexaoCotovelo", reps: 8, start_angle: 160, target_angle: 60, active: true },
    { id: 2, patient_id: 1, exercise_code: "AbducaoOmbro", reps: 10, start_angle: 15, target_angle: 80, active: true },
    { id: 3, patient_id: 2, exercise_code: "AbducaoOmbro", reps: 8, start_angle: 10, target_angle: 70, active: true },
  ],
  sessions: [
    makeSession(1, 1, "FlexaoCotovelo", "Flexão do cotovelo", "RightElbow", 14, 72, 6, 8, true),
    makeSession(2, 1, "FlexaoCotovelo", "Flexão do cotovelo", "RightElbow", 10, 80, 7, 8, true),
    makeSession(3, 1, "FlexaoCotovelo", "Flexão do cotovelo", "RightElbow", 6, 86, 8, 8, true),
    makeSession(4, 1, "FlexaoCotovelo", "Flexão do cotovelo", "RightElbow", 1, 94, 6, 8, false),
    makeSession(5, 2, "AbducaoOmbro", "Abdução do ombro", "RightShoulder", 2, 55, 8, 8, false),
  ],
  patient_messages: [
    { id: 1, patient_id: 1, session_uid: "demo3", kind: "elogio", body: "Ótima sessão! Já chega perto do alvo em todas as repetições.", created_at: iso(5, 18), read_at: iso(4, 9) },
  ],
};

const user = { id: "demo-user", email: "carla.fernandes@clinica.pt" };
const session = { user };

function withRelations(table, row) {
  if (table === "patients") {
    return { ...row,
      sessions: db.sessions.filter((s) => s.patient_id === row.id),
      prescriptions: db.prescriptions.filter((p) => p.patient_id === row.id) };
  }
  if (table === "sessions") {
    const p = db.patients.find((x) => x.id === row.patient_id);
    return { ...row, patients: { id: p?.id, code: p?.code } };
  }
  return { ...row };
}

const get = (row, col) => col.split(".").reduce((v, k) => (v == null ? v : v[k]), row);

class Query {
  constructor(table) { this.table = table; this.filters = []; this.op = "select"; this.mode = "many"; this.sort = null; }
  select() { if (this.op === "select") this.op = "select"; this.returning = true; return this; }
  eq(col, val) { this.filters.push((r) => get(r, col) === val); return this; }
  order(col, opts = {}) { this.sort = { col, asc: opts.ascending !== false }; return this; }
  limit() { return this; }
  maybeSingle() { this.mode = "maybe"; return this; }
  single() { this.mode = "single"; return this; }
  insert(values) { this.op = "insert"; this.values = values; return this; }
  update(values) { this.op = "update"; this.values = values; return this; }
  delete() { this.op = "delete"; return this; }
  then(resolve, reject) { return Promise.resolve().then(() => this.run()).then(resolve, reject); }

  run() {
    const rows = db[this.table];
    if (!rows) return { data: null, error: { message: `Tabela ${this.table} não existe no modo demo.` } };
    if (this.op === "insert") {
      const list = (Array.isArray(this.values) ? this.values : [this.values]).map((v) => ({
        id: Math.max(0, ...rows.map((r) => r.id || 0)) + 1, created_at: new Date().toISOString(), read_at: null, ...v,
      }));
      rows.push(...list);
      return this.shape(list.map((r) => withRelations(this.table, r)));
    }
    let matched = rows.filter((r) => this.filters.every((f) => f(withRelations(this.table, r))));
    if (this.op === "update") { matched.forEach((r) => Object.assign(r, this.values)); }
    if (this.op === "delete") { db[this.table] = rows.filter((r) => !matched.includes(r)); return { data: null, error: null }; }
    let out = matched.map((r) => withRelations(this.table, r));
    if (this.sort) {
      const { col, asc } = this.sort;
      out.sort((a, b) => (a[col] > b[col] ? 1 : a[col] < b[col] ? -1 : 0) * (asc ? 1 : -1));
    }
    return this.shape(out);
  }

  shape(list) {
    const data = JSON.parse(JSON.stringify(list));
    if (this.mode === "many") return { data, error: null };
    if (this.mode === "single" && data.length !== 1) return { data: null, error: { message: "Registo não encontrado." } };
    return { data: data[0] ?? null, error: null };
  }
}

export const demoClient = {
  from: (table) => new Query(table),
  rpc: async (name) => (name === "set_patient_pin"
    ? { data: String(Math.floor(100000 + Math.random() * 899999)), error: null }
    : { data: null, error: { message: `RPC ${name} não existe no modo demo.` } }),
  auth: {
    getSession: async () => ({ data: { session } }),
    getUser: async () => ({ data: { user } }),
    onAuthStateChange: () => ({ data: { subscription: { unsubscribe() {} } } }),
    signInWithPassword: async () => ({ error: null }),
    signOut: async () => ({ error: null }),
  },
};
