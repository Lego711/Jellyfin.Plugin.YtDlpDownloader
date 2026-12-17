export const PLUGIN_ID = 'b7a1f3c2-5d4e-4c8a-9e61-3f2a7d9c1e55'

function client() {
  const c = window.ApiClient
  if (!c) throw new Error('Jellyfin ApiClient ist nicht verfügbar.')
  return c
}

function qs(params) {
  const s = new URLSearchParams()
  Object.entries(params || {}).forEach(([k, v]) => {
    if (v !== undefined && v !== null && v !== '') s.append(k, String(v))
  })
  const t = s.toString()
  return t ? '?' + t : ''
}

async function toError(e) {
  if (e && typeof e.text === 'function') {
    let t = ''
    try { t = (await e.text()).trim() } catch { /* ignorieren */ }
    try {
      const j = JSON.parse(t)
      if (typeof j === 'string') t = j
      else if (j && (j.message || j.title)) t = j.message || j.title
    } catch { /* kein JSON, Text unverändert lassen */ }
    return new Error(t || `HTTP ${e.status || ''}`.trim())
  }
  return e instanceof Error ? e : new Error(String(e))
}

async function request(type, path, { params, body, json = true } = {}) {
  const c = client()
  const opts = { type, url: c.getUrl(path + qs(params)) }
  if (body !== undefined) {
    opts.data = JSON.stringify(body)
    opts.contentType = 'application/json'
  }
  if (json) opts.dataType = 'json'
  try {
    const res = await c.ajax(opts)
    if (res && typeof res.json === 'function') {
      if (!json) return null
      try { return await res.json() } catch { return null }
    }
    return res
  } catch (e) {
    throw await toError(e)
  }
}

export const api = {
  async getConfig() {
    return client().getPluginConfiguration(PLUGIN_ID)
  },

  /** Lädt die aktuelle Konfiguration frisch und überschreibt nur die übergebenen Felder. */
  async saveConfig(patch) {
    const fresh = await client().getPluginConfiguration(PLUGIN_ID)
    const merged = { ...fresh, ...patch }
    await client().updatePluginConfiguration(PLUGIN_ID, merged)
    return merged
  },

  async libraries() {
    const folders = (await request('GET', 'Library/VirtualFolders')) || []
    const out = []
    folders.forEach(f => (f.Locations || []).forEach(p => out.push({ label: `${f.Name} – ${p}`, path: p })))
    return out
  },

  types: () => request('GET', 'YtDlp/Types'),
  search: (q, limit) => request('GET', 'YtDlp/Search', { params: { q, limit } }),
  download: payload => request('POST', 'YtDlp/Download', { body: payload }),
  jobs: () => request('GET', 'YtDlp/Jobs'),
  cancel: id => request('DELETE', `YtDlp/Jobs/${id}`, { json: false }),
  history: () => request('GET', 'YtDlp/History'),
  removeHistory: id => request('DELETE', `YtDlp/History/${id}`, { json: false }),
  clearHistory: () => request('DELETE', 'YtDlp/History', { json: false }),
  log: lines => request('GET', 'YtDlp/Log', { params: { lines } }),
  clearLog: () => request('DELETE', 'YtDlp/Log', { json: false }),
  tools: refresh => request('GET', 'YtDlp/Tools', { params: { refresh: refresh ? 'true' : '' } }),
  updateTools: (tools, onlyOutdated) => request('POST', 'YtDlp/Tools/Update', { body: { tools, onlyOutdated }, json: false }),
  checkPath: path => request('POST', 'YtDlp/CheckPath', { body: { path } }),
  cleanPreview: payload => request('POST', 'YtDlp/CleanPreview', { body: payload }),
  about: () => request('GET', 'YtDlp/About'),
  subscriptions: () => request('GET', 'YtDlp/Subscriptions'),
  saveSubscription: payload => request('POST', 'YtDlp/Subscriptions', { body: payload }),
  deleteSubscription: id => request('DELETE', `YtDlp/Subscriptions/${id}`, { json: false }),
  checkSubscriptions: id => request('POST', 'YtDlp/Subscriptions/Check', { params: { id }, json: false })
}
