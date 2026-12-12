// Petits comportements interactifs du site (Alpine.js + AOS). Pas de framework SPA.

// ---------- Utilitaires de dates (format AAAA-MM-JJ, heure locale : on évite les décalages de fuseau) ----------
const pad = (n) => String(n).padStart(2, "0");
const isoOf = (y, m, d) => `${y}-${pad(m + 1)}-${pad(d)}`; // m = mois 0-11
const toIso = (d) => isoOf(d.getFullYear(), d.getMonth(), d.getDate());
const parseIso = (iso) => {
  const [y, m, d] = iso.split("-").map(Number);
  return new Date(y, m - 1, d);
};
const addDays = (iso, n) => {
  const d = parseIso(iso);
  d.setDate(d.getDate() + n);
  return toIso(d);
};
const daysBetween = (from, to) => Math.round((parseIso(to) - parseIso(from)) / 86400000);

const euro = new Intl.NumberFormat("fr-FR", { style: "currency", currency: "EUR" });
const longDate = new Intl.DateTimeFormat("fr-FR", { weekday: "short", day: "numeric", month: "short", year: "numeric" });
const monthName = new Intl.DateTimeFormat("fr-FR", { month: "long", year: "numeric" });
const fullDate = new Intl.DateTimeFormat("fr-FR", { weekday: "long", day: "numeric", month: "long", year: "numeric" });

document.addEventListener("alpine:init", () => {
  /**
   * Calendrier de séjour (arrivée → départ) en français, aux couleurs du site.
   * - on choisit d'abord l'arrivée puis le départ (le départ est toujours après l'arrivée) ;
   * - le nombre de nuits et le prix total se calculent en direct ;
   * - les valeurs sont envoyées au serveur par des champs cachés (arrivee / depart, au format AAAA-MM-JJ).
   */
  Alpine.data("stayDates", (init = {}) => ({
    checkIn: init.checkIn || "",
    checkOut: init.checkOut || "",
    price: init.price || 0,
    today: toIso(new Date()),
    open: false,
    step: "in", // quelle date on est en train de choisir : "in" (arrivée) ou "out" (départ)
    hover: "", // date survolée (aperçu de la plage)
    error: "",
    view: { y: 0, m: 0 }, // premier mois affiché

    init() {
      const base = parseIso(this.checkIn || this.today);
      this.view = { y: base.getFullYear(), m: base.getMonth() };
    },

    // ----- Affichage -----
    fmt(iso) {
      return iso ? longDate.format(parseIso(iso)) : ""; // Alpine évalue aussi les textes masqués : une date vide ne doit pas planter
    },
    get nights() {
      return this.checkIn && this.checkOut ? Math.max(0, daysBetween(this.checkIn, this.checkOut)) : 0;
    },
    get total() {
      return euro.format(this.nights * this.price);
    },
    get hint() {
      if (this.nights > 0) return `${this.nights} nuit${this.nights > 1 ? "s" : ""} sélectionnée${this.nights > 1 ? "s" : ""}`;
      return this.step === "in" ? "Choisissez votre date d'arrivée" : "Choisissez votre date de départ";
    },

    // ----- Ouverture / fermeture -----
    openFor(step) {
      this.step = step === "out" && this.checkIn ? "out" : "in";
      this.error = "";
      const focus = parseIso(this.step === "out" ? this.checkIn : this.checkIn || this.today);
      this.view = { y: focus.getFullYear(), m: focus.getMonth() };
      this.open = true;
    },
    close() {
      this.open = false;
      this.hover = "";
    },

    // ----- Navigation entre les mois -----
    get canGoBack() {
      const t = parseIso(this.today);
      return this.view.y > t.getFullYear() || (this.view.y === t.getFullYear() && this.view.m > t.getMonth());
    },
    shift(delta) {
      const d = new Date(this.view.y, this.view.m + delta, 1);
      this.view = { y: d.getFullYear(), m: d.getMonth() };
    },

    /** Les deux mois affichés : titre + cases (null = case vide avant le 1er du mois, semaine commençant le lundi). */
    get months() {
      return [0, 1].map((offset) => {
        const first = new Date(this.view.y, this.view.m + offset, 1);
        const y = first.getFullYear();
        const m = first.getMonth();
        const lead = (first.getDay() + 6) % 7;
        const count = new Date(y, m + 1, 0).getDate();
        const cells = Array.from({ length: lead }, () => null);
        for (let d = 1; d <= count; d++) cells.push({ iso: isoOf(y, m, d), day: d });
        const title = monthName.format(first);
        return { title: title.charAt(0).toUpperCase() + title.slice(1), cells };
      });
    },

    // ----- Choix d'une date -----
    isDisabled(iso) {
      return iso < this.today;
    },
    pick(iso) {
      if (this.isDisabled(iso)) return;

      if (this.step === "in" || !this.checkIn || iso <= this.checkIn) {
        // Nouvelle arrivée : on repart de zéro pour le départ
        this.checkIn = iso;
        this.checkOut = "";
        this.step = "out";
        return;
      }
      this.checkOut = iso;
      this.step = "in";
      this.error = "";
      this.close();
      this.notifyChange();
    },
    clear() {
      this.checkIn = "";
      this.checkOut = "";
      this.step = "in";
      this.notifyChange(true);
    },
    /** Prévient le formulaire parent (les filtres de la liste des chambres se rechargent sur "change"). */
    notifyChange(force = false) {
      if (!force && !(this.checkIn && this.checkOut)) return;
      this.$nextTick(() => this.$root.dispatchEvent(new Event("change", { bubbles: true })));
    },
    /** Empêche l'envoi d'un formulaire de réservation sans dates et ouvre le calendrier. */
    submitCheck(e) {
      if (this.checkIn && this.checkOut) return;
      e.preventDefault();
      this.openFor(this.checkIn ? "out" : "in");
      this.error = "Choisissez vos dates d'arrivée et de départ.";
    },

    // ----- Style des jours -----
    ariaDay(iso) {
      return fullDate.format(parseIso(iso));
    },
    dayClass(iso) {
      const rangeEnd = this.checkOut || (this.step === "out" && this.hover > this.checkIn ? this.hover : "");
      const isStart = iso === this.checkIn;
      const isEnd = iso === this.checkOut;
      const inRange = this.checkIn && rangeEnd && iso > this.checkIn && iso < rangeEnd;
      const base = "relative h-10 w-full text-sm font-semibold transition-colors duration-150 ";

      if (this.isDisabled(iso)) return base + "cursor-not-allowed text-muted/40 line-through rounded-full";
      if (isStart || isEnd) return base + "cursor-pointer rounded-full bg-petrol text-white shadow-sm";
      if (inRange) return base + "cursor-pointer bg-sand-dark/70 text-petrol rounded-none";
      const isToday = iso === this.today ? " ring-1 ring-gold" : "";
      return base + "cursor-pointer rounded-full text-ink hover:bg-sand-dark" + isToday;
    },
  }));

  /**
   * Liste déroulante personnalisée (remplace <select>) : même rendu que le calendrier, au clavier comme à la souris.
   * La valeur choisie est envoyée par un champ caché ; un événement "change" prévient le formulaire parent.
   */
  Alpine.data("dropdown", (init = {}) => ({
    value: init.value ?? "",
    options: init.options ?? [],
    open: false,
    active: -1,

    get label() {
      const current = this.options.find((o) => o.value === this.value) ?? this.options[0];
      return current ? current.text : "";
    },
    toggle() {
      this.open ? this.close() : this.show();
    },
    show() {
      this.open = true;
      this.active = Math.max(0, this.options.findIndex((o) => o.value === this.value));
      this.$nextTick(() => this.scrollToActive());
    },
    close() {
      this.open = false;
    },
    move(delta) {
      if (!this.open) return this.show();
      const n = this.options.length;
      this.active = (this.active + delta + n) % n;
      this.scrollToActive();
    },
    jump(index) {
      if (!this.open) return this.show();
      this.active = index < 0 ? this.options.length - 1 : index;
      this.scrollToActive();
    },
    scrollToActive() {
      this.$refs.list?.querySelector(`[data-index="${this.active}"]`)?.scrollIntoView({ block: "nearest" });
    },
    choose(index) {
      const option = this.options[index];
      if (!option) return;
      const changed = option.value !== this.value;
      this.value = option.value;
      this.close();
      this.$refs.button.focus();
      if (changed) this.$nextTick(() => this.$refs.field.dispatchEvent(new Event("change", { bubbles: true })));
    },
    onEnter() {
      this.open ? this.choose(this.active) : this.show();
    },
  }));

  /** Compteur de personnes (− / +) : remplace une liste déroulante pour un petit nombre. */
  Alpine.data("stepper", (value = 2, min = 1, max = 5) => ({
    value,
    min,
    max,
    change(delta) {
      const next = Math.min(this.max, Math.max(this.min, this.value + delta));
      if (next === this.value) return;
      this.value = next;
      // Prévient le formulaire parent (filtres de la liste des chambres)
      this.$nextTick(() => this.$refs.field.dispatchEvent(new Event("change", { bubbles: true })));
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
