const state = {
  start: Date.now(),
  cpuHistory: [],
  memoryHistory: [],
  coreHistories: [],
  gpuHistories: [],
  networkHistories: [],
  storageActivityHistory: [],
  storageRead: 0,
  storageWrite: 0,
  audio: new Array(64).fill(0),
  tick: 0,
  externalTelemetry: false,
  lastTelemetryAt: 0,
  samplingPaused: false,
  terminalLines: [],
  signalEvents: [],
  spinnerIndex: 0,
  spinnerLine: "",
  albumImage: null,
  albumArtSource: "",
  albumDirty: true,
  visual: {
    renderQualityMode: "balanced",
    hudGlowEnabled: true,
    chartGlowEnabled: true,
    albumArtEnabled: true,
    audioVisualizerEnabled: true,
    backgroundEffectsEnabled: true
  },
  render: {
    pending: false,
    timer: null,
    dirtySystem: false,
    dirtyAudio: false,
    dirtyStatus: false,
    lastSystemPaint: 0,
    lastAudioPaint: 0,
    lastStatusPaint: 0,
    systemInterval: 900,
    audioInterval: 125,
    statusInterval: 500,
    frameRateLimitFps: 30,
    frameInterval: 1000 / 30,
    lastFramePaint: 0,
    lastAlbumPaint: 0,
    albumInterval: 2200
  },
  panelPositionsFromSettings: new Map(),
  panelEnabled: new Map(),
  panelDefinitions: new Map(),
  panelDefinitionsByKind: new Map(),
  panelInstances: [],
  panelOptions: new Map(),
  online: {
    state: "offline",
    telemetryRequiredKey: "",
    location: {
      displayName: "UNKNOWN LOCATION"
    },
    weather: {
      temperatureC: null,
      apparentTemperatureC: null,
      humidityPercent: null,
      weatherCode: null,
      condition: "WAITING FOR NETWORK",
      isDay: true,
      sunrise: "",
      sunset: "",
      daylightDurationSeconds: null,
      timezone: "",
      timezoneAbbreviation: ""
    },
    moon: {
      phase: "WAITING FOR NETWORK",
      phaseKey: "",
      illuminationPercent: null
    },
    airQuality: {
      usAqi: null,
      status: "WAITING",
      pm10: null,
      pm25: null,
      carbonMonoxide: null,
      nitrogenDioxide: null,
      sulphurDioxide: null,
      ozone: null,
      uvIndex: null,
      time: ""
    },
    updatedAt: 0
  },
  settingsLanguage: "en",
  timeZoneRows: [
    { label: "UTC-4", offsetHours: -4 },
    { label: "UTC+8", offsetHours: 8 }
  ],
  terminalLineCount: 7,
  notePanel: {
    title: "NOTE",
    body: "DOUBLE CLICK EDIT MODE TO CUSTOMIZE THIS NOTE.",
    widthPx: 320,
    heightPx: 170
  },
  countdownPanel: {
    title: "TARGET DATE TIME COUNTDOWN",
    startAt: new Date().toISOString(),
    targetAt: new Date(Date.now() + 86400000).toISOString()
  },
  particleModelPanel: {
    modelSource: "models/spaceship.bin",
    modelName: "SPACESHIP.BIN",
    widthPx: 420,
    aspectRatio: "16:9",
    rotationSpeed: 36,
    animationIntervalSeconds: 10,
    pointDensity: 3600,
    modelScale: 270,
    backgroundOpacityPercent: 18,
    hideText: false
  },
  particleIconPanel: {
    imageSource: "assets/hud/patterns/samples/particle-icon-sample-data-monolith.png",
    imageName: "DATA MONOLITH",
    images: [
      {
        source: "assets/hud/patterns/samples/particle-icon-sample-data-monolith.png",
        name: "DATA MONOLITH"
      },
      {
        source: "assets/hud/patterns/samples/particle-icon-sample-orbit-slice.png",
        name: "ORBIT SLICE"
      }
    ],
    widthPx: 280,
    heightPx: 280,
    pointCount: 900,
    pointSize: 2.4,
    interactionRadius: 72,
    interactionStrength: 42,
    returnSpeed: 18,
    cycleIntervalSeconds: 10,
    backgroundOpacityPercent: 14,
    hideText: false
  },
  particleModels: {
    threePromise: null,
    modelCache: new Map(),
    scenes: new Map(),
    frameHandle: null,
    lastFrameAt: 0
  },
  particleIcons: {
    imageCache: new Map(),
    scenes: new Map(),
    frameHandle: null,
    lastFrameAt: 0
  },
  edit: {
    active: false,
    snapshot: null,
    dragging: null,
    selectedPanel: null,
    editorOpen: false
  }
};

const cpuCoreCount = 16;
const gpus = [
  { name: "GPU 0 / NVIDIA RTX PLACEHOLDER", usage: 0, clock: 0, memory: 0, vramUsage: 0, vramTotal: 12, temperatureC: null },
  { name: "GPU 1 / INTEGRATED GPU PLACEHOLDER", usage: 0, clock: 0, memory: 0, vramUsage: 0, vramTotal: 2, temperatureC: null }
];
const adapters = [
  { id: "placeholder-ethernet", name: "Ethernet Adapter Placeholder", down: 0, up: 0 },
  { id: "placeholder-wifi", name: "Wi-Fi Adapter Placeholder", down: 0, up: 0 }
];
const storageDevices = [
  { name: "C:", label: "SYSTEM", format: "NTFS", usage: 58, usedGb: 420, totalGb: 1000 }
];
const thermalDevices = [
  { name: "CPU PACKAGE", temperatureC: null }
];
const processWatch = [];

const visualPalette = Object.freeze({
  chartBackground: "rgba(70, 70, 66, 0.18)"
});

function upper(value) {
  return String(value).toUpperCase();
}

function uiText(en, zh) {
  return state.settingsLanguage === "zh" ? zh : en;
}

function setLoadLamp(element, value) {
  if (!element) return;
  element.classList.remove("load-green", "load-yellow", "load-red");
  if (value >= 85) {
    element.classList.add("load-red");
  } else if (value >= 60) {
    element.classList.add("load-yellow");
  } else {
    element.classList.add("load-green");
  }
}

function requestRender(kind = "system") {
  if (kind === "audio") {
    state.render.dirtyAudio = true;
  } else if (kind === "status") {
    state.render.dirtyStatus = true;
  } else if (kind === "all") {
    state.render.dirtySystem = true;
    state.render.dirtyAudio = true;
    state.render.dirtyStatus = true;
  } else {
    state.render.dirtySystem = true;
    state.render.dirtyStatus = true;
  }
  scheduleRender();
}

function scheduleRender(delay = 0) {
  if (state.render.pending || state.render.timer !== null) {
    return;
  }
  if (delay <= 0) {
    const waitForFrameCap = Math.max(0, state.render.frameInterval - (performance.now() - state.render.lastFramePaint));
    if (waitForFrameCap > 1) {
      state.render.timer = window.setTimeout(() => {
        state.render.timer = null;
        scheduleRender();
      }, waitForFrameCap);
      return;
    }
  }
  if (delay > 0) {
    state.render.timer = window.setTimeout(() => {
      state.render.timer = null;
      scheduleRender();
    }, delay);
    return;
  }
  state.render.pending = true;
  window.requestAnimationFrame(flushRender);
}

function flushRender(now) {
  state.render.pending = false;
  let nextDelay = null;
  let painted = false;

  const scheduleIfDirty = (lastPaint, interval) => {
    const wait = Math.max(16, interval - (now - lastPaint));
    nextDelay = nextDelay === null ? wait : Math.min(nextDelay, wait);
  };

  if (state.render.dirtyStatus && now - state.render.lastStatusPaint >= state.render.statusInterval) {
    renderStatusDataPanels();
    state.render.dirtyStatus = false;
    state.render.lastStatusPaint = now;
    painted = true;
  } else if (state.render.dirtyStatus) {
    scheduleIfDirty(state.render.lastStatusPaint, state.render.statusInterval);
  }

  if (!state.samplingPaused && state.render.dirtySystem && now - state.render.lastSystemPaint >= state.render.systemInterval) {
    renderSystemDataPanels();
    state.render.dirtySystem = false;
    state.render.lastSystemPaint = now;
    painted = true;
  } else if (!state.samplingPaused && state.render.dirtySystem) {
    scheduleIfDirty(state.render.lastSystemPaint, state.render.systemInterval);
  }

  if (!state.samplingPaused && state.render.dirtyAudio && now - state.render.lastAudioPaint >= state.render.audioInterval) {
    renderMediaDataPanels(now);
    state.render.dirtyAudio = false;
    state.render.lastAudioPaint = now;
    painted = true;
  } else if (!state.samplingPaused && state.render.dirtyAudio) {
    scheduleIfDirty(state.render.lastAudioPaint, state.render.audioInterval);
  }

  if (painted) {
    state.render.lastFramePaint = now;
  }

  if (state.render.dirtyStatus || (!state.samplingPaused && (state.render.dirtySystem || state.render.dirtyAudio))) {
    scheduleRender(nextDelay ?? 16);
  }
}

function setFrameRateLimit(value) {
  const fps = Math.round(clamp(Number(value) || 30, 15, 60));
  state.render.frameRateLimitFps = fps;
  state.render.frameInterval = 1000 / fps;
  document.documentElement.style.setProperty("--frame-rate-limit", String(fps));
}

function normalizeQualityMode(value) {
  const mode = String(value || "").toLowerCase();
  return ["high", "balanced", "performance", "minimal"].includes(mode) ? mode : "balanced";
}

function chartDrawStride() {
  if (state.visual.renderQualityMode === "minimal") return 4;
  if (state.visual.renderQualityMode === "performance") return 2;
  return 1;
}

function audioDrawStride() {
  if (state.visual.renderQualityMode === "minimal") return 4;
  if (state.visual.renderQualityMode === "performance") return 2;
  return 1;
}

function updateBodyClass(name, enabled) {
  document.body.classList.toggle(name, Boolean(enabled));
}

const els = {
  clock: document.getElementById("clock"),
  dateLine: document.getElementById("dateLine"),
  timeRows: document.getElementById("timeRows"),
  uptime: document.getElementById("uptime"),
  mediaTitle: document.getElementById("mediaTitle"),
  mediaArtist: document.getElementById("mediaArtist"),
  playbackState: document.getElementById("playbackState"),
  volumeBar: document.getElementById("volumeBar"),
  volumeText: document.getElementById("volumeText"),
  albumCanvas: document.getElementById("albumCanvas"),
  audioCanvas: document.getElementById("audioCanvas"),
  cpuUsage: document.getElementById("cpuUsage"),
  cpuLoadBar: document.getElementById("cpuLoadBar"),
  cpuModel: document.getElementById("cpuModel"),
  cpuFreq: document.getElementById("cpuFreq"),
  cpuVolt: document.getElementById("cpuVolt"),
  cpuCores: document.getElementById("cpuCores"),
  cpuTotalChart: document.getElementById("cpuTotalChart"),
  coreGrid: document.getElementById("coreGrid"),
  memoryUsed: document.getElementById("memoryUsed"),
  memoryFreq: document.getElementById("memoryFreq"),
  memoryPercent: document.getElementById("memoryPercent"),
  memoryBar: document.getElementById("memoryBar"),
  memoryChart: document.getElementById("memoryChart"),
  gpuList: document.getElementById("gpuList"),
  gpuCount: document.getElementById("gpuCount"),
  networkList: document.getElementById("networkList"),
  terminalOutput: document.getElementById("terminalOutput"),
  terminalState: document.getElementById("terminalState"),
  dataLinkState: document.getElementById("dataLinkState"),
  telemetryStatus: document.getElementById("telemetryStatus"),
  noteTitle: document.getElementById("noteTitle"),
  noteBody: document.getElementById("noteBody"),
  countdownTitle: document.getElementById("countdownTitle"),
  countdownState: document.getElementById("countdownState"),
  countdownValue: document.getElementById("countdownValue"),
  countdownBar: document.getElementById("countdownBar"),
  countdownPercent: document.getElementById("countdownPercent"),
  countdownTarget: document.getElementById("countdownTarget")
};

const terminalCommands = [
  "POLL PDH: CPU_TOTAL, CPU_LOGICAL[*]",
  "QUERY DXGI ADAPTER TABLE",
  "SCAN LHM SENSOR BUS",
  "READ NET IFACE OCTET DELTA",
  "NORMALIZE CLOCK DOMAIN",
  "MERGE AUDIO SESSION METADATA",
  "PACK TELEMETRY FRAME",
  "VERIFY MEMORY CHANNEL MAP",
  "SAMPLE VRAM RESIDENCY",
  "CHECK BRIDGE HEARTBEAT"
];

const terminalStatuses = [
  "OK  SENSOR FRAME ACCEPTED",
  "WARN  VOLTAGE SENSOR NOISE FILTERED",
  "OK  ADAPTER CACHE REFRESHED",
  "TRACE  CORE WINDOW ROTATED",
  "OK  NETWORK DELTA INTEGRATED",
  "INFO  MEDIA SESSION FALLBACK READY",
  "WARN  CLOCK DRIFT UNDER 2MS",
  "OK  HISTOGRAM BUFFER COMPACTED",
  "TRACE  GPU SAMPLE RATE LIMITED",
  "OK  DRAW QUEUE SYNCHRONIZED"
];

const spinnerFrames = ["|", "/", "-", "\\"];

function initHistories() {
  state.cpuHistory = seedHistory(120, 26, 12);
  state.memoryHistory = seedHistory(120, 54, 3);
  state.coreHistories = Array.from({ length: cpuCoreCount }, (_, index) => seedHistory(64, 16 + index * 2.1, 18));
  state.gpuHistories = gpus.map((_, index) => seedHistory(80, 18 + index * 8, 14));
  state.networkHistories = adapters.map(() => ({
    down: seedHistory(80, 20, 18),
    up: seedHistory(80, 8, 7)
  }));
  state.storageActivityHistory = seedHistory(80, 14, 12);
  state.signalEvents = [
    { time: "BOOT", text: "HUD SIGNAL BUS INITIALIZED" },
    { time: "LINK", text: "WAITING FOR NATIVE TELEMETRY" },
    { time: "SYNC", text: "MODULE CATALOG READY" }
  ];
}

function seedHistory(count, base, variance) {
  return Array.from({ length: count }, (_, index) => {
    const wave = Math.sin(index * 0.22) * variance;
    const noise = (Math.random() - 0.5) * variance;
    return clamp(base + wave + noise, 1, 98);
  });
}

function buildCoreGrid() {
  els.coreGrid.innerHTML = "";
  for (let index = 0; index < cpuCoreCount; index += 1) {
    const tile = document.createElement("div");
    tile.className = "core-tile";
    tile.innerHTML = `
      <div class="core-head">
        <span>CPU ${String(index).padStart(2, "0")}</span>
        <strong data-role="core-value" id="coreValue${index}">00%</strong>
      </div>
      <canvas id="coreCanvas${index}" width="160" height="72"></canvas>
    `;
    els.coreGrid.appendChild(tile);
  }
}

function buildGpuList() {
  els.gpuCount.textContent = `${gpus.length} DEVICES`;
  els.gpuList.innerHTML = "";
  gpus.forEach((gpu, index) => {
    const card = document.createElement("article");
    card.className = "gpu-card";
    card.innerHTML = `
      <div class="gpu-name" id="gpuName${index}">${upper(gpu.name)}</div>
      <div class="gpu-meta">
        <div class="load-readout gpu-load-row"><span>LOAD</span><div class="bar-track"><i id="gpuLoadBar${index}"></i></div><strong><i class="load-lamp" id="gpuLoadLamp${index}" aria-hidden="true"></i><span data-role="gpu-usage" id="gpuUsage${index}">00%</span></strong></div>
        <div><span>CLOCK</span><strong data-role="gpu-clock" id="gpuClock${index}">0000 MHz</strong></div>
        <div><span>VRAM</span><strong data-role="gpu-memory" id="gpuMemory${index}">0.0 GB</strong></div>
        <div><span>VRAM LOAD</span><strong><i class="load-lamp" id="gpuVramLamp${index}" aria-hidden="true"></i><span data-role="gpu-vram-usage" id="gpuVramUsage${index}">00%</span></strong></div>
      </div>
      <canvas id="gpuCanvas${index}" width="460" height="76"></canvas>
    `;
    els.gpuList.appendChild(card);
  });
}

function buildNetworkList() {
  els.networkList.innerHTML = "";
  adapters.forEach((adapter, index) => {
    const card = document.createElement("article");
    card.className = "adapter-card";
    card.innerHTML = `
      <div>
        <div class="adapter-name" id="netName${index}">${upper(adapter.name)}</div>
        <div class="adapter-speed">
          <div><span>DOWN</span><strong data-role="net-down" id="netDown${index}">0.0 MB/s</strong></div>
          <div><span>UP</span><strong data-role="net-up" id="netUp${index}">0.0 MB/s</strong></div>
        </div>
      </div>
      <canvas id="netCanvas${index}" width="640" height="96"></canvas>
    `;
    els.networkList.appendChild(card);
  });
}

function initializePanelTemplates() {
  getHudPanels().forEach((panel) => {
    panel.dataset.panelKind = panel.dataset.panelKind || panel.dataset.panel;
    panel.dataset.templatePanel = panel.dataset.templatePanel || panel.dataset.panelKind;
  });
}

function renderTerminal() {
  getHudPanels().filter((panel) => getPanelKind(panel) === "terminal").forEach(renderTerminalPanel);
}

function renderTerminalPanel(panel) {
  const options = getPanelOptions(panel);
  const lineCount = Math.round(clamp(Number(options.terminalLineCount ?? state.terminalLineCount), 3, 12));
  const lines = state.terminalLines.slice(-lineCount);
  if (state.spinnerLine) lines.push(state.spinnerLine);
  const stateText = panel.querySelector(".panel-state");
  if (stateText) stateText.textContent = state.spinnerLine ? spinnerFrames[state.spinnerIndex] : "EXEC";
  const output = panel.querySelector(".terminal-output");
  if (output) {
    output.style.minHeight = `${(lineCount + 1) * 1.16}em`;
    output.innerHTML = lines.map((line) => `<span class="terminal-line">${line}</span>`).join("");
  }
}

function pushTerminalLine(text) {
  state.terminalLines.push(text);
  if (state.terminalLines.length > 12) {
    state.terminalLines.shift();
  }
  renderTerminal();
}

function pushSignalEvent(text) {
  const now = new Date();
  const time = `${String(now.getHours()).padStart(2, "0")}:${String(now.getMinutes()).padStart(2, "0")}:${String(now.getSeconds()).padStart(2, "0")}`;
  const normalized = upper(text);
  if (state.signalEvents[0]?.text === normalized) {
    return;
  }
  state.signalEvents.unshift({ time, text: normalized });
  if (state.signalEvents.length > 10) {
    state.signalEvents.pop();
  }
  requestRender("status");
}

function randomItem(items) {
  return items[Math.floor(Math.random() * items.length)];
}

function scheduleTerminalLine() {
  const delay = 650 + Math.random() * 2600;
  setTimeout(() => {
    if (state.samplingPaused) {
      scheduleTerminalLine();
      return;
    }
    const roll = Math.random();
    if (roll < 0.22) {
      startTerminalProgress();
    } else {
      const prefix = roll < 0.56 ? "$" : ">";
      const source = roll < 0.56 ? terminalCommands : terminalStatuses;
      const text = randomItem(source);
      const cls = text.startsWith("OK") ? "ok" : text.startsWith("WARN") ? "warn" : "";
      pushTerminalLine(`${prefix} <strong class="${cls}">${upper(text)}</strong>`);
    }
    scheduleTerminalLine();
  }, delay);
}

function startTerminalProgress() {
  const label = randomItem([
    "FRAME BUILD",
    "SENSOR SWEEP",
    "ADAPTER SYNC",
    "CACHE COMMIT",
    "VRAM MAP",
    "CORE SAMPLE"
  ]);
  const totalSlots = 18;
  let value = Math.floor(Math.random() * 12);
  const lineIndex = state.terminalLines.length;
  state.terminalLines.push("");
  const step = () => {
    if (state.samplingPaused) {
      setTimeout(step, 1000);
      return;
    }
    value = Math.min(100, value + 3 + Math.floor(Math.random() * 18));
    const filled = Math.round(value / 100 * totalSlots);
    const bar = "#".repeat(filled) + "-".repeat(totalSlots - filled);
    state.terminalLines[lineIndex] = `# ${label} [${bar}] ${String(value).padStart(3, "0")}%`;
    renderTerminal();
    if (value < 100) {
      setTimeout(step, 180 + Math.random() * 820);
    } else {
      setTimeout(() => pushTerminalLine(`<strong class="ok">OK</strong> ${label} COMPLETE`), 260 + Math.random() * 700);
    }
  };
  setTimeout(step, 120 + Math.random() * 600);
}

function startTerminalSpinner() {
  setInterval(() => {
    if (state.samplingPaused) {
      return;
    }
    state.spinnerIndex = (state.spinnerIndex + 1) % spinnerFrames.length;
    const task = randomItem(["WAIT IO", "TRACE BUS", "LOCK STEP", "READ DMA", "IDLE TICK"]);
    state.spinnerLine = `${spinnerFrames[state.spinnerIndex]} ${task} :: ${String(Math.floor(Math.random() * 4096)).padStart(4, "0")}`;
    if (els.terminalState) els.terminalState.textContent = spinnerFrames[state.spinnerIndex];
    renderTerminal();
  }, 500);
}

function updateTime() {
  const now = new Date();
  els.clock.textContent = new Intl.DateTimeFormat("zh-CN", {
    hour: "2-digit",
    minute: "2-digit",
    second: "2-digit",
    hour12: false
  }).format(now);

  const weekday = new Intl.DateTimeFormat("en-US", { weekday: "short" }).format(now).toUpperCase();
  const date = [
    now.getFullYear(),
    String(now.getMonth() + 1).padStart(2, "0"),
    String(now.getDate()).padStart(2, "0")
  ].join("-");
  els.dateLine.textContent = `${weekday} ${date}`;

  const elapsed = Math.floor((Date.now() - state.start) / 1000);
  const hours = Math.floor(elapsed / 3600);
  const minutes = Math.floor((elapsed % 3600) / 60);
  const seconds = elapsed % 60;
  els.uptime.textContent = `${String(hours).padStart(3, "0")}:${String(minutes).padStart(2, "0")}:${String(seconds).padStart(2, "0")}`;
  renderTimeZoneRows(now);
  updateCountdown();
  renderSunsetDataPanels();
}

function formatUtcOffset(date, offsetHours) {
  const offsetDate = new Date(date.getTime() + offsetHours * 60 * 60 * 1000);
  return [
    String(offsetDate.getUTCHours()).padStart(2, "0"),
    String(offsetDate.getUTCMinutes()).padStart(2, "0"),
    String(offsetDate.getUTCSeconds()).padStart(2, "0")
  ].join(":");
}

function renderTimeZoneRows(now = new Date()) {
  getHudPanels().filter((panel) => getPanelKind(panel) === "time").forEach((panel) => renderTimePanel(panel, now));
}

function renderTimePanel(panel, now = new Date()) {
  const options = getPanelOptions(panel);
  const rows = options.timeZoneRows || state.timeZoneRows;
  const uptimeValue = panel.querySelector('[data-role="uptime"]')?.textContent || els.uptime?.textContent || "000:00:00";
  const fixedRows = `
    <span>UPTIME</span>
    <strong data-role="uptime">${uptimeValue}</strong>
    <span>PROFILE</span>
    <strong>DESKTOP HUD</strong>
  `;
  const dynamicRows = rows.map((row) => `
    <span>${escapeHtml(upper(row.label || "UTC"))}</span>
    <strong>${formatUtcOffset(now, Number(row.offsetHours) || 0)}</strong>
  `).join("");
  const grid = panel.querySelector(".tiny-grid");
  if (grid) {
    grid.innerHTML = `${dynamicRows}${fixedRows}`;
  }
  if (panel.dataset.panel === "time") {
    els.uptime = panel.querySelector('[data-role="uptime"]');
  }
}

function updateMockData() {
  if (state.samplingPaused) {
    return;
  }
  if (state.externalTelemetry && Date.now() - state.lastTelemetryAt < 3000) {
    return;
  }

  state.tick += 1;
  const t = state.tick;
  const cpu = clamp(34 + Math.sin(t * 0.13) * 18 + Math.random() * 10, 2, 96);
  const memory = clamp(57 + Math.sin(t * 0.05) * 4 + Math.random() * 1.5, 10, 92);
  const volume = clamp(44 + Math.sin(t * 0.07) * 16, 0, 100);

  pushHistory(state.cpuHistory, cpu);
  pushHistory(state.memoryHistory, memory);
  state.coreHistories.forEach((history, index) => {
    pushHistory(history, clamp(cpu * (0.45 + Math.random() * 0.75) + Math.sin(t * 0.18 + index) * 16, 1, 99));
  });

  gpus.forEach((gpu, index) => {
    gpu.usage = clamp(22 + Math.sin(t * 0.09 + index) * 16 + Math.random() * 7, 0, 99);
    gpu.clock = Math.round(820 + gpu.usage * 18 + index * 120);
    gpu.vramUsage = clamp(32 + Math.sin(t * 0.055 + index * 1.7) * 18 + gpu.usage * 0.18 + Math.random() * 5, 1, 96);
    gpu.memory = gpu.vramTotal * gpu.vramUsage / 100;
    gpu.temperatureC = clamp(44 + gpu.usage * 0.32 + Math.sin(t * 0.05 + index) * 5, 32, 92);
    pushHistory(state.gpuHistories[index], gpu.usage);
  });

  storageDevices[0].usage = clamp(58 + Math.sin(t * 0.018) * 4, 10, 94);
  storageDevices[0].usedGb = storageDevices[0].totalGb * storageDevices[0].usage / 100;
  state.storageRead = clamp(12 + Math.sin(t * 0.16) * 9 + Math.random() * 5, 0, 80);
  state.storageWrite = clamp(6 + Math.cos(t * 0.14) * 5 + Math.random() * 4, 0, 60);
  pushHistory(state.storageActivityHistory, clamp((state.storageRead + state.storageWrite) * 4, 0, 100));

  thermalDevices.length = 0;
  thermalDevices.push({ name: "CPU PACKAGE", temperatureC: clamp(48 + cpu * 0.28, 32, 92) });
  gpus.forEach((gpu) => thermalDevices.push({ name: gpu.name, temperatureC: gpu.temperatureC }));

  processWatch.length = 0;
  ["WEBVIEW2", "EXPLORER", "YU WALLPAPER", "AUDIODG", "DWM", "SYSTEM"].forEach((name, index) => {
    processWatch.push({
      pid: 1000 + index * 17,
      name,
      cpuPercent: clamp(cpu * (0.28 - index * 0.03) + Math.random() * 5, 0, 100),
      memoryMb: 180 + index * 46 + Math.random() * 80
    });
  });

  adapters.forEach((adapter, index) => {
    adapter.down = clamp(2.5 + Math.sin(t * 0.12 + index) * 1.8 + Math.random() * 2.2, 0, 18);
    adapter.up = clamp(0.7 + Math.cos(t * 0.11 + index) * 0.6 + Math.random() * 0.9, 0, 8);
    pushHistory(state.networkHistories[index].down, adapter.down * 5);
    pushHistory(state.networkHistories[index].up, adapter.up * 9);
  });

  state.audio = state.audio.map((_, index) => {
    const bandBias = 1 - index / 90;
    return clamp((Math.sin(t * 0.18 + index * 0.4) + 1) * 0.34 * bandBias + Math.random() * 0.2, 0.02, 1);
  });
  if (t % 6 === 0) {
    state.albumDirty = true;
  }

  els.cpuUsage.textContent = `${String(Math.round(cpu)).padStart(2, "0")}%`;
  els.cpuLoadBar.style.width = `${cpu}%`;
  setLoadLamp(document.getElementById("cpuLoadLamp"), cpu);
  els.cpuFreq.textContent = `${(3.2 + cpu / 100).toFixed(2)} GHZ`;
  els.cpuVolt.textContent = `${(1.04 + cpu / 420).toFixed(3)} V`;
  els.cpuCores.textContent = `${cpuCoreCount}T`;

  els.volumeBar.style.width = `${volume}%`;
  els.volumeText.textContent = `${Math.round(volume)}%`;
  els.playbackState.textContent = t % 14 < 10 ? "PLAYING" : "PAUSED";
  els.mediaTitle.textContent = upper(t % 18 < 9 ? "Audio Title Placeholder" : "Long Track Title Placeholder / Media Session");
  els.mediaArtist.textContent = upper(t % 18 < 9 ? "Audio Artist Placeholder" : "Artist Placeholder / Album Placeholder");

  const totalMemory = 32;
  const usedMemory = totalMemory * memory / 100;
  els.memoryUsed.textContent = `${usedMemory.toFixed(1)} GB / ${totalMemory.toFixed(0)} GB`;
  els.memoryFreq.textContent = "6000 MHZ";
  els.memoryPercent.textContent = `${Math.round(memory)}%`;
  els.memoryBar.style.width = `${memory}%`;
  setLoadLamp(document.getElementById("memoryLoadLamp"), memory);

  requestRender("all");
}

function normalizeTelemetryFrame(payload) {
  if (typeof payload === "string") {
    try {
      return JSON.parse(payload);
    } catch {
      return null;
    }
  }
  return payload && typeof payload === "object" ? payload : null;
}

function applyTelemetryFrame(payload) {
  const frame = normalizeTelemetryFrame(payload);
  if (!frame) {
    return;
  }

  if (frame.command) {
    handleCommandFrame(frame.command);
    if (Object.keys(frame).length === 1) {
      return;
    }
  }

  if (frame.settings) {
    applySettingsFrame(frame.settings);
    if (Object.keys(frame).length === 1) {
      return;
    }
  }

  if (frame.runtime) {
    applyRuntimeFrame(frame.runtime);
    if (Object.keys(frame).length === 1) {
      return;
    }
  }

  state.externalTelemetry = true;
  state.lastTelemetryAt = Date.now();
  els.dataLinkState.textContent = "LINK";
  els.telemetryStatus.textContent = frame.source === "native" ? "NATIVE TELEMETRY" : "EXTERNAL TELEMETRY";
  let systemDirty = false;
  let audioDirty = false;
  let statusDirty = true;
  let onlineDirty = false;

  if (frame.audio) {
    if (typeof frame.audio.title === "string") els.mediaTitle.textContent = upper(frame.audio.title);
    if (typeof frame.audio.artist === "string") els.mediaArtist.textContent = upper(frame.audio.artist);
    if (typeof frame.audio.state === "string") els.playbackState.textContent = upper(frame.audio.state);
    if (typeof frame.audio.albumArtDataUrl === "string" && frame.audio.albumArtDataUrl) {
      setAlbumArt(frame.audio.albumArtDataUrl);
    }
    audioDirty = true;
  }

  if (typeof frame.volume === "number") {
    const volume = clamp(frame.volume, 0, 100);
    els.volumeBar.style.width = `${volume}%`;
    els.volumeText.textContent = `${Math.round(volume)}%`;
    audioDirty = true;
  }

  if (frame.cpu) {
    const cpu = clamp(Number(frame.cpu.usage ?? 0), 0, 100);
    pushHistory(state.cpuHistory, cpu);
    els.cpuUsage.textContent = `${String(Math.round(cpu)).padStart(2, "0")}%`;
    els.cpuLoadBar.style.width = `${cpu}%`;
    setLoadLamp(document.getElementById("cpuLoadLamp"), cpu);
    if (typeof frame.cpu.model === "string") els.cpuModel.textContent = upper(frame.cpu.model);
    if (typeof frame.cpu.frequencyGHz === "number") els.cpuFreq.textContent = `${frame.cpu.frequencyGHz.toFixed(2)} GHZ`;
    if (typeof frame.cpu.voltage === "number") els.cpuVolt.textContent = `${frame.cpu.voltage.toFixed(3)} V`;
    if (Array.isArray(frame.cpu.cores)) {
      els.cpuCores.textContent = `${frame.cpu.cores.length}T`;
      frame.cpu.cores.slice(0, state.coreHistories.length).forEach((value, index) => {
        pushHistory(state.coreHistories[index], clamp(Number(value), 0, 100));
      });
    }
    if (cpu >= 90) pushSignalEvent(`CPU LOAD HIGH ${Math.round(cpu)}%`);
    systemDirty = true;
  }

  if (frame.memory) {
    const memory = clamp(Number(frame.memory.usage ?? 0), 0, 100);
    pushHistory(state.memoryHistory, memory);
    els.memoryPercent.textContent = `${Math.round(memory)}%`;
    els.memoryBar.style.width = `${memory}%`;
    setLoadLamp(document.getElementById("memoryLoadLamp"), memory);
    if (typeof frame.memory.usedGb === "number" && typeof frame.memory.totalGb === "number") {
      els.memoryUsed.textContent = `${frame.memory.usedGb.toFixed(1)} GB / ${frame.memory.totalGb.toFixed(0)} GB`;
    }
    if (typeof frame.memory.frequencyMHz === "number") els.memoryFreq.textContent = `${Math.round(frame.memory.frequencyMHz)} MHZ`;
    if (memory >= 88) pushSignalEvent(`MEMORY PRESSURE ${Math.round(memory)}%`);
    systemDirty = true;
  }

  if (Array.isArray(frame.gpus)) {
    syncGpuDevices(frame.gpus);
    frame.gpus.slice(0, gpus.length).forEach((source, index) => {
      if (typeof source.name === "string") gpus[index].name = source.name;
      gpus[index].usage = clamp(Number(source.usage ?? 0), 0, 100);
      gpus[index].clock = Math.round(Number(source.clockMHz ?? 0));
      gpus[index].temperatureC = numberOrNull(source.temperatureC);
      gpus[index].vramTotal = normalizeVramTotal(Number(source.vramTotalGb ?? gpus[index].vramTotal));
      const vramUsed = Number(source.vramUsedGb);
      if (Number.isFinite(vramUsed)) {
        gpus[index].memory = clamp(vramUsed, 0, gpus[index].vramTotal);
        gpus[index].vramUsage = gpus[index].vramTotal > 0 ? clamp(gpus[index].memory / gpus[index].vramTotal * 100, 0, 100) : 0;
      } else {
        gpus[index].vramUsage = clamp(Number(source.vramUsage ?? 0), 0, 100);
        gpus[index].memory = gpus[index].vramTotal * gpus[index].vramUsage / 100;
      }
      pushHistory(state.gpuHistories[index], gpus[index].usage);
      if (gpus[index].usage >= 90) pushSignalEvent(`GPU ${index} LOAD HIGH ${Math.round(gpus[index].usage)}%`);
    });
    systemDirty = true;
  }

  if (frame.thermal && typeof frame.thermal === "object") {
    thermalDevices.length = 0;
    thermalDevices.push({
      name: "CPU PACKAGE",
      temperatureC: numberOrNull(frame.thermal.cpuTemperatureC)
    });
    if (Array.isArray(frame.thermal.gpus)) {
      frame.thermal.gpus.forEach((gpu, index) => {
        thermalDevices.push({
          name: String(gpu.name || `GPU ${index}`),
          temperatureC: numberOrNull(gpu.temperatureC)
        });
      });
    }
    const hottest = thermalDevices.reduce((max, item) => Math.max(max, item.temperatureC || 0), 0);
    if (hottest >= 85) pushSignalEvent(`THERMAL LIMIT ${Math.round(hottest)}C`);
    systemDirty = true;
  }

  if (frame.storage && typeof frame.storage === "object") {
    storageDevices.length = 0;
    if (Array.isArray(frame.storage.drives)) {
      frame.storage.drives.forEach((drive) => {
        storageDevices.push({
          name: String(drive.name || "DISK"),
          label: String(drive.label || "LOCAL DISK"),
          format: String(drive.format || ""),
          usage: clamp(Number(drive.usage ?? 0), 0, 100),
          usedGb: Number(drive.usedGb ?? 0),
          totalGb: Number(drive.totalGb ?? 0)
        });
      });
    }
    const read = Number(frame.storage.readMBps ?? 0);
    const write = Number(frame.storage.writeMBps ?? 0);
    state.storageRead = Number.isFinite(read) ? read : 0;
    state.storageWrite = Number.isFinite(write) ? write : 0;
    pushHistory(state.storageActivityHistory, clamp((state.storageRead + state.storageWrite) * 4, 0, 100));
    systemDirty = true;
  }

  if (Array.isArray(frame.processes)) {
    processWatch.length = 0;
    frame.processes.slice(0, 6).forEach((process) => {
      processWatch.push({
        pid: Number(process.pid ?? 0),
        name: String(process.name || "PROCESS"),
        cpuPercent: clamp(Number(process.cpuPercent ?? 0), 0, 100),
        memoryMb: Math.max(0, Number(process.memoryMb ?? 0))
      });
    });
    systemDirty = true;
  }

  if (Array.isArray(frame.networkAdapters)) {
    if (frame.networkAdapters.length > 0) {
      syncNetworkAdapters(frame.networkAdapters);
    }
    frame.networkAdapters.slice(0, adapters.length).forEach((source, index) => {
      adapters[index].id = networkAdapterKey(source, index);
      if (typeof source.name === "string") adapters[index].name = source.name;
      adapters[index].down = Number(source.downMBps ?? 0);
      adapters[index].up = Number(source.upMBps ?? 0);
      pushHistory(state.networkHistories[index].down, clamp(adapters[index].down * 5, 0, 100));
      pushHistory(state.networkHistories[index].up, clamp(adapters[index].up * 9, 0, 100));
    });
    systemDirty = true;
  }

  if (frame.online && typeof frame.online === "object") {
    applyOnlineFrame(frame.online);
    pushSignalEvent(`ONLINE FRAME ${frame.online.state === "online" ? "RECEIVED" : "OFFLINE"}`);
    onlineDirty = true;
  }

  if (Array.isArray(frame.audioLevels)) {
    state.audio = frame.audioLevels.slice(0, state.audio.length).map((value) => clamp(Number(value), 0, 1));
    audioDirty = true;
  }

  if (systemDirty) requestRender("system");
  if (audioDirty) requestRender("audio");
  if (onlineDirty) requestRender("system");
  if (statusDirty && !systemDirty && !audioDirty && !onlineDirty) requestRender("status");
}

function applyOnlineFrame(online) {
  state.online.state = online.state === "online" ? "online" : "offline";
  state.online.updatedAt = Date.now();
  if (online.location && typeof online.location === "object") {
    state.online.location = {
      displayName: String(online.location.displayName || "UNKNOWN LOCATION"),
      city: String(online.location.city || ""),
      region: String(online.location.region || ""),
      country: String(online.location.country || ""),
      latitude: Number(online.location.latitude),
      longitude: Number(online.location.longitude),
      timezone: String(online.location.timezone || "")
    };
  }
  if (online.weather && typeof online.weather === "object") {
    state.online.weather = {
      temperatureC: numberOrNull(online.weather.temperatureC),
      apparentTemperatureC: numberOrNull(online.weather.apparentTemperatureC),
      humidityPercent: numberOrNull(online.weather.humidityPercent),
      weatherCode: Number.isFinite(Number(online.weather.weatherCode)) ? Math.round(Number(online.weather.weatherCode)) : null,
      condition: String(online.weather.condition || "UNKNOWN WEATHER"),
      isDay: online.weather.isDay !== false,
      sunrise: String(online.weather.sunrise || ""),
      sunset: String(online.weather.sunset || ""),
      daylightDurationSeconds: numberOrNull(online.weather.daylightDurationSeconds),
      timezone: String(online.weather.timezone || state.online.location.timezone || ""),
      timezoneAbbreviation: String(online.weather.timezoneAbbreviation || ""),
      utcOffsetSeconds: numberOrNull(online.weather.utcOffsetSeconds)
    };
  }
  if (online.moon && typeof online.moon === "object") {
    state.online.moon = {
      phase: String(online.moon.phase || "UNKNOWN PHASE"),
      phaseKey: String(online.moon.phaseKey || moonPhaseKey(online.moon.phase || "")),
      illuminationPercent: numberOrNull(online.moon.illuminationPercent),
      closestPhase: String(online.moon.closestPhase || "")
    };
  }
  if (online.airQuality && typeof online.airQuality === "object") {
    state.online.airQuality = {
      usAqi: numberOrNull(online.airQuality.usAqi),
      status: String(online.airQuality.status || "UNKNOWN"),
      pm10: numberOrNull(online.airQuality.pm10),
      pm25: numberOrNull(online.airQuality.pm25),
      carbonMonoxide: numberOrNull(online.airQuality.carbonMonoxide),
      nitrogenDioxide: numberOrNull(online.airQuality.nitrogenDioxide),
      sulphurDioxide: numberOrNull(online.airQuality.sulphurDioxide),
      ozone: numberOrNull(online.airQuality.ozone),
      uvIndex: numberOrNull(online.airQuality.uvIndex),
      time: String(online.airQuality.time || "")
    };
  }
}

function numberOrNull(value) {
  const number = Number(value);
  return Number.isFinite(number) ? number : null;
}

function applyRuntimeFrame(runtime) {
  if (!runtime || typeof runtime !== "object") {
    return;
  }
  if (typeof runtime.samplingPaused === "boolean") {
    state.samplingPaused = runtime.samplingPaused;
    document.body.classList.toggle("sampling-paused", state.samplingPaused);
    els.dataLinkState.textContent = state.samplingPaused ? "PAUSED" : "LINK";
    els.telemetryStatus.textContent = state.samplingPaused
      ? "SAMPLING PAUSED / FOREGROUND WINDOW"
      : "NATIVE TELEMETRY";
    requestRender("status");
    if (!state.samplingPaused) {
      requestRender("all");
    }
  }
}

function syncGpuDevices(sourceGpus) {
  if (sourceGpus.length === gpus.length) {
    return;
  }

  gpus.length = 0;
  state.gpuHistories.length = 0;
  sourceGpus.forEach((source, index) => {
    gpus.push({
      name: source.name || `GPU ${index}`,
      usage: 0,
      clock: 0,
      memory: 0,
      vramUsage: 0,
      vramTotal: normalizeVramTotal(Number(source.vramTotalGb ?? 1)),
      temperatureC: numberOrNull(source.temperatureC)
    });
    state.gpuHistories.push(seedHistory(80, 0, 0));
  });
  buildGpuList();
}

function syncNetworkAdapters(sourceAdapters) {
  const sourceKeys = sourceAdapters.map(networkAdapterKey);
  const currentKeys = adapters.map((adapter, index) => adapter.id || adapter.name || `NET ${index}`);
  const sameAdapters = sourceKeys.length === currentKeys.length &&
    sourceKeys.every((key, index) => key === currentKeys[index]);
  if (sameAdapters) {
    return;
  }

  const historiesByKey = new Map();
  adapters.forEach((adapter, index) => {
    const key = adapter.id || adapter.name || `NET ${index}`;
    historiesByKey.set(key, state.networkHistories[index]);
  });

  adapters.length = 0;
  state.networkHistories.length = 0;
  sourceAdapters.forEach((source, index) => {
    const key = networkAdapterKey(source, index);
    adapters.push({
      id: key,
      name: source.name || `NETWORK ${index}`,
      down: 0,
      up: 0
    });
    state.networkHistories.push(historiesByKey.get(key) || {
      down: seedHistory(80, 0, 0),
      up: seedHistory(80, 0, 0)
    });
  });

  buildNetworkList();
}

function networkAdapterKey(source, index) {
  return String(source?.id || source?.name || `NET ${index}`);
}

function normalizeVramTotal(value) {
  if (!Number.isFinite(value) || value <= 0) return 1;
  return value > 256 ? value / 1024 : value;
}

function setAlbumArt(dataUrl) {
  if (state.albumArtSource === dataUrl) {
    return;
  }

  state.albumArtSource = dataUrl;
  const image = new Image();
  image.onload = () => {
    state.albumImage = image;
    state.albumDirty = true;
    requestRender("audio");
  };
  image.src = dataUrl;
}

function applySettingsFrame(settings) {
  const backgroundSource = typeof settings.backgroundImageUri === "string" && settings.backgroundImageUri.trim()
    ? settings.backgroundImageUri.trim()
    : typeof settings.backgroundImagePath === "string" && settings.backgroundImagePath.trim()
      ? toFileUrl(settings.backgroundImagePath.trim())
      : "";

  if (backgroundSource) {
    document.documentElement.style.setProperty("--custom-background-image", cssUrl(backgroundSource));
    document.body.classList.add("has-custom-background");
  } else {
    document.documentElement.style.removeProperty("--custom-background-image");
    document.body.classList.remove("has-custom-background");
  }

  document.body.classList.toggle("background-original", settings.backgroundToneMode === "original");
  document.body.classList.toggle("desktop-standard", settings.desktopMode === "standard");
  document.body.classList.toggle("desktop-clean", settings.desktopMode !== "standard");
  document.body.classList.toggle("stripes-disabled", settings.pixelStripesEnabled === false);
  const previousVisual = { ...state.visual };
  state.visual.renderQualityMode = normalizeQualityMode(settings.renderQualityMode);
  state.visual.hudGlowEnabled = settings.hudGlowEnabled !== false;
  state.visual.chartGlowEnabled = settings.chartGlowEnabled !== false;
  state.visual.albumArtEnabled = settings.albumArtEnabled !== false;
  state.visual.audioVisualizerEnabled = settings.audioVisualizerEnabled !== false;
  state.visual.backgroundEffectsEnabled = settings.backgroundEffectsEnabled !== false;
  ["high", "balanced", "performance", "minimal"].forEach((mode) => {
    updateBodyClass(`quality-${mode}`, state.visual.renderQualityMode === mode);
  });
  updateBodyClass("hud-glow-disabled", !state.visual.hudGlowEnabled);
  updateBodyClass("chart-glow-disabled", !state.visual.chartGlowEnabled);
  updateBodyClass("album-art-disabled", !state.visual.albumArtEnabled);
  updateBodyClass("audio-visualizer-disabled", !state.visual.audioVisualizerEnabled);
  updateBodyClass("background-effects-disabled", !state.visual.backgroundEffectsEnabled);
  if (JSON.stringify(previousVisual) !== JSON.stringify(state.visual)) {
    state.albumDirty = true;
    refreshParticleModelScenes();
    refreshParticleIconScenes();
    requestRender("all");
  }
  setFrameRateLimit(settings.frameRateLimitFps);
  setHudBrightness(settings.hudBrightnessPercent);
  setCssDegrees("--custom-background-hue", settings.backgroundHueDegrees, 0, 360, 0);
  setCssPercent("--custom-background-saturation", settings.backgroundSaturationPercent, 0, 200, 28);
  setCssPercent("--custom-background-brightness", settings.backgroundBrightnessPercent, 10, 140, 50);
  if (typeof settings.settingsLanguage === "string") {
    state.settingsLanguage = settings.settingsLanguage === "zh" ? "zh" : "en";
    if (state.edit.active) ensureEditChrome(true);
  }
  if (Array.isArray(settings.panelDefinitions)) {
    state.panelDefinitionsByKind = new Map(settings.panelDefinitions.map((panel) => [String(panel.id), {
      id: String(panel.id),
      label: String(panel.label || panel.id),
      labelZh: String(panel.labelZh || panel.label || panel.id),
      customizable: panel.customizable === true
    }]));
  }
  if (Array.isArray(settings.timeZoneRows)) {
    state.timeZoneRows = normalizeTimeZoneRows(settings.timeZoneRows);
    renderTimeZoneRows();
  }
  if (Number.isFinite(Number(settings.terminalLineCount))) {
    state.terminalLineCount = Math.round(clamp(Number(settings.terminalLineCount), 3, 12));
    renderTerminal();
  }
  if (settings.notePanel && typeof settings.notePanel === "object") {
    state.notePanel = normalizeNotePanel(settings.notePanel);
    applyNotePanel();
  }
  if (settings.countdownPanel && typeof settings.countdownPanel === "object") {
    state.countdownPanel = normalizeCountdownPanel(settings.countdownPanel);
    applyCountdownPanel();
  }
  if (Array.isArray(settings.panelInstances)) {
    applyPanelInstances(settings.panelInstances);
  } else if (Array.isArray(settings.panels)) {
    applyPanelSettings(settings.panels);
  }
}

function handleCommandFrame(command) {
  if (command?.type === "enterEditMode") {
    enterEditMode();
  } else if (command?.type === "editModeExited") {
    if (state.edit.active) exitEditMode(false, true);
  } else if (command?.type === "setEditLanguage") {
    state.settingsLanguage = command.language === "zh" ? "zh" : "en";
    if (state.edit.active) ensureEditChrome(true);
  } else if (command?.type === "addPanel" && command.kindId) {
    addPanelInstance(String(command.kindId));
  }
}

function applyPanelInstances(instances) {
  const normalized = normalizePanelInstances(instances);
  state.panelInstances = normalized;
  const seen = new Set(normalized.map((instance) => instance.instanceId));
  ensurePanelsForInstances(normalized);

  getHudPanels().forEach((panel) => {
    const instanceId = panel.dataset.panel;
    if (!seen.has(instanceId)) {
      if (panel.dataset.templatePanel !== instanceId) {
        disposeParticleScene(panel);
        disposeParticleIconScene(panel);
        panel.remove();
      } else {
        panel.classList.add("panel-hidden");
      }
    }
  });

  const nextPositions = new Map();
  normalized.forEach((instance) => {
    const panel = document.querySelector(`.hud-panel[data-panel="${cssEscape(instance.instanceId)}"]`);
    if (!panel) return;
    panel.dataset.panelKind = instance.kindId;
    panel.classList.toggle("panel-hidden", instance.enabled === false);
    state.panelEnabled.set(instance.instanceId, instance.enabled !== false);
    state.panelOptions.set(instance.instanceId, normalizePanelOptions(instance.kindId, instance));
    if (instance.position) {
      const position = normalizePanelPosition(instance.position);
      if (position) {
        nextPositions.set(instance.instanceId, position);
        applyPanelPosition(panel, position);
      }
    } else {
      clearPanelPosition(panel);
    }
    applyPanelOptionsToPanel(panel);
  });

  state.panelPositionsFromSettings = nextPositions;
  renderTimeZoneRows();
  renderTerminal();
  applyNotePanel();
  applyCountdownPanel();
  syncParticleModelPanels();
  syncParticleIconPanels();
  renderDataBoundPanels();
  syncOnlineTelemetryRequirement(true);
  if (state.edit.active) {
    bindEditablePanels();
    refreshSelectedPanelChrome();
  }
}

function normalizePanelInstances(instances) {
  return instances
    .filter((instance) => instance && typeof instance === "object")
    .map((instance) => {
      const kindId = String(instance.kindId || instance.id || "").trim();
      const instanceId = String(instance.instanceId || kindId || createPanelInstanceId(kindId)).trim();
      return {
        ...instance,
        kindId,
        instanceId,
        enabled: instance.enabled !== false
      };
    })
    .filter((instance) => instance.kindId && instance.instanceId);
}

function ensurePanelsForInstances(instances) {
  instances.forEach((instance) => {
    if (document.querySelector(`.hud-panel[data-panel="${cssEscape(instance.instanceId)}"]`)) {
      return;
    }
    const panel = createPanelElement(instance.kindId, instance.instanceId);
    if (panel) {
      document.querySelector(".hud-layout").appendChild(panel);
    }
  });
}

function createPanelElement(kindId, instanceId) {
  const template = document.querySelector(`.hud-panel[data-template-panel="${cssEscape(kindId)}"]`) ||
    document.querySelector(`.hud-panel[data-panel-kind="${cssEscape(kindId)}"]`) ||
    document.querySelector(`.hud-panel[data-panel="${cssEscape(kindId)}"]`);
  if (!template) {
    return null;
  }

  const panel = template.cloneNode(true);
  panel.dataset.panel = instanceId;
  panel.dataset.panelKind = kindId;
  panel.dataset.editBound = "false";
  panel.classList.remove("panel-selected", "panel-dragging");
  panel.querySelectorAll(".panel-edit-handle, .panel-action-menu, .panel-edit-menu").forEach((node) => node.remove());
  panel.querySelectorAll("[id]").forEach((node) => node.removeAttribute("id"));
  panel.classList.remove("panel-hidden");
  clearPanelPosition(panel);
  offsetNewPanel(panel, kindId);
  return panel;
}

function offsetNewPanel(panel, kindId) {
  const sameKindCount = getHudPanels().filter((item) => getPanelKind(item) === kindId).length;
  const base = document.querySelector(`.hud-panel[data-template-panel="${cssEscape(kindId)}"]`)?.getBoundingClientRect();
  const shell = document.querySelector(".wallpaper-shell").getBoundingClientRect();
  if (!base || !shell.width || !shell.height) {
    return;
  }
  const left = clamp((base.left - shell.left) / shell.width * 100 + sameKindCount * 1.4, 2, 88);
  const top = clamp((base.top - shell.top) / shell.height * 100 + sameKindCount * 1.8, 2, 88);
  panel.style.left = `${left}%`;
  panel.style.top = `${top}%`;
  panel.style.right = "auto";
  panel.style.bottom = "auto";
}

function placeNewPanelAvoidingOverlap(panel, kindId) {
  const shell = document.querySelector(".wallpaper-shell");
  const shellRect = shell.getBoundingClientRect();
  const panelRect = panel.getBoundingClientRect();
  if (!shellRect.width || !shellRect.height || !panelRect.width || !panelRect.height) {
    return;
  }

  const base = document.querySelector(`.hud-panel[data-template-panel="${cssEscape(kindId)}"]`)?.getBoundingClientRect() || panelRect;
  const preferred = {
    left: clamp(base.left - shellRect.left, 0, shellRect.width - panelRect.width),
    top: clamp(base.top - shellRect.top, 0, shellRect.height - panelRect.height)
  };
  const stepX = Math.max(panelRect.width + 28, shellRect.width * 0.075);
  const stepY = Math.max(panelRect.height + 28, shellRect.height * 0.075);
  const candidates = [];

  for (let radius = 0; radius <= 7; radius++) {
    for (let y = -radius; y <= radius; y++) {
      for (let x = -radius; x <= radius; x++) {
        if (Math.max(Math.abs(x), Math.abs(y)) !== radius) continue;
        candidates.push({
          left: clamp(preferred.left + x * stepX, 12, shellRect.width - panelRect.width - 12),
          top: clamp(preferred.top + y * stepY, 12, shellRect.height - panelRect.height - 12)
        });
      }
    }
  }

  for (let top = 24; top < shellRect.height - panelRect.height; top += stepY) {
    candidates.push({ left: 24, top });
    candidates.push({ left: shellRect.width - panelRect.width - 24, top });
  }

  const existing = getVisibleHudPanels()
    .filter((item) => item !== panel)
    .map((item) => item.getBoundingClientRect());

  let best = candidates[0] || preferred;
  let bestOverlap = Number.POSITIVE_INFINITY;
  for (const candidate of candidates) {
    const overlap = existing.reduce((total, rect) => total + panelOverlapArea(candidate, panelRect, rect, shellRect), 0);
    if (overlap <= 0) {
      best = candidate;
      break;
    }
    if (overlap < bestOverlap) {
      bestOverlap = overlap;
      best = candidate;
    }
  }

  panel.style.left = `${best.left / shellRect.width * 100}%`;
  panel.style.top = `${best.top / shellRect.height * 100}%`;
  panel.style.right = "auto";
  panel.style.bottom = "auto";
}

function panelOverlapArea(candidate, panelRect, otherRect, shellRect) {
  const pad = 18;
  const aLeft = candidate.left - pad;
  const aTop = candidate.top - pad;
  const aRight = candidate.left + panelRect.width + pad;
  const aBottom = candidate.top + panelRect.height + pad;
  const bLeft = otherRect.left - shellRect.left - pad;
  const bTop = otherRect.top - shellRect.top - pad;
  const bRight = otherRect.right - shellRect.left + pad;
  const bBottom = otherRect.bottom - shellRect.top + pad;
  const width = Math.max(0, Math.min(aRight, bRight) - Math.max(aLeft, bLeft));
  const height = Math.max(0, Math.min(aBottom, bBottom) - Math.max(aTop, bTop));
  return width * height;
}

function addPanelInstance(kindId) {
  if (!state.edit.active) {
    enterEditMode();
  }
  const reusablePanel = findReusableTemplatePanel(kindId);
  if (reusablePanel) {
    reusablePanel.classList.remove("panel-hidden");
    state.panelOptions.set(reusablePanel.dataset.panel, defaultPanelOptions(kindId));
    state.panelEnabled.set(reusablePanel.dataset.panel, true);
    applyPanelOptionsToPanel(reusablePanel);
    placeNewPanelAvoidingOverlap(reusablePanel, kindId);
    bindEditablePanels();
    selectPanel(reusablePanel);
    renderDataBoundPanels();
    syncOnlineTelemetryRequirement();
    return;
  }

  const instanceId = createPanelInstanceId(kindId);
  const panel = createPanelElement(kindId, instanceId);
  if (!panel) return;
  document.querySelector(".hud-layout").appendChild(panel);
  placeNewPanelAvoidingOverlap(panel, kindId);
  const options = defaultPanelOptions(kindId);
  state.panelOptions.set(instanceId, options);
  state.panelEnabled.set(instanceId, true);
  applyPanelOptionsToPanel(panel);
  bindEditablePanels();
  selectPanel(panel);
  renderDataBoundPanels();
  syncOnlineTelemetryRequirement();
}

function findReusableTemplatePanel(kindId) {
  const panel = document.querySelector(`.hud-panel[data-template-panel="${cssEscape(kindId)}"][data-panel="${cssEscape(kindId)}"]`);
  return panel?.classList.contains("panel-hidden") ? panel : null;
}

function createPanelInstanceId(kindId) {
  let index = 1;
  let id = `${kindId}-${Date.now().toString(36)}-${index}`;
  while (document.querySelector(`.hud-panel[data-panel="${cssEscape(id)}"]`)) {
    index += 1;
    id = `${kindId}-${Date.now().toString(36)}-${index}`;
  }
  return id;
}

function applyPanelSettings(panelSettings) {
  const settingsById = new Map(panelSettings.map((panel) => [String(panel.id), panel]));
  const nextPositions = new Map();
  state.panelDefinitions = new Map(panelSettings.map((panel) => [String(panel.id), {
    id: String(panel.id),
    label: String(panel.label || panel.id),
    customizable: panel.customizable === true
  }]));
  state.panelDefinitionsByKind = new Map(state.panelDefinitions);

  getHudPanels().forEach((panel) => {
    const id = panel.dataset.panel;
    const setting = settingsById.get(id);
    const enabled = setting?.enabled !== false;
    state.panelEnabled.set(id, enabled);
    panel.classList.toggle("panel-hidden", !enabled);

    if (setting?.position) {
      const position = normalizePanelPosition(setting.position);
      if (position) {
        nextPositions.set(id, position);
        applyPanelPosition(panel, position);
      }
    } else {
      clearPanelPosition(panel);
    }
  });

  state.panelPositionsFromSettings = nextPositions;
  syncOnlineTelemetryRequirement(true);
  if (state.edit.active) {
    bindEditablePanels();
    if (state.edit.selectedPanel?.classList.contains("panel-hidden")) {
      selectPanel(null);
    } else {
      refreshSelectedPanelChrome();
    }
  }
}

function normalizeTimeZoneRows(rows) {
  const normalized = rows
    .filter((row) => row && typeof row === "object")
    .slice(0, 8)
    .map((row) => ({
      label: String(row.label || "UTC").slice(0, 24),
      offsetHours: clamp(Number(row.offsetHours) || 0, -14, 14)
    }));
  return normalized.length ? normalized : [{ label: "UTC+0", offsetHours: 0 }];
}

function normalizeNotePanel(note) {
  return {
    title: String(note.title || "NOTE").slice(0, 80),
    body: String(note.body || "").slice(0, 600),
    widthPx: Math.round(clamp(Number(note.widthPx) || 320, 180, 640)),
    heightPx: Math.round(clamp(Number(note.heightPx) || 170, 100, 420))
  };
}

function normalizeCountdownPanel(countdown) {
  return {
    title: String(countdown.title || "TARGET DATE TIME COUNTDOWN").slice(0, 80),
    startAt: normalizeIsoDate(countdown.startAt, new Date().toISOString()),
    targetAt: normalizeIsoDate(countdown.targetAt, new Date(Date.now() + 86400000).toISOString())
  };
}

function normalizeParticleModelPanel(model) {
  const source = model && typeof model === "object" ? model : state.particleModelPanel;
  const aspectRatio = String(source.aspectRatio || "16:9") === "4:3" ? "4:3" : "16:9";
  return {
    modelSource: String(source.modelSource || "models/spaceship.bin"),
    modelName: upper(String(source.modelName || "SPACESHIP.BIN")).slice(0, 120),
    widthPx: Math.round(clamp(Number(source.widthPx) || 420, 260, 820)),
    aspectRatio,
    rotationSpeed: Math.round(clamp(Number(source.rotationSpeed) || 36, 0, 120)),
    animationIntervalSeconds: Math.round(clamp(Number(source.animationIntervalSeconds) || 10, 4, 60)),
    pointDensity: Math.round(clamp(Number(source.pointDensity) || 3600, 600, 12000)),
    modelScale: Math.round(clamp(Number(source.modelScale) || 270, 20, 500)),
    backgroundOpacityPercent: Math.round(clamp(Number(source.backgroundOpacityPercent ?? 18), 0, 60)),
    hideText: source.hideText === true
  };
}

function normalizeParticleIconPanel(icon) {
  const source = icon && typeof icon === "object" ? icon : state.particleIconPanel;
  const images = normalizeParticleIconImages(source.images || source.imageQueue, source);
  const primary = images[0] || defaultParticleIconImage();
  return {
    imageSource: primary.source,
    imageName: primary.name,
    images,
    widthPx: Math.round(clamp(Number(source.widthPx) || 280, 160, 640)),
    heightPx: Math.round(clamp(Number(source.heightPx) || 280, 160, 640)),
    pointCount: Math.round(clamp(Number(source.pointCount) || 900, 180, 2400)),
    pointSize: clamp(Number(source.pointSize) || 2.4, 1, 5),
    interactionRadius: Math.round(clamp(Number(source.interactionRadius) || 72, 24, 180)),
    interactionStrength: Math.round(clamp(Number(source.interactionStrength) || 42, 0, 120)),
    returnSpeed: Math.round(clamp(Number(source.returnSpeed) || 18, 4, 60)),
    cycleIntervalSeconds: Math.round(clamp(Number(source.cycleIntervalSeconds) || 10, 4, 90)),
    backgroundOpacityPercent: Math.round(clamp(Number(source.backgroundOpacityPercent ?? 14), 0, 60)),
    hideText: source.hideText === true
  };
}

function defaultParticleIconImage() {
  return defaultParticleIconImages()[0];
}

function defaultParticleIconImages() {
  return [
    {
      source: "assets/hud/patterns/samples/particle-icon-sample-data-monolith.png",
      name: "DATA MONOLITH"
    },
    {
      source: "assets/hud/patterns/samples/particle-icon-sample-orbit-slice.png",
      name: "ORBIT SLICE"
    }
  ];
}

function isLegacyParticleIconSource(source) {
  return String(source || "").trim().replace(/\\/g, "/").toLowerCase() === "assets/hud/patterns/yu-particle-mark.svg";
}

function pushUniqueParticleIconImage(list, item) {
  const source = String(item?.source || "").trim();
  if (!source || list.some((image) => image.source === source)) {
    return;
  }
  list.push({
    source,
    name: upper(String(item.name || "PATTERN")).slice(0, 120)
  });
}

function replaceLegacyParticleIconImages(images) {
  const output = [];
  let insertedDefaults = false;
  images.forEach((image) => {
    if (isLegacyParticleIconSource(image.source)) {
      if (!insertedDefaults) {
        defaultParticleIconImages().forEach((defaultImage) => pushUniqueParticleIconImage(output, defaultImage));
        insertedDefaults = true;
      }
      return;
    }
    pushUniqueParticleIconImage(output, image);
  });
  return output;
}

function normalizeParticleIconImages(images, source = {}) {
  const list = Array.isArray(images)
    ? images
    : Array.isArray(source.patternImages)
      ? source.patternImages
      : [];
  const normalized = list
    .filter((item) => item && typeof item === "object")
    .map((item) => ({
      source: String(item.source || item.imageSource || "").trim(),
      name: upper(String(item.name || item.imageName || "PATTERN")).slice(0, 120)
    }))
    .filter((item) => item.source);

  const migrated = replaceLegacyParticleIconImages(normalized);

  if (!migrated.length) {
    const fallbackSource = String(source.imageSource || "").trim();
    const fallbackName = upper(String(source.imageName || "DATA MONOLITH")).slice(0, 120);
    if (fallbackSource && !isLegacyParticleIconSource(fallbackSource)) {
      pushUniqueParticleIconImage(migrated, { source: fallbackSource, name: fallbackName });
    } else {
      defaultParticleIconImages().forEach((defaultImage) => pushUniqueParticleIconImage(migrated, defaultImage));
    }
  }

  return migrated.slice(0, 12);
}

function normalizeIsoDate(value, fallback) {
  const date = new Date(value);
  return Number.isFinite(date.getTime()) ? date.toISOString() : fallback;
}

function defaultPanelOptions(kindId) {
  if (kindId === "time") {
    return { timeZoneRows: cloneJson(state.timeZoneRows) };
  }
  if (kindId === "terminal") {
    return { terminalLineCount: state.terminalLineCount };
  }
  if (kindId === "note") {
    return { notePanel: cloneJson(state.notePanel) };
  }
  if (false && kindId === "particle-model") {
    const model = normalizeParticleModelPanel(options.particleModelPanel || state.particleModelPanel);
    return `
      <strong>${uiText("PARTICLE MODEL", "\u7c92\u5b50\u6a21\u578b")}</strong>
      <label>${uiText("MODEL FILE", "\u6a21\u578b\u6587\u4ef6")} <span>${escapeHtml(upper(model.modelName))}</span></label>
      <input data-particle-model-file type="file" accept=".bin,.obj,.txt">
      <label>${uiText("HIDE TEXT", "\u9690\u85cf\u6587\u672c")} <input data-particle-hide-text type="checkbox" ${model.hideText ? "checked" : ""}></label>
      <label>${uiText("WIDTH", "\u5bbd\u5ea6")} <span>${model.widthPx}px</span></label>
      <input data-particle-width type="range" min="260" max="820" step="10" value="${model.widthPx}">
      <label>${uiText("BACKGROUND OPACITY", "\u80cc\u666f\u900f\u660e\u5ea6")} <span>${model.backgroundOpacityPercent}%</span></label>
      <input data-particle-background-opacity type="range" min="0" max="60" step="1" value="${model.backgroundOpacityPercent}">
      <label>${uiText("ASPECT RATIO", "\u5bbd\u9ad8\u6bd4")}</label>
      <div class="editor-actions">
        <button type="button" data-action="particle-aspect-16-9" class="${model.aspectRatio === "16:9" ? "active" : ""}">16:9</button>
        <button type="button" data-action="particle-aspect-4-3" class="${model.aspectRatio === "4:3" ? "active" : ""}">4:3</button>
      </div>
      <label>${uiText("ROTATION SPEED", "\u65cb\u8f6c\u901f\u5ea6")} <span>${model.rotationSpeed}</span></label>
      <input data-particle-rotation type="range" min="0" max="120" step="1" value="${model.rotationSpeed}">
      <label>${uiText("PRINT INTERVAL", "\u6253\u5370\u95f4\u9694")} <span>${model.animationIntervalSeconds}s</span></label>
      <input data-particle-interval type="range" min="4" max="60" step="1" value="${model.animationIntervalSeconds}">
      <label>${uiText("POINT DENSITY", "\u70b9\u4e91\u5bc6\u5ea6")} <span>${model.pointDensity}</span></label>
      <input data-particle-density type="range" min="600" max="12000" step="100" value="${model.pointDensity}">
      <label>${uiText("MODEL SCALE", "\u6a21\u578b\u7f29\u653e")} <span>${model.modelScale}%</span></label>
      <input data-particle-scale type="range" min="40" max="300" step="1" value="${model.modelScale}">
      <div class="editor-actions">
        <button type="button" data-action="restore-default">${uiText("RESTORE DEFAULT", "æ¢å¤é»˜è®¤")}</button>
      </div>
    `;
  }

  if (kindId === "countdown") {
    return { countdownPanel: cloneJson(state.countdownPanel) };
  }
  if (kindId === "particle-model") {
    return { particleModelPanel: cloneJson(state.particleModelPanel) };
  }
  if (kindId === "particle-icon") {
    return { particleIconPanel: cloneJson(state.particleIconPanel) };
  }
  return {};
}

function normalizePanelOptions(kindId, source) {
  const options = {};
  if (kindId === "time") {
    options.timeZoneRows = normalizeTimeZoneRows(source.timeZoneRows || state.timeZoneRows);
  } else if (kindId === "terminal") {
    options.terminalLineCount = Math.round(clamp(Number(source.terminalLineCount ?? state.terminalLineCount), 3, 12));
  } else if (kindId === "note") {
    options.notePanel = normalizeNotePanel(source.notePanel || state.notePanel);
  } else if (kindId === "countdown") {
    options.countdownPanel = normalizeCountdownPanel(source.countdownPanel || state.countdownPanel);
  } else if (kindId === "particle-model") {
    options.particleModelPanel = normalizeParticleModelPanel(source.particleModelPanel || state.particleModelPanel);
  } else if (kindId === "particle-icon") {
    options.particleIconPanel = normalizeParticleIconPanel(source.particleIconPanel || state.particleIconPanel);
  }
  return options;
}

function getPanelKind(panel) {
  return panel?.dataset?.panelKind || panel?.dataset?.panel || "";
}

function getPanelOptions(panelOrId) {
  const instanceId = typeof panelOrId === "string" ? panelOrId : panelOrId.dataset.panel;
  const panel = typeof panelOrId === "string" ? document.querySelector(`.hud-panel[data-panel="${cssEscape(panelOrId)}"]`) : panelOrId;
  const kindId = getPanelKind(panel);
  if (!state.panelOptions.has(instanceId)) {
    state.panelOptions.set(instanceId, defaultPanelOptions(kindId));
  }
  return state.panelOptions.get(instanceId);
}

function applyPanelOptionsToPanel(panel) {
  const kindId = getPanelKind(panel);
  if (kindId === "time") {
    renderTimePanel(panel);
  } else if (kindId === "terminal") {
    renderTerminalPanel(panel);
  } else if (kindId === "note") {
    applyNotePanelToPanel(panel);
  } else if (kindId === "countdown") {
    updateCountdownPanel(panel);
  } else if (kindId === "particle-model") {
    applyParticleModelPanelToPanel(panel);
  } else if (kindId === "particle-icon") {
    applyParticleIconPanelToPanel(panel);
  }
}

function applyNotePanel() {
  getHudPanels().filter((panel) => getPanelKind(panel) === "note").forEach(applyNotePanelToPanel);
}

function applyNotePanelToPanel(panel) {
  const note = getPanelOptions(panel).notePanel || state.notePanel;
  const title = panel.querySelector(".panel-kicker");
  const body = panel.querySelector(".note-body");
  if (title) title.textContent = upper(note.title || "NOTE");
  if (body) body.textContent = upper(note.body || "");
  panel.style.width = `${note.widthPx}px`;
  panel.style.minHeight = `${note.heightPx}px`;
}

function applyCountdownPanel() {
  getHudPanels().filter((panel) => getPanelKind(panel) === "countdown").forEach(updateCountdownPanel);
}

function applyParticleModelPanelToPanel(panel) {
  if (!panel) return;
  const options = getPanelOptions(panel);
  const model = normalizeParticleModelPanel(options.particleModelPanel || state.particleModelPanel);
  options.particleModelPanel = model;
  panel.style.width = `${model.widthPx}px`;
  panel.classList.toggle("particle-text-hidden", model.hideText);
  const stage = panel.querySelector("[data-role='particle-stage']");
  if (stage) {
    stage.style.aspectRatio = model.aspectRatio === "4:3" ? "4 / 3" : "16 / 9";
    stage.style.setProperty("--particle-stage-opacity", (model.backgroundOpacityPercent / 100).toFixed(2));
  }
  const name = panel.querySelector("[data-role='particle-model-name']");
  if (name) name.textContent = upper(model.modelName || "SPACESHIP.BIN");
  const scene = state.particleModels.scenes.get(panel.dataset.panel);
  if (scene && scene.settingsKey !== particleSceneSettingsKey(model)) {
    scene.needsRebuild = true;
  }
  syncParticleModelPanels();
}

function applyParticleIconPanelToPanel(panel) {
  if (!panel) return;
  const options = getPanelOptions(panel);
  const icon = normalizeParticleIconPanel(options.particleIconPanel || state.particleIconPanel);
  options.particleIconPanel = icon;
  panel.style.width = `${icon.widthPx}px`;
  panel.classList.toggle("particle-text-hidden", icon.hideText);
  const stage = panel.querySelector("[data-role='particle-icon-stage']");
  if (stage) {
    stage.style.height = `${icon.heightPx}px`;
    stage.style.setProperty("--particle-icon-stage-opacity", (icon.backgroundOpacityPercent / 100).toFixed(2));
  }
  const scene = state.particleIcons.scenes.get(panel.dataset.panel);
  const activePattern = scene ? particleIconPatternAt(icon, scene.patternIndex) : icon.images[0];
  const name = panel.querySelector("[data-role='particle-icon-name']");
  if (name) name.textContent = upper(activePattern?.name || icon.imageName || "DATA MONOLITH");
  if (scene && scene.settingsKey !== particleIconSettingsKey(icon)) {
    scene.needsRebuild = true;
  }
  syncParticleIconPanels();
}

function getHudPanels() {
  return Array.from(document.querySelectorAll(".hud-panel[data-panel]"));
}

function getVisibleHudPanels() {
  return getHudPanels().filter((panel) => !panel.classList.contains("panel-hidden"));
}

function isOnlinePanelKind(kindId) {
  return kindId === "weather" ||
    kindId === "sunset" ||
    kindId === "solar-cycle" ||
    kindId === "moon-phase" ||
    kindId === "air-quality";
}

function visibleOnlinePanelKinds() {
  return Array.from(new Set(
    getVisibleHudPanels()
      .map((panel) => getPanelKind(panel))
      .filter(isOnlinePanelKind)
  )).sort();
}

function hasVisibleOnlinePanels() {
  return visibleOnlinePanelKinds().length > 0;
}

function syncOnlineTelemetryRequirement(force = false) {
  const kinds = visibleOnlinePanelKinds();
  const required = kinds.length > 0;
  const key = kinds.join("|");
  if (!force && state.online.telemetryRequiredKey === key) {
    return;
  }

  state.online.telemetryRequiredKey = key;
  if (window.chrome?.webview) {
    window.chrome.webview.postMessage({
      type: "setOnlineTelemetryRequired",
      required,
      kinds
    });
  }
}

function normalizePanelPosition(source) {
  const leftPercent = Number(source.leftPercent);
  const topPercent = Number(source.topPercent);
  if (!Number.isFinite(leftPercent) || !Number.isFinite(topPercent)) {
    return null;
  }

  return {
    leftPercent: clamp(leftPercent, 0, 100),
    topPercent: clamp(topPercent, 0, 100)
  };
}

function applyPanelPosition(panel, position) {
  panel.style.left = `${position.leftPercent}%`;
  panel.style.top = `${position.topPercent}%`;
  panel.style.right = "auto";
  panel.style.bottom = "auto";
}

function clearPanelPosition(panel) {
  panel.style.removeProperty("left");
  panel.style.removeProperty("top");
  panel.style.removeProperty("right");
  panel.style.removeProperty("bottom");
}

function cssUrl(value) {
  return `url(${JSON.stringify(String(value))})`;
}

function setCssPercent(name, value, min, max, fallback) {
  const parsed = Number(value);
  const percent = Number.isFinite(parsed) ? clamp(parsed, min, max) : fallback;
  document.documentElement.style.setProperty(name, `${percent}%`);
}

function setHudBrightness(value) {
  const parsed = Number(value);
  const scale = (Number.isFinite(parsed) ? clamp(parsed, 50, 160) : 100) / 100;
  const setAlpha = (name, base, floor = 0.08) => {
    document.documentElement.style.setProperty(name, clamp(base * scale, floor, 1).toFixed(3));
  };

  setAlpha("--text-alpha", 0.88, 0.36);
  setAlpha("--muted-alpha", 0.74, 0.28);
  setAlpha("--dim-alpha", 0.70, 0.20);
  setAlpha("--white-alpha", 0.94, 0.42);
  setAlpha("--warn-alpha", 0.86, 0.34);
  setAlpha("--hud-glow-near-alpha", 0.16, 0);
  setAlpha("--hud-glow-far-alpha", 0.07, 0);
}

function setCssDegrees(name, value, min, max, fallback) {
  const parsed = Number(value);
  const degrees = Number.isFinite(parsed) ? clamp(parsed, min, max) : fallback;
  document.documentElement.style.setProperty(name, `${degrees}deg`);
}

function toFileUrl(path) {
  const normalized = String(path).replace(/\\/g, "/");
  if (/^[A-Za-z]:\//.test(normalized)) {
    const drive = normalized.slice(0, 2);
    const rest = normalized
      .slice(2)
      .split("/")
      .map((part) => encodeURIComponent(part))
      .join("/");
    return `file:///${drive}${rest}`;
  }

  if (normalized.startsWith("//")) {
    const parts = normalized
      .slice(2)
      .split("/")
      .map((part) => encodeURIComponent(part));
    return `file://${parts.join("/")}`;
  }

  return encodeURI(normalized);
}

function enterEditMode() {
  if (state.edit.active) {
    return;
  }

  state.edit.active = true;
  state.edit.snapshot = capturePanelSnapshot();
  document.body.classList.add("edit-mode");
  ensureEditChrome();
  bindEditablePanels();
  selectPanel(null);
  hideSnapGuides();
}

function exitEditMode(save, external = false) {
  if (!state.edit.active) {
    return;
  }

  if (save) {
    const payload = captureLayoutPayload();
    const positions = payload.positions;
    state.panelPositionsFromSettings = new Map(Object.entries(positions));
    if (window.chrome?.webview) {
      window.chrome.webview.postMessage({
        type: "saveLayout",
        ...payload
      });
    }
  } else {
    restorePanelSnapshot(state.edit.snapshot);
  }

  state.edit.active = false;
  state.edit.snapshot = null;
  state.edit.dragging = null;
  state.edit.selectedPanel = null;
  state.edit.editorOpen = false;
  document.body.classList.remove("edit-mode");
  removePanelChrome();
  hideSnapGuides();
  const toolbar = document.getElementById("editToolbar");
  if (toolbar) toolbar.remove();
  if (!external && window.chrome?.webview) {
    window.chrome.webview.postMessage({ type: "editModeExited" });
  }
}

function capturePanelSnapshot() {
  const snapshot = {
    panels: new Map(),
    dynamicPanels: [],
    panelInstances: cloneJson(capturePanelInstances()),
    panelOptions: cloneJson(Object.fromEntries(state.panelOptions)),
    timeZoneRows: cloneJson(state.timeZoneRows),
    terminalLineCount: state.terminalLineCount,
    notePanel: cloneJson(state.notePanel),
    countdownPanel: cloneJson(state.countdownPanel)
  };
  getHudPanels().forEach((panel) => {
    snapshot.panels.set(panel.dataset.panel, {
      left: panel.style.left,
      top: panel.style.top,
      right: panel.style.right,
      bottom: panel.style.bottom,
      hidden: panel.classList.contains("panel-hidden")
    });
    if (panel.dataset.templatePanel !== panel.dataset.panel) {
      snapshot.dynamicPanels.push(panel.dataset.panel);
    }
  });
  return snapshot;
}

function restorePanelSnapshot(snapshot) {
  if (!snapshot) return;
  state.timeZoneRows = cloneJson(snapshot.timeZoneRows);
  state.terminalLineCount = snapshot.terminalLineCount;
  state.notePanel = cloneJson(snapshot.notePanel);
  state.countdownPanel = cloneJson(snapshot.countdownPanel);
  state.panelOptions = new Map(Object.entries(snapshot.panelOptions || {}));
  applyPanelInstances(cloneJson(snapshot.panelInstances));
  getHudPanels().forEach((panel) => {
    const saved = snapshot.panels.get(panel.dataset.panel);
    if (!saved) return;
    panel.style.left = saved.left;
    panel.style.top = saved.top;
    panel.style.right = saved.right;
    panel.style.bottom = saved.bottom;
    panel.classList.toggle("panel-hidden", saved.hidden);
    state.panelEnabled.set(panel.dataset.panel, !saved.hidden);
  });
  renderTimeZoneRows();
  renderTerminal();
  applyNotePanel();
  applyCountdownPanel();
  syncParticleModelPanels();
  syncParticleIconPanels();
  renderDataBoundPanels();
  syncOnlineTelemetryRequirement(true);
}

function captureLayoutPayload() {
  return {
    positions: capturePanelPositions(),
    enabledPanels: captureEnabledPanels(),
    panelInstances: capturePanelInstances(),
    timeZoneRows: cloneJson(state.timeZoneRows),
    terminalLineCount: state.terminalLineCount,
    notePanel: cloneJson(state.notePanel),
    countdownPanel: cloneJson(state.countdownPanel)
  };
}

function capturePanelInstances() {
  const shell = document.querySelector(".wallpaper-shell");
  const shellRect = shell.getBoundingClientRect();
  return getHudPanels().filter((panel) =>
    panel.dataset.templatePanel === panel.dataset.panel ||
    !panel.classList.contains("panel-hidden")
  ).map((panel) => {
    const rect = panel.getBoundingClientRect();
    const instanceId = panel.dataset.panel;
    const kindId = getPanelKind(panel);
    const options = getPanelOptions(panel);
    return {
      instanceId,
      kindId,
      enabled: !panel.classList.contains("panel-hidden"),
      position: {
        leftPercent: roundPercent((rect.left - shellRect.left) / shellRect.width * 100),
        topPercent: roundPercent((rect.top - shellRect.top) / shellRect.height * 100)
      },
      ...cloneJson(options)
    };
  });
}

function capturePanelPositions() {
  const shell = document.querySelector(".wallpaper-shell");
  const shellRect = shell.getBoundingClientRect();
  const positions = Object.fromEntries(state.panelPositionsFromSettings);
  getVisibleHudPanels().forEach((panel) => {
    const rect = panel.getBoundingClientRect();
    positions[panel.dataset.panel] = {
      leftPercent: roundPercent((rect.left - shellRect.left) / shellRect.width * 100),
      topPercent: roundPercent((rect.top - shellRect.top) / shellRect.height * 100)
    };
  });
  return positions;
}

function captureEnabledPanels() {
  const enabled = {};
  getHudPanels().forEach((panel) => {
    enabled[panel.dataset.panel] = !panel.classList.contains("panel-hidden");
  });
  return enabled;
}

function roundPercent(value) {
  return Math.round(clamp(value, 0, 100) * 1000) / 1000;
}

function legacyEnsureEditChromeUnused() {
  let toolbar = document.getElementById("editToolbar");
  if (!toolbar) {
    toolbar = document.createElement("div");
    toolbar.id = "editToolbar";
    toolbar.className = "edit-toolbar";
    toolbar.innerHTML = `
      <span>LAYOUT EDIT MODE</span>
      <button type="button" id="saveEditMode">保存并退出</button>
      <button type="button" id="cancelEditMode">撤销并退出</button>
    `;
    toolbar.innerHTML = buildEditToolbarMarkup();
    document.querySelector(".wallpaper-shell").appendChild(toolbar);
    toolbar.querySelector("#saveEditMode").addEventListener("click", () => exitEditMode(true));
    toolbar.querySelector("#cancelEditMode").addEventListener("click", () => exitEditMode(false));
  }

  ensureSnapGuide("x");
  ensureSnapGuide("y");
}

function ensureSnapGuide(axis) {
  const id = axis === "x" ? "snapGuideX" : "snapGuideY";
  let guide = document.getElementById(id);
  if (!guide) {
    guide = document.createElement("div");
    guide.id = id;
    guide.className = `snap-guide snap-guide-${axis}`;
    guide.innerHTML = "<span></span>";
    document.querySelector(".wallpaper-shell").appendChild(guide);
  }
  return guide;
}

function ensureSelectionCrosshair(axis) {
  const id = axis === "x" ? "selectionCrosshairX" : "selectionCrosshairY";
  let guide = document.getElementById(id);
  if (!guide) {
    guide = document.createElement("div");
    guide.id = id;
    guide.className = `selection-crosshair selection-crosshair-${axis}`;
    document.querySelector(".wallpaper-shell").appendChild(guide);
  }
  return guide;
}

function updateSelectionCrosshair(panel) {
  if (!state.edit.active || !panel || panel.classList.contains("panel-hidden")) {
    hideSelectionCrosshair();
    return;
  }

  const shellRect = document.querySelector(".wallpaper-shell").getBoundingClientRect();
  const rect = panel.getBoundingClientRect();
  const centerX = rect.left - shellRect.left + rect.width / 2;
  const centerY = rect.top - shellRect.top + rect.height / 2;
  const guideX = ensureSelectionCrosshair("x");
  const guideY = ensureSelectionCrosshair("y");
  guideX.style.left = `${centerX}px`;
  guideY.style.top = `${centerY}px`;
  guideX.classList.add("visible");
  guideY.classList.add("visible");
}

function hideSelectionCrosshair() {
  document.querySelectorAll(".selection-crosshair").forEach((guide) => guide.classList.remove("visible"));
}

function refreshEditHandles() {
  removeEditHandles();
  if (!state.edit.active) {
    return;
  }

  getVisibleHudPanels().forEach((panel) => {
    ["nw", "ne", "sw", "se"].forEach((corner) => {
      const handle = document.createElement("button");
      handle.type = "button";
      handle.className = `panel-edit-handle panel-edit-handle-${corner}`;
      handle.setAttribute("aria-label", "拖动改变位置");
      handle.dataset.corner = corner;
      handle.addEventListener("pointerdown", startPanelDrag);
      panel.appendChild(handle);
    });
  });
}

function removeEditHandles() {
  document.querySelectorAll(".panel-edit-handle").forEach((handle) => handle.remove());
}

function buildEditToolbarMarkup() {
  return `
    <div class="edit-toolbar-row">
      <span class="edit-toolbar-title">${uiText("LAYOUT EDIT MODE", "\u5e03\u5c40\u7f16\u8f91\u6a21\u5f0f")}</span>
      <button type="button" id="saveEditMode">${uiText("SAVE AND EXIT", "\u4fdd\u5b58\u5e76\u9000\u51fa")}</button>
      <button type="button" id="cancelEditMode">${uiText("CANCEL AND EXIT", "\u64a4\u9500\u5e76\u9000\u51fa")}</button>
    </div>
    <div class="edit-toolbar-help">
      <small>${uiText("SELECT: CLICK A MODULE ON THE WALLPAPER TO SHOW ITS CONTROLS.", "\u9009\u62e9\uff1a\u5355\u51fb\u58c1\u7eb8\u4e0a\u7684\u677f\u5757\uff0c\u663e\u793a\u5b83\u7684\u64cd\u4f5c\u63a7\u4ef6\u3002")}</small>
      <small>${uiText("MOVE: DRAG THE WHITE CORNER MARKERS TO REPOSITION THE SELECTED MODULE.", "\u79fb\u52a8\uff1a\u62d6\u52a8\u767d\u8272\u89d2\u6807\uff0c\u6539\u53d8\u5df2\u9009\u677f\u5757\u7684\u4f4d\u7f6e\u3002")}</small>
      <small>${uiText("SNAP: NEARBY EDGES ALIGN AUTOMATICALLY; HOLD ALT TO MOVE FREELY.", "\u5438\u9644\uff1a\u8fb9\u7f18\u63a5\u8fd1\u65f6\u4f1a\u81ea\u52a8\u5bf9\u9f50\uff1b\u6309\u4f4f ALT \u53ef\u81ea\u7531\u79fb\u52a8\u3002")}</small>
      <small>${uiText("MENU: DELETE OR EDIT APPEARS ON THE SIDE FACING THE SCREEN CENTER.", "\u83dc\u5355\uff1a\u5220\u9664\u6216\u7f16\u8f91\u6309\u94ae\u4f1a\u51fa\u73b0\u5728\u9760\u8fd1\u5c4f\u5e55\u4e2d\u5fc3\u7684\u4e00\u4fa7\u3002")}</small>
      <small>${uiText("EXIT: SAVE WRITES THE LAYOUT; CANCEL RESTORES THE STATE FROM BEFORE EDIT MODE.", "\u9000\u51fa\uff1a\u4fdd\u5b58\u4f1a\u5199\u5165\u5e03\u5c40\uff1b\u64a4\u9500\u4f1a\u6062\u590d\u8fdb\u5165\u7f16\u8f91\u6a21\u5f0f\u524d\u7684\u72b6\u6001\u3002")}</small>
    </div>
  `;
}

function ensureEditChrome(force = false) {
  let toolbar = document.getElementById("editToolbar");
  if (toolbar && force) {
    toolbar.remove();
    toolbar = null;
  }
  if (!toolbar) {
    toolbar = document.createElement("div");
    toolbar.id = "editToolbar";
    toolbar.className = "edit-toolbar";
    toolbar.innerHTML = `
      <div class="edit-toolbar-row">
        <span>${uiText("LAYOUT EDIT MODE", "布局编辑模式")}</span>
        <button type="button" id="saveEditMode">${uiText("SAVE AND EXIT", "保存并退出")}</button>
        <button type="button" id="cancelEditMode">${uiText("CANCEL AND EXIT", "撤销并退出")}</button>
      </div>
      <small>${uiText("CLICK A PANEL TO SELECT. DRAG CORNER MARKERS TO MOVE. HOLD ALT TO DISABLE SNAP.", "单击板块选中。拖动四角控件移动。按住 ALT 取消吸附。")}</small>
    `;
    document.querySelector(".wallpaper-shell").appendChild(toolbar);
    toolbar.innerHTML = buildEditToolbarMarkup();
    toolbar.querySelector("#saveEditMode").addEventListener("click", () => exitEditMode(true));
    toolbar.querySelector("#cancelEditMode").addEventListener("click", () => exitEditMode(false));
  }

  ensureSnapGuide("x");
  ensureSnapGuide("y");
}

function bindEditBlankDeselect() {
  const shell = document.querySelector(".wallpaper-shell");
  shell.addEventListener("pointerdown", (event) => {
    if (!state.edit.active || event.button !== 0) {
      return;
    }
    if (event.target.closest(".hud-panel, .panel-action-menu, .panel-edit-menu, .edit-toolbar, .snap-guide")) {
      return;
    }
    selectPanel(null);
  });
}

function bindSelectionGuard() {
  document.addEventListener("selectstart", (event) => {
    if (event.target.closest("input, textarea")) {
      return;
    }
    event.preventDefault();
  });
  document.addEventListener("dragstart", (event) => {
    event.preventDefault();
  });
}

function bindEditablePanels() {
  getHudPanels().forEach((panel) => {
    if (panel.dataset.editBound === "true") {
      return;
    }
    panel.dataset.editBound = "true";
    panel.addEventListener("pointerdown", onEditablePanelPointerDown);
  });
}

function onEditablePanelPointerDown(event) {
  if (!state.edit.active || event.target.closest(".panel-edit-handle")) {
    return;
  }
  selectPanel(event.currentTarget);
}

function refreshSelectedPanelChrome() {
  if (!state.edit.active) {
    return;
  }
  const panel = state.edit.selectedPanel;
  if (!panel || panel.classList.contains("panel-hidden")) {
    selectPanel(null);
    return;
  }
  updateSelectionCrosshair(panel);
  renderPanelActionMenu(panel);
  if (state.edit.editorOpen) {
    renderPanelEditMenu(panel);
  }
}

function selectPanel(panel) {
  removePanelChrome();
  getHudPanels().forEach((item) => item.classList.remove("panel-selected"));
  state.edit.selectedPanel = panel;
  state.edit.editorOpen = false;
  if (!panel || panel.classList.contains("panel-hidden")) {
    return;
  }

  panel.classList.add("panel-selected");
  addEditHandles(panel);
  updateSelectionCrosshair(panel);
  renderPanelActionMenu(panel);
}

function addEditHandles(panel) {
  ["nw", "ne", "sw", "se"].forEach((corner) => {
    const handle = document.createElement("button");
    handle.type = "button";
    handle.className = `panel-edit-handle panel-edit-handle-${corner}`;
    handle.setAttribute("aria-label", "DRAG TO REPOSITION");
    handle.dataset.corner = corner;
    handle.addEventListener("pointerdown", startPanelDrag);
    panel.appendChild(handle);
  });
}

function removePanelChrome() {
  removeEditHandles();
  document.querySelectorAll(".panel-action-menu, .panel-edit-menu").forEach((menu) => menu.remove());
  hideSelectionCrosshair();
}

function renderPanelActionMenu(panel) {
  document.querySelectorAll(".panel-action-menu").forEach((menu) => menu.remove());
  const menu = document.createElement("div");
  menu.className = "panel-action-menu";
  const id = panel.dataset.panel;
  const kindId = getPanelKind(panel);
  const definition = state.panelDefinitions.get(id) || state.panelDefinitionsByKind.get(kindId);
  const customizable = definition?.customizable === true || ["time", "terminal", "note", "countdown", "particle-model", "particle-icon"].includes(kindId);
  menu.innerHTML = `
    <button type="button" data-action="delete">${uiText("DELETE", "删除")}</button>
    ${customizable ? `<button type="button" data-action="edit">${uiText("EDIT", "编辑")}</button>` : ""}
  `;
  menu.querySelector('[data-action="delete"]').addEventListener("click", () => deleteSelectedPanel(panel));
  const edit = menu.querySelector('[data-action="edit"]');
  if (edit) {
    edit.addEventListener("click", () => {
      state.edit.editorOpen = true;
      renderPanelEditMenu(panel);
    });
  }
  document.querySelector(".wallpaper-shell").appendChild(menu);
  positionFloatingMenu(panel, menu);
}

function renderPanelEditMenu(panel) {
  if (!panel) return;
  document.querySelectorAll(".panel-edit-menu").forEach((menu) => menu.remove());
  const menu = document.createElement("div");
  menu.className = "panel-edit-menu";
  menu.innerHTML = `
    <div class="panel-edit-header">
      <span>${uiText("EDIT OPTIONS", "ç¼–è¾‘é€‰é¡¹")}</span>
      <button type="button" data-action="close-editor" aria-label="${uiText("CLOSE", "å…³é—­")}">X</button>
    </div>
    ${buildPanelEditMarkup(panel.dataset.panel)}
  `;
  document.querySelector(".wallpaper-shell").appendChild(menu);
  bindPanelEditMenu(panel.dataset.panel, menu);
  positionFloatingMenu(panel, menu, true);
}

function positionFloatingMenu(panel, menu, secondary = false) {
  const shell = document.querySelector(".wallpaper-shell");
  const shellRect = shell.getBoundingClientRect();
  const rect = panel.getBoundingClientRect();
  const menuRect = menu.getBoundingClientRect();
  const panelCenter = rect.left - shellRect.left + rect.width / 2;
  const shellCenter = shellRect.width / 2;
  const sideTowardCenter = panelCenter < shellCenter ? "right" : "left";
  const gap = secondary ? 14 : 12;
  let left = sideTowardCenter === "right"
    ? rect.right - shellRect.left + gap
    : rect.left - shellRect.left - menuRect.width - gap;
  let top = rect.top - shellRect.top;
  if (secondary) {
    const actionMenu = document.querySelector(".panel-action-menu");
    if (actionMenu) {
      const actionRect = actionMenu.getBoundingClientRect();
      top = actionRect.bottom - shellRect.top + 8;
    }
    if (top + menuRect.height > shellRect.height - 12) {
      top = rect.bottom - shellRect.top - menuRect.height;
    }
  }
  left = clamp(left, 12, shellRect.width - menuRect.width - 12);
  top = clamp(top, 12, shellRect.height - menuRect.height - 12);
  menu.style.left = `${left}px`;
  menu.style.top = `${top}px`;
}

function deleteSelectedPanel(panel) {
  panel.classList.add("panel-hidden");
  state.panelEnabled.set(panel.dataset.panel, false);
  disposeParticleScene(panel);
  disposeParticleIconScene(panel);
  selectPanel(null);
  syncOnlineTelemetryRequirement();
}

function buildPanelEditMarkup(panelId) {
  const panel = document.querySelector(`.hud-panel[data-panel="${cssEscape(panelId)}"]`);
  const kindId = getPanelKind(panel);
  const options = getPanelOptions(panelId);
  if (kindId === "time") {
    const rows = (options.timeZoneRows || state.timeZoneRows).map((row, index) => `
      <div class="editor-grid-row">
        <input data-time-label="${index}" value="${escapeAttribute(upper(row.label))}" maxlength="24">
        <input data-time-offset="${index}" type="number" min="-14" max="14" step="0.5" value="${Number(row.offsetHours) || 0}">
      </div>
    `).join("");
    return `
      <strong>${uiText("TIME ZONES", "时区")}</strong>
      <div class="editor-grid">${rows}</div>
      <div class="editor-actions">
        <button type="button" data-action="add-time-row">${uiText("ADD ROW", "增加行")}</button>
        <button type="button" data-action="remove-time-row">${uiText("REMOVE ROW", "减少行")}</button>
        <button type="button" data-action="restore-default">${uiText("RESTORE DEFAULT", "恢复默认")}</button>
      </div>
    `;
  }

  if (kindId === "terminal") {
    const lineCount = options.terminalLineCount ?? state.terminalLineCount;
    return `
      <strong>PROCESS QUEUE</strong>
      <label>${uiText("ROWS", "行数")} <span>${lineCount}</span></label>
      <input data-terminal-lines type="range" min="3" max="12" step="1" value="${lineCount}">
      <div class="editor-actions">
        <button type="button" data-action="restore-default">${uiText("RESTORE DEFAULT", "恢复默认")}</button>
      </div>
    `;
  }

  if (kindId === "note") {
    const note = options.notePanel || state.notePanel;
    return `
      <strong>${uiText("NOTE", "便签")}</strong>
      <label>${uiText("TITLE", "标题")}</label>
      <input data-note-title value="${escapeAttribute(note.title)}" maxlength="80">
      <label>${uiText("BODY", "正文")}</label>
      <textarea data-note-body maxlength="600">${escapeHtml(note.body)}</textarea>
      <label>${uiText("WIDTH", "宽度")} <span>${note.widthPx}px</span></label>
      <input data-note-width type="range" min="180" max="640" step="10" value="${note.widthPx}">
      <label>${uiText("HEIGHT", "高度")} <span>${note.heightPx}px</span></label>
      <input data-note-height type="range" min="100" max="420" step="10" value="${note.heightPx}">
      <div class="editor-actions">
        <button type="button" data-action="restore-default">${uiText("RESTORE DEFAULT", "恢复默认")}</button>
      </div>
    `;
  }

  if (kindId === "particle-model") {
    const model = normalizeParticleModelPanel(options.particleModelPanel || state.particleModelPanel);
    return `
      <strong>${uiText("PARTICLE MODEL", "\u7c92\u5b50\u6a21\u578b")}</strong>
      <label>${uiText("MODEL FILE", "\u6a21\u578b\u6587\u4ef6")} <span>${escapeHtml(upper(model.modelName))}</span></label>
      <input data-particle-model-file type="file" accept=".bin,.obj,.txt">
      <label>${uiText("HIDE ALL TEXT", "\u9690\u85cf\u5168\u90e8\u6587\u5b57")} <input data-particle-hide-text type="checkbox" ${model.hideText ? "checked" : ""}></label>
      <label>${uiText("WIDTH", "\u5bbd\u5ea6")} <span>${model.widthPx}px</span></label>
      <input data-particle-width type="range" min="260" max="820" step="10" value="${model.widthPx}">
      <label>${uiText("ASPECT RATIO", "\u5bbd\u9ad8\u6bd4")}</label>
      <div class="editor-actions">
        <button type="button" data-action="particle-aspect-16-9" class="${model.aspectRatio === "16:9" ? "active" : ""}">16:9</button>
        <button type="button" data-action="particle-aspect-4-3" class="${model.aspectRatio === "4:3" ? "active" : ""}">4:3</button>
      </div>
      <label>${uiText("BACKGROUND OPACITY", "\u80cc\u666f\u900f\u660e\u5ea6")} <span>${model.backgroundOpacityPercent}%</span></label>
      <input data-particle-background-opacity type="range" min="0" max="60" step="1" value="${model.backgroundOpacityPercent}">
      <label>${uiText("ROTATION SPEED", "\u65cb\u8f6c\u901f\u5ea6")} <span>${model.rotationSpeed}</span></label>
      <input data-particle-rotation type="range" min="0" max="120" step="1" value="${model.rotationSpeed}">
      <label>${uiText("PRINT INTERVAL", "\u6253\u5370\u95f4\u9694")} <span>${model.animationIntervalSeconds}s</span></label>
      <input data-particle-interval type="range" min="4" max="60" step="1" value="${model.animationIntervalSeconds}">
      <label>${uiText("POINT DENSITY", "\u70b9\u4e91\u5bc6\u5ea6")} <span>${model.pointDensity}</span></label>
      <input data-particle-density type="range" min="600" max="12000" step="100" value="${model.pointDensity}">
      <label>${uiText("MODEL SCALE", "\u6a21\u578b\u7f29\u653e")} <span>${model.modelScale}%</span></label>
      <input data-particle-scale type="range" min="20" max="500" step="1" value="${model.modelScale}">
      <div class="editor-actions">
        <button type="button" data-action="restore-default">${uiText("RESTORE DEFAULT", "æ¢å¤é»˜è®¤")}</button>
      </div>
    `;
  }

  if (kindId === "particle-icon") {
    const icon = normalizeParticleIconPanel(options.particleIconPanel || state.particleIconPanel);
    const queue = icon.images.map((image, index) => `
      <div class="particle-icon-queue-row">
        <span>${String(index + 1).padStart(2, "0")} / ${escapeHtml(upper(image.name))}</span>
        <button type="button" data-action="particle-icon-delete-image" data-index="${index}">${uiText("DEL", "\u5220\u9664")}</button>
      </div>
    `).join("");
    return `
      <strong>${uiText("PARTICLE ICON", "\u4e8c\u7ef4\u7c92\u5b50\u56fe\u6807")}</strong>
      <label>${uiText("PATTERN QUEUE", "\u56fe\u6848\u961f\u5217")} <span>${icon.images.length}</span></label>
      <input data-particle-icon-image-file type="file" accept="image/*,.svg" multiple>
      <div class="particle-icon-queue">${queue}</div>
      <label>${uiText("HIDE ALL TEXT", "\u9690\u85cf\u5168\u90e8\u6587\u5b57")} <input data-particle-icon-hide-text type="checkbox" ${icon.hideText ? "checked" : ""}></label>
      <label>${uiText("WIDTH", "\u5bbd\u5ea6")} <span>${icon.widthPx}px</span></label>
      <input data-particle-icon-width type="range" min="160" max="640" step="10" value="${icon.widthPx}">
      <label>${uiText("HEIGHT", "\u9ad8\u5ea6")} <span>${icon.heightPx}px</span></label>
      <input data-particle-icon-height type="range" min="160" max="640" step="10" value="${icon.heightPx}">
      <label>${uiText("POINT COUNT", "\u7c92\u5b50\u6570\u91cf")} <span>${icon.pointCount}</span></label>
      <input data-particle-icon-count type="range" min="180" max="2400" step="20" value="${icon.pointCount}">
      <label>${uiText("POINT SIZE", "\u7c92\u5b50\u5c3a\u5bf8")} <span>${icon.pointSize.toFixed(1)}</span></label>
      <input data-particle-icon-size type="range" min="1" max="5" step="0.1" value="${icon.pointSize}">
      <label>${uiText("HOVER RADIUS", "\u60ac\u6d6e\u534a\u5f84")} <span>${icon.interactionRadius}px</span></label>
      <input data-particle-icon-radius type="range" min="24" max="180" step="2" value="${icon.interactionRadius}">
      <label>${uiText("HOVER FORCE", "\u60ac\u6d6e\u5f3a\u5ea6")} <span>${icon.interactionStrength}</span></label>
      <input data-particle-icon-strength type="range" min="0" max="120" step="1" value="${icon.interactionStrength}">
      <label>${uiText("RETURN SPEED", "\u56de\u5f39\u901f\u5ea6")} <span>${icon.returnSpeed}</span></label>
      <input data-particle-icon-return type="range" min="4" max="60" step="1" value="${icon.returnSpeed}">
      <label>${uiText("QUEUE INTERVAL", "\u961f\u5217\u95f4\u9694")} <span>${icon.cycleIntervalSeconds}s</span></label>
      <input data-particle-icon-cycle type="range" min="4" max="90" step="1" value="${icon.cycleIntervalSeconds}">
      <label>${uiText("BACKGROUND OPACITY", "\u80cc\u666f\u900f\u660e\u5ea6")} <span>${icon.backgroundOpacityPercent}%</span></label>
      <input data-particle-icon-background-opacity type="range" min="0" max="60" step="1" value="${icon.backgroundOpacityPercent}">
      <div class="editor-actions">
        <button type="button" data-action="restore-default">${uiText("RESTORE DEFAULT", "\u6062\u590d\u9ed8\u8ba4")}</button>
      </div>
    `;
  }

  if (kindId === "countdown") {
    const countdown = options.countdownPanel || state.countdownPanel;
    return `
      <strong>${uiText("COUNTDOWN", "倒计时")}</strong>
      <label>${uiText("TITLE", "标题")}</label>
      <input data-countdown-title value="${escapeAttribute(countdown.title || "TARGET DATE TIME COUNTDOWN")}" maxlength="80">
      <label>${uiText("TARGET DATE TIME", "目标日期时间")}</label>
      <input data-countdown-target type="datetime-local" value="${dateToLocalInputValue(countdown.targetAt)}">
      <div class="editor-actions">
        <button type="button" data-action="restore-default">${uiText("RESTORE DEFAULT", "恢复默认")}</button>
      </div>
    `;
  }

  return `<strong>${uiText("NO EDITABLE OPTIONS", "没有可编辑选项")}</strong>`;
}

function bindPanelEditMenu(panelId, menu) {
  menu.addEventListener("input", (event) => {
    const target = event.target;
    const panel = document.querySelector(`.hud-panel[data-panel="${cssEscape(panelId)}"]`);
    const options = getPanelOptions(panelId);
    if (target.matches("[data-time-label]")) {
      const index = Number(target.dataset.timeLabel);
      options.timeZoneRows ||= cloneJson(state.timeZoneRows);
      if (options.timeZoneRows[index]) options.timeZoneRows[index].label = target.value || "UTC";
      if (panel) renderTimePanel(panel);
    } else if (target.matches("[data-time-offset]")) {
      const index = Number(target.dataset.timeOffset);
      options.timeZoneRows ||= cloneJson(state.timeZoneRows);
      if (options.timeZoneRows[index]) options.timeZoneRows[index].offsetHours = clamp(Number(target.value) || 0, -14, 14);
      if (panel) renderTimePanel(panel);
    } else if (target.matches("[data-terminal-lines]")) {
      options.terminalLineCount = Math.round(clamp(Number(target.value) || 7, 3, 12));
      if (panel) renderTerminalPanel(panel);
      updateEditorValueLabels(menu);
    } else if (target.matches("[data-note-title]")) {
      options.notePanel ||= cloneJson(state.notePanel);
      options.notePanel.title = target.value || "NOTE";
      if (panel) applyNotePanelToPanel(panel);
    } else if (target.matches("[data-note-body]")) {
      options.notePanel ||= cloneJson(state.notePanel);
      options.notePanel.body = target.value || "";
      if (panel) applyNotePanelToPanel(panel);
    } else if (target.matches("[data-note-width]")) {
      options.notePanel ||= cloneJson(state.notePanel);
      options.notePanel.widthPx = Math.round(clamp(Number(target.value) || 320, 180, 640));
      if (panel) applyNotePanelToPanel(panel);
      updateEditorValueLabels(menu);
    } else if (target.matches("[data-note-height]")) {
      options.notePanel ||= cloneJson(state.notePanel);
      options.notePanel.heightPx = Math.round(clamp(Number(target.value) || 170, 100, 420));
      if (panel) applyNotePanelToPanel(panel);
      updateEditorValueLabels(menu);
    } else if (target.matches("[data-countdown-title]")) {
      options.countdownPanel ||= cloneJson(state.countdownPanel);
      options.countdownPanel.title = target.value || "TARGET DATE TIME COUNTDOWN";
      if (panel) updateCountdownPanel(panel);
    } else if (target.matches("[data-countdown-target]")) {
      const parsed = localInputValueToIso(target.value);
      if (parsed) {
        options.countdownPanel ||= cloneJson(state.countdownPanel);
        options.countdownPanel.startAt = new Date().toISOString();
        options.countdownPanel.targetAt = parsed;
        if (panel) updateCountdownPanel(panel);
      }
    } else if (target.matches("[data-particle-width]")) {
      options.particleModelPanel = normalizeParticleModelPanel(options.particleModelPanel || state.particleModelPanel);
      options.particleModelPanel.widthPx = Math.round(clamp(Number(target.value) || 420, 260, 820));
      if (panel) applyParticleModelPanelToPanel(panel);
      updateEditorValueLabels(menu);
    } else if (target.matches("[data-particle-background-opacity]")) {
      options.particleModelPanel = normalizeParticleModelPanel(options.particleModelPanel || state.particleModelPanel);
      options.particleModelPanel.backgroundOpacityPercent = Math.round(clamp(Number(target.value) || 0, 0, 60));
      if (panel) applyParticleModelPanelToPanel(panel);
      updateEditorValueLabels(menu);
    } else if (target.matches("[data-particle-rotation]")) {
      options.particleModelPanel = normalizeParticleModelPanel(options.particleModelPanel || state.particleModelPanel);
      options.particleModelPanel.rotationSpeed = Math.round(clamp(Number(target.value) || 0, 0, 120));
      if (panel) applyParticleModelPanelToPanel(panel);
      updateEditorValueLabels(menu);
    } else if (target.matches("[data-particle-interval]")) {
      options.particleModelPanel = normalizeParticleModelPanel(options.particleModelPanel || state.particleModelPanel);
      options.particleModelPanel.animationIntervalSeconds = Math.round(clamp(Number(target.value) || 10, 4, 60));
      if (panel) applyParticleModelPanelToPanel(panel);
      updateEditorValueLabels(menu);
    } else if (target.matches("[data-particle-density]")) {
      options.particleModelPanel = normalizeParticleModelPanel(options.particleModelPanel || state.particleModelPanel);
      options.particleModelPanel.pointDensity = Math.round(clamp(Number(target.value) || 3600, 600, 12000));
      if (panel) {
        markParticleSceneForRebuild(panel);
        applyParticleModelPanelToPanel(panel);
      }
      updateEditorValueLabels(menu);
    } else if (target.matches("[data-particle-scale]")) {
      options.particleModelPanel = normalizeParticleModelPanel(options.particleModelPanel || state.particleModelPanel);
      options.particleModelPanel.modelScale = Math.round(clamp(Number(target.value) || 270, 20, 500));
      if (panel) {
        markParticleSceneForRebuild(panel);
        applyParticleModelPanelToPanel(panel);
      }
      updateEditorValueLabels(menu);
    } else if (target.matches("[data-particle-icon-width]")) {
      options.particleIconPanel = normalizeParticleIconPanel(options.particleIconPanel || state.particleIconPanel);
      options.particleIconPanel.widthPx = Math.round(clamp(Number(target.value) || 280, 160, 640));
      if (panel) {
        markParticleIconSceneForRebuild(panel);
        applyParticleIconPanelToPanel(panel);
      }
      updateEditorValueLabels(menu);
    } else if (target.matches("[data-particle-icon-height]")) {
      options.particleIconPanel = normalizeParticleIconPanel(options.particleIconPanel || state.particleIconPanel);
      options.particleIconPanel.heightPx = Math.round(clamp(Number(target.value) || 280, 160, 640));
      if (panel) {
        markParticleIconSceneForRebuild(panel);
        applyParticleIconPanelToPanel(panel);
      }
      updateEditorValueLabels(menu);
    } else if (target.matches("[data-particle-icon-count]")) {
      options.particleIconPanel = normalizeParticleIconPanel(options.particleIconPanel || state.particleIconPanel);
      options.particleIconPanel.pointCount = Math.round(clamp(Number(target.value) || 900, 180, 2400));
      if (panel) {
        markParticleIconSceneForRebuild(panel);
        applyParticleIconPanelToPanel(panel);
      }
      updateEditorValueLabels(menu);
    } else if (target.matches("[data-particle-icon-size]")) {
      options.particleIconPanel = normalizeParticleIconPanel(options.particleIconPanel || state.particleIconPanel);
      options.particleIconPanel.pointSize = clamp(Number(target.value) || 2.4, 1, 5);
      if (panel) applyParticleIconPanelToPanel(panel);
      updateEditorValueLabels(menu);
    } else if (target.matches("[data-particle-icon-radius]")) {
      options.particleIconPanel = normalizeParticleIconPanel(options.particleIconPanel || state.particleIconPanel);
      options.particleIconPanel.interactionRadius = Math.round(clamp(Number(target.value) || 72, 24, 180));
      if (panel) applyParticleIconPanelToPanel(panel);
      updateEditorValueLabels(menu);
    } else if (target.matches("[data-particle-icon-strength]")) {
      options.particleIconPanel = normalizeParticleIconPanel(options.particleIconPanel || state.particleIconPanel);
      options.particleIconPanel.interactionStrength = Math.round(clamp(Number(target.value) || 42, 0, 120));
      if (panel) applyParticleIconPanelToPanel(panel);
      updateEditorValueLabels(menu);
    } else if (target.matches("[data-particle-icon-return]")) {
      options.particleIconPanel = normalizeParticleIconPanel(options.particleIconPanel || state.particleIconPanel);
      options.particleIconPanel.returnSpeed = Math.round(clamp(Number(target.value) || 18, 4, 60));
      if (panel) applyParticleIconPanelToPanel(panel);
      updateEditorValueLabels(menu);
    } else if (target.matches("[data-particle-icon-cycle]")) {
      options.particleIconPanel = normalizeParticleIconPanel(options.particleIconPanel || state.particleIconPanel);
      options.particleIconPanel.cycleIntervalSeconds = Math.round(clamp(Number(target.value) || 10, 4, 90));
      if (panel) applyParticleIconPanelToPanel(panel);
      updateEditorValueLabels(menu);
    } else if (target.matches("[data-particle-icon-background-opacity]")) {
      options.particleIconPanel = normalizeParticleIconPanel(options.particleIconPanel || state.particleIconPanel);
      options.particleIconPanel.backgroundOpacityPercent = Math.round(clamp(Number(target.value) || 0, 0, 60));
      if (panel) applyParticleIconPanelToPanel(panel);
      updateEditorValueLabels(menu);
    }
  });

  menu.addEventListener("change", async (event) => {
    const target = event.target;
    if (target.matches("[data-particle-icon-hide-text]")) {
      const panel = document.querySelector(`.hud-panel[data-panel="${cssEscape(panelId)}"]`);
      const options = getPanelOptions(panelId);
      options.particleIconPanel = normalizeParticleIconPanel(options.particleIconPanel || state.particleIconPanel);
      options.particleIconPanel.hideText = target.checked === true;
      if (panel) applyParticleIconPanelToPanel(panel);
      return;
    }

    if (target.matches("[data-particle-icon-image-file]") && target.files?.length) {
      const files = Array.from(target.files);
      const panel = document.querySelector(`.hud-panel[data-panel="${cssEscape(panelId)}"]`);
      const options = getPanelOptions(panelId);
      options.particleIconPanel = normalizeParticleIconPanel(options.particleIconPanel || state.particleIconPanel);
      const additions = await Promise.all(files.map(async (file) => ({
        source: await readFileAsDataUrl(file),
        name: upper(file.name || "CUSTOM PATTERN")
      })));
      options.particleIconPanel.images = normalizeParticleIconImages([
        ...options.particleIconPanel.images,
        ...additions
      ]);
      options.particleIconPanel.imageSource = options.particleIconPanel.images[0].source;
      options.particleIconPanel.imageName = options.particleIconPanel.images[0].name;
      if (panel) {
        markParticleIconSceneForRebuild(panel);
        applyParticleIconPanelToPanel(panel);
      }
      renderPanelEditMenu(panel);
      return;
    }

    if (target.matches("[data-particle-hide-text]")) {
      const panel = document.querySelector(`.hud-panel[data-panel="${cssEscape(panelId)}"]`);
      const options = getPanelOptions(panelId);
      options.particleModelPanel = normalizeParticleModelPanel(options.particleModelPanel || state.particleModelPanel);
      options.particleModelPanel.hideText = target.checked === true;
      if (panel) applyParticleModelPanelToPanel(panel);
      return;
    }

    if (!target.matches("[data-particle-model-file]") || !target.files?.length) {
      return;
    }
    const file = target.files[0];
    const panel = document.querySelector(`.hud-panel[data-panel="${cssEscape(panelId)}"]`);
    const options = getPanelOptions(panelId);
    options.particleModelPanel = normalizeParticleModelPanel(options.particleModelPanel || state.particleModelPanel);
    options.particleModelPanel.modelName = upper(file.name || "CUSTOM MODEL");
    options.particleModelPanel.modelSource = await readFileAsDataUrl(file);
    if (panel) {
      markParticleSceneForRebuild(panel);
      applyParticleModelPanelToPanel(panel);
    }
    renderPanelEditMenu(panel);
  });

  menu.addEventListener("click", (event) => {
    const action = event.target?.dataset?.action;
    if (!action) return;
    if (action === "close-editor") {
      state.edit.editorOpen = false;
      menu.remove();
    } else if (action === "add-time-row") {
      const options = getPanelOptions(panelId);
      options.timeZoneRows ||= cloneJson(state.timeZoneRows);
      options.timeZoneRows.push({ label: `UTC+${options.timeZoneRows.length}`, offsetHours: 0 });
      options.timeZoneRows = normalizeTimeZoneRows(options.timeZoneRows);
      const panel = document.querySelector(`.hud-panel[data-panel="${cssEscape(panelId)}"]`);
      if (panel) renderTimePanel(panel);
      renderPanelEditMenu(panel);
    } else if (action === "remove-time-row") {
      const options = getPanelOptions(panelId);
      options.timeZoneRows ||= cloneJson(state.timeZoneRows);
      if (options.timeZoneRows.length > 1) options.timeZoneRows.pop();
      const panel = document.querySelector(`.hud-panel[data-panel="${cssEscape(panelId)}"]`);
      if (panel) renderTimePanel(panel);
      renderPanelEditMenu(panel);
    } else if (action === "particle-aspect-16-9" || action === "particle-aspect-4-3") {
      const options = getPanelOptions(panelId);
      options.particleModelPanel = normalizeParticleModelPanel(options.particleModelPanel || state.particleModelPanel);
      options.particleModelPanel.aspectRatio = action === "particle-aspect-4-3" ? "4:3" : "16:9";
      const panel = document.querySelector(`.hud-panel[data-panel="${cssEscape(panelId)}"]`);
      if (panel) {
        applyParticleModelPanelToPanel(panel);
      }
      renderPanelEditMenu(panel);
    } else if (action === "particle-icon-delete-image") {
      const index = Number(event.target?.dataset?.index);
      const options = getPanelOptions(panelId);
      options.particleIconPanel = normalizeParticleIconPanel(options.particleIconPanel || state.particleIconPanel);
      if (Number.isFinite(index)) {
        options.particleIconPanel.images.splice(index, 1);
      }
      options.particleIconPanel.images = normalizeParticleIconImages(options.particleIconPanel.images);
      options.particleIconPanel.imageSource = options.particleIconPanel.images[0].source;
      options.particleIconPanel.imageName = options.particleIconPanel.images[0].name;
      const panel = document.querySelector(`.hud-panel[data-panel="${cssEscape(panelId)}"]`);
      if (panel) {
        const scene = state.particleIcons.scenes.get(panel.dataset.panel);
        if (scene) scene.patternIndex = clamp(scene.patternIndex, 0, options.particleIconPanel.images.length - 1);
        markParticleIconSceneForRebuild(panel);
        applyParticleIconPanelToPanel(panel);
      }
      renderPanelEditMenu(panel);
    } else if (action === "restore-default") {
      restorePanelDefaults(panelId);
      renderPanelEditMenu(document.querySelector(`[data-panel="${panelId}"]`));
    }
  });
}

function updateEditorValueLabels(menu) {
  const options = state.edit.selectedPanel ? getPanelOptions(state.edit.selectedPanel) : {};
  const terminal = menu.querySelector("[data-terminal-lines]");
  if (terminal) {
    const label = terminal.previousElementSibling?.querySelector("span");
    if (label) label.textContent = options.terminalLineCount ?? state.terminalLineCount;
  }
  const width = menu.querySelector("[data-note-width]");
  if (width) {
    const label = width.previousElementSibling?.querySelector("span");
    if (label) label.textContent = `${(options.notePanel || state.notePanel).widthPx}px`;
  }
  const height = menu.querySelector("[data-note-height]");
  if (height) {
    const label = height.previousElementSibling?.querySelector("span");
    if (label) label.textContent = `${(options.notePanel || state.notePanel).heightPx}px`;
  }
  const particle = options.particleModelPanel || state.particleModelPanel;
  const particleWidth = menu.querySelector("[data-particle-width]");
  if (particleWidth) {
    const label = particleWidth.previousElementSibling?.querySelector("span");
    if (label) label.textContent = `${particle.widthPx}px`;
  }
  const particleRotation = menu.querySelector("[data-particle-rotation]");
  if (particleRotation) {
    const label = particleRotation.previousElementSibling?.querySelector("span");
    if (label) label.textContent = particle.rotationSpeed;
  }
  const particleBackgroundOpacity = menu.querySelector("[data-particle-background-opacity]");
  if (particleBackgroundOpacity) {
    const label = particleBackgroundOpacity.previousElementSibling?.querySelector("span");
    if (label) label.textContent = `${particle.backgroundOpacityPercent}%`;
  }
  const particleInterval = menu.querySelector("[data-particle-interval]");
  if (particleInterval) {
    const label = particleInterval.previousElementSibling?.querySelector("span");
    if (label) label.textContent = `${particle.animationIntervalSeconds}s`;
  }
  const particleDensity = menu.querySelector("[data-particle-density]");
  if (particleDensity) {
    const label = particleDensity.previousElementSibling?.querySelector("span");
    if (label) label.textContent = particle.pointDensity;
  }
  const particleScale = menu.querySelector("[data-particle-scale]");
  if (particleScale) {
    const label = particleScale.previousElementSibling?.querySelector("span");
    if (label) label.textContent = `${particle.modelScale}%`;
  }
  const icon = options.particleIconPanel || state.particleIconPanel;
  const iconWidth = menu.querySelector("[data-particle-icon-width]");
  if (iconWidth) {
    const label = iconWidth.previousElementSibling?.querySelector("span");
    if (label) label.textContent = `${icon.widthPx}px`;
  }
  const iconHeight = menu.querySelector("[data-particle-icon-height]");
  if (iconHeight) {
    const label = iconHeight.previousElementSibling?.querySelector("span");
    if (label) label.textContent = `${icon.heightPx}px`;
  }
  const iconCount = menu.querySelector("[data-particle-icon-count]");
  if (iconCount) {
    const label = iconCount.previousElementSibling?.querySelector("span");
    if (label) label.textContent = icon.pointCount;
  }
  const iconSize = menu.querySelector("[data-particle-icon-size]");
  if (iconSize) {
    const label = iconSize.previousElementSibling?.querySelector("span");
    if (label) label.textContent = Number(icon.pointSize).toFixed(1);
  }
  const iconRadius = menu.querySelector("[data-particle-icon-radius]");
  if (iconRadius) {
    const label = iconRadius.previousElementSibling?.querySelector("span");
    if (label) label.textContent = `${icon.interactionRadius}px`;
  }
  const iconStrength = menu.querySelector("[data-particle-icon-strength]");
  if (iconStrength) {
    const label = iconStrength.previousElementSibling?.querySelector("span");
    if (label) label.textContent = icon.interactionStrength;
  }
  const iconReturn = menu.querySelector("[data-particle-icon-return]");
  if (iconReturn) {
    const label = iconReturn.previousElementSibling?.querySelector("span");
    if (label) label.textContent = icon.returnSpeed;
  }
  const iconCycle = menu.querySelector("[data-particle-icon-cycle]");
  if (iconCycle) {
    const label = iconCycle.previousElementSibling?.querySelector("span");
    if (label) label.textContent = `${icon.cycleIntervalSeconds}s`;
  }
  const iconBackgroundOpacity = menu.querySelector("[data-particle-icon-background-opacity]");
  if (iconBackgroundOpacity) {
    const label = iconBackgroundOpacity.previousElementSibling?.querySelector("span");
    if (label) label.textContent = `${icon.backgroundOpacityPercent}%`;
  }
}

function restorePanelDefaults(panelId) {
  const panel = document.querySelector(`.hud-panel[data-panel="${cssEscape(panelId)}"]`);
  const kindId = getPanelKind(panel);
  const options = getPanelOptions(panelId);
  if (kindId === "time") {
    options.timeZoneRows = [
      { label: "UTC-4", offsetHours: -4 },
      { label: "UTC+8", offsetHours: 8 }
    ];
    if (panel) renderTimePanel(panel);
  } else if (kindId === "terminal") {
    options.terminalLineCount = 7;
    if (panel) renderTerminalPanel(panel);
  } else if (kindId === "note") {
    options.notePanel = {
      title: "NOTE",
      body: "DOUBLE CLICK EDIT MODE TO CUSTOMIZE THIS NOTE.",
      widthPx: 320,
      heightPx: 170
    };
    if (panel) applyNotePanelToPanel(panel);
  } else if (kindId === "countdown") {
    options.countdownPanel = {
      title: "TARGET DATE TIME COUNTDOWN",
      startAt: new Date().toISOString(),
      targetAt: new Date(Date.now() + 86400000).toISOString()
    };
    if (panel) updateCountdownPanel(panel);
  } else if (kindId === "particle-model") {
    options.particleModelPanel = cloneJson(state.particleModelPanel);
    if (panel) {
      markParticleSceneForRebuild(panel);
      applyParticleModelPanelToPanel(panel);
    }
  } else if (kindId === "particle-icon") {
    options.particleIconPanel = cloneJson(state.particleIconPanel);
    if (panel) {
      markParticleIconSceneForRebuild(panel);
      applyParticleIconPanelToPanel(panel);
    }
  }
}

function startPanelDrag(event) {
  if (!state.edit.active) {
    return;
  }

  event.preventDefault();
  const panel = event.currentTarget.closest(".hud-panel");
  const shell = document.querySelector(".wallpaper-shell");
  const shellRect = shell.getBoundingClientRect();
  const panelRect = panel.getBoundingClientRect();
  state.edit.dragging = {
    panel,
    shellRect,
    startX: event.clientX,
    startY: event.clientY,
    initialLeft: panelRect.left - shellRect.left,
    initialTop: panelRect.top - shellRect.top,
    width: panelRect.width,
    height: panelRect.height
  };

  event.currentTarget.setPointerCapture(event.pointerId);
  window.addEventListener("pointermove", dragPanel);
  window.addEventListener("pointerup", stopPanelDrag, { once: true });
  panel.classList.add("panel-dragging");
  document.body.classList.add("panel-drag-active");
}

function dragPanel(event) {
  const drag = state.edit.dragging;
  if (!drag) {
    return;
  }

  const dx = event.clientX - drag.startX;
  const dy = event.clientY - drag.startY;
  let left = clamp(drag.initialLeft + dx, 0, drag.shellRect.width - drag.width);
  let top = clamp(drag.initialTop + dy, 0, drag.shellRect.height - drag.height);

  if (event.altKey) {
    showAltSnapState(left, top);
  } else {
    const snap = applyEdgeSnap(drag.panel, left, top, drag.width, drag.height, drag.shellRect);
    left = snap.left;
    top = snap.top;
    showSnapGuides(snap);
  }

  drag.panel.style.left = `${left / drag.shellRect.width * 100}%`;
  drag.panel.style.top = `${top / drag.shellRect.height * 100}%`;
  drag.panel.style.right = "auto";
  drag.panel.style.bottom = "auto";
  updateSelectionCrosshair(drag.panel);
  refreshSelectedPanelChrome();
}

function stopPanelDrag() {
  if (state.edit.dragging?.panel) {
    state.edit.dragging.panel.classList.remove("panel-dragging");
  }

  state.edit.dragging = null;
  document.body.classList.remove("panel-drag-active");
  window.removeEventListener("pointermove", dragPanel);
  hideSnapGuides();
}

function applyEdgeSnap(panel, left, top, width, height, shellRect) {
  const threshold = 12;
  const verticalTargets = [];
  const horizontalTargets = [];
  getVisibleHudPanels().forEach((other) => {
    if (other === panel) return;
    const rect = other.getBoundingClientRect();
    verticalTargets.push(rect.left - shellRect.left, rect.right - shellRect.left);
    horizontalTargets.push(rect.top - shellRect.top, rect.bottom - shellRect.top);
  });

  const verticalSnap = findClosestSnap([
    { edge: "left", value: left, offset: 0 },
    { edge: "right", value: left + width, offset: width }
  ], verticalTargets, threshold);
  const horizontalSnap = findClosestSnap([
    { edge: "top", value: top, offset: 0 },
    { edge: "bottom", value: top + height, offset: height }
  ], horizontalTargets, threshold);

  if (verticalSnap) {
    left = clamp(verticalSnap.target - verticalSnap.offset, 0, shellRect.width - width);
  }
  if (horizontalSnap) {
    top = clamp(horizontalSnap.target - horizontalSnap.offset, 0, shellRect.height - height);
  }

  return {
    left,
    top,
    x: verticalSnap?.target ?? null,
    y: horizontalSnap?.target ?? null,
    label: "EDGE SNAP / ALT 取消吸附"
  };
}

function findClosestSnap(edges, targets, threshold) {
  let best = null;
  edges.forEach((edge) => {
    targets.forEach((target) => {
      const distance = Math.abs(edge.value - target);
      if (distance <= threshold && (!best || distance < best.distance)) {
        best = {
          distance,
          target,
          offset: edge.offset
        };
      }
    });
  });
  return best;
}

function showSnapGuides(snap) {
  const guideX = ensureSnapGuide("x");
  const guideY = ensureSnapGuide("y");
  if (snap.x !== null) {
    guideX.style.left = `${snap.x}px`;
    guideX.querySelector("span").textContent = snap.label;
    guideX.classList.remove("snap-off");
    guideX.classList.add("visible");
  } else {
    guideX.classList.remove("visible");
  }

  if (snap.y !== null) {
    guideY.style.top = `${snap.y}px`;
    guideY.querySelector("span").textContent = snap.label;
    guideY.classList.remove("snap-off");
    guideY.classList.add("visible");
  } else {
    guideY.classList.remove("visible");
  }
}

function showAltSnapState(left, top) {
  const guideX = ensureSnapGuide("x");
  const guideY = ensureSnapGuide("y");
  guideX.style.left = `${left}px`;
  guideX.querySelector("span").textContent = "ALT：吸附已关闭";
  guideX.classList.add("visible", "snap-off");
  guideY.style.top = `${top}px`;
  guideY.querySelector("span").textContent = "ALT：吸附已关闭";
  guideY.classList.add("visible", "snap-off");
}

function hideSnapGuides() {
  ["snapGuideX", "snapGuideY"].forEach((id) => {
    const guide = document.getElementById(id);
    if (!guide) return;
    guide.classList.remove("visible", "snap-off");
  });
}

function pushHistory(history, value) {
  history.push(value);
  history.shift();
}

function getPanelsByKind(kindId) {
  return getHudPanels().filter((panel) => getPanelKind(panel) === kindId && !panel.classList.contains("panel-hidden"));
}

function setScopedText(root, selector, value) {
  const element = root?.querySelector(selector);
  if (element) element.textContent = value;
}

function setScopedImage(root, selector, value) {
  const element = root?.querySelector(selector);
  if (element && element.getAttribute("src") !== value) {
    element.setAttribute("src", value);
  }
}

function setScopedBar(root, selector, value) {
  const element = root?.querySelector(selector);
  if (element) element.style.width = `${clamp(Number(value) || 0, 0, 100)}%`;
}

function currentPercentText(history, fallback = "00%") {
  const value = history?.length ? history[history.length - 1] : Number.parseFloat(fallback);
  return Number.isFinite(value) ? `${String(Math.round(value)).padStart(2, "0")}%` : fallback;
}

function formatGb(value) {
  const number = Number(value);
  if (!Number.isFinite(number) || number <= 0) return "-- GB";
  if (number >= 1000) return `${(number / 1024).toFixed(1)} TB`;
  return `${number.toFixed(number >= 100 ? 0 : 1)} GB`;
}

function formatMemoryMb(value) {
  const number = Number(value);
  if (!Number.isFinite(number) || number <= 0) return "-- MB";
  return number >= 1024 ? `${(number / 1024).toFixed(1)} GB` : `${Math.round(number)} MB`;
}

function formatTemperature(value) {
  const number = Number(value);
  return Number.isFinite(number) && number > 0 ? `${Math.round(number)} C` : "-- C";
}

function pollutantPercent(value, max) {
  const number = Number(value);
  return Number.isFinite(number) ? clamp(number / max * 100, 0, 100) : 0;
}

function renderDataBoundPanels() {
  renderMediaDataPanels(performance.now());
  renderSystemDataPanels();
  renderStatusDataPanels();
}

function renderSystemDataPanels() {
  renderCpuSummaryDataPanels();
  renderCoreDataPanels();
  renderMemoryDataPanels();
  renderGpuDataPanels();
  renderNetworkDataPanels();
  renderStorageDataPanels();
  renderThermalDataPanels();
  renderProcessWatchDataPanels();
  renderOnlineDataPanels();
}

function renderMediaDataPanels(now = performance.now()) {
  const title = els.mediaTitle?.textContent || "AUDIO TITLE PLACEHOLDER";
  const artist = els.mediaArtist?.textContent || "AUDIO ARTIST PLACEHOLDER";
  const playback = els.playbackState?.textContent || "PLACEHOLDER";
  const volume = els.volumeText?.textContent || "00%";
  const volumeWidth = Number.parseFloat(els.volumeBar?.style.width || volume) || 0;
  const shouldDrawAlbum = state.albumDirty ||
    (state.visual.albumArtEnabled && now - state.render.lastAlbumPaint >= state.render.albumInterval);

  getPanelsByKind("media").forEach((panel) => {
    setScopedText(panel, ".media-title", title);
    setScopedText(panel, ".media-artist", artist);
    setScopedText(panel, ".panel-state", playback);
    setScopedText(panel, ".volume-row strong", volume);
    setScopedBar(panel, ".volume-row .bar-track i", volumeWidth);
    if (shouldDrawAlbum) {
      drawAlbumCover(panel.querySelector(".album-canvas"), state.tick);
    }
    drawAudio(panel.querySelector(".audio-canvas"), state.audio);
  });
  if (shouldDrawAlbum) {
    state.albumDirty = false;
    state.render.lastAlbumPaint = now;
  }
}

function renderCpuSummaryDataPanels() {
  const usageValue = state.cpuHistory.length ? state.cpuHistory[state.cpuHistory.length - 1] : 0;
  const usageText = els.cpuUsage?.textContent || currentPercentText(state.cpuHistory);
  const metrics = [
    els.cpuModel?.textContent || "UNKNOWN CPU",
    els.cpuFreq?.textContent || "0.00 GHZ",
    els.cpuVolt?.textContent || "0.000 V",
    els.cpuCores?.textContent || `${cpuCoreCount}T`
  ];

  getPanelsByKind("cpu-summary").forEach((panel) => {
    setScopedText(panel, ".cpu-load-row strong span", usageText);
    setScopedBar(panel, ".cpu-load-row .bar-track i", usageValue);
    setLoadLamp(panel.querySelector(".cpu-load-row .load-lamp"), usageValue);
    panel.querySelectorAll(".metric-strip strong").forEach((strong, index) => {
      if (metrics[index]) strong.textContent = metrics[index];
    });
    drawLineChart(panel.querySelector(".wide-chart"), [state.cpuHistory], { max: 100, legend: ["CPU LOAD"] });
  });
}

function ensureCoreGridForPanel(panel) {
  const grid = panel.querySelector(".core-grid");
  if (!grid) return;
  const expected = state.coreHistories.length || cpuCoreCount;
  if (grid.querySelectorAll(".core-tile").length === expected) {
    return;
  }

  grid.innerHTML = "";
  for (let index = 0; index < expected; index += 1) {
    const tile = document.createElement("div");
    tile.className = "core-tile";
    tile.innerHTML = `
      <div class="core-head">
        <span>CPU ${String(index).padStart(2, "0")}</span>
        <strong data-role="core-value">00%</strong>
      </div>
      <canvas width="160" height="72"></canvas>
    `;
    grid.appendChild(tile);
  }
}

function renderCoreDataPanels() {
  getPanelsByKind("cpu-cores").forEach((panel) => {
    ensureCoreGridForPanel(panel);
    panel.querySelectorAll(".core-tile").forEach((tile, index) => {
      const history = state.coreHistories[index] || state.cpuHistory;
      const value = Math.round(history[history.length - 1] || 0);
      setScopedText(tile, '[data-role="core-value"]', `${value}%`);
      drawLineChart(tile.querySelector("canvas"), [history], { max: 100, compact: true });
    });
  });
}

function renderMemoryDataPanels() {
  const memoryValue = state.memoryHistory.length ? state.memoryHistory[state.memoryHistory.length - 1] : 0;
  const usage = els.memoryUsed?.textContent || "00.0 GB / 00.0 GB";
  const frequency = els.memoryFreq?.textContent || "0000 MHZ";
  const percent = els.memoryPercent?.textContent || currentPercentText(state.memoryHistory);

  getPanelsByKind("memory").forEach((panel) => {
    const mainValues = panel.querySelectorAll(".memory-main strong");
    if (mainValues[0]) mainValues[0].textContent = usage;
    if (mainValues[1]) mainValues[1].textContent = frequency;
    setScopedText(panel, ".memory-row strong span", percent);
    setScopedBar(panel, ".memory-row .bar-track i", memoryValue);
    setLoadLamp(panel.querySelector(".memory-row .load-lamp"), memoryValue);
    drawLineChart(panel.querySelector(".wide-chart"), [state.memoryHistory], { max: 100, legend: ["MEM LOAD"] });
  });
}

function gpuCardMarkup() {
  return `
    <div class="gpu-name">GPU</div>
    <div class="gpu-meta">
      <div class="load-readout gpu-load-row"><span>LOAD</span><div class="bar-track"><i></i></div><strong><i class="load-lamp" aria-hidden="true"></i><span data-role="gpu-usage">00%</span></strong></div>
      <div><span>CLOCK</span><strong data-role="gpu-clock">0000 MHZ</strong></div>
      <div><span>VRAM</span><strong data-role="gpu-memory">0.0 GB</strong></div>
      <div><span>VRAM LOAD</span><strong><i class="load-lamp" aria-hidden="true"></i><span data-role="gpu-vram-usage">00%</span></strong></div>
    </div>
    <canvas width="460" height="76"></canvas>
  `;
}

function ensureGpuListForPanel(panel) {
  const list = panel.querySelector(".gpu-list");
  if (!list) return;
  if (list.querySelectorAll(".gpu-card").length === gpus.length) {
    return;
  }

  list.innerHTML = "";
  gpus.forEach(() => {
    const card = document.createElement("article");
    card.className = "gpu-card";
    card.innerHTML = gpuCardMarkup();
    list.appendChild(card);
  });
}

function renderGpuDataPanels() {
  getPanelsByKind("gpu").forEach((panel) => {
    setScopedText(panel, ".panel-state", `${gpus.length} DEVICES`);
    ensureGpuListForPanel(panel);
    panel.querySelectorAll(".gpu-card").forEach((card, index) => {
      const gpu = gpus[index];
      if (!gpu) return;
      setScopedText(card, ".gpu-name", upper(gpu.name));
      setScopedText(card, '[data-role="gpu-usage"]', `${Math.round(gpu.usage)}%`);
      setScopedBar(card, ".gpu-load-row .bar-track i", gpu.usage);
      setLoadLamp(card.querySelector(".gpu-load-row .load-lamp"), gpu.usage);
      setScopedText(card, '[data-role="gpu-clock"]', `${gpu.clock} MHZ`);
      setScopedText(card, '[data-role="gpu-memory"]', `${gpu.memory.toFixed(1)} / ${gpu.vramTotal.toFixed(0)} GB`);
      setScopedText(card, '[data-role="gpu-vram-usage"]', `${Math.round(gpu.vramUsage)}%`);
      setLoadLamp(card.querySelector(".gpu-meta > div:nth-child(4) .load-lamp"), gpu.vramUsage);
      drawLineChart(card.querySelector("canvas"), [state.gpuHistories[index] || state.cpuHistory], { max: 100, legend: ["GPU LOAD"] });
    });
  });
}

function networkCardMarkup() {
  return `
    <div>
      <div class="adapter-name">NETWORK</div>
      <div class="adapter-speed">
        <div><span>DOWN</span><strong data-role="net-down">0.0 MB/S</strong></div>
        <div><span>UP</span><strong data-role="net-up">0.0 MB/S</strong></div>
      </div>
    </div>
    <canvas width="640" height="96"></canvas>
  `;
}

function ensureNetworkListForPanel(panel) {
  const list = panel.querySelector(".network-list");
  if (!list) return;
  if (list.querySelectorAll(".adapter-card").length === adapters.length) {
    return;
  }

  list.innerHTML = "";
  adapters.forEach(() => {
    const card = document.createElement("article");
    card.className = "adapter-card";
    card.innerHTML = networkCardMarkup();
    list.appendChild(card);
  });
}

function renderNetworkDataPanels() {
  getPanelsByKind("network").forEach((panel) => {
    ensureNetworkListForPanel(panel);
    panel.querySelectorAll(".adapter-card").forEach((card, index) => {
      const adapter = adapters[index];
      if (!adapter) return;
      setScopedText(card, ".adapter-name", upper(adapter.name));
      setScopedText(card, '[data-role="net-down"]', `${adapter.down.toFixed(1)} MB/S`);
      setScopedText(card, '[data-role="net-up"]', `${adapter.up.toFixed(1)} MB/S`);
      const history = state.networkHistories[index] || { down: state.cpuHistory, up: state.memoryHistory };
      drawLineChart(card.querySelector("canvas"), [history.down, history.up], { max: 100, secondDashed: true, legend: ["DOWN", "UP"] });
    });
  });
}

function renderStorageDataPanels() {
  getPanelsByKind("storage-array").forEach((panel) => {
    setScopedText(panel, ".panel-state", `${storageDevices.length} VOLUMES`);
    setScopedText(panel, '[data-role="storage-read"]', `${(state.storageRead || 0).toFixed(1)} MB/S`);
    setScopedText(panel, '[data-role="storage-write"]', `${(state.storageWrite || 0).toFixed(1)} MB/S`);
    drawLineChart(panel.querySelector('[data-role="storage-chart"]'), [state.storageActivityHistory], { max: 100, legend: ["DISK IO"] });
    const list = panel.querySelector('[data-role="storage-list"]');
    if (!list) return;
    list.innerHTML = storageDevices.slice(0, 4).map((drive) => `
      <div class="storage-drive">
        <span>${escapeHtml(upper(drive.name))}</span>
        <div class="bar-track"><i style="width:${clamp(drive.usage || 0, 0, 100)}%"></i></div>
        <strong>${Math.round(drive.usage || 0)}%</strong>
        <span>${escapeHtml(upper(drive.label || drive.format || "DISK"))}</span>
        <strong>${formatGb(drive.usedGb)} / ${formatGb(drive.totalGb)}</strong>
      </div>
    `).join("");
  });
}

function renderThermalDataPanels() {
  getPanelsByKind("thermal-bus").forEach((panel) => {
    const cpu = thermalDevices[0] || {};
    const hottest = thermalDevices.reduce((max, item) => Math.max(max, item.temperatureC || 0), 0);
    setScopedText(panel, ".panel-state", hottest >= 85 ? "HOT" : hottest >= 70 ? "WARM" : "NOMINAL");
    setScopedText(panel, '[data-role="thermal-cpu-temp"]', formatTemperature(cpu.temperatureC));
    const list = panel.querySelector('[data-role="thermal-list"]');
    if (!list) return;
    list.innerHTML = thermalDevices.slice(0, 5).map((item) => {
      const temp = Number.isFinite(item.temperatureC) ? clamp(item.temperatureC, 0, 110) : 0;
      const lampClass = temp >= 85 ? "load-red" : temp >= 70 ? "load-yellow" : "load-green";
      return `
        <div class="thermal-row">
          <strong>${escapeHtml(upper(item.name || "SENSOR"))}</strong>
          <div class="thermal-gauge"><i class="load-lamp ${lampClass}" aria-hidden="true"></i><strong>${formatTemperature(item.temperatureC)}</strong></div>
        </div>
      `;
    }).join("");
  });
}

function renderProcessWatchDataPanels() {
  getPanelsByKind("process-watch").forEach((panel) => {
    const list = panel.querySelector('[data-role="process-list"]');
    if (!list) return;
    list.innerHTML = processWatch.slice(0, 6).map((process) => `
      <div class="process-row">
        <strong>${escapeHtml(upper(process.name || "PROCESS"))}</strong>
        <div class="bar-track"><i style="width:${clamp(process.cpuPercent || 0, 0, 100)}%"></i></div>
        <span>${Math.round(process.cpuPercent || 0)}%</span>
        <span>PID ${Math.round(process.pid || 0)}</span>
        <strong>${formatMemoryMb(process.memoryMb)}</strong>
      </div>
    `).join("");
  });
}

function renderOnlineDataPanels() {
  renderWeatherDataPanels();
  renderSunsetDataPanels();
  renderSolarCycleDataPanels();
  renderMoonPhaseDataPanels();
  renderAirQualityDataPanels();
}

function renderWeatherDataPanels() {
  const online = state.online;
  const weather = online.weather || {};
  const onlineReady = online.state === "online" &&
    (Number.isFinite(weather.temperatureC) || weather.weatherCode !== null);
  const temperature = Number.isFinite(weather.temperatureC) ? `${Math.round(weather.temperatureC)} C` : "-- C";
  const feels = Number.isFinite(weather.apparentTemperatureC) ? `FEELS ${Math.round(weather.apparentTemperatureC)} C` : "";
  const humidity = Number.isFinite(weather.humidityPercent) ? ` / HUM ${Math.round(weather.humidityPercent)}%` : "";
  const condition = onlineReady ? `${upper(weather.condition || "UNKNOWN WEATHER")}${feels ? ` / ${feels}` : ""}${humidity}` : "ONLINE DATA UNAVAILABLE";
  const location = onlineReady ? upper(online.location?.displayName || "UNKNOWN LOCATION") : "WAITING FOR NETWORK";
  const icon = onlineReady ? weatherIconPath(weather.weatherCode, weather.isDay) : weatherIconPath(null, true);

  getPanelsByKind("weather").forEach((panel) => {
    setScopedText(panel, ".panel-state", onlineReady ? "ONLINE" : "OFFLINE");
    setScopedImage(panel, '[data-role="weather-icon"]', icon);
    setScopedText(panel, '[data-role="weather-temp"]', temperature);
    setScopedText(panel, '[data-role="weather-condition"]', condition);
    setScopedText(panel, '[data-role="weather-location"]', location);
  });
}

function renderSunsetDataPanels() {
  const online = state.online;
  const weather = online.weather || {};
  const sunset = parseLocalDateTime(weather.sunset);
  const now = new Date();
  const onlineReady = online.state === "online" && sunset;
  const sunsetTime = onlineReady
    ? `${String(sunset.getHours()).padStart(2, "0")}:${String(sunset.getMinutes()).padStart(2, "0")}`
    : "--:--";
  const dayStart = onlineReady ? new Date(sunset.getFullYear(), sunset.getMonth(), sunset.getDate(), 6, 0, 0) : null;
  const progress = onlineReady ? clamp((now.getTime() - dayStart.getTime()) / Math.max(1, sunset.getTime() - dayStart.getTime()) * 100, 0, 100) : 0;
  const remainingMs = onlineReady ? sunset.getTime() - now.getTime() : 0;
  const beforeSunset = remainingMs > 0;
  const phase = onlineReady
    ? beforeSunset ? "DAYLIGHT DECAY" : "AFTERGLOW"
    : "WAITING FOR NETWORK";
  const countdown = onlineReady
    ? beforeSunset ? `T-${formatDurationCompact(remainingMs)}` : `T+${formatDurationCompact(Math.abs(remainingMs))}`
    : "--";
  const percent = `${String(Math.round(progress)).padStart(3, "0")}%`;

  getPanelsByKind("sunset").forEach((panel) => {
    setScopedText(panel, ".panel-state", onlineReady ? "ONLINE" : "OFFLINE");
    setScopedText(panel, '[data-role="sunset-time"]', sunsetTime);
    setScopedText(panel, '[data-role="sunset-phase"]', phase);
    setScopedText(panel, '[data-role="sunset-percent"]', percent);
    setScopedText(panel, '[data-role="sunset-countdown"]', countdown);
    setScopedBar(panel, '[data-role="sunset-progress"]', progress);
  });
}

function renderSolarCycleDataPanels() {
  const online = state.online;
  const weather = online.weather || {};
  const sunrise = parseLocalDateTime(weather.sunrise);
  const sunset = parseLocalDateTime(weather.sunset);
  const now = new Date();
  const onlineReady = online.state === "online" && sunrise && sunset;
  const progress = onlineReady ? clamp((now.getTime() - sunrise.getTime()) / Math.max(1, sunset.getTime() - sunrise.getTime()) * 100, 0, 100) : 0;
  const phase = onlineReady
    ? now < sunrise ? "PRE DAWN" : now > sunset ? "NIGHT CYCLE" : "DAYLIGHT WINDOW"
    : "WAITING FOR NETWORK";
  const markerX = 10 + progress * 0.8;
  const arc = Math.sin(progress / 100 * Math.PI);
  const markerY = 14 + arc * -34;
  const daylightSeconds = Number(weather.daylightDurationSeconds);

  getPanelsByKind("solar-cycle").forEach((panel) => {
    setScopedText(panel, ".panel-state", onlineReady ? "ONLINE" : "OFFLINE");
    setScopedText(panel, '[data-role="solar-sunrise"]', onlineReady ? formatClockTime(sunrise) : "--:--");
    setScopedText(panel, '[data-role="solar-sunset"]', onlineReady ? formatClockTime(sunset) : "--:--");
    setScopedText(panel, '[data-role="solar-daylight"]', Number.isFinite(daylightSeconds) ? formatDurationCompact(daylightSeconds * 1000) : "--H --M");
    setScopedText(panel, '[data-role="solar-phase"]', phase);
    setScopedText(panel, '[data-role="solar-percent"]', `${String(Math.round(progress)).padStart(3, "0")}%`);
    setScopedBar(panel, '[data-role="solar-progress"]', progress);
    const marker = panel.querySelector('[data-role="solar-marker"]');
    if (marker) {
      marker.style.left = `${markerX}%`;
      marker.style.bottom = `${markerY}px`;
    }
  });
}

function renderMoonPhaseDataPanels() {
  const online = state.online;
  const moon = online.moon || {};
  const onlineReady = online.state === "online" && moon.phaseKey;
  const phaseKey = onlineReady ? moon.phaseKey : "";
  const phase = onlineReady ? upper(moon.phase || "UNKNOWN PHASE") : "WAITING FOR NETWORK";
  const illumination = onlineReady && Number.isFinite(moon.illuminationPercent)
    ? `${Math.round(moon.illuminationPercent)}% LIT`
    : "--%";

  getPanelsByKind("moon-phase").forEach((panel) => {
    setScopedText(panel, ".panel-state", onlineReady ? "ONLINE" : "OFFLINE");
    setScopedText(panel, '[data-role="moon-current"]', phase);
    setScopedText(panel, '[data-role="moon-illumination"]', illumination);
    panel.querySelectorAll(".moon-phase-item").forEach((item) => {
      item.classList.toggle("active", item.dataset.phase === phaseKey);
    });
  });
}

function renderAirQualityDataPanels() {
  const online = state.online;
  const air = online.airQuality || {};
  const onlineReady = online.state === "online" && Number.isFinite(air.usAqi);
  const rows = [
    ["PM2.5", air.pm25, 75, "UG/M3"],
    ["PM10", air.pm10, 150, "UG/M3"],
    ["OZONE", air.ozone, 200, "UG/M3"],
    ["NO2", air.nitrogenDioxide, 120, "UG/M3"],
    ["UV", air.uvIndex, 11, ""]
  ];

  getPanelsByKind("air-quality").forEach((panel) => {
    setScopedText(panel, ".panel-state", onlineReady ? "ONLINE" : "OFFLINE");
    setScopedText(panel, '[data-role="aqi-value"]', onlineReady ? String(Math.round(air.usAqi)) : "---");
    setScopedText(panel, '[data-role="aqi-status"]', onlineReady ? upper(air.status || "UNKNOWN") : "WAITING");
    setScopedText(panel, '[data-role="aqi-location"]', onlineReady ? upper(online.location?.displayName || "UNKNOWN LOCATION") : "WAITING FOR NETWORK");
    const list = panel.querySelector('[data-role="aqi-list"]');
    if (!list) return;
    list.innerHTML = rows.map(([label, value, max, unit]) => {
      const number = Number(value);
      const text = Number.isFinite(number) ? `${number.toFixed(number >= 10 ? 0 : 1)} ${unit}`.trim() : "--";
      return `
        <div class="aqi-row">
          <span>${label}</span>
          <div class="bar-track"><i style="width:${pollutantPercent(value, max)}%"></i></div>
          <strong>${text}</strong>
        </div>
      `;
    }).join("");
  });
}

function renderSignalLogDataPanels() {
  getPanelsByKind("signal-log").forEach((panel) => {
    const list = panel.querySelector('[data-role="signal-log-list"]');
    if (!list) return;
    list.innerHTML = state.signalEvents.slice(0, 7).map((event) => `
      <div class="signal-row">
        <span>${escapeHtml(event.time)}</span>
        <strong>${escapeHtml(event.text)}</strong>
      </div>
    `).join("");
  });
}

function weatherIconPath(code, isDay = true) {
  if (code === 0) return isDay ? "assets/hud/weather/clear-day.svg" : "assets/hud/weather/clear-night.svg";
  if ([1, 2].includes(code)) return isDay ? "assets/hud/weather/partly-cloudy-day.svg" : "assets/hud/weather/partly-cloudy-night.svg";
  if (code === 3) return "assets/hud/weather/overcast.svg";
  if ([45, 48].includes(code)) return "assets/hud/weather/fog.svg";
  if ([51, 53, 55, 56, 57].includes(code)) return "assets/hud/weather/drizzle.svg";
  if ([61, 63, 65, 66, 67, 80, 81, 82].includes(code)) return "assets/hud/weather/rain.svg";
  if ([71, 73, 75, 77, 85, 86].includes(code)) return "assets/hud/weather/snow.svg";
  if ([95, 96, 99].includes(code)) return "assets/hud/weather/thunderstorm.svg";
  return "assets/hud/weather/unknown.svg";
}

function moonPhaseKey(value) {
  return String(value).trim().toLowerCase().replace(/\s+/g, "-");
}

function parseLocalDateTime(value) {
  if (!value) return null;
  const date = new Date(value);
  return Number.isFinite(date.getTime()) ? date : null;
}

function formatClockTime(date) {
  return `${String(date.getHours()).padStart(2, "0")}:${String(date.getMinutes()).padStart(2, "0")}`;
}

function formatDurationCompact(milliseconds) {
  const totalMinutes = Math.max(0, Math.round(milliseconds / 60000));
  const hours = Math.floor(totalMinutes / 60);
  const minutes = totalMinutes % 60;
  return `${String(hours).padStart(2, "0")}H ${String(minutes).padStart(2, "0")}M`;
}

function renderStatusDataPanels() {
  const dataLink = els.dataLinkState?.textContent || "STANDBY";
  const telemetry = els.telemetryStatus?.textContent || "WAITING FOR NATIVE DATA";
  getPanelsByKind("status").forEach((panel) => {
    setScopedText(panel, ".panel-state", dataLink);
    const values = panel.querySelectorAll(".status-grid strong");
    if (values[0]) values[0].textContent = telemetry;
  });
  renderSignalLogDataPanels();
}

function drawLineChart(canvas, seriesList, options = {}) {
  if (!canvas) return;
  const ctx = canvas.getContext("2d");
  const width = canvas.width;
  const height = canvas.height;
  const max = options.max || 100;
  ctx.clearRect(0, 0, width, height);
  ctx.fillStyle = visualPalette.chartBackground;
  ctx.fillRect(0, 0, width, height);

  if (state.visual.renderQualityMode !== "minimal") {
    drawChartGrid(ctx, width, height, options.compact ? 3 : 5);
  }

  const stride = chartDrawStride();
  const useChartGlow = state.visual.chartGlowEnabled && state.visual.renderQualityMode !== "minimal";
  seriesList.forEach((series, seriesIndex) => {
    ctx.beginPath();
    ctx.setLineDash(options.secondDashed && seriesIndex === 1 ? [6, 5] : []);
    ctx.lineWidth = options.compact ? 1.1 : 1.45;
    ctx.strokeStyle = seriesIndex === 0 ? "rgba(244, 241, 231, 0.92)" : "rgba(197, 192, 178, 0.82)";
    ctx.shadowColor = seriesIndex === 0 ? "rgba(244, 226, 190, 0.26)" : "rgba(197, 192, 178, 0.14)";
    ctx.shadowBlur = useChartGlow ? options.compact ? 2 : 4 : 0;
    for (let index = 0; index < series.length; index += stride) {
      const value = series[index];
      const x = series.length === 1 ? 0 : index / (series.length - 1) * width;
      const y = height - clamp(value, 0, max) / max * (height - 8) - 4;
      if (index === 0) ctx.moveTo(x, y);
      else ctx.lineTo(x, y);
    }
    if (series.length > 1 && (series.length - 1) % stride !== 0) {
      const index = series.length - 1;
      const value = series[index];
      const x = index / (series.length - 1) * width;
      const y = height - clamp(value, 0, max) / max * (height - 8) - 4;
      ctx.lineTo(x, y);
    }
    ctx.stroke();
    ctx.shadowBlur = 0;
    ctx.setLineDash([]);
  });

  if (options.legend) {
    drawLegend(ctx, options.legend, width);
  }
}

function drawLegend(ctx, labels, width) {
  const startX = 9;
  const y = 10;
  const itemWidth = Math.min(96, Math.max(54, width / Math.max(labels.length, 1) - 8));
  ctx.save();
  ctx.shadowBlur = 0;
  ctx.font = "10px monospace";
  ctx.textBaseline = "middle";
  labels.forEach((label, index) => {
    const x = startX + index * itemWidth;
    ctx.beginPath();
    ctx.setLineDash(index === 1 ? [5, 4] : []);
    ctx.lineWidth = 1.4;
    ctx.strokeStyle = index === 0 ? "rgba(244, 241, 231, 0.78)" : "rgba(197, 192, 178, 0.72)";
    ctx.moveTo(x, y);
    ctx.lineTo(x + 18, y);
    ctx.stroke();
    ctx.setLineDash([]);
    ctx.fillStyle = "rgba(168, 164, 152, 0.72)";
    ctx.fillText(label, x + 24, y + 0.5);
  });
  ctx.restore();
}

function drawChartGrid(ctx, width, height, divisions) {
  ctx.strokeStyle = "rgba(244, 241, 231, 0.04)";
  ctx.lineWidth = 1;
  for (let i = 1; i < divisions; i += 1) {
    const y = height / divisions * i;
    ctx.beginPath();
    ctx.moveTo(0, y);
    ctx.lineTo(width, y);
    ctx.stroke();
  }
  for (let i = 1; i < divisions + 2; i += 1) {
    const x = width / (divisions + 2) * i;
    ctx.beginPath();
    ctx.moveTo(x, 0);
    ctx.lineTo(x, height);
    ctx.stroke();
  }
}

function drawAudio(canvas, values) {
  if (!canvas) return;
  const ctx = canvas.getContext("2d");
  const width = canvas.width;
  const height = canvas.height;
  const stride = audioDrawStride();
  const columns = Math.max(1, Math.ceil(values.length / stride));
  const rows = state.visual.renderQualityMode === "minimal" ? 5 : 9;
  const gap = 3;
  const cellWidth = width / columns - gap;
  const cellHeight = (height - gap * (rows + 1)) / rows;
  ctx.clearRect(0, 0, width, height);
  ctx.fillStyle = visualPalette.chartBackground;
  ctx.fillRect(0, 0, width, height);
  if (!state.visual.audioVisualizerEnabled) {
    return;
  }
  ctx.shadowColor = "rgba(244, 226, 190, 0.22)";
  ctx.shadowBlur = state.visual.chartGlowEnabled && state.visual.renderQualityMode !== "minimal" ? 2 : 0;
  let column = 0;
  for (let index = 0; index < values.length; index += stride) {
    const value = values[index];
    const activeRows = Math.max(1, Math.round(value * rows));
    const x = column * (cellWidth + gap) + gap * 0.5;
    for (let row = 0; row < rows; row += 1) {
      const isActive = rows - row <= activeRows;
      const y = gap + row * (cellHeight + gap);
      ctx.fillStyle = isActive ? `rgba(244, 241, 231, ${0.26 + value * 0.58})` : "rgba(244, 241, 231, 0.055)";
      ctx.fillRect(x, y, Math.max(1, cellWidth), Math.max(1, cellHeight));
    }
    column++;
  }
  ctx.shadowBlur = 0;
}

function drawAlbumCover(canvas, tick = 0) {
  if (!canvas) return;
  const ctx = canvas.getContext("2d");
  const width = canvas.width;
  const height = canvas.height;
  ctx.clearRect(0, 0, width, height);
  ctx.fillStyle = visualPalette.chartBackground;
  ctx.fillRect(0, 0, width, height);
  if (!state.visual.albumArtEnabled) {
    ctx.strokeStyle = "rgba(244, 241, 231, 0.08)";
    ctx.strokeRect(0.5, 0.5, width - 1, height - 1);
    return;
  }
  const cell = 4;
  const cols = Math.floor(width / cell);
  const rows = Math.floor(height / cell);
  const source = state.albumImage;
  const sampler = document.createElement("canvas");
  sampler.width = cols;
  sampler.height = rows;
  const sampleCtx = sampler.getContext("2d");
  let pixels = null;
  if (source?.complete) {
    const imageWidth = source.naturalWidth || source.width;
    const imageHeight = source.naturalHeight || source.height;
    const side = Math.min(imageWidth, imageHeight);
    const sx = (imageWidth - side) / 2;
    const sy = (imageHeight - side) / 2;
    sampleCtx.drawImage(source, sx, sy, side, side, 0, 0, cols, rows);
    pixels = sampleCtx.getImageData(0, 0, cols, rows).data;
  }

  ctx.save();
  ctx.filter = state.visual.backgroundEffectsEnabled ? "grayscale(1) contrast(1.18) brightness(0.82)" : "none";
  for (let y = 0; y < rows; y += 1) {
    for (let x = 0; x < cols; x += 1) {
      const dx = x - cols / 2;
      const dy = y - rows / 2;
      const dist = Math.sqrt(dx * dx + dy * dy);
      const wave = Math.sin(dist * 0.72 - tick * 0.035) + Math.cos(x * 0.55 + tick * 0.018);
      const band = Math.sin((x + y) * 0.22 + tick * 0.012);
      const vignette = clamp(1 - dist / (cols * 0.72), 0, 1);
      let value = clamp((wave * 0.26 + band * 0.18 + 0.48) * vignette, 0.05, 0.92);
      if (pixels) {
        const offset = (y * cols + x) * 4;
        const luma = (pixels[offset] * 0.299 + pixels[offset + 1] * 0.587 + pixels[offset + 2] * 0.114) / 255;
        value = clamp((luma * 0.88 + band * 0.08) * (0.72 + vignette * 0.28), 0.04, 0.94);
      }
      const alpha = 0.12 + value * 0.72;
      ctx.fillStyle = `rgba(244, 241, 231, ${alpha})`;
      ctx.fillRect(x * cell + 1, y * cell + 1, cell - 1.5, cell - 1.5);
    }
  }
  ctx.restore();
  ctx.fillStyle = "rgba(11, 12, 11, 0.18)";
  ctx.fillRect(0, 0, width, height);
  ctx.strokeStyle = "rgba(244, 241, 231, 0.08)";
  ctx.strokeRect(0.5, 0.5, width - 1, height - 1);
}

function syncParticleIconPanels() {
  const visiblePanels = getVisibleHudPanels().filter((panel) => getPanelKind(panel) === "particle-icon");
  const visibleIds = new Set();
  visiblePanels.forEach((panel) => {
    visibleIds.add(panel.dataset.panel);
    ensureParticleIconScene(panel);
  });
  Array.from(state.particleIcons.scenes.keys()).forEach((id) => {
    if (!visibleIds.has(id)) {
      disposeParticleIconScene(id);
    }
  });
  if (visiblePanels.length) {
    startParticleIconLoop();
  } else {
    stopParticleIconLoop();
  }
}

function refreshParticleIconScenes() {
  state.particleIcons.scenes.forEach((scene) => {
    scene.needsRebuild = true;
  });
  syncParticleIconPanels();
}

function markParticleIconSceneForRebuild(panelOrId) {
  const id = typeof panelOrId === "string" ? panelOrId : panelOrId?.dataset?.panel;
  const scene = id ? state.particleIcons.scenes.get(id) : null;
  if (scene) {
    scene.needsRebuild = true;
  }
}

function particleIconSettingsKey(settings) {
  return [
    settings.images.map((image) => `${image.name}:${image.source}`).join("~"),
    settings.widthPx,
    settings.heightPx,
    settings.pointCount,
    state.visual.renderQualityMode
  ].join("|");
}

function ensureParticleIconScene(panel) {
  const canvas = panel.querySelector("[data-role='particle-icon-canvas']");
  if (!canvas) {
    return;
  }

  const settings = normalizeParticleIconPanel(getPanelOptions(panel).particleIconPanel || state.particleIconPanel);
  const key = particleIconSettingsKey(settings);
  let scene = state.particleIcons.scenes.get(panel.dataset.panel);
  if (scene && scene.canvas !== canvas) {
    disposeParticleIconScene(panel.dataset.panel);
    scene = null;
  }

  if (!scene) {
    scene = {
      id: panel.dataset.panel,
      panel,
      canvas,
      ctx: canvas.getContext("2d", { alpha: true }),
      settings,
      settingsKey: "",
      loading: false,
      needsRebuild: true,
      particles: [],
      mouse: { x: -9999, y: -9999, active: false },
      mode: "idle",
      patternIndex: 0,
      phaseStartedAt: 0,
      phaseDuration: 1,
      nextCycleAt: 0,
      cssWidth: 0,
      cssHeight: 0,
      pixelRatio: 1,
      lastDrawAt: 0
    };
    bindParticleIconCanvas(scene);
    state.particleIcons.scenes.set(scene.id, scene);
  }

  scene.panel = panel;
  scene.canvas = canvas;
  scene.settings = settings;
  if (!scene.ctx) {
    scene.ctx = canvas.getContext("2d", { alpha: true });
  }
  if (scene.loading) {
    return;
  }
  if (scene.needsRebuild || scene.settingsKey !== key) {
    scene.loading = true;
    const status = panel.querySelector("[data-role='particle-icon-state']");
    if (status) status.textContent = "LOADING";
    buildParticleIconScene(scene, settings, key)
      .catch((error) => {
        console.warn("Particle icon scene build failed", error);
        const nextStatus = panel.querySelector("[data-role='particle-icon-state']");
        if (nextStatus) nextStatus.textContent = "FALLBACK";
      })
      .finally(() => {
        scene.loading = false;
      });
  }
}

function bindParticleIconCanvas(scene) {
  scene.canvas.addEventListener("pointermove", (event) => {
    const rect = scene.canvas.getBoundingClientRect();
    scene.mouse.x = event.clientX - rect.left;
    scene.mouse.y = event.clientY - rect.top;
    scene.mouse.active = true;
  });
  scene.canvas.addEventListener("pointerleave", () => {
    scene.mouse.active = false;
    scene.mouse.x = -9999;
    scene.mouse.y = -9999;
  });
}

async function buildParticleIconScene(scene, settings, settingsKey) {
  if (!state.particleIcons.scenes.has(scene.id)) {
    return;
  }
  scene.patternIndex = Math.round(clamp(Number(scene.patternIndex) || 0, 0, settings.images.length - 1));
  const pattern = particleIconPatternAt(settings, scene.patternIndex);
  const image = String(pattern.source).includes("yu-particle-mark.svg")
    ? null
    : await loadParticleIconImage(pattern.source);
  if (!state.particleIcons.scenes.has(scene.id)) {
    return;
  }
  resizeParticleIconScene(scene, true);
  const width = scene.cssWidth || settings.widthPx;
  const height = scene.cssHeight || settings.heightPx;
  const count = effectiveParticleIconCount(settings.pointCount);
  const targets = sampleParticleIconTargets(image, width, height, count, pattern.source);
  applyParticleIconTargets(scene, targets, width, height, performance.now());
  scene.settingsKey = settingsKey;
  scene.needsRebuild = false;
  scene.mode = "build";
  scene.phaseStartedAt = performance.now();
  scene.phaseDuration = particleIconBuildDuration();
  scene.nextCycleAt = scene.phaseStartedAt + settings.cycleIntervalSeconds * 1000;
  updateParticleIconReadout(scene, pattern, "BUILD");
}

function applyParticleIconTargets(scene, targets, width, height, now = performance.now()) {
  const previous = scene.particles;
  scene.particles = targets.map((target, index) => {
    const old = previous[index];
    const seed = deterministicNoise(index * 17 + 3) * Math.PI * 2;
    return {
      x: old ? old.x : target.x + (deterministicNoise(index * 11 + 5) - 0.5) * width * 0.62,
      y: old ? old.y : target.y + (deterministicNoise(index * 11 + 7) - 0.5) * height * 0.62,
      vx: old ? old.vx : 0,
      vy: old ? old.vy : 0,
      tx: target.x,
      ty: target.y,
      alpha: old ? old.alpha : 0,
      targetAlpha: target.alpha,
      accent: target.accent,
      scatterX: old?.scatterX ?? target.x + (deterministicNoise(index * 13 + 11) - 0.5) * width,
      scatterY: old?.scatterY ?? target.y + (deterministicNoise(index * 13 + 12) - 0.5) * height,
      seed
    };
  });
  scene.phaseStartedAt = now;
}

function updateParticleIconReadout(scene, pattern, statusText) {
  const countText = scene.panel.querySelector("[data-role='particle-icon-count']");
  const status = scene.panel.querySelector("[data-role='particle-icon-state']");
  const name = scene.panel.querySelector("[data-role='particle-icon-name']");
  if (countText) countText.textContent = `${String(scene.particles.length).padStart(4, "0")} PTS`;
  if (status) status.textContent = statusText;
  if (name) name.textContent = upper(pattern.name || "PATTERN");
}

function particleIconPatternAt(settings, index) {
  return settings.images[Math.round(clamp(index, 0, settings.images.length - 1))] || defaultParticleIconImage();
}

function loadParticleIconImage(source) {
  const key = String(source || state.particleIconPanel.imageSource);
  if (!state.particleIcons.imageCache.has(key)) {
    state.particleIcons.imageCache.set(key, new Promise((resolve, reject) => {
      const image = new Image();
      image.onload = () => resolve(image);
      image.onerror = reject;
      image.src = key;
    }));
  }
  return state.particleIcons.imageCache.get(key);
}

function sampleParticleIconTargets(image, width, height, targetCount, source = "") {
  if (String(source).includes("yu-particle-mark.svg")) {
    return defaultYuParticleIconTargets(width, height, targetCount);
  }

  const sampleSize = state.visual.renderQualityMode === "minimal" ? 96 : 144;
  const canvas = document.createElement("canvas");
  canvas.width = sampleSize;
  canvas.height = sampleSize;
  const ctx = canvas.getContext("2d", { willReadFrequently: true });
  ctx.clearRect(0, 0, sampleSize, sampleSize);
  const naturalWidth = image.naturalWidth || image.width || sampleSize;
  const naturalHeight = image.naturalHeight || image.height || sampleSize;
  const scale = Math.min(sampleSize / naturalWidth, sampleSize / naturalHeight) * 0.86;
  const drawWidth = naturalWidth * scale;
  const drawHeight = naturalHeight * scale;
  let data;
  try {
    ctx.drawImage(image, (sampleSize - drawWidth) / 2, (sampleSize - drawHeight) / 2, drawWidth, drawHeight);
    data = ctx.getImageData(0, 0, sampleSize, sampleSize).data;
  } catch (error) {
    console.warn("Particle icon image sampling failed; using fallback pattern", error);
    return fallbackParticleIconTargets(width, height, targetCount);
  }
  const candidates = [];
  const step = state.visual.renderQualityMode === "minimal" ? 3 : 2;
  for (let y = 0; y < sampleSize; y += step) {
    for (let x = 0; x < sampleSize; x += step) {
      const offset = (y * sampleSize + x) * 4;
      const alpha = data[offset + 3] / 255;
      if (alpha <= 0.04) continue;
      const luma = (data[offset] * 0.299 + data[offset + 1] * 0.587 + data[offset + 2] * 0.114) / 255;
      const value = alpha * luma;
      if (value <= 0.08) continue;
      const amber = data[offset] > 230 && data[offset + 1] > 150 && data[offset + 2] < 80;
      candidates.push({ x, y, value, amber });
    }
  }

  if (!candidates.length) {
    return fallbackParticleIconTargets(width, height, targetCount);
  }

  candidates.sort((a, b) => (a.y - b.y) || (a.x - b.x));
  const count = Math.min(targetCount, candidates.length);
  const stride = Math.max(1, candidates.length / count);
  const padding = Math.max(12, Math.min(width, height) * 0.08);
  const output = [];
  for (let index = 0; index < count; index += 1) {
    const source = candidates[Math.min(candidates.length - 1, Math.floor(index * stride))];
    output.push({
      x: padding + source.x / (sampleSize - 1) * (width - padding * 2),
      y: padding + source.y / (sampleSize - 1) * (height - padding * 2),
      alpha: clamp(0.26 + source.value * 0.7, 0.24, 0.94),
      accent: source.amber || deterministicNoise(index * 5 + 2) > 0.92
    });
  }
  return output;
}

function defaultYuParticleIconTargets(width, height, targetCount) {
  const shapes = [
    { type: "line", x1: 0.2, y1: 0.16, x2: 0.46, y2: 0.42, amber: false },
    { type: "line", x1: 0.72, y1: 0.16, x2: 0.46, y2: 0.42, amber: false },
    { type: "line", x1: 0.46, y1: 0.42, x2: 0.46, y2: 0.78, amber: false },
    { type: "line", x1: 0.64, y1: 0.42, x2: 0.64, y2: 0.68, amber: false },
    { type: "line", x1: 0.83, y1: 0.42, x2: 0.83, y2: 0.68, amber: false },
    { type: "line", x1: 0.64, y1: 0.68, x2: 0.83, y2: 0.68, amber: false },
    { type: "arc", cx: 0.5, cy: 0.52, rx: 0.38, ry: 0.31, start: Math.PI * 1.08, end: Math.PI * 1.88, amber: true },
    { type: "arc", cx: 0.5, cy: 0.52, rx: 0.38, ry: 0.31, start: Math.PI * 0.08, end: Math.PI * 0.82, amber: true },
    { type: "line", x1: 0.18, y1: 0.86, x2: 0.82, y2: 0.86, amber: true }
  ];
  const totalWeight = shapes.reduce((sum, shape) => sum + particleIconShapeLength(shape), 0);
  const output = [];
  for (const shape of shapes) {
    const count = Math.max(4, Math.round(targetCount * particleIconShapeLength(shape) / totalWeight));
    for (let index = 0; index < count && output.length < targetCount; index += 1) {
      const t = count <= 1 ? 0 : index / (count - 1);
      let x;
      let y;
      if (shape.type === "arc") {
        const angle = shape.start + (shape.end - shape.start) * t;
        x = shape.cx + Math.cos(angle) * shape.rx;
        y = shape.cy + Math.sin(angle) * shape.ry;
      } else {
        x = shape.x1 + (shape.x2 - shape.x1) * t;
        y = shape.y1 + (shape.y2 - shape.y1) * t;
      }
      const jitter = state.visual.renderQualityMode === "minimal" ? 0.001 : 0.003;
      const seed = output.length;
      output.push({
        x: clamp((x + (deterministicNoise(seed * 7 + 1) - 0.5) * jitter) * width, 6, width - 6),
        y: clamp((y + (deterministicNoise(seed * 7 + 2) - 0.5) * jitter) * height, 6, height - 6),
        alpha: shape.amber ? 0.72 : 0.82,
        accent: shape.amber || seed % 29 === 0
      });
    }
  }
  while (output.length < targetCount) {
    const seed = output.length;
    const angle = deterministicNoise(seed * 11 + 3) * Math.PI * 2;
    const radius = Math.min(width, height) * (0.18 + deterministicNoise(seed * 11 + 4) * 0.22);
    output.push({
      x: width / 2 + Math.cos(angle) * radius,
      y: height / 2 + Math.sin(angle) * radius,
      alpha: 0.42,
      accent: seed % 31 === 0
    });
  }
  return output.slice(0, targetCount);
}

function particleIconShapeLength(shape) {
  if (shape.type === "arc") {
    return Math.abs(shape.end - shape.start) * (shape.rx + shape.ry) * 0.5;
  }
  const dx = shape.x2 - shape.x1;
  const dy = shape.y2 - shape.y1;
  return Math.sqrt(dx * dx + dy * dy);
}

function fallbackParticleIconTargets(width, height, targetCount) {
  const output = [];
  const centerX = width / 2;
  const centerY = height / 2;
  const radius = Math.min(width, height) * 0.34;
  for (let index = 0; index < targetCount; index += 1) {
    const t = index / Math.max(1, targetCount - 1);
    const angle = t * Math.PI * 2 * 1.7;
    output.push({
      x: centerX + Math.cos(angle) * radius * (0.38 + t * 0.58),
      y: centerY + Math.sin(angle) * radius * (0.38 + t * 0.58),
      alpha: 0.52,
      accent: index % 17 === 0
    });
  }
  return output;
}

function disposeParticleIconScene(panelOrId) {
  const id = typeof panelOrId === "string" ? panelOrId : panelOrId?.dataset?.panel;
  if (!id) {
    return;
  }
  state.particleIcons.scenes.delete(id);
  if (!state.particleIcons.scenes.size) {
    stopParticleIconLoop();
  }
}

function startParticleIconLoop() {
  if (state.particleIcons.frameHandle !== null) {
    return;
  }
  state.particleIcons.frameHandle = requestAnimationFrame(animateParticleIconScenes);
}

function stopParticleIconLoop() {
  if (state.particleIcons.frameHandle !== null) {
    cancelAnimationFrame(state.particleIcons.frameHandle);
    state.particleIcons.frameHandle = null;
  }
}

function animateParticleIconScenes(now) {
  state.particleIcons.frameHandle = null;
  if (!state.particleIcons.scenes.size) {
    return;
  }

  const minInterval = Math.max(state.render.frameInterval, particleIconFrameInterval());
  if (now - state.particleIcons.lastFrameAt < minInterval) {
    startParticleIconLoop();
    return;
  }
  const dt = Math.min(0.08, Math.max(0.001, (now - (state.particleIcons.lastFrameAt || now)) / 1000));
  state.particleIcons.lastFrameAt = now;

  if (!state.samplingPaused) {
    state.particleIcons.scenes.forEach((scene) => {
      if (!scene.canvas || !scene.ctx) return;
      if (resizeParticleIconScene(scene)) {
        scene.needsRebuild = true;
      }
      if (scene.needsRebuild) {
        ensureParticleIconScene(scene.panel);
        return;
      }
      updateParticleIconScene(scene, now, dt);
      drawParticleIconScene(scene, now);
    });
  }

  startParticleIconLoop();
}

function resizeParticleIconScene(scene, force = false) {
  const rect = scene.canvas.getBoundingClientRect();
  const cssWidth = Math.max(2, Math.floor(rect.width));
  const cssHeight = Math.max(2, Math.floor(rect.height));
  const pixelRatio = particleIconPixelRatio();
  const width = Math.max(2, Math.floor(cssWidth * pixelRatio));
  const height = Math.max(2, Math.floor(cssHeight * pixelRatio));
  const changed = force || scene.cssWidth !== cssWidth || scene.cssHeight !== cssHeight || scene.pixelRatio !== pixelRatio;
  if (changed) {
    scene.cssWidth = cssWidth;
    scene.cssHeight = cssHeight;
    scene.pixelRatio = pixelRatio;
    scene.canvas.width = width;
    scene.canvas.height = height;
    scene.ctx.setTransform(pixelRatio, 0, 0, pixelRatio, 0, 0);
  }
  return changed && !force;
}

function updateParticleIconScene(scene, now, dt) {
  const settings = normalizeParticleIconPanel(scene.settings || state.particleIconPanel);
  if (scene.mode === "steady" && now >= scene.nextCycleAt) {
    startParticleIconScatter(scene, now);
  } else if (scene.mode === "scatter") {
    const progress = clamp((now - scene.phaseStartedAt) / scene.phaseDuration, 0, 1);
    if (progress >= 1 && !scene.loading) {
      beginParticleIconPatternBuild(scene, settings, now);
    }
  } else if (scene.mode === "build") {
    const progress = clamp((now - scene.phaseStartedAt) / scene.phaseDuration, 0, 1);
    if (progress >= 1) {
      scene.mode = "steady";
      scene.nextCycleAt = now + settings.cycleIntervalSeconds * 1000;
      updateParticleIconReadout(scene, particleIconPatternAt(settings, scene.patternIndex), "PATTERN");
    }
  }

  const radius = settings.interactionRadius;
  const strength = settings.interactionStrength / 120;
  const modeProgress = clamp((now - scene.phaseStartedAt) / Math.max(1, scene.phaseDuration), 0, 1);
  const scatterMode = scene.mode === "scatter" || scene.mode === "loading";
  const returnForce = scatterMode ? 9 : Math.max(10, settings.returnSpeed * 1.35);
  const damping = scatterMode ? 0.86 : 0.54;
  const settleRate = scatterMode ? 0 : 1 - Math.exp(-returnForce * dt);
  scene.particles.forEach((particle) => {
    const targetX = scatterMode
      ? particle.scatterX
      : particle.tx;
    const targetY = scatterMode
      ? particle.scatterY
      : particle.ty;
    const targetAlpha = scatterMode
      ? Math.max(0.03, particle.targetAlpha * (0.28 - modeProgress * 0.2))
      : particle.targetAlpha;

    if (scatterMode) {
      particle.vx += (targetX - particle.x) * returnForce * dt;
      particle.vy += (targetY - particle.y) * returnForce * dt;
      particle.x += particle.vx;
      particle.y += particle.vy;
      particle.vx *= damping;
      particle.vy *= damping;
    } else {
      if (scene.mouse.active && strength > 0) {
        const dx = particle.x - scene.mouse.x;
        const dy = particle.y - scene.mouse.y;
        const distance = Math.max(0.001, Math.sqrt(dx * dx + dy * dy));
        if (distance < radius) {
          const falloff = 1 - distance / radius;
          const force = falloff * falloff * strength * 150 * dt;
          particle.vx += dx / distance * force;
          particle.vy += dy / distance * force;
        }
      }

      particle.vx *= damping;
      particle.vy *= damping;
      particle.x += particle.vx;
      particle.y += particle.vy;
      particle.x += (targetX - particle.x) * settleRate;
      particle.y += (targetY - particle.y) * settleRate;
      const dx = particle.x - targetX;
      const dy = particle.y - targetY;
      if (Math.abs(dx) < 0.03 && Math.abs(dy) < 0.03 && Math.abs(particle.vx) < 0.02 && Math.abs(particle.vy) < 0.02) {
        particle.x = targetX;
        particle.y = targetY;
        particle.vx = 0;
        particle.vy = 0;
      }
    }

    particle.alpha += (targetAlpha - particle.alpha) * Math.min(1, dt * (scatterMode ? 6.4 : 5.2));
  });
}

function startParticleIconScatter(scene, now) {
  const width = scene.cssWidth || scene.settings.widthPx;
  const height = scene.cssHeight || scene.settings.heightPx;
  scene.particles.forEach((particle, index) => {
    const angle = deterministicNoise(index * 23 + now * 0.001) * Math.PI * 2;
    const radius = Math.max(width, height) * (0.32 + deterministicNoise(index * 29 + 7) * 0.62);
    particle.scatterX = width / 2 + Math.cos(angle) * radius;
    particle.scatterY = height / 2 + Math.sin(angle) * radius;
  });
  scene.mode = "scatter";
  scene.phaseStartedAt = now;
  scene.phaseDuration = particleIconScatterDuration();
  updateParticleIconReadout(scene, particleIconPatternAt(scene.settings, scene.patternIndex), "SCATTER");
}

function beginParticleIconPatternBuild(scene, settings, now) {
  scene.mode = "loading";
  scene.loading = true;
  scene.patternIndex = (scene.patternIndex + 1) % Math.max(1, settings.images.length);
  const pattern = particleIconPatternAt(settings, scene.patternIndex);
  updateParticleIconReadout(scene, pattern, "LOAD");
  const width = scene.cssWidth || settings.widthPx;
  const height = scene.cssHeight || settings.heightPx;
  const count = effectiveParticleIconCount(settings.pointCount);
  const imagePromise = String(pattern.source).includes("yu-particle-mark.svg")
    ? Promise.resolve(null)
    : loadParticleIconImage(pattern.source);
  imagePromise
    .then((image) => {
      if (!state.particleIcons.scenes.has(scene.id)) {
        return;
      }
      const targets = sampleParticleIconTargets(image, width, height, count, pattern.source);
      applyParticleIconTargets(scene, targets, width, height, performance.now());
      scene.mode = "build";
      scene.phaseStartedAt = performance.now();
      scene.phaseDuration = particleIconBuildDuration();
      updateParticleIconReadout(scene, pattern, "BUILD");
    })
    .catch((error) => {
      console.warn("Particle icon pattern switch failed", error);
      scene.mode = "build";
      scene.phaseStartedAt = performance.now();
      scene.phaseDuration = particleIconBuildDuration();
      updateParticleIconReadout(scene, pattern, "FALLBACK");
    })
    .finally(() => {
      scene.loading = false;
    });
}

function drawParticleIconScene(scene, now) {
  const ctx = scene.ctx;
  const settings = normalizeParticleIconPanel(scene.settings || state.particleIconPanel);
  const width = scene.cssWidth || settings.widthPx;
  const height = scene.cssHeight || settings.heightPx;
  ctx.clearRect(0, 0, width, height);
  const backgroundOpacity = settings.backgroundOpacityPercent / 100;
  if (backgroundOpacity > 0) {
    ctx.fillStyle = `rgba(70, 70, 66, ${backgroundOpacity})`;
    ctx.fillRect(0, 0, width, height);
    ctx.strokeStyle = `rgba(244, 241, 231, ${backgroundOpacity * 0.18})`;
    ctx.lineWidth = 1;
    for (let x = 0; x <= width; x += 24) {
      ctx.beginPath();
      ctx.moveTo(x + 0.5, 0);
      ctx.lineTo(x + 0.5, height);
      ctx.stroke();
    }
    for (let y = 0; y <= height; y += 24) {
      ctx.beginPath();
      ctx.moveTo(0, y + 0.5);
      ctx.lineTo(width, y + 0.5);
      ctx.stroke();
    }
  }

  if (scene.mouse.active && settings.interactionStrength > 0) {
    ctx.strokeStyle = "rgba(244, 241, 231, 0.13)";
    ctx.lineWidth = 1;
    ctx.setLineDash([6, 7]);
    ctx.beginPath();
    ctx.arc(scene.mouse.x, scene.mouse.y, settings.interactionRadius, 0, Math.PI * 2);
    ctx.stroke();
    ctx.setLineDash([]);
  }

  const size = settings.pointSize;
  const glow = state.visual.chartGlowEnabled && state.visual.renderQualityMode !== "minimal";
  ctx.shadowBlur = glow ? 3 : 0;
  scene.particles.forEach((particle) => {
    const alpha = clamp(particle.alpha, 0, 1);
    if (alpha <= 0.01) return;
    ctx.globalAlpha = alpha;
    ctx.shadowColor = particle.accent ? "rgba(255, 195, 0, 0.26)" : "rgba(244, 241, 231, 0.18)";
    ctx.fillStyle = particle.accent ? "rgba(255, 195, 0, 0.92)" : "rgba(244, 241, 231, 0.9)";
    ctx.fillRect(Math.round(particle.x), Math.round(particle.y), size, size);
  });
  ctx.globalAlpha = 1;
  ctx.shadowBlur = 0;
}

function effectiveParticleIconCount(requested) {
  const caps = {
    high: 1800,
    balanced: 1000,
    performance: 560,
    minimal: 320
  };
  return Math.round(Math.min(Math.max(180, requested), caps[state.visual.renderQualityMode] || caps.balanced));
}

function particleIconFrameInterval() {
  if (state.visual.renderQualityMode === "minimal") return 1000 / 12;
  if (state.visual.renderQualityMode === "performance") return 1000 / 18;
  if (state.visual.renderQualityMode === "balanced") return 1000 / 30;
  return 1000 / 45;
}

function particleIconBuildDuration() {
  if (state.visual.renderQualityMode === "minimal") return 900;
  if (state.visual.renderQualityMode === "performance") return 1100;
  if (state.visual.renderQualityMode === "balanced") return 1350;
  return 1600;
}

function particleIconScatterDuration() {
  if (state.visual.renderQualityMode === "minimal") return 520;
  if (state.visual.renderQualityMode === "performance") return 640;
  return 760;
}

function particleIconPixelRatio() {
  if (state.visual.renderQualityMode === "minimal") return 0.65;
  if (state.visual.renderQualityMode === "performance") return 0.8;
  if (state.visual.renderQualityMode === "balanced") return Math.min(1, window.devicePixelRatio || 1);
  return Math.min(1.15, window.devicePixelRatio || 1);
}

function syncParticleModelPanels() {
  const visiblePanels = getVisibleHudPanels().filter((panel) => getPanelKind(panel) === "particle-model");
  const visibleIds = new Set();
  visiblePanels.forEach((panel) => {
    visibleIds.add(panel.dataset.panel);
    ensureParticleScene(panel);
  });
  Array.from(state.particleModels.scenes.keys()).forEach((id) => {
    if (!visibleIds.has(id)) {
      disposeParticleScene(id);
    }
  });
  if (visiblePanels.length) {
    startParticleLoop();
  } else {
    stopParticleLoop();
  }
}

function refreshParticleModelScenes() {
  state.particleModels.scenes.forEach((scene) => {
    scene.needsRebuild = true;
  });
  syncParticleModelPanels();
}

function markParticleSceneForRebuild(panelOrId) {
  const id = typeof panelOrId === "string" ? panelOrId : panelOrId?.dataset?.panel;
  const scene = id ? state.particleModels.scenes.get(id) : null;
  if (scene) {
    scene.needsRebuild = true;
  }
}

function particleSceneSettingsKey(settings) {
  return [
    settings.modelSource,
    settings.modelName,
    settings.pointDensity,
    settings.modelScale,
    state.visual.renderQualityMode
  ].join("|");
}

async function ensureParticleThree() {
  if (!state.particleModels.threePromise) {
    state.particleModels.threePromise = import("./vendor/three.module.min.js");
  }
  return state.particleModels.threePromise;
}

function ensureParticleScene(panel) {
  const canvas = panel.querySelector("[data-role='particle-canvas']");
  if (!canvas) {
    return;
  }

  const settings = normalizeParticleModelPanel(getPanelOptions(panel).particleModelPanel || state.particleModelPanel);
  const key = particleSceneSettingsKey(settings);
  let scene = state.particleModels.scenes.get(panel.dataset.panel);
  if (scene && scene.canvas !== canvas) {
    disposeParticleScene(panel.dataset.panel);
    scene = null;
  }

  if (!scene) {
    scene = {
      id: panel.dataset.panel,
      panel,
      canvas,
      renderer: null,
      threeScene: null,
      camera: null,
      group: null,
      points: null,
      pointGeometry: null,
      pointMaterial: null,
      lines: null,
      lineGeometry: null,
      lineMaterial: null,
      targetPositions: null,
      currentPositions: null,
      originPositions: null,
      originWorldOffsets: null,
      scatterPositions: null,
      revealStarts: null,
      lineIndices: [],
      visiblePointCount: 0,
      vanishingWorldLeft: null,
      vanishingWorldRight: null,
      tempVector: null,
      settings,
      settingsKey: "",
      loading: false,
      needsRebuild: true,
      mode: "idle",
      animationStart: 0,
      animationDuration: 1,
      nextTriggerAt: 0,
      lastWidth: 0,
      lastHeight: 0
    };
    state.particleModels.scenes.set(scene.id, scene);
  }

  scene.panel = panel;
  scene.canvas = canvas;
  scene.settings = settings;
  if (scene.loading) {
    return;
  }
  if (!scene.renderer || scene.needsRebuild || scene.settingsKey !== key) {
    scene.loading = true;
    const status = panel.querySelector("[data-role='particle-model-state']");
    if (status) status.textContent = "LOADING";
    buildParticleScene(scene, settings, key)
      .catch((error) => {
        console.warn("Particle model scene build failed", error);
        const nextStatus = panel.querySelector("[data-role='particle-model-state']");
        if (nextStatus) nextStatus.textContent = "FALLBACK";
      })
      .finally(() => {
        scene.loading = false;
      });
  }
}

async function buildParticleScene(scene, settings, settingsKey) {
  const THREE = await ensureParticleThree();
  if (!state.particleModels.scenes.has(scene.id)) {
    return;
  }

  disposeParticleSceneResources(scene, true);
  scene.renderer ||= new THREE.WebGLRenderer({
    canvas: scene.canvas,
    alpha: true,
    antialias: false,
    depth: true,
    stencil: false,
    powerPreference: state.visual.renderQualityMode === "high" ? "default" : "low-power"
  });
  scene.renderer.setClearColor(0x000000, 0);
  scene.renderer.setPixelRatio(particlePixelRatio());

  scene.threeScene = new THREE.Scene();
  scene.camera = new THREE.PerspectiveCamera(42, 16 / 9, 0.1, 60);
  scene.camera.position.set(0, 0, 4.8);
  scene.group = new THREE.Group();
  scene.threeScene.add(scene.group);
  scene.vanishingWorldLeft = new THREE.Vector3(-5.8, 0.16, -5.8);
  scene.vanishingWorldRight = new THREE.Vector3(5.8, 0.16, -5.8);
  scene.tempVector = new THREE.Vector3();

  const sourcePoints = await loadParticleModelPoints(settings.modelSource, settings.modelName);
  if (!state.particleModels.scenes.has(scene.id)) {
    return;
  }

  const sampled = orderParticlePointsForReveal(sampleParticleModelPoints(sourcePoints, effectiveParticleDensity(settings.pointDensity)));
  const pointCount = Math.max(1, Math.floor(sampled.length / 3));
  const modelScale = settings.modelScale / 100;
  scene.targetPositions = new Float32Array(sampled.length);
  scene.currentPositions = new Float32Array(sampled.length);
  scene.originPositions = new Float32Array(sampled.length);
  scene.originWorldOffsets = new Float32Array(sampled.length);
  scene.scatterPositions = new Float32Array(sampled.length);
  scene.revealStarts = new Float32Array(pointCount);

  for (let index = 0; index < sampled.length; index += 3) {
    scene.targetPositions[index] = sampled[index] * modelScale;
    scene.targetPositions[index + 1] = sampled[index + 1] * modelScale;
    scene.targetPositions[index + 2] = sampled[index + 2] * modelScale;
  }

  prepareParticleOriginOffsets(scene);
  prepareParticleReveal(scene, pointCount);
  prepareParticleOrigins(scene);
  scene.currentPositions.set(scene.originPositions);

  scene.pointGeometry = new THREE.BufferGeometry();
  scene.pointGeometry.setAttribute("position", new THREE.BufferAttribute(scene.currentPositions, 3));
  scene.pointMaterial = new THREE.PointsMaterial({
    color: 0xf4f1e7,
    size: particlePointSize(),
    sizeAttenuation: true,
    transparent: true,
    opacity: 0.78,
    depthWrite: false
  });
  scene.points = new THREE.Points(scene.pointGeometry, scene.pointMaterial);
  scene.pointGeometry.setDrawRange(0, 0);
  scene.group.add(scene.points);

  scene.lineIndices = buildParticleLineIndices(pointCount);
  scene.lineGeometry = new THREE.BufferGeometry();
  scene.lineGeometry.setAttribute("position", new THREE.BufferAttribute(new Float32Array(scene.lineIndices.length * 6), 3));
  scene.lineMaterial = new THREE.LineBasicMaterial({
    color: 0xbebeb6,
    transparent: true,
    opacity: 0,
    depthWrite: false
  });
  scene.lines = new THREE.LineSegments(scene.lineGeometry, scene.lineMaterial);
  scene.lineGeometry.setDrawRange(0, 0);
  scene.group.add(scene.lines);

  scene.settingsKey = settingsKey;
  scene.needsRebuild = false;
  scene.mode = "build";
  scene.animationStart = performance.now();
  scene.animationDuration = particleBuildDuration();
  scene.nextTriggerAt = scene.animationStart + settings.animationIntervalSeconds * 1000;
  resizeParticleScene(scene);
  updateParticleLineGeometry(scene, 0, 0);

  const count = scene.panel.querySelector("[data-role='particle-model-count']");
  const status = scene.panel.querySelector("[data-role='particle-model-state']");
  if (count) count.textContent = `${String(pointCount).padStart(4, "0")} PTS`;
  if (status) status.textContent = "PRINT";
}

function disposeParticleScene(panelOrId) {
  const id = typeof panelOrId === "string" ? panelOrId : panelOrId?.dataset?.panel;
  if (!id) {
    return;
  }
  const scene = state.particleModels.scenes.get(id);
  if (!scene) {
    return;
  }
  disposeParticleSceneResources(scene, false);
  state.particleModels.scenes.delete(id);
  if (!state.particleModels.scenes.size) {
    stopParticleLoop();
  }
}

function disposeParticleSceneResources(scene, keepRenderer) {
  scene.pointGeometry?.dispose();
  scene.pointMaterial?.dispose();
  scene.lineGeometry?.dispose();
  scene.lineMaterial?.dispose();
  scene.pointGeometry = null;
  scene.pointMaterial = null;
  scene.lineGeometry = null;
  scene.lineMaterial = null;
  scene.points = null;
  scene.lines = null;
  scene.threeScene = null;
  scene.camera = null;
  scene.group = null;
  scene.targetPositions = null;
  scene.currentPositions = null;
  scene.originPositions = null;
  scene.originWorldOffsets = null;
  scene.scatterPositions = null;
  scene.revealStarts = null;
  scene.lineIndices = [];
  scene.visiblePointCount = 0;
  scene.vanishingWorldLeft = null;
  scene.vanishingWorldRight = null;
  scene.tempVector = null;
  if (!keepRenderer && scene.renderer) {
    scene.renderer.dispose();
    scene.renderer = null;
  }
}

function startParticleLoop() {
  if (state.particleModels.frameHandle !== null) {
    return;
  }
  state.particleModels.frameHandle = requestAnimationFrame(animateParticleScenes);
}

function stopParticleLoop() {
  if (state.particleModels.frameHandle !== null) {
    cancelAnimationFrame(state.particleModels.frameHandle);
    state.particleModels.frameHandle = null;
  }
}

function animateParticleScenes(now) {
  state.particleModels.frameHandle = null;
  if (!state.particleModels.scenes.size) {
    return;
  }

  const minInterval = Math.max(state.render.frameInterval, particleFrameInterval());
  if (now - state.particleModels.lastFrameAt < minInterval) {
    startParticleLoop();
    return;
  }
  const dt = Math.min(0.08, Math.max(0.001, (now - (state.particleModels.lastFrameAt || now)) / 1000));
  state.particleModels.lastFrameAt = now;

  if (!state.samplingPaused) {
    state.particleModels.scenes.forEach((scene) => {
      if (!scene.renderer || !scene.threeScene || !scene.camera || !scene.group) {
        return;
      }
      if (scene.needsRebuild) {
        ensureParticleScene(scene.panel);
        return;
      }
      resizeParticleScene(scene);
      updateParticleScene(scene, now, dt);
      scene.renderer.render(scene.threeScene, scene.camera);
    });
  }

  startParticleLoop();
}

function updateParticleScene(scene, now, dt) {
  const settings = normalizeParticleModelPanel(scene.settings || state.particleModelPanel);
  const spin = settings.rotationSpeed / 120 * 1.05;
  scene.group.rotation.y += dt * spin;
  scene.group.rotation.x = Math.sin(now * 0.00018) * 0.14;
  scene.group.rotation.z = Math.sin(now * 0.00011) * 0.05;

  if (!scene.currentPositions || !scene.targetPositions) {
    return;
  }

  if (scene.mode === "steady" && now >= scene.nextTriggerAt) {
    startParticleScatter(scene, now);
  }

  if (scene.mode === "scatter") {
    const progress = clamp((now - scene.animationStart) / scene.animationDuration, 0, 1);
    const eased = easeInCubic(progress);
    scene.pointGeometry.setDrawRange(0, Math.floor(scene.targetPositions.length / 3));
    scene.lineGeometry.setDrawRange(0, 0);
    interpolateParticlePositions(scene.currentPositions, scene.targetPositions, scene.scatterPositions, eased);
    scene.pointMaterial.opacity = 0.72 * (1 - progress);
    scene.lineMaterial.opacity = 0;
    scene.pointGeometry.attributes.position.needsUpdate = true;
    if (progress >= 1) {
      startParticleBuild(scene, now);
    }
  } else if (scene.mode === "build") {
    const progress = clamp((now - scene.animationStart) / scene.animationDuration, 0, 1);
    updateParticleOrigins(scene);
    const visiblePoints = updateParticleBuildPositions(scene, progress);
    scene.pointMaterial.opacity = 0.82;
    scene.lineMaterial.opacity = (1 - progress * 0.58) * (state.visual.chartGlowEnabled ? 0.62 : 0.4);
    scene.pointGeometry.attributes.position.needsUpdate = true;
    scene.pointGeometry.setDrawRange(0, visiblePoints);
    updateParticleLineGeometry(scene, progress, visiblePoints);
    scene.lineGeometry.setDrawRange(0, Math.min(scene.lineIndices.length, visiblePoints) * 2);
    if (progress >= 1) {
      scene.currentPositions.set(scene.targetPositions);
      scene.pointGeometry.attributes.position.needsUpdate = true;
      scene.pointGeometry.setDrawRange(0, Math.floor(scene.targetPositions.length / 3));
      scene.lineGeometry.setDrawRange(0, 0);
      scene.lineMaterial.opacity = 0;
      scene.mode = "steady";
      scene.nextTriggerAt = now + settings.animationIntervalSeconds * 1000;
      const status = scene.panel.querySelector("[data-role='particle-model-state']");
      if (status) status.textContent = "ROTATE";
    }
  }
}

function startParticleScatter(scene, now) {
  prepareParticleScatter(scene);
  scene.mode = "scatter";
  scene.animationStart = now;
  scene.animationDuration = particleScatterDuration();
  const status = scene.panel.querySelector("[data-role='particle-model-state']");
  if (status) status.textContent = "DISPERSE";
}

function startParticleBuild(scene, now) {
  prepareParticleOrigins(scene);
  scene.currentPositions.set(scene.originPositions);
  scene.mode = "build";
  scene.animationStart = now;
  scene.animationDuration = particleBuildDuration();
  scene.visiblePointCount = 0;
  scene.pointGeometry.setDrawRange(0, 0);
  scene.lineGeometry.setDrawRange(0, 0);
  scene.pointMaterial.opacity = 0.82;
  const status = scene.panel.querySelector("[data-role='particle-model-state']");
  if (status) status.textContent = "PRINT";
}

function prepareParticleOrigins(scene) {
  updateParticleOrigins(scene);
}

function prepareParticleOriginOffsets(scene) {
  const offsets = scene.originWorldOffsets;
  if (!offsets) {
    return;
  }
  const count = offsets.length / 3;
  for (let point = 0; point < count; point += 1) {
    const offset = point * 3;
    const row = point % 9 - 4;
    const column = Math.floor(point / 9) % 7 - 3;
    offsets[offset] = 0;
    offsets[offset + 1] = row * 0.018 + (deterministicNoise(point * 3 + 1) - 0.5) * 0.012;
    offsets[offset + 2] = column * 0.018 + (deterministicNoise(point * 3 + 2) - 0.5) * 0.012;
  }
}

function prepareParticleReveal(scene, pointCount) {
  if (!scene.revealStarts) {
    return;
  }
  const batchCount = particleBatchCount();
  const batchSize = Math.max(1, Math.ceil(pointCount / batchCount));
  const revealWindow = particleRevealWindow();
  const batchDenominator = Math.max(1, batchCount - 1);
  for (let point = 0; point < pointCount; point += 1) {
    const batch = Math.min(batchCount - 1, Math.floor(point / batchSize));
    const jitter = (deterministicNoise(point * 5 + 13) - 0.5) * 0.014;
    scene.revealStarts[point] = clamp(batch / batchDenominator * revealWindow + jitter, 0, revealWindow);
  }
}

function updateParticleOrigins(scene) {
  const origins = scene.originPositions;
  const offsets = scene.originWorldOffsets;
  if (!origins || !offsets || !scene.group || !scene.tempVector || !scene.vanishingWorldLeft || !scene.vanishingWorldRight) {
    return;
  }
  scene.group.updateMatrixWorld(true);
  const count = origins.length / 3;
  for (let point = 0; point < count; point += 1) {
    const offset = point * 3;
    const base = point % 2 === 0 ? scene.vanishingWorldLeft : scene.vanishingWorldRight;
    scene.tempVector.set(
      base.x + offsets[offset],
      base.y + offsets[offset + 1],
      base.z + offsets[offset + 2]
    );
    scene.group.worldToLocal(scene.tempVector);
    origins[offset] = scene.tempVector.x;
    origins[offset + 1] = scene.tempVector.y;
    origins[offset + 2] = scene.tempVector.z;
  }
}

function updateParticleBuildPositions(scene, progress) {
  const output = scene.currentPositions;
  const from = scene.originPositions;
  const to = scene.targetPositions;
  const starts = scene.revealStarts;
  if (!output || !from || !to || !starts) {
    return 0;
  }
  const count = Math.floor(to.length / 3);
  let visible = 0;
  const batchTravel = particleBuildTravel();
  for (let point = 0; point < count; point += 1) {
    const offset = point * 3;
    const rawProgress = (progress - starts[point]) / batchTravel;
    if (rawProgress <= 0) {
      output[offset] = from[offset];
      output[offset + 1] = from[offset + 1];
      output[offset + 2] = from[offset + 2];
      continue;
    }
    visible = point + 1;
    const localProgress = clamp(rawProgress, 0, 1);
    const eased = easeOutQuart(localProgress);
    output[offset] = from[offset] * (1 - eased) + to[offset] * eased;
    output[offset + 1] = from[offset + 1] * (1 - eased) + to[offset + 1] * eased;
    output[offset + 2] = from[offset + 2] * (1 - eased) + to[offset + 2] * eased;
  }
  scene.visiblePointCount = visible;
  return visible;
}

function prepareParticleScatter(scene) {
  const scatter = scene.scatterPositions;
  const target = scene.targetPositions;
  if (!scatter || !target) {
    return;
  }
  const count = target.length / 3;
  for (let point = 0; point < count; point += 1) {
    const offset = point * 3;
    const noiseA = deterministicNoise(point * 5 + 7) - 0.5;
    const noiseB = deterministicNoise(point * 5 + 8) - 0.5;
    const noiseC = deterministicNoise(point * 5 + 9) - 0.5;
    scatter[offset] = target[offset] + noiseA * 4.8;
    scatter[offset + 1] = target[offset + 1] + noiseB * 3.2;
    scatter[offset + 2] = target[offset + 2] + noiseC * 4.2;
  }
}

function updateParticleLineGeometry(scene, progress = 0, visibleCount = scene.lineIndices.length) {
  if (!scene.lineGeometry || !scene.currentPositions || !scene.originPositions || !scene.targetPositions || !scene.revealStarts || !scene.lineIndices.length) {
    return;
  }
  const positions = scene.lineGeometry.attributes.position.array;
  const lineCount = Math.min(scene.lineIndices.length, Math.max(0, Math.floor(visibleCount)));
  const moveDuration = particleBuildTravel();
  const eraseDuration = particleTrailEraseTravel();
  for (let lineIndex = 0; lineIndex < lineCount; lineIndex += 1) {
    const pointIndex = scene.lineIndices[lineIndex];
    const sourceOffset = pointIndex * 3;
    const lineOffset = lineIndex * 6;
    const rawProgress = (progress - scene.revealStarts[pointIndex]) / moveDuration;
    if (rawProgress <= 0) {
      positions[lineOffset] = scene.originPositions[sourceOffset];
      positions[lineOffset + 1] = scene.originPositions[sourceOffset + 1];
      positions[lineOffset + 2] = scene.originPositions[sourceOffset + 2];
      positions[lineOffset + 3] = scene.originPositions[sourceOffset];
      positions[lineOffset + 4] = scene.originPositions[sourceOffset + 1];
      positions[lineOffset + 5] = scene.originPositions[sourceOffset + 2];
      continue;
    }
    const eraseProgress = easeInCubic(clamp((rawProgress - 1) / eraseDuration, 0, 1));
    positions[lineOffset] = scene.originPositions[sourceOffset] * (1 - eraseProgress) + scene.targetPositions[sourceOffset] * eraseProgress;
    positions[lineOffset + 1] = scene.originPositions[sourceOffset + 1] * (1 - eraseProgress) + scene.targetPositions[sourceOffset + 1] * eraseProgress;
    positions[lineOffset + 2] = scene.originPositions[sourceOffset + 2] * (1 - eraseProgress) + scene.targetPositions[sourceOffset + 2] * eraseProgress;
    positions[lineOffset + 3] = scene.currentPositions[sourceOffset];
    positions[lineOffset + 4] = scene.currentPositions[sourceOffset + 1];
    positions[lineOffset + 5] = scene.currentPositions[sourceOffset + 2];
  }
  scene.lineGeometry.attributes.position.needsUpdate = true;
}

function interpolateParticlePositions(output, from, to, progress) {
  const inverse = 1 - progress;
  for (let index = 0; index < output.length; index += 1) {
    output[index] = from[index] * inverse + to[index] * progress;
  }
}

function resizeParticleScene(scene) {
  const rect = scene.canvas.getBoundingClientRect();
  const width = Math.max(2, Math.floor(rect.width));
  const height = Math.max(2, Math.floor(rect.height));
  if (width === scene.lastWidth && height === scene.lastHeight) {
    return;
  }
  scene.lastWidth = width;
  scene.lastHeight = height;
  scene.renderer.setPixelRatio(particlePixelRatio());
  scene.renderer.setSize(width, height, false);
  scene.camera.aspect = width / height;
  scene.camera.position.z = width / height < 1.45 ? 5.35 : 4.75;
  scene.camera.updateProjectionMatrix();
}

async function loadParticleModelPoints(source, modelName) {
  const cacheKey = `${source}|${modelName}`;
  if (state.particleModels.modelCache.has(cacheKey)) {
    return state.particleModels.modelCache.get(cacheKey);
  }

  let points = null;
  try {
    const response = await fetch(source, { cache: "force-cache" });
    if (response.ok) {
      if (/\.(obj|txt)$/i.test(modelName || source)) {
        points = parseObjParticlePoints(await response.text());
      } else {
        points = parseRawFloatParticlePoints(await response.arrayBuffer());
      }
    }
  } catch (error) {
    console.warn("Particle model fetch failed, using fallback", error);
  }

  if (!points || points.length < 9) {
    points = generateFallbackParticleModelPoints(5200);
  }
  const normalized = normalizeParticleModelPoints(points);
  state.particleModels.modelCache.set(cacheKey, normalized);
  return normalized;
}

function parseRawFloatParticlePoints(buffer) {
  const length = Math.floor(buffer.byteLength / 12) * 3;
  if (length < 3) {
    return null;
  }
  const raw = new Float32Array(buffer, 0, length);
  const points = new Float32Array(length);
  let write = 0;
  for (let index = 0; index < raw.length; index += 3) {
    const x = raw[index];
    const y = raw[index + 1];
    const z = raw[index + 2];
    if (Number.isFinite(x) && Number.isFinite(y) && Number.isFinite(z)) {
      points[write] = x;
      points[write + 1] = y;
      points[write + 2] = z;
      write += 3;
    }
  }
  return write === points.length ? points : points.slice(0, write);
}

function parseObjParticlePoints(text) {
  const values = [];
  text.split(/\r?\n/).forEach((line) => {
    if (!line.startsWith("v ")) {
      return;
    }
    const parts = line.trim().split(/\s+/);
    const x = Number(parts[1]);
    const y = Number(parts[2]);
    const z = Number(parts[3]);
    if (Number.isFinite(x) && Number.isFinite(y) && Number.isFinite(z)) {
      values.push(x, y, z);
    }
  });
  return values.length >= 9 ? new Float32Array(values) : null;
}

function normalizeParticleModelPoints(points) {
  let minX = Infinity;
  let minY = Infinity;
  let minZ = Infinity;
  let maxX = -Infinity;
  let maxY = -Infinity;
  let maxZ = -Infinity;
  for (let index = 0; index < points.length; index += 3) {
    const x = points[index];
    const y = points[index + 1];
    const z = points[index + 2];
    minX = Math.min(minX, x);
    minY = Math.min(minY, y);
    minZ = Math.min(minZ, z);
    maxX = Math.max(maxX, x);
    maxY = Math.max(maxY, y);
    maxZ = Math.max(maxZ, z);
  }
  const centerX = (minX + maxX) / 2;
  const centerY = (minY + maxY) / 2;
  const centerZ = (minZ + maxZ) / 2;
  const maxDimension = Math.max(maxX - minX, maxY - minY, maxZ - minZ, 1);
  const normalized = new Float32Array(points.length);
  for (let index = 0; index < points.length; index += 3) {
    normalized[index] = (points[index] - centerX) / maxDimension * 2.05;
    normalized[index + 1] = (points[index + 1] - centerY) / maxDimension * 2.05;
    normalized[index + 2] = (points[index + 2] - centerZ) / maxDimension * 2.05;
  }
  return normalized;
}

function sampleParticleModelPoints(points, requestedCount) {
  const count = Math.floor(points.length / 3);
  const targetCount = Math.max(1, Math.min(count, requestedCount));
  const cellSize = Math.max(0.014, 2.3 / Math.sqrt(targetCount) * 0.75);
  const cells = new Map();

  for (let point = 0; point < count; point += 1) {
    const offset = point * 3;
    const x = Math.round(points[offset] / cellSize);
    const y = Math.round(points[offset + 1] / cellSize);
    const z = Math.round(points[offset + 2] / cellSize);
    const key = `${x}:${y}:${z}`;
    if (!cells.has(key)) {
      cells.set(key, { x, y, z, px: x * cellSize, py: y * cellSize, pz: z * cellSize });
    }
  }

  if (cells.size < targetCount) {
    const stride = Math.max(1, Math.floor(count / targetCount));
    for (let point = 0; point < count && cells.size < targetCount; point += stride) {
      const offset = point * 3;
      const x = Math.round(points[offset] / cellSize);
      const y = Math.round(points[offset + 1] / cellSize);
      const z = Math.round(points[offset + 2] / cellSize);
      const key = `${x}:${y}:${z}`;
      if (!cells.has(key)) {
        cells.set(key, { x, y, z, px: x * cellSize, py: y * cellSize, pz: z * cellSize });
      }
    }
  }

  const surfaceCells = extractSurfaceParticleCells(Array.from(cells.values()));
  const gridPoints = (surfaceCells.length ? surfaceCells : Array.from(cells.values()))
    .sort((a, b) => a.y - b.y || a.z - b.z || a.x - b.x)
    .slice(0, targetCount);
  const finalCount = Math.max(1, gridPoints.length);
  const sampled = new Float32Array(finalCount * 3);
  for (let index = 0; index < finalCount; index += 1) {
    const point = gridPoints[index];
    sampled[index * 3] = point.px;
    sampled[index * 3 + 1] = point.py;
    sampled[index * 3 + 2] = point.pz;
  }
  return sampled;
}

function extractSurfaceParticleCells(cells) {
  const xy = new Map();
  const xz = new Map();
  const yz = new Map();
  const updateRange = (map, key, value) => {
    const range = map.get(key);
    if (!range) {
      map.set(key, { min: value, max: value });
    } else {
      range.min = Math.min(range.min, value);
      range.max = Math.max(range.max, value);
    }
  };

  cells.forEach((cell) => {
    updateRange(xy, `${cell.x}:${cell.y}`, cell.z);
    updateRange(xz, `${cell.x}:${cell.z}`, cell.y);
    updateRange(yz, `${cell.y}:${cell.z}`, cell.x);
  });

  return cells.filter((cell) => {
    const xyRange = xy.get(`${cell.x}:${cell.y}`);
    const xzRange = xz.get(`${cell.x}:${cell.z}`);
    const yzRange = yz.get(`${cell.y}:${cell.z}`);
    return cell.z === xyRange.min ||
      cell.z === xyRange.max ||
      cell.y === xzRange.min ||
      cell.y === xzRange.max ||
      cell.x === yzRange.min ||
      cell.x === yzRange.max;
  });
}

function orderParticlePointsForReveal(points) {
  const count = Math.floor(points.length / 3);
  const ordered = Array.from({ length: count }, (_, index) => index)
    .sort((a, b) => deterministicNoise(a * 19 + 5) - deterministicNoise(b * 19 + 5));
  const output = new Float32Array(points.length);
  ordered.forEach((sourcePoint, targetPoint) => {
    output[targetPoint * 3] = points[sourcePoint * 3];
    output[targetPoint * 3 + 1] = points[sourcePoint * 3 + 1];
    output[targetPoint * 3 + 2] = points[sourcePoint * 3 + 2];
  });
  return output;
}

function generateFallbackParticleModelPoints(count) {
  const values = new Float32Array(count * 3);
  for (let index = 0; index < count; index += 1) {
    const t = index / Math.max(1, count - 1);
    const band = index % 5;
    const angle = deterministicNoise(index + 11) * Math.PI * 2;
    const radiusNoise = 0.55 + deterministicNoise(index + 13) * 0.45;
    let x = (t - 0.5) * 3.0;
    let y = Math.sin(angle) * 0.18 * radiusNoise;
    let z = Math.cos(angle) * 0.18 * radiusNoise;
    if (band === 1) {
      x = (deterministicNoise(index + 17) - 0.5) * 1.7;
      y = -0.12 - deterministicNoise(index + 19) * 0.55;
      z = (deterministicNoise(index + 23) - 0.5) * (1.2 - Math.abs(x) * 0.42);
    } else if (band === 2) {
      x = (deterministicNoise(index + 29) - 0.5) * 1.35;
      y = 0.1 + deterministicNoise(index + 31) * 0.42;
      z = (deterministicNoise(index + 37) - 0.5) * (0.9 - Math.abs(x) * 0.35);
    } else if (band === 3) {
      x = 1.08 + deterministicNoise(index + 41) * 0.35;
      y = (deterministicNoise(index + 43) - 0.5) * 0.42;
      z = (deterministicNoise(index + 47) - 0.5) * 0.32;
    }
    values[index * 3] = x;
    values[index * 3 + 1] = y;
    values[index * 3 + 2] = z;
  }
  return values;
}

function buildParticleLineIndices(pointCount) {
  const indices = [];
  for (let index = 0; index < pointCount; index += 1) {
    indices.push(index);
  }
  return indices;
}

function effectiveParticleDensity(requested) {
  const caps = {
    high: 12000,
    balanced: 5200,
    performance: 2600,
    minimal: 1200
  };
  return Math.round(Math.min(Math.max(600, requested), caps[state.visual.renderQualityMode] || caps.balanced));
}

function effectiveParticleLineCount(pointCount) {
  const caps = {
    high: 520,
    balanced: 320,
    performance: 180,
    minimal: 80
  };
  return Math.min(pointCount, caps[state.visual.renderQualityMode] || caps.balanced);
}

function particleFrameInterval() {
  if (state.visual.renderQualityMode === "minimal") return 1000 / 12;
  if (state.visual.renderQualityMode === "performance") return 1000 / 18;
  if (state.visual.renderQualityMode === "balanced") return 1000 / 30;
  return 1000 / 45;
}

function particlePixelRatio() {
  if (state.visual.renderQualityMode === "minimal") return 0.7;
  if (state.visual.renderQualityMode === "performance") return 0.85;
  if (state.visual.renderQualityMode === "balanced") return Math.min(1, window.devicePixelRatio || 1);
  return Math.min(1.25, window.devicePixelRatio || 1);
}

function particlePointSize() {
  if (state.visual.renderQualityMode === "minimal") return 0.018;
  if (state.visual.renderQualityMode === "performance") return 0.015;
  return 0.0125;
}

function particleBuildDuration() {
  if (state.visual.renderQualityMode === "minimal") return 1600;
  if (state.visual.renderQualityMode === "performance") return 1900;
  if (state.visual.renderQualityMode === "balanced") return 2300;
  return 2700;
}

function particleBuildTravel() {
  return 0.34;
}

function particleTrailEraseTravel() {
  return 0.2;
}

function particleRevealWindow() {
  return Math.max(0.12, 1 - particleBuildTravel() - particleTrailEraseTravel() - 0.02);
}

function particleBatchCount() {
  if (state.visual.renderQualityMode === "minimal") return 12;
  if (state.visual.renderQualityMode === "performance") return 18;
  if (state.visual.renderQualityMode === "balanced") return 26;
  return 34;
}

function particleScatterDuration() {
  if (state.visual.renderQualityMode === "minimal") return 520;
  if (state.visual.renderQualityMode === "performance") return 650;
  return 820;
}

function deterministicNoise(value) {
  return fract(Math.sin(value * 12.9898) * 43758.5453);
}

function fract(value) {
  return value - Math.floor(value);
}

function easeOutCubic(value) {
  return 1 - Math.pow(1 - value, 3);
}

function easeOutQuart(value) {
  return 1 - Math.pow(1 - value, 4);
}

function easeInCubic(value) {
  return value * value * value;
}

function readFileAsDataUrl(file) {
  return new Promise((resolve, reject) => {
    const reader = new FileReader();
    reader.addEventListener("load", () => resolve(String(reader.result || "")));
    reader.addEventListener("error", () => reject(reader.error || new Error("Failed to read model file")));
    reader.readAsDataURL(file);
  });
}

function updateCountdown() {
  getHudPanels().filter((panel) => getPanelKind(panel) === "countdown").forEach(updateCountdownPanel);
}

function updateCountdownPanel(panel) {
  const countdown = getPanelOptions(panel).countdownPanel || state.countdownPanel;
  const title = panel.querySelector(".panel-kicker");
  if (title) title.textContent = upper(countdown.title || "TARGET DATE TIME COUNTDOWN");
  const start = new Date(countdown.startAt);
  const target = new Date(countdown.targetAt);
  const now = new Date();
  if (!Number.isFinite(start.getTime()) || !Number.isFinite(target.getTime())) {
    return;
  }

  const total = Math.max(1, target.getTime() - start.getTime());
  const elapsed = now.getTime() - start.getTime();
  const remaining = target.getTime() - now.getTime();
  const complete = remaining <= 0;
  const percent = clamp(elapsed / total * 100, 0, 100);
  const absRemaining = Math.abs(remaining);
  const days = Math.floor(absRemaining / 86400000);
  const hours = Math.floor(absRemaining % 86400000 / 3600000);
  const minutes = Math.floor(absRemaining % 3600000 / 60000);
  const seconds = Math.floor(absRemaining % 60000 / 1000);

  const value = panel.querySelector(".countdown-value");
  const percentText = panel.querySelector(".countdown-meta span");
  const bar = panel.querySelector(".countdown-track i");
  const targetText = panel.querySelector(".countdown-meta strong");
  const stateText = panel.querySelector(".panel-state");
  if (value) value.textContent = `${complete ? "+" : ""}${String(days).padStart(3, "0")}D ${String(hours).padStart(2, "0")}:${String(minutes).padStart(2, "0")}:${String(seconds).padStart(2, "0")}`;
  if (percentText) percentText.textContent = `${String(Math.round(percent)).padStart(3, "0")}%`;
  if (bar) bar.style.width = `${percent}%`;
  if (targetText) targetText.textContent = upper(formatTargetDate(target));
  if (stateText) stateText.textContent = complete ? "ELAPSED" : "ACTIVE";
  panel.classList.toggle("countdown-expired", complete);
}

function formatTargetDate(date) {
  return [
    date.getFullYear(),
    String(date.getMonth() + 1).padStart(2, "0"),
    String(date.getDate()).padStart(2, "0")
  ].join("-") + " " + [
    String(date.getHours()).padStart(2, "0"),
    String(date.getMinutes()).padStart(2, "0")
  ].join(":");
}

function dateToLocalInputValue(value) {
  const date = new Date(value);
  if (!Number.isFinite(date.getTime())) {
    return "";
  }
  return [
    date.getFullYear(),
    String(date.getMonth() + 1).padStart(2, "0"),
    String(date.getDate()).padStart(2, "0")
  ].join("-") + "T" + [
    String(date.getHours()).padStart(2, "0"),
    String(date.getMinutes()).padStart(2, "0")
  ].join(":");
}

function localInputValueToIso(value) {
  const date = new Date(value);
  return Number.isFinite(date.getTime()) ? date.toISOString() : null;
}

function escapeHtml(value) {
  return String(value)
    .replace(/&/g, "&amp;")
    .replace(/</g, "&lt;")
    .replace(/>/g, "&gt;");
}

function escapeAttribute(value) {
  return escapeHtml(value).replace(/"/g, "&quot;");
}

function cloneJson(value) {
  return JSON.parse(JSON.stringify(value));
}

function cssEscape(value) {
  if (window.CSS?.escape) {
    return CSS.escape(String(value));
  }
  return String(value).replace(/["\\]/g, "\\$&");
}

function clamp(value, min, max) {
  return Math.min(max, Math.max(min, value));
}

function boot() {
  setFrameRateLimit(state.render.frameRateLimitFps);
  initializePanelTemplates();
  initHistories();
  buildCoreGrid();
  buildGpuList();
  buildNetworkList();
  bindEditBlankDeselect();
  bindSelectionGuard();
  drawAlbumCover(els.albumCanvas);
  pushTerminalLine("$ <strong>BOOT TELEMETRY SHELL</strong>");
  pushTerminalLine("> <strong class=\"ok\">OK</strong> MOCK SENSOR BUS ONLINE");
  scheduleTerminalLine();
  startTerminalSpinner();
  updateTime();
  updateMockData();
  setInterval(updateTime, 1000);
  setInterval(updateMockData, 1000);
  syncOnlineTelemetryRequirement(true);

  window.addEventListener("hud-telemetry", (event) => applyTelemetryFrame(event.detail || {}));
  if (window.chrome?.webview) {
    window.chrome.webview.addEventListener("message", (event) => applyTelemetryFrame(event.data || {}));
    window.chrome.webview.postMessage({
      type: "clientReady"
    });
  }
}

boot();
