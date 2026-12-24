> **Hinweis:** Dieses Projekt ist "vibe-coded": Der gesamte Code stammt von Claude (Sonnet 5.5, Anthropic) und wurde nicht ausführlich getestet oder geprüft. Es ist **nicht für den Produktiveinsatz gedacht**. Nutzung auf eigene Gefahr.

# Jellyfin yt-dlp Downloader

Jellyfin-Plugin, das Videos und Audio per Suche oder URL mit **yt-dlp** herunterlädt und direkt in deine Bibliotheken legt. Läuft unter Linux (x64/arm64), getestet nur im Zusammenspiel mit Jellyfin 12.4 im LXC.

## Funktionen

- **Suche:** YouTube-Suche oder URL (Video, Playlist, andere Seiten) mit Trefferliste, Thumbnails, Mehrfachauswahl und "bereits geladen"-Markierung.
- **Medientypen:** Film, Serie, Konzert, Musik … legen beim Standard-Zielordner automatisch passende Unterordner an (frei konfigurierbar, plus optionaler Unterordner wie `Serienname/Staffel 01`). Wählst du einen Zielordner selbst aus, landet die Datei direkt dort, ohne zusätzlichen Typ-Ordner.
- **Zielordner:** Standardordner in den Einstellungen, pro Download wählbar aus deinen Bibliotheken oder als eigener Pfad.
- **Abos:** Kanäle und Playlists beobachten, neue Videos werden automatisch eingereiht (Filter nach Titel und Mindestlänge, Limit pro Prüfung, Prüfung alle 6 Stunden per geplanter Aufgabe).
- **Downloads:** Warteschlange mit Fortschritt, Geschwindigkeit, Restzeit, Abbrechen, parallelen Downloads und Verlauf (erneut laden, entfernen).
- **Dateinamen:** Titel werden vor dem Speichern bereinigt: senkrechte Striche, Emojis und Füllphrasen wie "ganzer Film" oder "Full Movie" fliegen raus (Liste frei editierbar, mit Vorschau).
- **Tools:** yt-dlp, deno und ffmpeg lassen sich im Plugin installieren und aktualisieren, yt-dlp und deno auch täglich automatisch (geplante Aufgabe).
- **Video:** Maximale Auflösung (bis "beste verfügbare"), Codec-Vorliebe (H.264 für beste Kompatibilität oder AV1/VP9 für beste Qualität) und Container (mkv oder mp4).
- **Audio (mp3):** Qualität von 128 kbit/s bis beste VBR, das Thumbnail wird als Cover eingebettet, auf Wunsch mittig auf 1:1 zugeschnitten.
- **Untertitel:** Sprachen frei wählbar, wahlweise eingebettet oder als separate .srt-Datei, auf Wunsch auch automatisch erzeugte.
- **Fehlerbehandlung:** Scheitert die Nachbearbeitung mit ffmpeg, wird automatisch noch einmal ohne Metadaten, Thumbnail und Untertitel versucht. Fehler erscheinen mit den letzten Zeilen der yt-dlp-Ausgabe im Reiter Logs, optional mit ausführlicher Protokollierung. Vor jedem Download wird der freie Speicher im Zielordner geprüft.
- **Weitere Einstellungen:** Geschwindigkeitslimit, parallele Downloads, Playlists, Bibliotheksscan nach dem Download.
- **Logs:** Plugin-Meldungen direkt im Dashboard.
- **About:** Versionsnummer, Herkunftshinweis und Projektlinks.
- **Einrichtungs-Assistent:** führt beim ersten Start durch Tools, Zielordner und Medientypen.

Dieses Plugin ist ein Add-on für Jellyfin. Es stammt weder vom yt-dlp-Team noch von YouTube und steht in keiner Verbindung zu diesen.

## Installation (ohne Konsole, über GitHub und die Jellyfin-Weboberfläche)

1. Öffentliches GitHub-Repository anlegen und den Inhalt dieses Ordners hochladen. Der versteckte Ordner `.github/workflows/` muss mit hoch.
2. Unter *Actions → Build und Release → Run workflow* starten. Der Workflow baut das Plugin, legt ein Release an und schreibt eine `manifest.json` ins Repository.
3. In Jellyfin: *Dashboard → Plugins → Repositories → Hinzufügen*
   - URL: `https://raw.githubusercontent.com/<BENUTZER>/<REPO>/main/manifest.json`
4. *Plugins → Katalog* → "yt-dlp Downloader" installieren, Jellyfin neu starten.
5. Der Assistent startet beim ersten Öffnen automatisch.

Bei Änderungen: `version` in `meta.json` erhöhen und den Workflow erneut starten.

## Rechte im LXC

Jellyfin muss in den Zielordnern schreiben dürfen. Bei Bind-Mounts in unprivilegierten Containern sind die UIDs verschoben: UID/GID von `jellyfin` im Container mit `id jellyfin` ermitteln und auf dem Proxmox-Host `chown -R <100000+UID>:<100000+GID> /pfad` setzen. Im Plugin prüft "Schreibrechte prüfen" den Pfad.

## Entwicklung

Die Oberfläche ist eine Vue-3-App in `Configuration/Web/VueJS/`. Das fertig gebaute Bundle `Configuration/Web/YtDlpDownloaderVue.js` liegt im Repository und wird in die DLL eingebettet, der GitHub-Build braucht also kein Node.

    cd Configuration/Web/VueJS
    npm install
    npm test                # Oberflächen-Tests (Vitest)
    npm run build           # erzeugt dist/YtDlpDownloaderVue.js
    cp dist/YtDlpDownloaderVue.js ../YtDlpDownloaderVue.js

Das Plugin selbst (C#, .NET 10) wird mit `dotnet publish -c Release` gebaut. Die Paketversionen von `Jellyfin.Controller` und `Jellyfin.Model` in der `.csproj` müssen zur Jellyfin-Version passen.

## Danksagung

Aufbau und Bedienkonzept der Oberfläche (Tabs, einklappbare Einstellungen, Einrichtungs-Assistent) sind angelehnt an [jellyfin-plugin-MediathekViewDL](https://github.com/CatNoir2006/jellyfin-plugin-MediathekViewDL) von CatNoir2006 (GPL-3.0). Der Code dieses Projekts wurde eigenständig geschrieben, es wurde kein Quelltext von dort übernommen.
