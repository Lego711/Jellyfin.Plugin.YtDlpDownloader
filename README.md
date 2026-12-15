# Jellyfin yt-dlp Downloader (Grundgerüst)

## Bauen (Rechner mit .NET 10 SDK, nicht zwingend der Jellyfin-Server)
1. In der .csproj die Versionen von Jellyfin.Controller und Jellyfin.Model auf die installierte Jellyfin-Version setzen (Dashboard -> Info).
2. `dotnet publish -c Release -o publish`
3. Nur `publish/Jellyfin.Plugin.YtDlpDownloader.dll` und `meta.json` verwenden.

## Installieren (LXC)
    systemctl stop jellyfin
    mkdir -p /var/lib/jellyfin/plugins/YtDlpDownloader_0.4.0.0
    cp Jellyfin.Plugin.YtDlpDownloader.dll meta.json /var/lib/jellyfin/plugins/YtDlpDownloader_0.4.0.0/
    chown -R jellyfin:jellyfin /var/lib/jellyfin/plugins/YtDlpDownloader_0.4.0.0
    systemctl start jellyfin

## Tools (yt-dlp, deno, ffmpeg)
Alles wird über die Plugin-Seite installiert und aktualisiert (Ablage: `<Jellyfin-Datenordner>/ytdlp-tools/`).
- yt-dlp: Standalone-Binary von GitHub, mit SHA-256-Prüfung
- deno: nötig, damit yt-dlp YouTube-Abfragen lösen kann (wird per `--js-runtimes` übergeben)
- ffmpeg: optional; ohne eigenes ffmpeg wird das von Jellyfin benutzt. Der Download (BtbN-Build) braucht `xz-utils` im LXC (`apt install xz-utils`)
- Geplante Aufgabe "yt-dlp und deno aktualisieren" läuft täglich um 04:00 (Dashboard -> Geplante Aufgaben)
- Nur Linux x64/arm64, der Container braucht ausgehenden Zugriff auf github.com

## Zielordner
Muss in einer Jellyfin-Bibliothek liegen und für den Benutzer `jellyfin` beschreibbar sein
(bei Bind-Mounts in LXC: Rechte/UID-Mapping prüfen).

## Installation ohne Konsole (GitHub + Jellyfin-Weboberfläche)
1. Neues **öffentliches** GitHub-Repository anlegen, Inhalt dieses Ordners hochladen
   (Add file -> Upload files; der Ordner `.github/workflows/` mit `build.yml` muss mit hoch,
   sonst unter Add file -> Create new file den Pfad `.github/workflows/build.yml` eintippen und den Inhalt einfügen).
2. Repository -> Actions -> "Build und Release" -> Run workflow. Danach liegen ein Release mit der Plugin-ZIP
   und eine `manifest.json` im Repository.
3. In Jellyfin: Dashboard -> Plugins -> Repositories -> Hinzufügen
   - Name: yt-dlp Downloader
   - URL: https://raw.githubusercontent.com/<BENUTZER>/<REPO>/main/manifest.json
4. Dashboard -> Plugins -> Katalog -> "yt-dlp Downloader" installieren, Jellyfin neu starten.
Bei Änderungen: `version` in `meta.json` erhöhen und den Workflow erneut starten.
