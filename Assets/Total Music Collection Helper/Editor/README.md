# Total Music Collection Helper

An in-editor browser that turns the **Total Music Collection** library into a fast,
searchable, audition-anywhere tool — right inside Unity. Find the perfect track in
seconds instead of digging through folders.

---

## Overview

Total Music Collection Helper is an Editor window. It scans the music library, builds
rich multi-facet filters from folder and track names, and lets you preview, favorite,
sort and locate any track without leaving the editor. The grid is virtualized, so it
stays smooth across the whole collection (1700+ tracks).

---

## Features

### Find tracks fast — three independent facets
- **Categories** — genre & use-case (Rock, Orchestral, Electronic, Battle, Trailer, Logo, Puzzle, and more).
- **Setting** — world / aesthetic (Fantasy, Space, Cyber, Medieval, Horror, Retro, Nature, Cartoon, 80s, Modern).
- **Mood** — emotional tone (Happy, Calm, Epic, Dark, Tense, Romantic, Triumphant — ~20 total).

Facets are independent and combine with **AND**, so you can ask for things like
"Battle + Space + Tense".

### Smart search
- Type keywords separated by commas or spaces (e.g. `Battle, Combat`).
- A track matches if **any** keyword is found, so adding keywords broadens the result.
- Searches every field: name, category, sub-genre, mood, setting, pack and collection.
- A hint is shown in the empty search box and disappears when you click in.

### Quick filters & sorting
- **Loops Only / Non-Loops / Favorites** toggles.
- **Sort by** Category, Name or Duration, ascending or descending.

### Instant preview
- Every track has **Play / Pause / Resume / Stop**.
- Clickable, **seekable progress bar** — click anywhere to jump.
- **Loop preview**: tracks with "loop" in the name auto-loop so you can audition the seam.

### Global player bar
A persistent bar at the bottom controls playback from anywhere:
- **Prev / Next** manual paging.
- **Auto** (continuous play) and **Shuffle**.
- **Volume** slider (remembered between sessions).
- **Loop** toggle and the **now-playing** track name.
- **Locate** — scrolls the list to the currently playing track (handy with Shuffle).

### Two view modes
- **Grid** — cards with full controls and a progress bar.
- **List** — a dense, scannable row view (star, name, category, duration, Play, In Project, In Explorer).
- The choice is remembered between sessions.

### Quality-of-life
- **Favorites** — star any track; saved between sessions.
- **Now-playing highlight** — the active card/row is color-coded (green = playing, orange = paused).
- **One-click access** — jump to the asset (**In Project**) or the file (**In Explorer**).
- **Virtualized list** — only visible items are drawn; smooth on huge libraries.

---

## How to use

### Opening the window
Main menu: **Tools -> Total Music Collection Helper**.

### Choosing the music folder
- By default the tool looks in `Assets/Total Music Collection`.
- If you moved or renamed the folder, the tool tries to auto-detect it.
- If it can't, a setup panel offers **Browse...** (pick the folder) and **Auto-detect**.
- You can change the folder any time via the **Folder...** button in the header.
- The chosen folder must be inside the project's `Assets`.

### Browsing
1. Click a **Category**, **Setting** or **Mood** to filter. Click again to clear it.
2. Combine facets and type in **Search** to narrow further.
3. Use **Loops Only / Non-Loops / Favorites** and **Sort by** as needed.

### Previewing
- Press **Play** on a card or list row, or click the progress bar to start at a position.
- Use the bottom **player bar** for Prev/Next, Auto, Shuffle, volume and Locate.
- Star a track to add it to **Favorites**.

### Switching views
Use the **Grid / List** toggle in the header. List is best for quickly scanning hundreds
of tracks; Grid gives larger cards with a full player per track.

---

## Requirements
- Unity **2019.4** or newer.
- Editor-only tool (does not ship anything into builds).

---