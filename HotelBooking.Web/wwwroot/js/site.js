// Petits comportements interactifs du site (Alpine.js + AOS). Pas de framework SPA.

// ---------- Utilitaires de dates (format AAAA-MM-JJ, heure locale) ----------
const toIso = (d) =>
  `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, "0")}-${String(d.getDate()).padStart(2, "0")}`;

const addDays = (iso, n) => {
  const d = new Date(iso + "T00:00:00");
  d.setDate(d.getDate() + n);
  return toIso(d);
};

const euro = new Intl.NumberFormat("fr-FR", { style: "currency", currency: "EUR" });

document.addEventListener("alpine:init", () => {
  /**
   * Sélecteur de dates arrivée / départ : le départ est toujours après l'arrivée,
   * et on affiche en direct le nombre de nuits et le prix total.
   */
  Alpine.data("stayDates", (init = {}) => ({
    checkIn: init.checkIn || "",
    checkOut: init.checkOut || "",
    price: init.price || 0,
    today: toIso(new Date()),

    get minOut() {
      return addDays(this.checkIn || this.today, 1);
    },
    get nights() {
      if (!this.checkIn || !this.checkOut) return 0;
      const diff = (new Date(this.checkOut) - new Date(this.checkIn)) / 86400000;
      return diff > 0 ? Math.round(diff) : 0;
    },
    get total() {
      return euro.format(this.nights * this.price);
    },
    onCheckInChange() {
      // Si le départ n'est plus valide, on le décale au lendemain de l'arrivée
      if (!this.checkOut || this.checkOut <= this.checkIn) this.checkOut = addDays(this.checkIn, 1);
    },
  }));

  /**
   * Filtres de la liste des chambres : à chaque changement, on recharge uniquement les cartes
   * avec fetch (pas de rechargement de page). Sans JavaScript, le formulaire GET fonctionne normalement.
   */
  Alpine.data("roomFilters", () => ({
    loading: false,
    async refresh(form) {
      this.loading = true;
      const params = new URLSearchParams(new FormData(form));
      const url = `${form.getAttribute("action")}?${params.toString()}`;
      try {
        const res = await fetch(`${url}&partial=true`, { headers: { "X-Requested-With": "fetch" } });
        if (!res.ok) throw new Error(res.statusText);
        document.getElementById("room-results").innerHTML = await res.text();
        history.replaceState(null, "", url); // l'URL reste partageable
      } catch {
        form.submit(); // en cas de problème, on retombe sur le fonctionnement classique
      } finally {
        this.loading = false;
      }
    },
  }));
});

// ---------- Animations d'apparition au défilement (AOS), désactivées si l'utilisateur préfère moins de mouvement ----------
window.addEventListener("DOMContentLoaded", () => {
  const reduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
  if (window.AOS) {
    AOS.init({ duration: 650, easing: "ease-out-cubic", once: true, offset: 40, disable: reduceMotion });
  }
});
