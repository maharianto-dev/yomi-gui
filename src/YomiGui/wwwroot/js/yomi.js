// Browser-side helpers: scrolling and the HLS video player.
window.yomi = (() => {
    const HLS_URL = "lib/hls/hls.min.js";
    const players = new WeakMap();
    const MAX_DECODE_RECOVERIES = 5;
    let hlsLoading;

    function loadHls() {
        if (window.Hls) return Promise.resolve();
        hlsLoading ??= new Promise((resolve, reject) => {
            const script = document.createElement("script");
            script.src = HLS_URL;
            script.onload = resolve;
            script.onerror = () => {
                hlsLoading = undefined;
                script.remove();
                reject(new Error("Could not load the player library. Reload the page."));
            };
            document.head.appendChild(script);
        });
        return hlsLoading;
    }

    function report(state, message) {
        state.host.invokeMethodAsync("OnPlayerError", message).catch(() => { });
    }

    async function attach(video, state, source, startAt) {
        const nativeHls = video.canPlayType("application/vnd.apple.mpegurl") !== "";
        try {
            await loadHls();
        } catch (error) {
            if (!nativeHls) throw error;
        }
        // The element may have been replaced while the library was loading.
        if (players.get(video) !== state) return;
        state.source = source;

        if (window.Hls?.isSupported()) {
            const hls = new window.Hls({ startPosition: startAt > 0 ? startAt : -1 });
            let networkRetries = 0;
            let mediaRetries = 0;
            // Attaching a new source resets the text tracks, so the chosen subtitle is applied again.
            hls.on(window.Hls.Events.MANIFEST_PARSED, () => {
                showTrack(video, state.subtitle);
                video.play().catch(() => { });
            });
            hls.on(window.Hls.Events.FRAG_BUFFERED, () => { networkRetries = 0; });
            hls.on(window.Hls.Events.ERROR, (_, data) => {
                if (!data.fatal) return;
                if (data.type === window.Hls.ErrorTypes.NETWORK_ERROR && networkRetries++ < 3) {
                    // A manifest that never loaded has to be requested again from the start.
                    if (data.details.startsWith("manifest")) hls.loadSource(source);
                    else hls.startLoad();
                } else if (data.type === window.Hls.ErrorTypes.MEDIA_ERROR && mediaRetries++ < 2) {
                    hls.recoverMediaError();
                } else {
                    report(state, `Playback failed (${data.details}).`);
                    hls.destroy();
                }
            });
            hls.loadSource(source);
            hls.attachMedia(video);
            state.hls = hls;
        } else if (nativeHls) {
            video.src = source;
            video.addEventListener("loadedmetadata", () => {
                if (startAt > 0) video.currentTime = startAt;
                showTrack(video, state.subtitle);
                video.play().catch(() => { });
            }, { once: true });
        } else {
            throw new Error("This browser cannot play HLS streams. Use a local player instead.");
        }
    }

    async function reload(video, state, source, startAt) {
        state.hls?.destroy();
        state.hls = undefined;
        buildTracks(video, state);
        await attach(video, state, source, startAt);
    }

    // One damaged frame stops a browser decoder for good, so playback is restarted just past it.
    function recoverFromDecodeError(video, state) {
        if (players.get(video) !== state || video.error?.code !== MediaError.MEDIA_ERR_DECODE) return;
        if (state.recoveries >= MAX_DECODE_RECOVERIES) {
            report(state, "The browser cannot decode this stream. Try another quality or a local player.");
            return;
        }
        state.recoveries++;
        reload(video, state, state.source, video.currentTime + 0.5)
            .catch(error => report(state, error.message));
    }

    // hls.js empties the text tracks when it lets go of a video element, so they are rebuilt for every source.
    function buildTracks(video, state) {
        video.querySelectorAll("track").forEach(track => track.remove());
        for (const item of state.tracks) {
            const track = document.createElement("track");
            track.kind = "subtitles";
            track.label = item.label;
            track.src = item.src;
            video.appendChild(track);
        }
        showTrack(video, state.subtitle);
    }

    function showTrack(video, index) {
        video.querySelectorAll("track").forEach((element, i) => {
            element.track.mode = i === index ? "showing" : "disabled";
        });
    }

    function destroy(video) {
        const state = video && players.get(video);
        if (!state) return;
        players.delete(video);
        state.hls?.destroy();
        video.onended = null;
        video.onerror = null;
        video.pause();
        video.removeAttribute("src");
        video.load();
    }

    return {
        scrollTop(id) {
            document.getElementById(id)?.scrollTo(0, 0);
        },

        player: {
            async load(video, options, host) {
                if (!video) return;
                destroy(video);
                const state = { host, tracks: options.tracks, subtitle: options.subtitle, recoveries: 0 };
                players.set(video, state);

                buildTracks(video, state);
                video.onended = () => host.invokeMethodAsync("OnPlaybackEnded").catch(() => { });
                video.onerror = () => recoverFromDecodeError(video, state);

                await attach(video, state, options.source, 0);
            },

            async setSource(video, source) {
                const state = players.get(video);
                if (!state) return;
                await reload(video, state, source, video.currentTime);
            },

            setSubtitle(video, index) {
                const state = video && players.get(video);
                if (!state) return;
                state.subtitle = index;
                showTrack(video, index);
            },

            replay(video) {
                if (!video) return;
                video.currentTime = 0;
                video.play().catch(() => { });
            },

            pause(video) {
                video?.pause();
            },

            destroy
        }
    };
})();

// A picture that does not exist is swapped for its second address, then hidden. YouTube answers for a missing
// frame with a tiny placeholder instead of an error, so very small pictures count as missing too.
(() => {
    function check(event, failed) {
        const image = event.target;
        if (!(image instanceof HTMLImageElement) || !image.hasAttribute("data-picture")) return;
        if (!failed && image.naturalWidth > 120) return;
        const fallback = image.getAttribute("data-fallback");
        if (fallback && image.getAttribute("src") !== fallback) {
            image.setAttribute("src", fallback);
        } else {
            image.closest(".picture")?.classList.add("missing");
        }
    }

    document.addEventListener("load", event => check(event, false), true);
    document.addEventListener("error", event => check(event, true), true);

    window.yomi.scrollRow = (row, direction) => row?.scrollBy({ left: direction * row.clientWidth * 0.9, behavior: "smooth" });

    window.yomi.openDialog = dialog => {
        if (!dialog || dialog.open) return;
        // A click beside the picture closes the viewer.
        dialog.onclick = event => { if (event.target === dialog) dialog.close(); };
        dialog.showModal();
    };

    window.yomi.closeDialog = dialog => dialog?.close();
})();

// Which layout to draw. A phone turned on its side is wider than the breakpoint but is still a phone.
(() => {
    const query = window.matchMedia("(max-width: 760px), (max-height: 500px) and (pointer: coarse)");
    let listener;

    function unwatch() {
        if (listener) query.removeEventListener("change", listener);
        listener = undefined;
    }

    window.yomi.phone = {
        watch(host) {
            unwatch();
            listener = event => host.invokeMethodAsync("OnPhoneChanged", event.matches).catch(() => { });
            query.addEventListener("change", listener);
            return query.matches;
        },
        unwatch
    };

    window.yomi.back = fallback => {
        if (window.history.length > 1) window.history.back();
        else window.location.assign(fallback);
    };
})();
