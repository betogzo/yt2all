window.yt2all = {
    /**
     * @param {string} origin e.g. https://localhost:5027
     * @param {string} path e.g. /api/download?...
     * @param {DotNetObject} dotNetHelper Blazor component with [JSInvokable] OnDownloadFinished and OnDownloadFailed
     */
    startDownload: async function (origin, path, dotNetHelper) {
        const url = origin + path;
        try {
            const r = await fetch(url, { method: "GET", credentials: "same-origin" });
            if (!r.ok) {
                const text = await r.text();
                await dotNetHelper.invokeMethodAsync("OnDownloadFailed", text || "Error " + r.status);
                return;
            }

            const blob = await r.blob();
            const cd = r.headers.get("Content-Disposition");
            let name = "yt2all-download";
            if (cd) {
                const star = /filename\*=UTF-8''([^;\n]+)/i.exec(cd);
                const quoted = /filename="([^"]+)"/i.exec(cd);
                const plain = /filename=([^;\n]+)/i.exec(cd);
                const raw = star ? star[1] : quoted ? quoted[1] : plain ? plain[1] : null;
                if (raw) {
                    name = decodeURIComponent(raw.trim().replace(/^["']|["']$/g, ""));
                }
            }

            const a = document.createElement("a");
            a.href = URL.createObjectURL(blob);
            a.download = name;
            document.body.appendChild(a);
            a.click();
            a.remove();
            setTimeout(function () {
                URL.revokeObjectURL(a.href);
            }, 60_000);
        } catch (e) {
            console.error(e);
            const msg = e && e.message ? String(e.message) : "Network error while downloading.";
            try {
                await dotNetHelper.invokeMethodAsync("OnDownloadFailed", msg);
            } catch (_) {
                /* Blazor circuit may have disconnected */
            }
        } finally {
            try {
                await dotNetHelper.invokeMethodAsync("OnDownloadFinished");
            } catch (_) {
                /* ignore */
            }
        }
    },

    /**
     * @param {string} text
     * @returns {Promise<void>}
     */
    copyToClipboard: function (text) {
        return navigator.clipboard.writeText(String(text));
    },
};
