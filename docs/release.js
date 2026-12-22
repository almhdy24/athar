// Fills download buttons with the latest release's real asset URLs (falls back to the releases page).
(function () {
  var REL = "https://github.com/almhdy24/athar/releases/latest";
  fetch("https://api.github.com/repos/almhdy24/athar/releases/latest", { headers: { Accept: "application/vnd.github+json" } })
    .then(function (r) { return r.ok ? r.json() : Promise.reject(r.status); })
    .then(function (rel) {
      var v = (rel.tag_name || "").replace(/^v/, "");
      (rel.assets || []).forEach(function (a) {
        var id = /^Athar-Setup-.*\.exe$/.test(a.name) ? "dl-setup" : a.name === "Athar.exe" ? "dl-exe" : a.name === "SHA256SUMS.txt" ? "dl-sums" : null;
        if (!id) return;
        document.querySelectorAll("[data-dl=" + id + "]").forEach(function (el) {
          el.href = a.browser_download_url;
          var mb = el.querySelector(".mb"); if (mb) mb.textContent = (a.size / 1048576).toFixed(0) + " MB";
        });
      });
      document.querySelectorAll("[data-version]").forEach(function (el) { el.textContent = v; });
    })
    .catch(function () {
      document.querySelectorAll("[data-dl]").forEach(function (el) { el.href = REL; });
    });
})();
