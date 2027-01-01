/* Uses Just the Docs 0.12 native schemes. No network or tracking services. */
(function () {
  "use strict";
  const key = "als-docs-appearance";
  let appearance = "light";
  try {
    if (window.localStorage.getItem(key) === "dark") appearance = "dark";
  } catch (_) { /* Storage restrictions retain a usable session selection. */ }

  function apply(value) {
    appearance = value === "dark" ? "dark" : "light";
    window.jtd.setTheme(appearance === "dark" ? "dark" : "default");
    document.documentElement.style.colorScheme = appearance;
    for (const value of ["light", "dark"]) {
      const button = document.getElementById("appearance-" + value);
      if (button) {
        button.setAttribute("aria-pressed", String(value === appearance));
        button.classList.toggle("btn-primary", value === appearance);
      }
    }
  }
  apply(appearance);
  window.jtd.onReady(function () {
    for (const value of ["light", "dark"]) {
      const button = document.getElementById("appearance-" + value);
      if (!button) continue;
      button.disabled = false;
      button.addEventListener("click", function () {
        apply(value);
        try { window.localStorage.setItem(key, appearance); } catch (_) { }
      });
    }
    apply(appearance);
  });
})();
