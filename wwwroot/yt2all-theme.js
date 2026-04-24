window.yt2allTheme = {
    get: function () {
        return document.documentElement.getAttribute("data-theme") || "light";
    },
    set: function (mode) {
        document.documentElement.setAttribute("data-theme", mode);
        try {
            localStorage.setItem("yt2all-theme", mode);
        } catch (e) {
            /* ignore */
        }
    },
};
