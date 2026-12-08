# Glossary

**Title**: An anime (series or movie) as known to AniList, identified by its AniList ID.

**Watchlist Entry**: A Title the user tracks, with a Watch Status. A Title has at most one Watchlist Entry.

**Watch Status**: One of *Watching*, *Completed*, *Dropped*. New entries start as *Watching*.

**Feed**: A saved nyaa.si search for one Title (query, translation language, optional group and resolution), checked hourly while the app is running. Creating a Feed also creates a Watchlist Entry if none exists. A Feed can be *active* or *paused*.

**Release**: One item published on nyaa.si that matches a Feed. Several Releases may carry the same Episode (different groups, resolutions, batches).

**Episode**: A numbered part of a Title. A Release is a *new Episode* when its episode number hasn't been seen for that Feed; if no number can be read, the Release itself counts as new.

**Torrent**: A Release the user chose to download or stream; its files land in the download folder. After finishing it *seeds* until a ratio or time limit is reached.

**Auto-download**: A per-Feed option that starts a Torrent for the best matching Release when a new Episode appears.

**Notification**: An in-app message telling the user something happened (e.g. a new Episode). It is *unread* until the user views it.

## Relationships

- A **Title** has zero or one **Watchlist Entry** and zero or one **Feed**.
- Dropping or completing a **Watchlist Entry** offers to pause its **Feed**; removing it offers to delete the **Feed**.
- A **Feed** yields many **Releases**; a new **Episode** produces one **Notification**, however many **Releases** carry it.
