export function resolveTarget(o) {
  if (!o) return ''
  return o.targetSel === '__custom' ? (o.customPath || '').trim() : (o.targetSel || '')
}

export function fmtDuration(sec) {
  if (sec == null || isNaN(sec)) return ''
  const s = Math.round(sec)
  const h = Math.floor(s / 3600)
  const m = Math.floor((s % 3600) / 60)
  const r = s % 60
  const mm = String(m).padStart(h ? 2 : 1, '0')
  const rr = String(r).padStart(2, '0')
  return h ? `${h}:${mm}:${rr}` : `${mm}:${rr}`
}

export function fmtDate(iso) {
  if (!iso) return ''
  const d = new Date(iso)
  return isNaN(d) ? '' : d.toLocaleString('de-DE')
}

export function parseTypes(text) {
  return (text || '')
    .split('\n')
    .map(l => l.trim())
    .filter(Boolean)
    .map(l => {
      const p = l.split('|')
      return { name: (p[0] || '').trim(), folder: (p[1] || '').trim(), template: (p[2] || '').trim() }
    })
}

export function serializeTypes(rows) {
  return rows
    .filter(r => r.name.trim() && r.folder.trim())
    .map(r => [r.name.trim(), r.folder.trim(), (r.template || '').trim()].join('|').replace(/\|$/, ''))
    .join('\n')
}
