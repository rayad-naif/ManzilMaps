// Manzil Maps · Pakistan — browser client.
// All algorithms run on the ASP.NET Core server (ManzilMaps.Core); this file only draws results.
// Two map engines are supported: Leaflet (free tile providers + Google via GoogleMutant) and Apple MapKit JS.
'use strict';

const PK_CENTER = [30.0, 69.6];
const PK_BOUNDS = [[23.5, 60.5], [37.2, 77.9]];

// ───────────────────────────── map providers ─────────────────────────────
const esri = (path, name, maxZoom = 19) => ({
  name, url: `https://server.arcgisonline.com/ArcGIS/rest/services/${path}/MapServer/tile/{z}/{y}/{x}`,
  attr: 'Tiles &copy; Esri and contributors', maxZoom,
});
const carto = (style, name) => ({
  name, url: `https://{s}.basemaps.cartocdn.com/rastertiles/${style}/{z}/{x}/{y}{r}.png`,
  attr: '&copy; OpenStreetMap contributors &copy; CARTO', maxZoom: 20, subdomains: 'abcd',
});
const ESRI_LABELS = [
  'https://server.arcgisonline.com/ArcGIS/rest/services/Reference/World_Boundaries_and_Places/MapServer/tile/{z}/{y}/{x}',
  'https://server.arcgisonline.com/ArcGIS/rest/services/Reference/World_Transportation/MapServer/tile/{z}/{y}/{x}',
];

const PROVIDERS = {
  'Free providers': {
    'osm': { name: 'OpenStreetMap — Standard', url: 'https://tile.openstreetmap.org/{z}/{x}/{y}.png', attr: '&copy; OpenStreetMap contributors', maxZoom: 19 },
    'osm-hot': { name: 'OpenStreetMap — Humanitarian', url: 'https://{s}.tile.openstreetmap.fr/hot/{z}/{x}/{y}.png', attr: '&copy; OpenStreetMap contributors, HOT', maxZoom: 19, subdomains: 'abc' },
    'carto-voyager': carto('voyager', 'CARTO — Voyager'),
    'carto-light': carto('light_all', 'CARTO — Light'),
    'carto-dark': carto('dark_all', 'CARTO — Dark'),
    'esri-imagery': esri('World_Imagery', 'Esri — Satellite'),
    'esri-hybrid': { ...esri('World_Imagery', 'Esri — Hybrid (satellite + labels)'), overlays: ESRI_LABELS },
    'esri-street': esri('World_Street_Map', 'Esri — Streets'),
    'esri-topo': esri('World_Topo_Map', 'Esri — Topographic'),
    'esri-relief': { ...esri('World_Shaded_Relief', 'Esri — Shaded relief', 13), overlays: ESRI_LABELS },
    'opentopo': { name: 'OpenTopoMap — Terrain', url: 'https://{s}.tile.opentopomap.org/{z}/{x}/{y}.png', attr: '&copy; OpenStreetMap contributors, SRTM, &copy; OpenTopoMap', maxZoom: 17, subdomains: 'abc' },
    'offline': { name: 'Offline — no tiles (network only)', offline: true },
  },
  'Google Maps': {
    'google-roadmap': { name: 'Google — Roadmap', google: 'roadmap' },
    'google-satellite': { name: 'Google — Satellite', google: 'satellite' },
    'google-hybrid': { name: 'Google — Hybrid', google: 'hybrid' },
    'google-terrain': { name: 'Google — Terrain', google: 'terrain' },
  },
  'Apple Maps': {
    'apple-standard': { name: 'Apple — Standard', apple: 'Standard' },
    'apple-satellite': { name: 'Apple — Satellite', apple: 'Satellite' },
    'apple-hybrid': { name: 'Apple — Hybrid', apple: 'Hybrid' },
    'apple-muted': { name: 'Apple — Muted', apple: 'MutedStandard' },
  },
};
const findProvider = id => Object.values(PROVIDERS).map(g => g[id]).find(Boolean);

// ───────────────────────────── state & helpers ─────────────────────────────
const S = {
  cfg: {}, cities: [], roads: [], byName: new Map(),
  engine: 'leaflet', providerId: 'osm',
  overlay: { lines: [], markers: [] }, // what the active tab wants highlighted
  cityStyle: null,                      // optional per-city colour function (SCC tab)
  onCityClick: null, onMapClick: null,
  tab: 'route',
};
const $ = sel => document.querySelector(sel);
const esc = s => String(s).replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
const km = v => `${Math.round(v).toLocaleString()} km`;
const fmt = (v, d = 1) => Number(v).toLocaleString(undefined, { maximumFractionDigits: d, minimumFractionDigits: d });
const css = name => getComputedStyle(document.documentElement).getPropertyValue(name).trim();
const store = {
  get(k, d) { try { return localStorage.getItem(k) ?? d; } catch { return d; } },
  set(k, v) { try { localStorage.setItem(k, v); } catch { /* storage unavailable */ } },
};

async function api(path, body) {
  const res = await fetch(`/api/${path}`, body ? { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) } : undefined);
  const data = await res.json().catch(() => ({}));
  if (!res.ok) throw new Error(data.error || `Request failed (${res.status})`);
  return data;
}

function toast(msg, ms = 4000) {
  const t = $('#toast'); t.textContent = msg; t.hidden = false;
  clearTimeout(toast.timer); toast.timer = setTimeout(() => { t.hidden = true; }, ms);
}
function hint(msg) { const h = $('#hint'); h.textContent = msg || ''; h.hidden = !msg; }

function setOverlay(lines = [], markers = [], fit = true) {
  S.overlay = { lines, markers };
  Engine.current().draw();
  if (fit) Engine.current().fit(lines.flatMap(l => l.ids).concat(markers.filter(m => m.id != null).map(m => m.id)), markers.filter(m => m.latlng).map(m => m.latlng));
}
const cityLatLng = id => [S.cities[id].lat, S.cities[id].lon];

// ───────────────────────────── Leaflet engine ─────────────────────────────
const LeafletEngine = {
  map: null, base: [], network: null, overlayLayer: null, tileErrors: 0,

  init() {
    this.map = L.map('map', { zoomControl: true, preferCanvas: true, worldCopyJump: true }).fitBounds(PK_BOUNDS);
    L.control.scale({ imperial: false }).addTo(this.map);
    this.network = L.layerGroup().addTo(this.map);
    this.overlayLayer = L.layerGroup().addTo(this.map);
    this.map.on('click', e => S.onMapClick?.(e.latlng.lat, e.latlng.lng));
    this.map.on('zoomend', () => this.drawNetwork());
  },

  async setProvider(p) {
    this.base.forEach(l => this.map.removeLayer(l));
    this.base = [];
    this.tileErrors = 0;
    if (p.offline) return;
    if (p.google) {
      await loadGoogle();
      this.base.push(L.gridLayer.googleMutant({ type: p.google, maxZoom: 21 }).addTo(this.map));
      return;
    }
    const opts = { attribution: p.attr, maxZoom: p.maxZoom ?? 19, subdomains: p.subdomains ?? 'abc', crossOrigin: true };
    const layer = L.tileLayer(p.url, opts).addTo(this.map);
    layer.on('tileerror', () => {
      if (++this.tileErrors === 4) toast('Map tiles could not load (offline or blocked?). Cities, roads and every algorithm still work.', 7000);
    });
    this.base.push(layer);
    for (const url of p.overlays ?? []) this.base.push(L.tileLayer(url, { maxZoom: p.maxZoom ?? 19 }).addTo(this.map));
    this.base.forEach(l => l.bringToBack());
  },

  drawNetwork() {
    if (!this.map) return;
    this.network.clearLayers();
    const road = css('--road');
    for (const r of S.roads) {
      L.polyline([cityLatLng(r.from), cityLatLng(r.to)], { color: road, weight: 2, opacity: .55, interactive: true })
        .bindTooltip(`${esc(r.highway ?? 'Road')} · ${km(r.km)}<br><span class="muted">${esc(S.cities[r.from].name)} ↔ ${esc(S.cities[r.to].name)}</span>`, { sticky: true })
        .addTo(this.network);
    }
    const showLabels = this.map.getZoom() >= 7;
    for (const c of S.cities) {
      const color = S.cityStyle?.(c) ?? (c.hub ? css('--accent') : '#ffffff');
      const m = L.circleMarker([c.lat, c.lon], {
        radius: c.hub ? 7 : 5, color: c.hub ? '#ffffff' : css('--accent'), weight: 2, fillColor: color, fillOpacity: 1,
      }).addTo(this.network);
      m.bindTooltip(`<b>${esc(c.name)}</b>${c.hub ? ' · logistics hub' : ''}<br><span class="muted">${esc(c.region)}</span>`,
        showLabels && c.hub ? { permanent: true, direction: 'right', className: 'city-label', offset: [6, 0] } : {});
      if (showLabels && c.hub) m.setTooltipContent(esc(c.name));
      m.on('click', e => { L.DomEvent.stopPropagation(e); S.onCityClick?.(c); });
    }
  },

  draw() {
    this.overlayLayer.clearLayers();
    for (const l of S.overlay.lines) {
      const pts = l.latlngs ?? l.ids.map(cityLatLng);
      if (l.halo !== false) L.polyline(pts, { color: '#ffffff', weight: (l.weight ?? 5) + 4, opacity: .8, interactive: false }).addTo(this.overlayLayer);
      L.polyline(pts, { color: l.color ?? css('--route'), weight: l.weight ?? 5, opacity: .95, dashArray: l.dash, interactive: false }).addTo(this.overlayLayer);
    }
    for (const m of S.overlay.markers) {
      const ll = m.latlng ?? cityLatLng(m.id);
      const mk = L.circleMarker(ll, { radius: m.radius ?? 9, color: '#fff', weight: 3, fillColor: m.color ?? css('--route'), fillOpacity: 1 }).addTo(this.overlayLayer);
      if (m.label) mk.bindTooltip(esc(m.label), { permanent: !!m.permanent, direction: 'top', offset: [0, -8] });
    }
  },

  fit(ids, latlngs = []) {
    const pts = ids.map(cityLatLng).concat(latlngs);
    if (pts.length >= 2) this.map.fitBounds(L.latLngBounds(pts), { padding: [40, 40], maxZoom: 9 });
    else if (pts.length === 1) this.map.setView(pts[0], Math.max(this.map.getZoom(), 8));
  },
  flyTo(id) { this.map.flyTo(cityLatLng(id), 9, { duration: .8 }); },
  show(v) { $('#map').hidden = !v; if (v) setTimeout(() => this.map.invalidateSize(), 0); },
};

let googleLoading;
function loadGoogle() {
  if (!S.cfg.googleMapsApiKey) return Promise.reject(new Error('No Google Maps API key configured.'));
  googleLoading ??= new Promise((resolve, reject) => {
    const s1 = document.createElement('script');
    s1.src = `https://maps.googleapis.com/maps/api/js?key=${encodeURIComponent(S.cfg.googleMapsApiKey)}&loading=async&callback=__rfGoogleReady`;
    window.__rfGoogleReady = () => {
      const s2 = document.createElement('script');
      s2.src = 'lib/googlemutant/Leaflet.GoogleMutant.js';
      s2.onload = resolve; s2.onerror = reject;
      document.head.appendChild(s2);
    };
    s1.onerror = () => reject(new Error('Google Maps failed to load.'));
    document.head.appendChild(s1);
  });
  return googleLoading;
}

// ───────────────────────────── Apple MapKit JS engine ─────────────────────────────
const AppleEngine = {
  map: null, networkItems: [], overlayItems: [],

  async init() {
    if (this.map) return;
    if (!S.cfg.appleMapKitToken) throw new Error('No Apple MapKit JS token configured.');
    await new Promise((resolve, reject) => {
      const s = document.createElement('script');
      s.src = 'https://cdn.apple-mapkit.com/mk/5.x.x/mapkit.js';
      s.crossOrigin = 'anonymous';
      s.onload = resolve; s.onerror = () => reject(new Error('Apple MapKit JS failed to load.'));
      document.head.appendChild(s);
    });
    mapkit.init({ authorizationCallback: done => done(S.cfg.appleMapKitToken) });
    this.map = new mapkit.Map('apple-map', { showsCompass: mapkit.FeatureVisibility.Adaptive, showsScale: mapkit.FeatureVisibility.Visible });
    this.map.region = new mapkit.CoordinateRegion(new mapkit.Coordinate(30.4, 69.2), new mapkit.CoordinateSpan(14, 18));
    this.map.addEventListener('select', e => {
      const id = e.annotation?.data?.cityId;
      if (id != null) { S.onCityClick?.(S.cities[id]); this.map.selectedAnnotation = null; }
    });
    this.map.addEventListener('single-tap', e => {
      if (!S.onMapClick) return;
      const c = this.map.convertPointOnPageToCoordinate(e.pointOnPage);
      S.onMapClick(c.latitude, c.longitude);
    });
  },

  async setProvider(p) {
    await this.init();
    this.map.mapType = mapkit.Map.MapTypes[p.apple] ?? mapkit.Map.MapTypes.Standard;
  },

  coord: ([lat, lon]) => new mapkit.Coordinate(lat, lon),

  drawNetwork() {
    if (!this.map) return;
    this.map.removeItems(this.networkItems);
    const roadStyle = new mapkit.Style({ lineWidth: 2, strokeColor: '#7a857d', strokeOpacity: .7 });
    const roads = S.roads.map(r => new mapkit.PolylineOverlay([this.coord(cityLatLng(r.from)), this.coord(cityLatLng(r.to))], { style: roadStyle }));
    const cities = S.cities.map(c => new mapkit.MarkerAnnotation(this.coord([c.lat, c.lon]), {
      title: c.name, subtitle: c.region, color: S.cityStyle?.(c) ?? (c.hub ? '#01411c' : '#4f7b5c'),
      glyphText: c.hub ? '★' : '', displayPriority: c.hub ? 1000 : 250, data: { cityId: c.id },
    }));
    this.networkItems = [...roads, ...cities];
    this.map.addItems(this.networkItems);
  },

  draw() {
    if (!this.map) return;
    this.map.removeItems(this.overlayItems);
    const items = [];
    for (const l of S.overlay.lines) {
      const pts = (l.latlngs ?? l.ids.map(cityLatLng)).map(this.coord);
      items.push(new mapkit.PolylineOverlay(pts, { style: new mapkit.Style({ lineWidth: l.weight ?? 5, strokeColor: l.color ?? '#e8590c', lineDash: l.dash ? [8, 6] : [] }) }));
    }
    for (const m of S.overlay.markers) {
      items.push(new mapkit.MarkerAnnotation(this.coord(m.latlng ?? cityLatLng(m.id)), { title: m.label ?? '', color: m.color ?? '#e8590c', displayPriority: 1000 }));
    }
    this.overlayItems = items;
    this.map.addItems(items);
  },

  fit(ids, latlngs = []) {
    if (!this.map) return;
    const pts = ids.map(cityLatLng).concat(latlngs);
    if (pts.length === 0) return;
    const lats = pts.map(p => p[0]), lons = pts.map(p => p[1]);
    const pad = 1.3;
    this.map.setRegionAnimated(new mapkit.CoordinateRegion(
      new mapkit.Coordinate((Math.min(...lats) + Math.max(...lats)) / 2, (Math.min(...lons) + Math.max(...lons)) / 2),
      new mapkit.CoordinateSpan(Math.max(.5, (Math.max(...lats) - Math.min(...lats)) * pad), Math.max(.5, (Math.max(...lons) - Math.min(...lons)) * pad))));
  },
  flyTo(id) { this.fit([id]); },
  show(v) { $('#apple-map').hidden = !v; },
};

const Engine = {
  current: () => (S.engine === 'apple' ? AppleEngine : LeafletEngine),
  async use(providerId) {
    const p = findProvider(providerId);
    if (!p) return;
    const engine = p.apple ? 'apple' : 'leaflet';
    try {
      if (engine === 'apple') await AppleEngine.setProvider(p);
      else await LeafletEngine.setProvider(p);
    } catch (e) {
      toast(`${e.message} Falling back to OpenStreetMap.`);
      $('#provider').value = 'osm';
      return this.use('osm');
    }
    S.engine = engine; S.providerId = providerId;
    store.set('rf.provider', providerId);
    LeafletEngine.show(engine === 'leaflet');
    AppleEngine.show(engine === 'apple');
    this.current().drawNetwork();
    this.current().draw();
  },
  redrawNetwork() { this.current().drawNetwork(); },
};

function buildProviderSelect() {
  const sel = $('#provider');
  for (const [group, items] of Object.entries(PROVIDERS)) {
    const og = document.createElement('optgroup');
    const needsGoogle = group === 'Google Maps' && !S.cfg.googleMapsApiKey;
    const needsApple = group === 'Apple Maps' && !S.cfg.appleMapKitToken;
    og.label = needsGoogle ? 'Google Maps (add API key to enable)' : needsApple ? 'Apple Maps (add MapKit token to enable)' : group;
    for (const [id, p] of Object.entries(items)) {
      const o = document.createElement('option');
      o.value = id; o.textContent = p.name; o.disabled = needsGoogle || needsApple;
      og.appendChild(o);
    }
    sel.appendChild(og);
  }
  let saved = store.get('rf.provider', 'osm');
  const opt = [...sel.options].find(o => o.value === saved && !o.disabled);
  if (!opt) saved = 'osm';
  sel.value = saved;
  sel.addEventListener('change', () => Engine.use(sel.value));
  return saved;
}

// ───────────────────────────── UI widgets ─────────────────────────────
function cityInput(id, label, value = '') {
  return `<label class="field" id="f-${id}"><span>${label}</span>
    <input type="text" id="${id}" list="city-list" value="${esc(value)}" autocomplete="off" placeholder="Type or click a city on the map"></label>`;
}
function bars(rows, unit = '', color) {
  const max = Math.max(...rows.map(r => r.value), 1e-9);
  return `<div class="bars">${rows.map(r => `<div class="bar"><span>${esc(r.label)}</span>
    <div class="track"><div class="fill" style="width:${(r.value / max * 100).toFixed(1)}%;${r.color || color ? `background:${r.color || color}` : ''}"></div></div>
    <span class="val">${fmt(r.value, r.digits ?? 1)}${unit}</span></div>`).join('')}</div>`;
}
const kpi = (v, l) => `<div class="kpi"><div class="v">${v}</div><div class="l">${l}</div></div>`;
function busy(btn, on) { if (btn) { btn.disabled = on; btn.dataset.label ??= btn.textContent; btn.textContent = on ? 'Working…' : btn.dataset.label; } }
function resolveCity(name) {
  const c = S.byName.get(String(name).trim().toLowerCase());
  if (!c) throw new Error(`"${name}" is not in the city list — pick a suggestion or click the map.`);
  return c;
}

/** Lets map clicks fill whichever city field was focused last. */
function bindPickers(ids) {
  let active = ids[0];
  const mark = () => ids.forEach(i => document.getElementById(`f-${i}`)?.classList.toggle('active', i === active));
  ids.forEach(i => document.getElementById(i).addEventListener('focus', () => { active = i; mark(); }));
  mark();
  S.onCityClick = c => {
    document.getElementById(active).value = c.name;
    const next = ids[(ids.indexOf(active) + 1) % ids.length];
    active = next; mark();
  };
}

// ───────────────────────────── tabs ─────────────────────────────
const TABS = [
  { id: 'route', ic: '🧭', label: 'Route', render: RouteTab },
  { id: 'tour', ic: '🚚', label: 'Tour', render: TourTab },
  { id: 'truck', ic: '📦', label: 'Truck', render: TruckTab },
  { id: 'network', ic: '🔌', label: 'Network', render: NetworkTab },
  { id: 'nearest', ic: '📍', label: 'Nearest', render: NearestTab },
  { id: 'search', ic: '🔎', label: 'Search', render: SearchTab },
  { id: 'oneway', ic: '↪️', label: 'One-way', render: OneWayTab },
  { id: 'schedule', ic: '🗓️', label: 'Schedule', render: ScheduleTab },
  { id: 'matrix', ic: '📊', label: 'Matrix', render: MatrixTab },
  { id: 'bench', ic: '⏱️', label: 'Sorting', render: BenchTab },
];

function buildTabs() {
  const nav = $('#tabs');
  nav.innerHTML = TABS.map(t => `<button class="tab" role="tab" data-tab="${t.id}" aria-selected="false"><span class="ic">${t.ic}</span>${t.label}</button>`).join('');
  nav.addEventListener('click', e => { const b = e.target.closest('.tab'); if (b) openTab(b.dataset.tab); });
}

function openTab(id) {
  S.tab = id;
  store.set('rf.tab', id);
  document.querySelectorAll('.tab').forEach(b => b.setAttribute('aria-selected', String(b.dataset.tab === id)));
  S.onCityClick = null; S.onMapClick = null; hint('');
  if (S.cityStyle) { S.cityStyle = null; Engine.redrawNetwork(); }
  setOverlay([], [], false);
  const tab = TABS.find(t => t.id === id) ?? TABS[0];
  tab.render($('#content'));
}

// 🧭 Shortest route
function RouteTab(el) {
  el.innerHTML = `<h2>Shortest route</h2>
    <p class="lead">Fastest road between two cities, solved three ways so you can compare them.</p>
    <div class="row">${cityInput('from', 'From', store.get('rf.from', 'Karachi'))}
      <button class="btn shrink" id="swap" title="Swap" style="margin-bottom:10px">⇅</button></div>
    ${cityInput('to', 'To', store.get('rf.to', 'Islamabad'))}
    <div class="actions"><button class="btn primary" id="go">Find route</button>
      <button class="btn small" data-q="Karachi|Khunjerab Pass">Karachi → Khunjerab</button>
      <button class="btn small" data-q="Gwadar|Peshawar">Gwadar → Peshawar</button>
      <button class="btn small" data-q="Lahore|Quetta">Lahore → Quetta</button></div>
    <div id="out"></div>`;
  bindPickers(['from', 'to']);
  const run = async () => {
    const btn = $('#go'); busy(btn, true);
    try {
      const a = resolveCity($('#from').value), b = resolveCity($('#to').value);
      store.set('rf.from', a.name); store.set('rf.to', b.name);
      const r = await api(`route?from=${encodeURIComponent(a.name)}&to=${encodeURIComponent(b.name)}`);
      const total = r.legs.reduce((s, l) => s + l.km, 0);
      const fastest = Math.min(...r.results.map(x => x.explored));
      $('#out').innerHTML = `
        <div class="kpis">${kpi(km(total), 'road distance')}${kpi(km(r.straightLineKm), 'straight line')}${kpi(r.legs.length, 'road segments')}${kpi(`${fmt(total / 80, 1)} h`, 'at 80 km/h avg')}</div>
        <h3>Algorithm comparison</h3>
        <table><tr><th>Algorithm</th><th class="num">km</th><th class="num">Explored</th><th class="num">Time</th></tr>
        ${r.results.map(x => `<tr class="${x.explored === fastest ? 'best' : ''}"><td>${esc(x.algorithm)}<div class="algo">${esc(x.complexity)}</div></td>
          <td class="num">${fmt(x.costKm, 1)}</td><td class="num">${x.explored}</td><td class="num">${fmt(x.micros, 1)} µs</td></tr>`).join('')}</table>
        <div class="note">All three agree on the distance. <b>A*</b> uses the great-circle (haversine) distance to the destination as a heuristic. Roads are never shorter than that, so it stays optimal while exploring fewer cities.</div>
        <h3>Itinerary</h3>
        <ul class="itinerary">${r.legs.map(l => `<li><span class="dot"></span><span>${esc(S.cities[l.from].name)} → ${esc(S.cities[l.to].name)}<div class="hw">${esc(l.highway ?? 'Road')}</div></span><span class="num">${km(l.km)}</span></li>`).join('')}</ul>
        <p class="algo">LRU cache: ${r.cache.hits} hits / ${r.cache.misses} misses. Repeat queries skip the search entirely.</p>`;
      setOverlay([{ ids: r.path }], [{ id: a.id, label: a.name, color: css('--good'), permanent: true }, { id: b.id, label: b.name, color: css('--bad'), permanent: true }]);
    } catch (e) { $('#out').innerHTML = `<p class="error">${esc(e.message)}</p>`; }
    finally { busy(btn, false); }
  };
  $('#go').onclick = run;
  $('#swap').onclick = () => { const f = $('#from').value; $('#from').value = $('#to').value; $('#to').value = f; run(); };
  el.querySelectorAll('[data-q]').forEach(b => b.onclick = () => { const [f, t] = b.dataset.q.split('|'); $('#from').value = f; $('#to').value = t; run(); });
  run();
}

// 🚚 Delivery tour
function TourTab(el) {
  const hubs = S.cities.filter(c => c.hub);
  let stops = JSON.parse(store.get('rf.stops', 'null') ?? 'null') ?? ['Faisalabad', 'Multan', 'Sialkot', 'Gujranwala', 'Sargodha', 'Bahawalpur', 'Sahiwal', 'Jhelum'];
  el.innerHTML = `<h2>Delivery tour</h2>
    <p class="lead">Start at a hub, visit every stop, return. This is the travelling-salesman problem.</p>
    <label class="field"><span>Depot</span><select id="depot">${hubs.map(h => `<option ${h.name === store.get('rf.depot', 'Lahore') ? 'selected' : ''}>${esc(h.name)}</option>`).join('')}</select></label>
    <div class="row">${cityInput('add', 'Add stop')}<button class="btn shrink" id="addbtn" style="margin-bottom:10px">Add</button></div>
    <div class="chips" id="chips"></div>
    <div class="actions"><button class="btn primary" id="go">Plan tour</button>
      <button class="btn small" id="p-punjab">Punjab run</button><button class="btn small" id="p-north">Northern areas</button>
      <button class="btn small" id="p-big">All 18 big cities</button><button class="btn small" id="clear">Clear</button></div>
    <div id="out"></div>`;
  const drawChips = () => {
    store.set('rf.stops', JSON.stringify(stops));
    $('#chips').innerHTML = stops.length ? stops.map((s, i) => `<span class="chip">${esc(s)}<button data-i="${i}" aria-label="Remove ${esc(s)}">×</button></span>`).join('')
      : '<span class="muted">No stops yet. Click cities on the map.</span>';
    setOverlay([], stops.map(n => S.byName.get(n.toLowerCase())).filter(Boolean).map(c => ({ id: c.id, radius: 7, color: css('--route-2') })), false);
  };
  const add = name => { try { const c = resolveCity(name); if (!stops.includes(c.name) && c.name !== $('#depot').value) stops.push(c.name); drawChips(); } catch (e) { toast(e.message); } };
  $('#chips').onclick = e => { const b = e.target.closest('button[data-i]'); if (b) { stops.splice(+b.dataset.i, 1); drawChips(); } };
  $('#addbtn').onclick = () => { add($('#add').value); $('#add').value = ''; };
  $('#add').addEventListener('keydown', e => { if (e.key === 'Enter') $('#addbtn').click(); });
  S.onCityClick = c => add(c.name);
  hint('Click cities on the map to add them as stops');
  $('#p-punjab').onclick = () => { stops = ['Faisalabad', 'Multan', 'Sialkot', 'Gujranwala', 'Sargodha', 'Bahawalpur', 'Sahiwal', 'Jhelum']; drawChips(); };
  $('#p-north').onclick = () => { $('#depot').value = 'Islamabad'; stops = ['Murree', 'Abbottabad', 'Naran', 'Gilgit', 'Hunza (Karimabad)', 'Skardu', 'Mingora (Swat)', 'Chitral', 'Muzaffarabad']; drawChips(); };
  $('#p-big').onclick = () => { $('#depot').value = 'Karachi'; stops = ['Lahore', 'Faisalabad', 'Rawalpindi', 'Gujranwala', 'Peshawar', 'Multan', 'Hyderabad', 'Islamabad', 'Quetta', 'Bahawalpur', 'Sargodha', 'Sialkot', 'Sukkur', 'Larkana', 'Rahim Yar Khan', 'Sheikhupura', 'Jhang', 'Mardan']; drawChips(); };
  $('#clear').onclick = () => { stops = []; drawChips(); $('#out').innerHTML = ''; };
  $('#go').onclick = async () => {
    const btn = $('#go'); busy(btn, true);
    try {
      store.set('rf.depot', $('#depot').value);
      const r = await api('tour', { depot: $('#depot').value, stops });
      const best = r.exact ?? r.heuristic;
      const gap = r.exact ? (r.heuristic.lengthKm / r.exact.lengthKm - 1) * 100 : null;
      $('#out').innerHTML = `
        <div class="kpis">${kpi(km(best.lengthKm), 'round trip')}${kpi(best.order.length - 2, 'stops')}${kpi(`${fmt(best.lengthKm / 70, 1)} h`, 'driving at 70 km/h')}</div>
        <table><tr><th>Solver</th><th class="num">km</th><th class="num">Time</th></tr>
          <tr class="${r.exact ? 'best' : ''}"><td>Held–Karp bitmask DP<div class="algo">exact · O(2ⁿ·n²)</div></td>
            <td class="num">${r.exact ? fmt(r.exact.lengthKm, 0) : '—'}</td><td class="num">${r.exact ? `${fmt(r.exact.millis, 2)} ms` : `<span class="muted">needs ≤ ${r.maxExactStops} stops</span>`}</td></tr>
          <tr><td>Nearest neighbour + 2-opt<div class="algo">heuristic · O(n²) per pass</div></td>
            <td class="num">${fmt(r.heuristic.lengthKm, 0)}</td><td class="num">${fmt(r.heuristic.millis, 2)} ms</td></tr></table>
        ${gap !== null ? `<div class="note">The heuristic tour is <b>${fmt(gap, 1)}%</b> ${gap < 0.05 ? '(it matched the optimum)' : 'longer than the proven optimum'}.</div>` : '<div class="note">Too many stops for the exact solver, so 2-opt local search is used. It usually lands within a few percent of optimal.</div>'}
        <h3>Visit order</h3><ol class="steps">${best.order.map(id => `<li>${esc(S.cities[id].name)}</li>`).join('')}</ol>`;
      const markers = best.order.slice(0, -1).map((id, i) => ({ id, label: i === 0 ? `Depot: ${S.cities[id].name}` : `${i}. ${S.cities[id].name}`, permanent: true, color: i === 0 ? css('--accent') : css('--route-2'), radius: 8 }));
      setOverlay([{ ids: r.path }], markers);
    } catch (e) { $('#out').innerHTML = `<p class="error">${esc(e.message)}</p>`; }
    finally { busy(btn, false); }
  };
  drawChips();
}

// 📦 Truck loading
async function TruckTab(el) {
  el.innerHTML = `<h2>Load the truck</h2>
    <p class="lead">Pick the cargo worth the most without going over the weight limit (0/1 knapsack).</p>
    <label class="field"><span>Capacity: <b id="capv"></b> kg</span><input type="range" id="cap" min="20" max="250" step="5"></label>
    <div id="out"><p class="muted">Loading…</p></div>`;
  $('#cap').value = store.get('rf.cap', '100');
  const run = async () => {
    const cap = +$('#cap').value; $('#capv').textContent = cap; store.set('rf.cap', cap);
    try {
      const r = await api('knapsack', { capacity: cap });
      const dp = new Set(r.dp.chosen), gr = new Set(r.greedy.chosen);
      $('#out').innerHTML = `
        ${bars([{ label: 'DP (optimal)', value: r.dp.totalValue, digits: 0, color: css('--good') }, { label: 'Greedy by Rs/kg', value: r.greedy.totalValue, digits: 0, color: css('--warn') }], 'k')}
        <p class="algo">Value in thousands of rupees. DP filled ${r.dp.totalWeight}/${cap} kg using a ${r.dp.cells.toLocaleString()}-cell table in ${fmt(r.dp.micros, 1)} µs.
          ${r.dp.totalValue > r.greedy.totalValue ? '<b>Greedy loses</b> because it can\'t undo an early choice.' : 'Greedy happens to tie at this capacity. Move the slider to find where it loses.'}</p>
        <table><tr><th>Cargo</th><th class="num">kg</th><th class="num">Rs k</th><th class="num">DP</th><th class="num">Greedy</th></tr>
          ${r.items.map(i => `<tr><td>${esc(i.name)}</td><td class="num">${i.weight}</td><td class="num">${i.value}</td>
            <td class="num">${dp.has(i.name) ? '<span class="ok">✔</span>' : ''}</td><td class="num">${gr.has(i.name) ? '✔' : ''}</td></tr>`).join('')}</table>`;
    } catch (e) { $('#out').innerHTML = `<p class="error">${esc(e.message)}</p>`; }
  };
  let t; $('#cap').oninput = () => { $('#capv').textContent = $('#cap').value; clearTimeout(t); t = setTimeout(run, 120); };
  run();
}

// 🔌 Minimum spanning tree
async function NetworkTab(el) {
  el.innerHTML = `<h2>Cheapest network</h2><p class="lead">The fewest kilometres of road that still connect every city (minimum spanning tree), e.g. for laying fibre or planning a courier backbone.</p><div id="out"><p class="muted">Computing…</p></div>`;
  try {
    const r = await api('mst');
    $('#out').innerHTML = `
      <div class="kpis">${kpi(km(r.kruskal.totalKm), 'tree length')}${kpi(km(r.totalRoadKm), 'all roads')}${kpi(`${Math.round((1 - r.kruskal.totalKm / r.totalRoadKm) * 100)}%`, 'saved')}${kpi(`${r.kruskal.edges}/${r.roadCount}`, 'roads kept')}</div>
      <table><tr><th>Algorithm</th><th class="num">km</th><th class="num">Time</th></tr>
        <tr><td>Kruskal<div class="algo">merge sort + union-find · O(E log E)</div></td><td class="num">${fmt(r.kruskal.totalKm, 0)}</td><td class="num">${fmt(r.kruskal.micros, 1)} µs</td></tr>
        <tr><td>Prim<div class="algo">indexed priority queue · O(E log V)</div></td><td class="num">${fmt(r.prim.totalKm, 0)}</td><td class="num">${fmt(r.prim.micros, 1)} µs</td></tr></table>
      <div class="note">Both rely on the <b>cut property</b>: the lightest road crossing any split of the country belongs to some minimum tree. They always agree on the total.</div>
      <h3>Longest links in the tree</h3>
      <ul class="list">${[...r.tree].sort((a, b) => b.km - a.km).slice(0, 6).map(e => `<li><span>${esc(S.cities[e.from].name)} ↔ ${esc(S.cities[e.to].name)}<div class="algo">${esc(e.highway ?? '')}</div></span><span class="num">${km(e.km)}</span></li>`).join('')}</ul>`;
    setOverlay(r.tree.map(e => ({ ids: [e.from, e.to], color: css('--good'), weight: 4, halo: false })), []);
  } catch (e) { $('#out').innerHTML = `<p class="error">${esc(e.message)}</p>`; }
}

// 📍 Nearest hub
function NearestTab(el) {
  el.innerHTML = `<h2>Nearest hub</h2><p class="lead">Click anywhere in Pakistan, or use your location, to find the closest logistics hubs.</p>
    <div class="actions"><button class="btn" id="geo">📍 Use my location</button><button class="btn small" id="demo">Try Murree</button></div>
    <div id="out"></div>`;
  hint('Click anywhere on the map');
  const run = async (lat, lon) => {
    try {
      const r = await api(`nearest?lat=${lat}&lon=${lon}&k=3`);
      $('#out').innerHTML = `
        <p>Closest city: <b>${esc(r.nearestCity.name)}</b> <span class="muted">(${km(r.nearestCityKm)} away, ${esc(r.nearestCity.region)})</span></p>
        <table><tr><th>#</th><th>Hub</th><th class="num">Straight</th><th class="num">By road*</th></tr>
          ${r.depots.map((d, i) => `<tr class="${i === 0 ? 'best' : ''}"><td>${i + 1}</td><td>${esc(d.depot.name)}</td><td class="num">${km(d.straightKm)}</td><td class="num">${km(d.roadKmFromNearestCity)}</td></tr>`).join('')}</table>
        <p class="algo">* by road from ${esc(r.nearestCity.name)}. The k-d tree examined ${r.visited} of ${r.depotCount} hubs: it splits on alternating median longitude/latitude and skips any half that can't be closer.</p>`;
      const colors = [css('--good'), css('--route-2'), css('--warn')];
      setOverlay(
        r.depots.map((d, i) => ({ latlngs: [[lat, lon], [d.depot.lat, d.depot.lon]], color: colors[i], weight: 3, dash: '6 6', halo: false })),
        [{ latlng: [lat, lon], label: 'You', permanent: true, color: css('--bad') }, ...r.depots.map((d, i) => ({ id: d.depot.id, label: `${i + 1}. ${d.depot.name}`, permanent: true, color: colors[i] }))]);
    } catch (e) { $('#out').innerHTML = `<p class="error">${esc(e.message)}</p>`; }
  };
  S.onMapClick = run;
  S.onCityClick = c => run(c.lat, c.lon);
  $('#demo').onclick = () => run(33.907, 73.394);
  $('#geo').onclick = () => {
    if (!navigator.geolocation) return toast('Geolocation is not available in this browser.');
    navigator.geolocation.getCurrentPosition(p => run(p.coords.latitude, p.coords.longitude), () => toast('Location permission was denied.'));
  };
}

// 🔎 Search
function SearchTab(el) {
  el.innerHTML = `<h2>Search cities</h2><p class="lead">Prefix autocomplete, substring match and typo-tolerant suggestions.</p>
    <input type="search" id="q" placeholder="Try: isl, abad, pehsawar, gilgt" style="width:100%" value="${esc(store.get('rf.q', 'abad'))}">
    <div id="out"></div>`;
  const hl = (name, i, n) => `${esc(name.slice(0, i))}<mark>${esc(name.slice(i, i + n))}</mark>${esc(name.slice(i + n))}`;
  const run = async () => {
    const q = $('#q').value.trim(); store.set('rf.q', q);
    if (!q) { $('#out').innerHTML = ''; return; }
    try {
      const r = await api(`search?q=${encodeURIComponent(q)}`);
      const li = (c, html, right = '') => `<li data-id="${c.id}"><span>${html}</span><span class="muted">${right}</span></li>`;
      $('#out').innerHTML = `
        <h3>Starts with <span class="algo">· trie, O(L + k)</span></h3><ul class="list">${r.prefix.map(c => li(c, hl(c.name, 0, q.length), esc(c.region))).join('') || '<li class="muted">none</li>'}</ul>
        <h3>Contains <span class="algo">· KMP, O(n + m)</span></h3><ul class="list">${r.contains.map(x => li(x.city, hl(x.city.name, x.index, x.length), esc(x.city.region))).join('') || '<li class="muted">none</li>'}</ul>
        <h3>Did you mean? <span class="algo">· Levenshtein DP</span></h3><ul class="list">${r.fuzzy.map(x => li(x.city, esc(x.city.name), `${x.edits} edit${x.edits === 1 ? '' : 's'}`)).join('')}</ul>`;
      const all = [...new Set([...r.prefix.map(c => c.id), ...r.contains.map(x => x.city.id)])];
      setOverlay([], all.map(id => ({ id, label: S.cities[id].name, color: css('--route-2'), radius: 8 })), all.length > 0);
    } catch (e) { $('#out').innerHTML = `<p class="error">${esc(e.message)}</p>`; }
  };
  $('#out').onclick = e => { const li = e.target.closest('li[data-id]'); if (li) { const id = +li.dataset.id; setOverlay([], [{ id, label: S.cities[id].name, permanent: true }], false); Engine.current().flyTo(id); } };
  let t; $('#q').oninput = () => { clearTimeout(t); t = setTimeout(run, 150); };
  run();
}

// ↪ One-way streets / SCC
function OneWayTab(el) {
  el.innerHTML = `<h2>One-way audit</h2><p class="lead">Suppose some highways became one-way. Which groups of cities could still reach each other <i>and get back</i>?</p>
    <label class="field"><span>Roads made one-way: <b id="rv"></b></span><input type="range" id="ratio" min="0" max="1" step="0.05" value="${store.get('rf.ratio', '0.5')}"></label>
    <label class="field"><span>Random seed</span><input type="number" id="seed" value="7" min="0" max="9999"></label>
    <div id="out"></div>`;
  const palette = ['#2b8a3e', '#1c7ed6', '#e8590c', '#ae3ec9', '#f08c00', '#0ca678', '#d6336c', '#5c7cfa', '#74b816', '#868e96'];
  const run = async () => {
    const ratio = +$('#ratio').value; $('#rv').textContent = `${Math.round(ratio * 100)}%`; store.set('rf.ratio', ratio);
    try {
      const r = await api(`scc?seed=${+$('#seed').value || 0}&ratio=${ratio}`);
      const comp = new Map();
      r.components.forEach((c, i) => c.forEach(v => comp.set(v, i)));
      const colorOf = i => (r.components[i].length === 1 ? '#c92a2a' : palette[i % palette.length]);
      S.cityStyle = c => colorOf(comp.get(c.id));
      Engine.redrawNetwork();
      const lines = r.arcs.filter(a => comp.get(a.from) === comp.get(a.to)).map(a => ({ ids: [a.from, a.to], color: colorOf(comp.get(a.from)), weight: 3, halo: false }));
      setOverlay(lines, [], false);
      const trapped = r.components.filter(c => c.length === 1).map(c => S.cities[c[0]].name);
      $('#out').innerHTML = `
        <div class="kpis">${kpi(r.components.length, 'regions')}${kpi(r.components[0].length, 'largest region')}${kpi(trapped.length, 'isolated cities')}</div>
        <ul class="list">${r.components.filter(c => c.length > 1).map((c, i) => `<li><span><span class="swatch" style="background:${colorOf(i)}"></span>${c.slice(0, 5).map(v => esc(S.cities[v].name)).join(', ')}${c.length > 5 ? '…' : ''}</span><span class="num">${c.length}</span></li>`).join('')}</ul>
        ${trapped.length ? `<p><span class="warn">No round trip from:</span> ${trapped.slice(0, 12).map(esc).join(', ')}${trapped.length > 12 ? '…' : ''}</p>` : ''}
        <div class="note">Tarjan's algorithm finds every strongly connected component in a single DFS (O(V + E)) by tracking each city's <i>low-link</i>.</div>`;
    } catch (e) { $('#out').innerHTML = `<p class="error">${esc(e.message)}</p>`; }
  };
  let t; $('#ratio').oninput = () => { $('#rv').textContent = `${Math.round($('#ratio').value * 100)}%`; clearTimeout(t); t = setTimeout(run, 120); };
  $('#seed').onchange = run;
  run();
}

// 🗓 Schedule
async function ScheduleTab(el) {
  el.innerHTML = `<h2>Dispatch schedule</h2><p class="lead">Tasks with prerequisites, ordered so each one comes after everything it depends on (topological sort).</p><div id="out"></div>`;
  try {
    const r = await api('schedule');
    $('#out').innerHTML = `
      <h3>Dependencies</h3><ul class="list">${r.tasks.map(t => `<li style="cursor:default"><span>${esc(t.name)}</span><span class="muted">${t.dependsOn.length ? '← ' + t.dependsOn.map(esc).join(', ') : 'none'}</span></li>`).join('')}</ul>
      <h3>Valid order <span class="algo">· Kahn's algorithm with a min-heap</span></h3><ol class="steps">${r.order.map(n => `<li>${esc(n)}</li>`).join('')}</ol>
      <div class="note"><b>Cycle detection:</b> if ${esc(r.cycleDemo.change)}, no valid order exists. Kahn's algorithm stops with <b>${r.cycleDemo.stuck.length}</b> tasks stuck: ${r.cycleDemo.stuck.map(esc).join(', ')}.</div>`;
  } catch (e) { $('#out').innerHTML = `<p class="error">${esc(e.message)}</p>`; }
}

// 📊 Floyd–Warshall
async function MatrixTab(el) {
  el.innerHTML = `<h2>Hub distance matrix</h2><p class="lead">Road distance between every pair of cities (all-pairs shortest paths).</p><div id="out"><p class="muted">Computing…</p></div>`;
  try {
    const r = await api('matrix');
    const short = n => n.split(' ')[0];
    $('#out').innerHTML = `
      <div style="overflow-x:auto"><table><tr><th></th>${r.hubs.map(h => `<th class="num">${esc(short(h.name))}</th>`).join('')}</tr>
        ${r.hubs.map((a, i) => `<tr><th>${esc(short(a.name))}</th>${r.matrix[i].map((d, j) => `<td class="num">${i === j ? '—' : Math.round(d).toLocaleString()}</td>`).join('')}</tr>`).join('')}</table></div>
      <p class="algo">Floyd–Warshall computed all ${r.pairs.toLocaleString()} city pairs in ${fmt(r.millis, 2)} ms (Θ(V³) dynamic programming).</p>
      <div class="note">Longest shortest route in the network: <b>${esc(r.diameter.from)} → ${esc(r.diameter.to)}</b>, ${km(r.diameter.km)}.</div>`;
    setOverlay([], r.hubs.map(h => ({ id: h.id, label: h.name, color: css('--accent'), radius: 8 })));
  } catch (e) { $('#out').innerHTML = `<p class="error">${esc(e.message)}</p>`; }
}

// ⏱ Sorting benchmark
function BenchTab(el) {
  el.innerHTML = `<h2>Sorting benchmark</h2><p class="lead">Hand-written sorts against .NET's built-in introsort, run on the server.</p>
    <div class="row"><label class="field"><span>Elements</span><select id="n"><option>10000</option><option selected>100000</option><option>1000000</option></select></label>
    <button class="btn primary shrink" id="go" style="margin-bottom:10px">Run</button></div><div id="out"></div>`;
  $('#go').onclick = async () => {
    const btn = $('#go'); busy(btn, true);
    try {
      const r = await api(`sort?n=${$('#n').value}`);
      const colors = [css('--route-2'), css('--good'), css('--warn'), css('--muted')];
      const section = (key, title) => `<h3>${title}</h3>${bars(r.results.map((x, i) => ({ label: x.algorithm, value: x.ms[key], digits: 1, color: colors[i] })), ' ms')}`;
      $('#out').innerHTML = `<p class="algo">${r.size.toLocaleString()} integers</p>
        ${section('random', 'Random')}${section('fewUnique', 'Few unique keys')}${section('sorted', 'Already sorted')}
        <div class="note">Merge sort skips merging halves that are already in order, so sorted input is linear. 3-way quicksort is linear when there are few distinct keys. Heap sort is Θ(n log n) on every input.</div>`;
    } catch (e) { $('#out').innerHTML = `<p class="error">${esc(e.message)}</p>`; }
    finally { busy(btn, false); }
  };
  $('#go').click();
}

// ───────────────────────────── boot ─────────────────────────────
(async function boot() {
  try {
    const [cfg, map] = await Promise.all([api('config'), api('map')]);
    S.cfg = cfg; S.cities = map.cities; S.roads = map.roads;
    S.cities.forEach(c => S.byName.set(c.name.toLowerCase(), c));
    const dl = document.createElement('datalist'); dl.id = 'city-list';
    dl.innerHTML = [...S.cities].sort((a, b) => a.name.localeCompare(b.name)).map(c => `<option value="${esc(c.name)}">${esc(c.region)}</option>`).join('');
    document.body.appendChild(dl);
    $('#stats').textContent = `${S.cities.length} cities · ${S.roads.length} highway segments · ${S.cities.filter(c => c.hub).length} hubs · all algorithms hand-written in C#`;

    LeafletEngine.init();
    buildTabs();
    await Engine.use(buildProviderSelect());
    openTab(TABS.some(t => t.id === store.get('rf.tab')) ? store.get('rf.tab') : 'route');
  } catch (e) {
    $('#content').innerHTML = `<p class="error">Could not start: ${esc(e.message)}</p>`;
  }
})();
