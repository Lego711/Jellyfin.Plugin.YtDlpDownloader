import { describe, it, expect, beforeEach, afterEach } from 'vitest'
import { mount, flushPromises } from '@vue/test-utils'
import App from '../App.vue'

let calls
let wrapper
let cfg

function installMocks({ wizardCompleted = true } = {}) {
  calls = []
  cfg = {
    WizardCompleted: wizardCompleted,
    UseManagedTools: true,
    AutoUpdateTools: true,
    YtDlpPath: '/usr/local/bin/yt-dlp',
    FfmpegPath: '',
    DownloadPath: '/media/downloads',
    OutputTemplate: '%(uploader)s/%(title)s [%(id)s].%(ext)s',
    MediaTypes: 'Film|Filme|\nSerie|Serien|%(title)s.%(ext)s',
    MaxHeight: 1080,
    MaxParallel: 1,
    LimitRateMBps: 0,
    ScanAfterDownload: true
  }
  window.ApiClient = {
    getUrl: p => '/' + p,
    getPluginConfiguration: async () => ({ ...cfg }),
    updatePluginConfiguration: async (_id, c) => { calls.push(['SAVE', c]); cfg = c },
    ajax: async opts => {
      calls.push([opts.type, opts.url, opts.data])
      const u = opts.url
      if (u.startsWith('/Library/VirtualFolders')) return [{ Name: 'Filme', Locations: ['/media/filme'] }]
      if (u.startsWith('/YtDlp/Types')) return ['Film', 'Serie']
      if (u.startsWith('/YtDlp/Search')) return [
        { id: 'a', title: 'Erstes Video', channel: 'Kanal A', duration: 125, thumbnail: 'http://x/t.jpg', url: 'https://www.youtube.com/watch?v=aaaaaaaaaaa', site: 'Youtube', downloaded: true },
        { id: 'b', title: 'Zweites Video', channel: 'Kanal B', duration: 3700, thumbnail: null, url: 'https://www.youtube.com/watch?v=bbbbbbbbbbb', site: 'Youtube', downloaded: false }
      ]
      if (u.startsWith('/YtDlp/Download')) return { id: '1' }
      if (u.startsWith('/YtDlp/Jobs')) return [{ id: 'j1', title: 'Läuft gerade', mode: 'video', state: 'Running', progress: 42, speed: '2MiB/s', eta: '00:10', folder: '/media/downloads' }]
      if (u.startsWith('/YtDlp/History')) return [{ id: 'h1', title: 'Fertiges Video', url: 'https://x', mode: 'video', mediaType: 'Film', folder: '/media/downloads/Filme', state: 'Done', finished: '2026-12-15T10:00:00Z' }]
      if (u.startsWith('/YtDlp/Log')) return [{ time: '2026-12-15T10:00:00Z', level: 'INFO', message: 'Plugin gestartet' }]
      if (u.startsWith('/YtDlp/Tools')) return { busy: false, message: '', tools: [
        { name: 'yt-dlp', path: '/data/yt-dlp', installed: '2026.12.01', latest: '2026.12.10', managed: true, updateAvailable: true },
        { name: 'deno', path: 'deno', installed: null, latest: '2.5.6', managed: false, updateAvailable: false },
        { name: 'ffmpeg', path: '/usr/bin/ffmpeg', installed: '7.1', latest: null, managed: false, updateAvailable: false }] }
      if (u.startsWith('/YtDlp/CheckPath')) return { ok: true, message: 'Schreibzugriff OK.' }
      return null
    }
  }
}

async function mountApp() {
  wrapper = mount(App, { attachTo: document.body })
  await flushPromises()
}

beforeEach(() => { document.body.innerHTML = '' })
afterEach(() => { wrapper?.unmount(); wrapper = null })

describe('yt-dlp Downloader UI', () => {
  it('zeigt Titel, Tabs und keinen Assistenten, wenn er abgeschlossen ist', async () => {
    installMocks()
    await mountApp()
    expect(wrapper.text()).toContain('yt-dlp Downloader')
    expect(wrapper.text()).toContain('Vibe-coded')
    ;['Suche', 'Downloads', 'Einstellungen', 'Logs'].forEach(t => expect(wrapper.text()).toContain(t))
    expect(document.querySelector('[data-testid=wizard]')).toBeNull()
  })

  it('öffnet den Assistenten bei Neuinstallation und speichert WizardCompleted beim Überspringen', async () => {
    installMocks({ wizardCompleted: false })
    await mountApp()
    const wiz = document.querySelector('[data-testid=wizard]')
    expect(wiz).not.toBeNull()
    expect(wiz.textContent).toContain('Willkommen')
    ;[...wiz.querySelectorAll('button')].find(b => b.textContent.includes('Überspringen')).click()
    await flushPromises()
    const save = calls.find(c => c[0] === 'SAVE')
    expect(save[1].WizardCompleted).toBe(true)
    expect(document.querySelector('[data-testid=wizard]')).toBeNull()
  })

  it('führt durch alle Assistenten-Schritte und speichert Pfad und Typen', async () => {
    installMocks({ wizardCompleted: false })
    await mountApp()
    const click = txt => [...document.querySelectorAll('[data-testid=wizard] button')].find(b => b.textContent.includes(txt)).click()
    click('Weiter'); await flushPromises()
    expect(document.querySelector('[data-testid=wizard]').textContent).toContain('Tools installieren')
    click('Weiter'); await flushPromises()
    const input = document.querySelector('[data-testid=wizard] [data-testid=path-input]')
    input.value = '/media/neu'; input.dispatchEvent(new Event('input'))
    click('Weiter'); await flushPromises()
    document.querySelector('[data-testid=wiz-types]').click()
    click('Weiter'); await flushPromises()
    click('Fertig'); await flushPromises()
    const save = calls.filter(c => c[0] === 'SAVE').pop()[1]
    expect(save.DownloadPath).toBe('/media/neu')
    expect(save.MediaTypes).toBe('')
    expect(save.WizardCompleted).toBe(true)
  })

  it('sucht, zeigt Treffer und reiht einen Download mit den Optionen ein', async () => {
    installMocks()
    await mountApp()
    const input = wrapper.get('[data-testid=search-input]')
    await input.setValue('test video')
    await wrapper.get('[data-testid=search-btn]').trigger('click')
    await flushPromises()
    const res = wrapper.findAll('[data-testid=result]')
    expect(res).toHaveLength(2)
    expect(res[0].text()).toContain('bereits geladen')
    expect(res[1].text()).toContain('1:01:40')

    await wrapper.get('[data-testid=opt-type]').setValue('Serie')
    await res[1].get('[data-testid=dl-btn]').trigger('click')
    await flushPromises()
    const post = calls.find(c => c[0] === 'POST' && c[1].startsWith('/YtDlp/Download'))
    const body = JSON.parse(post[2])
    expect(body.url).toContain('bbbbbbbbbbb')
    expect(body.mediaType).toBe('Serie')
    expect(body.mode).toBe('video')
  })

  it('zeigt Downloads und Verlauf', async () => {
    installMocks()
    await mountApp()
    await wrapper.get('[data-testid=tab-downloads]').trigger('click')
    await flushPromises()
    expect(wrapper.findAll('[data-testid=job]')).toHaveLength(1)
    expect(wrapper.text()).toContain('Läuft gerade')
    expect(wrapper.findAll('[data-testid=history]')).toHaveLength(1)
    expect(wrapper.text()).toContain('Fertiges Video')
  })

  it('zeigt Tools in den Einstellungen und speichert Medientypen', async () => {
    installMocks()
    await mountApp()
    await wrapper.get('[data-testid=tab-settings]').trigger('click')
    await flushPromises()
    const tools = wrapper.get('[data-testid=tools-table]').text()
    expect(tools).toContain('yt-dlp')
    expect(tools).toContain('Update')
    expect(tools).toContain('fehlt')
    expect(wrapper.findAll('[data-testid=types-table] tbody tr')).toHaveLength(2)
    await wrapper.get('[data-testid=save-btn]').trigger('click')
    await flushPromises()
    const save = calls.find(c => c[0] === 'SAVE')[1]
    expect(save.MediaTypes).toBe('Film|Filme\nSerie|Serien|%(title)s.%(ext)s')
    expect(save.DownloadPath).toBe('/media/downloads')
    expect(save.MaxParallel).toBe(1)
  })

  it('zeigt Logs', async () => {
    installMocks()
    await mountApp()
    await wrapper.get('[data-testid=tab-logs]').trigger('click')
    await flushPromises()
    expect(wrapper.get('[data-testid=logbox]').text()).toContain('Plugin gestartet')
  })
})
