# Attribution

Yomi (yomi-gui) is a derivative work of [yomi-cli](https://github.com/VANTASEED/yomi-cli) by VANTASEED. yomi-cli is in turn a derivative work of [ani-cli](https://github.com/pystardust/ani-cli), originally published by the ani-cli contributors under the GNU GPL-3.0 license.

This project retains that license and acknowledges both projects.

- **ani-cli** provided the interactive episode workflow, player dispatch structure, history handling, and related implementation patterns that formed the starting point of the lineage.
- **yomi-cli** provided the Yomi.to watch routes, MegaPlay playback resolution, the HLS and subtitle relay behaviour, subtitle selection and persistence, and the history format that Yomi reimplements in C#.

Yomi is a separate .NET application with its own web interface, terminal launcher, and download queue. Neither yomi-cli nor ani-cli is included in this repository as an executable or source tree.

## Recommendations

The seasonal rankings and picture galleries are adapted from the anime features of [Yomi Recommends](https://github.com/VANTASEED/yomi-recommends) by VANTASEED, reimplemented in C#. Trailer frames come from YouTube and episode screenshots from Crunchyroll, through the addresses AniList lists. Artwork belongs to its respective owners.

## Studio assets

The VHS tape artwork and the VANTASEED Studio logo come from [Autonomuse](https://github.com/VANTASEED/autonomuse) by VANTASEED, whose visual language this interface follows.

## Bundled third-party components

| Component | License | License text |
| --- | --- | --- |
| [hls.js](https://github.com/video-dev/hls.js) 1.5.20 | Apache-2.0 | [LICENSE.txt](src/YomiGui/wwwroot/lib/hls/LICENSE.txt) |
| [Asap Condensed](https://fonts.google.com/specimen/Asap+Condensed) | SIL Open Font License 1.1 | [OFL.txt](src/YomiGui/wwwroot/fonts/OFL.txt) |

## External services and programs

Metadata comes from [AniList](https://anilist.co/). Playback sources and framed players are supplied by third-party websites. Yomi can hand work to mpv, VLC, IINA, Syncplay, yt-dlp, ffmpeg, and ani-skip when they are installed; none of them is distributed with this project. Yomi is not affiliated with any of these services or projects.
