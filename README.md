# Yomi

`Yomi` (yomi-gui) is a .NET web interface for searching, watching, and downloading anime from your own computer. It uses [Yomi.to](https://yomi.to/) watch routes and [MegaPlay](https://megaplay.buzz/) for playback sources, with search and episode metadata from [AniList](https://anilist.co/).

It is the graphical successor of [yomi-cli](https://github.com/VANTASEED/yomi-cli). It is a standalone application: yomi-cli, a POSIX shell, and Python are not needed. The visual language follows [Autonomuse](https://github.com/VANTASEED/autonomuse), also by VANTASEED.

## Features

- Search anime through AniList metadata, or browse what is trending.
- Play subbed or dubbed episodes.
- Select video quality.
- Watch in the browser, with a choice of servers.
- Watch with mpv, VLC, IINA, Syncplay, or another URL-capable player.
- Choose a subtitle track, disable subtitles, and persist the selection.
- Continue from history, including an existing yomi-cli history.
- Select individual episodes or ranges.
- Download episodes with `yt-dlp` or `ffmpeg`, with a queue and live progress.
- Use `ani-skip` with mpv to skip openings when supported.
- Relay HLS streams and WebVTT subtitles inside the application when required by the player.
- Start from a terminal launcher, or by double-clicking the published executable on a Linux desktop.
- Change accent and card colours, panel opacity and blur, and the wallpaper of each section.

## Installation

Yomi does not publish distro packages in this repository. Build it from a checked-out copy with the [.NET 10 SDK](https://dotnet.microsoft.com/download), then install the optional programs for your platform.

### Linux

Publish a self-contained build:

```sh
dotnet publish src/YomiGui -c Release -r linux-x64 --self-contained -p:PublishSingleFile=true -o publish/linux-x64
```

Then run `./Yomi.sh`, or start `publish/linux-x64/YomiGui` directly. The published build does not need .NET to be installed. Keep the files in `publish/linux-x64` together.

### Debian and Ubuntu

```sh
sudo apt update
sudo apt install mpv ffmpeg yt-dlp
```

### Fedora

Enable the repositories that provide your preferred media player, then install:

```sh
sudo dnf install mpv ffmpeg yt-dlp
```

Use `vlc` instead of or in addition to `mpv` if VLC is your preferred player.

### Arch Linux and SteamOS

On Arch Linux:

```sh
sudo pacman -S --needed mpv ffmpeg yt-dlp
```

On Steam Deck, mpv can be installed as `io.mpv.Mpv` from Discover or Flathub. Yomi detects the Flatpak when no `mpv` command is on `PATH`.

### openSUSE

```sh
sudo zypper install mpv ffmpeg yt-dlp
```

### Windows

```sh
dotnet publish src/YomiGui -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -o publish/win-x64
```

Then start `publish\win-x64\YomiGui.exe`. Install mpv or VLC, plus `yt-dlp` or `ffmpeg` for downloads, and keep them on `PATH`.

The Windows build can be produced from Linux but has not yet been tested on a Windows machine.

### macOS

The code includes IINA, VLC, and Syncplay detection for macOS, but Yomi has not been built or tested there.

## Dependencies

Required:

- .NET 10 SDK to build or run from source
- Network access to AniList and the playback services

Browser playback needs nothing else; [hls.js](https://github.com/video-dev/hls.js) ships with the application.

Optional:

- `mpv` or `VLC` for local playback
- `iina` on macOS
- `Syncplay`
- `yt-dlp` or `ffmpeg` for downloads
- `ani-skip` for mpv intro skipping

The Tools section of the Settings page shows which of these were found.

## Usage

```sh
# Run from source, then open http://localhost:5230
dotnet run --project src/YomiGui

# Start the published build in the terminal launcher
./Yomi.sh

# Plain log output instead of the launcher
./Yomi.sh --plain

# Do not open the browser at start
./Yomi.sh --no-browser

# Listen on another port
./Yomi.sh --urls http://localhost:5240

# Show the launcher options
./Yomi.sh --help
```

### Terminal launcher

When started in a terminal, Yomi shows its address, folders, history, current playback, and downloads.

| Key | Action |
| --- | --- |
| `O` | Open Yomi in the browser |
| `D` | Open the download folder |
| `L` | Show or hide the log |
| `A` | Toggle opening the browser at start |
| `S` | Stop the local player |
| `Q` or `Ctrl+C` | Quit |

On a Linux desktop, double-clicking the executable reopens it in a terminal window. If Yomi is already running on the same port, a second start offers to open it in the browser or to stop it and start again.

### In the browser

| Page | Purpose |
| --- | --- |
| Dashboard | Choose sub or dub, search, and continue watching |
| Anime | Trending titles and search results; each title opens its details and episode grid |
| History | Resume, remove, or clear watched series |
| Downloads | Follow, stop, or retry queued downloads |
| Settings | Playback, subtitles, downloads, tools, and personalization |

## Metadata and playback

Search and episode metadata are retrieved from AniList. Yomi.to and MegaPlay resolve the HLS video and subtitle streams. For an airing series, released episodes are derived from the next scheduled episode, so current episodes remain selectable.

The browser can watch from any of these servers, chosen on the watch page:

| Server | Player | Subtitle positioning | English subtitles |
| --- | --- | --- | --- |
| AniEmbed (default) | provider's own, in a frame | yes | yes |
| Yomi Player | built into Yomi | no | selectable |
| Flixera | provider's own, in a frame | yes | yes |
| CineXtream | provider's own, in a frame | no subtitles by default | none by default |

The framed players are third-party pages. They run in a sandbox that blocks pop-ups, and their quality and subtitle settings are chosen inside them. Availability and behaviour can differ between titles and change without notice; the table reflects a check of a single episode.

Local players and downloads always use the Yomi Player stream.

## Subtitles

Subtitles start enabled and prefer the `English` track. With the Yomi Player server, choose another available track or `Off` from the Subtitles menu on the watch page. The preferred language label can also be changed in Settings.

The selection is saved in the `subtitles` file of the data directory and reused for later episodes.

VLC receives a temporary local WebVTT file. mpv and other URL-capable players receive the local relay URL directly.

## Configuration

Most options are changed on the Settings page. The following environment variables are also read:

| Variable | Purpose | Default |
| --- | --- | --- |
| `YOMI_GUI_CONFIG_DIR` | Data directory | `$XDG_CONFIG_HOME/yomi-gui`, `%APPDATA%\yomi-gui` on Windows, or `~/.config/yomi-gui` |
| `YOMI_CLI_HIST_DIR` | yomi-cli directory to import from on first start | `$XDG_STATE_HOME/yomi-cli` or `~/.local/state/yomi-cli` |
| `NO_COLOR` | Draw the terminal launcher without colour | unset |

The data directory holds:

| Path | Contents |
| --- | --- |
| `settings.json` | Application and appearance settings |
| `history.tsv` | Watch history |
| `subtitles` | Subtitle selection |
| `playback.log` | Playback log |
| `wallpapers/` | Uploaded section wallpapers |
| `keys/` | Cookie protection keys; keep these private |

Downloads are saved to `~/Videos/Yomi` unless another folder is set in Settings.

An existing yomi-cli history and subtitle selection are copied on first start. The yomi-cli files are never modified.

### Network exposure

Yomi listens on `localhost` only by default and has no sign-in. Do not expose it to a network.

## Development

```sh
dotnet build
```

| Path | Contents |
| --- | --- |
| `src/YomiGui/Components/` | Blazor pages, layouts, and shared components |
| `src/YomiGui/Launcher/` | Terminal launcher and desktop start handling |
| `src/YomiGui/Services/` | Metadata, history, players, downloads, and settings |
| `src/YomiGui/Services/Provider/` | Provider addresses, source decryption, stream resolution, and servers |
| `src/YomiGui/Services/Streaming/` | HLS, subtitle, and transport stream relay |

If playback stops working because a provider changed, start with `ProviderOptions.cs`, `ProviderClient.cs`, and `Services/Streaming/`. Provider fixes made in yomi-cli are not picked up automatically and must be ported.

## Disclaimer

Yomi only requests and plays resources supplied by external websites. It does not host or distribute video or subtitle files. It is not affiliated with any of the services it contacts. Use the software only where permitted by applicable law and the terms of the services involved. The software is provided without warranty; see [LICENSE](LICENSE).

## Attribution

Yomi is a derivative work of [yomi-cli](https://github.com/VANTASEED/yomi-cli), which is itself a derivative work of [ani-cli](https://github.com/pystardust/ani-cli). yomi-cli provided the provider routes, source resolution, relay behaviour, subtitle handling, and history format that this application reimplements in C#; ani-cli provided the original workflow, player integration patterns, history flow, and GPL-3.0-licensed foundation behind it. This project keeps the original credit and GPL-3.0 license; see [ATTRIBUTION.md](ATTRIBUTION.md) and [LICENSE](LICENSE).

## Contributing

Before opening a pull request:

- Run `dotnet build`. Warnings are treated as errors in the application project.
- Exercise the affected user path, not only the build. For playback changes, note the player or server, operating system, episode, and whether subtitles were enabled.
- Update this README when behaviour or configuration changes.
- Keep the yomi-cli and ani-cli attribution and the GPL-3.0 license intact.
- Do not commit provider credentials, personal history files, cookies, build output, or media.
