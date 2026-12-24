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
    VideoCodec: 'compat',
    VideoContainer: 'mkv',
    AudioQuality: 'best',
    AudioEmbedCover: true,
    AudioCoverSquare: true,
    DownloadSubtitles: false,
    SubtitleMode: 'embed',
    MaxParallel: 1,
    MinFreeSpaceMB: 1024,
    RetryWithoutPostprocessing: true,
    LimitRateMBps: 0,
    ScanAfterDownload: true,
    CleanFilenames: true,
    CleanEmojis: true,
    CleanPipes: true,
    RemovePhrases: 'ganzer Film\nHD'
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
      if (u.startsWith('/YtDlp/CleanPreview')) return { result: 'Die große Reise - Abenteuer' }
      if (u.startsWith('/YtDlp/About')) return { version: '0.7.0.0' }
      if (u.startsWith('/YtDlp/Subscriptions/Check')) return null
      if (u.startsWith('/YtDlp/Subscriptions') && opts.type === 'POST') return { id: 'new-sub' }
      if (u.startsWith('/YtDlp/Subscriptions')) return { checking: false, items: [
        { id: 's1', name: 'Mein Kanal', url: 'https://www.youtube.com/@mein/videos', mode: 'video', mediaType: 'Serie', subFolder: 'Mein Kanal', targetPath: null, enabled: true, initialCount: 0, maxPerRun: 5, minDurationMinutes: 2, titleContains: '', titleExcludes: '', lastCheck: '2026-12-15T10:00:00Z', lastResult: '2 neu eingereiht, 1 übersprungen', seenCount: 3 }] }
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
    expect(wrapper.text()).not.toMatch(/vibe/i)
    ;['Suche', 'Abos', 'Downloads', 'Einstellungen', 'Logs', 'About'].forEach(t => expect(wrapper.text()).toContain(t))
    expect(document.querySelector('[data-testid=wizard]')).toBeNull()
  })

  it('öffnet den Assistenten bei Neuinstallation und speichert WizardCompleted beim Überspringen', async () => {
    installMocks({ wizardCompleted: false })
    await mountApp()
    const wiz = document.querySelector('[data-testid=wizard]')
    expect(wiz).not.toBeNull()
    expect(wiz.textContent).toContain('Willkommen')
    expect(wiz.textContent).not.toMatch(/vibe/i)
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

  it('zeigt Abos und legt ein neues Abo an', async () => {
    installMocks()
    await mountApp()
    await wrapper.get('[data-testid=tab-abos]').trigger('click')
    await flushPromises()
    const subs = wrapper.findAll('[data-testid=sub]')
    expect(subs).toHaveLength(1)
    expect(subs[0].text()).toContain('Mein Kanal')
    expect(subs[0].text()).toContain('2 neu eingereiht')

    await wrapper.get('[data-testid=sub-add]').trigger('click')
    await flushPromises()
    const dlg = document.querySelector('[data-testid=sub-dialog]')
    expect(dlg).not.toBeNull()

    // ungültige URL wird abgelehnt
    document.querySelector('[data-testid=sub-save]').click()
    await flushPromises()
    expect(document.querySelector('[data-testid=sub-error]')).not.toBeNull()
    expect(calls.some(c => c[0] === 'POST' && c[1].startsWith('/YtDlp/Subscriptions'))).toBe(false)

    const url = document.querySelector('[data-testid=sub-url]')
    url.value = 'https://www.youtube.com/@neuer'; url.dispatchEvent(new Event('input'))
    document.querySelector('[data-testid=sub-dialog] [data-testid=opt-type]').value = 'Serie'
    document.querySelector('[data-testid=sub-dialog] [data-testid=opt-type]').dispatchEvent(new Event('change'))
    await flushPromises()
    document.querySelector('[data-testid=sub-save]').click()
    await flushPromises()
    const post = calls.find(c => c[0] === 'POST' && c[1] === '/YtDlp/Subscriptions')
    const body = JSON.parse(post[2])
    expect(body.url).toBe('https://www.youtube.com/@neuer')
    expect(body.mediaType).toBe('Serie')
    expect(body.maxPerRun).toBe(5)
    expect(document.querySelector('[data-testid=sub-dialog]')).toBeNull()
  })

  it('startet die Prüfung eines Abos', async () => {
    installMocks()
    await mountApp()
    await wrapper.get('[data-testid=tab-abos]').trigger('click')
    await flushPromises()
    const btn = wrapper.findAll('button').find(b => b.text().includes('Jetzt prüfen'))
    await btn.trigger('click')
    await flushPromises()
    expect(calls.some(c => c[0] === 'POST' && c[1].startsWith('/YtDlp/Subscriptions/Check') && c[1].includes('id=s1'))).toBe(true)
  })

  it('zeigt im About-Tab Version, Herkunftshinweis und den Vibe-Coded-Hinweis', async () => {
    installMocks()
    await mountApp()
    await wrapper.get('[data-testid=tab-about]').trigger('click')
    await flushPromises()
    expect(wrapper.get('[data-testid=about-version]').text()).toBe('0.7.0.0')
    const t = wrapper.get('[data-testid=about]').element.parentElement.textContent
    expect(t).toContain('Add-on für Jellyfin')
    expect(t).toContain('weder vom yt-dlp-Team noch von YouTube')
    expect(t).toMatch(/Vibe-coded mit Claude/)
  })

  it('bereinigt Dateinamen: Einstellungen und Vorschau', async () => {
    installMocks()
    await mountApp()
    await wrapper.get('[data-testid=tab-settings]').trigger('click')
    await flushPromises()
    expect(wrapper.get('[data-testid=phrases]').element.value).toBe('ganzer Film\nHD')
    await wrapper.get('[data-testid=sample]').setValue('Test | Ganzer Film 🎬')
    await wrapper.get('[data-testid=preview-btn]').trigger('click')
    await flushPromises()
    expect(wrapper.get('[data-testid=preview-result]').text()).toBe('Die große Reise - Abenteuer')
    const post = calls.find(c => c[0] === 'POST' && c[1].startsWith('/YtDlp/CleanPreview'))
    const body = JSON.parse(post[2])
    expect(body.title).toBe('Test | Ganzer Film 🎬')
    expect(body.cleanEmojis).toBe(true)
    expect(body.removePhrases).toBe('ganzer Film\nHD')

    await wrapper.get('[data-testid=phrases]').setValue('Full Movie')
    await wrapper.get('[data-testid=save-btn]').trigger('click')
    await flushPromises()
    const save = calls.find(c => c[0] === 'SAVE')[1]
    expect(save.RemovePhrases).toBe('Full Movie')
    expect(save.CleanFilenames).toBe(true)

    await wrapper.get('[data-testid=clean-master]').setValue(false)
    expect(wrapper.find('[data-testid=phrases]').exists()).toBe(false)
  })

  it('weist darauf hin, dass bei selbst gewähltem Zielordner kein Typ-Ordner angelegt wird', async () => {
    installMocks()
    await mountApp()
    expect(wrapper.find('[data-testid=type-hint]').exists()).toBe(false)
    await wrapper.get('[data-testid=opt-type]').setValue('Serie')
    expect(wrapper.find('[data-testid=type-hint]').exists()).toBe(false)
    expect(wrapper.text()).toContain('legt der Medientyp einen eigenen Unterordner an')
    await wrapper.get('[data-testid=opt-target]').setValue('/media/filme')
    expect(wrapper.get('[data-testid=type-hint]').text()).toContain('kein Typ-Ordner')
  })

  it('Einstellungen: Auflösung, Codec, Container, Audio-Cover und Untertitel', async () => {
    installMocks()
    await mountApp()
    await wrapper.get('[data-testid=tab-settings]').trigger('click')
    await flushPromises()
    expect(wrapper.get('[data-testid=max-height]').element.value).toBe('1080')
    expect(wrapper.get('[data-testid=video-codec]').element.value).toBe('compat')
    expect(wrapper.find('[data-testid=subs-mode]').exists()).toBe(false)

    await wrapper.get('[data-testid=max-height]').setValue('0')
    await wrapper.get('[data-testid=video-codec]').setValue('best')
    await wrapper.get('[data-testid=video-container]').setValue('mp4')
    await wrapper.get('[data-testid=audio-quality]').setValue('320')
    await wrapper.get('[data-testid=audio-square]').setValue(false)
    await wrapper.get('[data-testid=subs-on]').setValue(true)
    await wrapper.get('[data-testid=subs-mode]').setValue('file')
    await wrapper.get('[data-testid=subs-auto]').setValue(true)
    expect(wrapper.find('[data-testid=audio-square]').exists()).toBe(true)
    await wrapper.get('[data-testid=audio-cover]').setValue(false)
    expect(wrapper.find('[data-testid=audio-square]').exists()).toBe(false)

    await wrapper.get('[data-testid=save-btn]').trigger('click')
    await flushPromises()
    const save = calls.find(c => c[0] === 'SAVE')[1]
    expect(save.MaxHeight).toBe(0)
    expect(save.VideoCodec).toBe('best')
    expect(save.VideoContainer).toBe('mp4')
    expect(save.AudioQuality).toBe('320')
    expect(save.AudioEmbedCover).toBe(false)
    expect(save.DownloadSubtitles).toBe(true)
    expect(save.SubtitleMode).toBe('file')
    expect(save.SubtitleAuto).toBe(true)
  })

  it('Einstellungen: Fehlerbehandlung und Mindest-Speicherplatz', async () => {
    installMocks()
    await mountApp()
    await wrapper.get('[data-testid=tab-settings]').trigger('click')
    await flushPromises()
    expect(wrapper.get('[data-testid=min-free]').element.value).toBe('1024')
    expect(wrapper.get('[data-testid=retry]').element.checked).toBe(true)
    expect(wrapper.get('[data-testid=verbose]').element.checked).toBe(false)
    await wrapper.get('[data-testid=min-free]').setValue('0')
    await wrapper.get('[data-testid=retry]').setValue(false)
    await wrapper.get('[data-testid=verbose]').setValue(true)
    await wrapper.get('[data-testid=save-btn]').trigger('click')
    await flushPromises()
    const save = calls.find(c => c[0] === 'SAVE')[1]
    expect(save.MinFreeSpaceMB).toBe(0)
    expect(save.RetryWithoutPostprocessing).toBe(false)
    expect(save.VerboseLog).toBe(true)
  })
})
