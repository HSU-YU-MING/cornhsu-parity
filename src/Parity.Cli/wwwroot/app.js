/* Parity 本機報告 UI(M3)
   - 疊框以截圖原始像素為基準,用百分比定位 → 視窗縮放不跑位
   - 檢視模式:清單 ↔ 疊框互相選取
   - 配對模式:選未配對圖層 → 點截圖元素(hit-test 實作樹)→ POST /api/map
   - agent 提的對應(t.suggestions)也在配對模式裡,接受或退回 → POST /api/suggestions */

const $ = (sel) => document.querySelector(sel);

const state = {
  data: null,        // /api/state 回應
  cur: 0,            // 目前 target index
  mode: 'inspect',   // inspect | map
  selected: null,    // designId
  mapLayer: null,    // 配對模式:選中的未配對圖層 { designId, designLayer }(同名圖層很多,要認 id)
  candidate: null,   // 配對模式:hit-test 出的候選 { selector }
  detail: null,      // /api/detail/{cur}(lazy,配對用)
  natural: { w: 1, h: 1 },
};

const sevRank = { critical: 4, serious: 3, medium: 2, minor: 1, none: 0 };
const matchedByLabel = { selector: 'snapshot', explicit: 'manual', 'auto-text': 'text', 'auto-name': 'name', 'auto-container': 'container', 'auto-shared': 'shared', 'auto-picture': 'picture' };

// ---------- 資料 ----------

async function load() {
  const res = await fetch('/api/state');
  state.data = await res.json();
  if (state.cur >= state.data.targets.length) state.cur = 0;
  state.detail = null;
  render();
}

function target() { return state.data.targets[state.cur]; }

async function loadDetail() {
  if (state.detail) return state.detail;
  const res = await fetch(`/api/detail/${state.cur}`);
  state.detail = await res.json();
  return state.detail;
}

// ---------- 畫面 ----------

function render() {
  const d = state.data;
  const badge = $('#gate-badge');
  badge.textContent = d.gateFail ? '✘ GATE FAIL' : '✔ PASS';
  badge.className = 'badge ' + (d.gateFail ? 'fail' : 'pass');
  // 不過的原因(例如 0 配對——畫面上沒半條落差,卻 FAIL)滑鼠移上去要看得到
  badge.title = (d.gateReasons || []).join('\n');
  $('#score').textContent = `fidelity ${d.score}/100`;
  $('#generated-at').textContent = new Date(d.generatedAt).toLocaleTimeString();
  $('#watch-dot').hidden = !d.watch;

  const tabs = $('#target-tabs');
  tabs.innerHTML = '';
  d.targets.forEach((t, i) => {
    const b = document.createElement('button');
    b.textContent = t.route;
    b.className = i === state.cur ? 'active' : '';
    b.onclick = () => { state.cur = i; state.selected = null; state.detail = null; render(); };
    tabs.appendChild(b);
  });

  renderSidebar();
  renderStage();
  renderMapBar();
}

function renderSidebar() {
  const t = target();
  const side = $('#sidebar');
  side.innerHTML = '';

  if (state.mode === 'map') {
    side.insertAdjacentHTML('beforeend', `
      <div class="map-hint">
        <b>Map mode</b><br>
        1. Pick an unmatched design layer below<br>
        2. Click the matching element on the screenshot<br>
        3. Confirm — it is written to parity.map.json and re-scanned automatically
      </div>`);
    renderSuggestions(side, t);
    side.insertAdjacentHTML('beforeend', `<div class="section-title">Unmatched (${t.unmatched.length})</div>`);
    if (t.unmatched.length === 0)
      side.insertAdjacentHTML('beforeend', '<div class="empty">🎉 nothing unmatched</div>');
    for (const u of t.unmatched) {
      const el = document.createElement('div');
      el.className = 'unmatched-item' + (isMapLayer(u.designId) ? ' selected' : '');
      el.innerHTML = `<span class="sev critical"></span><span class="name"></span><span class="reason">${u.reason}</span>`;
      el.querySelector('.name').textContent = u.designLayer;
      el.onclick = () => { state.mapLayer = u; state.candidate = null; render(); };
      side.appendChild(el);
    }
    return;
  }

  const withDiffs = t.nodes.filter(n => n.diffs.length > 0)
    .sort((a, b) => sevRank[b.severity] - sevRank[a.severity]);
  const clean = t.nodes.filter(n => n.diffs.length === 0);

  const s = t.summary;
  side.insertAdjacentHTML('beforeend', `
    <div class="section-title">Summary</div>
    <div class="node" style="padding:8px 10px">
      matched ${s.matched}/${s.designNodes} design nodes, ${s.nodesWithDiffs} with diffs<br>
      <span class="muted">diffs: critical ${s.critical}, serious ${s.serious}, medium ${s.medium}, minor ${s.minor}</span>
    </div>`);

  side.insertAdjacentHTML('beforeend', `<div class="section-title">With diffs (${withDiffs.length})</div>`);
  if (withDiffs.length === 0)
    side.insertAdjacentHTML('beforeend', '<div class="empty">🎉 no diffs</div>');
  for (const n of withDiffs) side.appendChild(nodeItem(n, true));

  if (t.unmatched.length > 0) {
    side.insertAdjacentHTML('beforeend', `<div class="section-title">Unmatched (${t.unmatched.length})</div>`);
    for (const u of t.unmatched) {
      const el = document.createElement('div');
      el.className = 'unmatched-item' + (state.selected === u.designId ? ' selected' : '');
      el.dataset.id = u.designId;
      el.innerHTML = `<span class="sev critical"></span><span class="name"></span><span class="reason">${u.reason}</span>`;
      el.querySelector('.name').textContent = u.designLayer;
      const fig = figmaLink(u.designId);
      if (fig) el.querySelector('.name').after(fig);
      el.onclick = () => select(u.designId);
      side.appendChild(el);
    }
  }

  if (clean.length > 0) {
    side.insertAdjacentHTML('beforeend', `<div class="section-title">Matching (${clean.length})</div>`);
    for (const n of clean) side.appendChild(nodeItem(n, false));
  }
}

function isMapLayer(designId) { return state.mapLayer?.designId === designId; }

// agent 提的對應:點一列看它指到哪裡,逐筆或整批接受。圖層名與理由來自設計檔和 agent,一律用 textContent
function renderSuggestions(side, t) {
  const list = [...(t.suggestions ?? [])];
  if (list.length === 0) return;
  const rank = { high: 0, medium: 1, low: 2 };
  list.sort((a, b) => (rank[a.confidence] ?? 3) - (rank[b.confidence] ?? 3));

  side.insertAdjacentHTML('beforeend', `<div class="section-title">Suggested by your agent (${list.length})</div>`);
  const high = list.filter(s => s.confidence === 'high');
  if (high.length > 1) {
    const all = document.createElement('button');
    all.className = 'accept-all';
    all.textContent = `Accept all ${high.length} high-confidence`;
    all.onclick = () => resolveSuggestions(high.map(s => s.designId), []);
    side.appendChild(all);
  }
  for (const s of list) {
    const el = document.createElement('div');
    el.className = 'suggestion' + (isMapLayer(s.designId) && state.candidate?.selector === s.selector ? ' selected' : '');
    el.innerHTML = `<div class="row"><span class="name"></span><span class="confidence"></span>
      <button class="accept" title="Accept this mapping">✓</button><button class="reject" title="Reject this mapping">✕</button></div>
      <code></code><div class="why"></div>`;
    el.querySelector('.name').textContent = s.layer;
    el.querySelector('.confidence').textContent = s.confidence;
    el.querySelector('code').textContent = s.selector;
    el.querySelector('.why').textContent = s.why ?? '';
    el.onclick = () => {
      state.mapLayer = { designId: s.designId, designLayer: s.layer };
      state.candidate = { selector: s.selector, box: s.box };
      render();
      requestAnimationFrame(() => $('#rects .rect.candidate')?.scrollIntoView({ block: 'center', inline: 'center', behavior: 'smooth' }));
    };
    el.querySelector('.accept').onclick = (e) => { e.stopPropagation(); resolveSuggestions([s.designId], []); };
    el.querySelector('.reject').onclick = (e) => { e.stopPropagation(); resolveSuggestions([], [s.designId]); };
    side.appendChild(el);
  }
}

async function resolveSuggestions(accept, reject) {
  for (const b of document.querySelectorAll('.suggestion button, .accept-all')) b.disabled = true;
  const res = await fetch('/api/suggestions', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ route: target().route, accept, reject }),
  });
  state.mapLayer = null;
  state.candidate = null;
  if (!res.ok) toast('failed: ' + (await res.text()));
  else if (accept.length > 0) toast(`accepted ${(await res.json()).accepted} mapping(s)`);
  await load(); // 只退回時不重掃、沒有 SSE,自己重抓
}

function nodeItem(n, open) {
  const det = document.createElement('details');
  det.className = 'node' + (state.selected === n.designId ? ' selected' : '');
  det.open = open && state.selected === n.designId;
  det.dataset.id = n.designId;

  const sum = document.createElement('summary');
  sum.innerHTML = `<span class="sev ${n.severity}"></span><span class="name"></span>
    <span class="how">${matchedByLabel[n.matchedBy] ?? n.matchedBy}</span><span class="sel"></span>`;
  sum.querySelector('.name').textContent = n.designLayer;
  sum.querySelector('.sel').textContent = n.selector;
  const fig = figmaLink(n.designId);
  if (fig) sum.querySelector('.name').after(fig);
  sum.addEventListener('click', () => select(n.designId, false));
  det.appendChild(sum);

  if (n.diffs.length > 0) {
    const table = document.createElement('table');
    table.className = 'diff-table';
    for (const diff of n.diffs) {
      const isColor = ['color', 'background', 'borderColor', 'shadowColor'].includes(diff.prop);
      const row = table.insertRow();
      row.insertCell().textContent = diff.prop + (diff.accepted ? ' ⁽accepted⁾' : diff.soft ? ' ⁽soft⁾' : '');
      if (diff.accepted) row.title = 'accepted: ' + diff.accepted;
      const exp = row.insertCell(); exp.className = 'exp';
      const act = row.insertCell(); act.className = 'act';
      if (isColor) {
        exp.innerHTML = `<i class="swatch" style="background:${diff.expected}"></i>${diff.expected}`;
        act.innerHTML = `<i class="swatch" style="background:${diff.actual}"></i>${diff.actual}` +
          (diff.delta != null ? ` <span class="soft-note">ΔE ${diff.delta}</span>` : '');
      } else {
        exp.textContent = `${diff.expected}${diff.unit ?? ''}`;
        act.textContent = `${diff.actual}${diff.unit ?? ''}` +
          (diff.delta != null ? ` (off by ${diff.delta})` : '');
      }
    }
    det.appendChild(table);
  }
  return det;
}

// 設計來源是 Figma 時,給「跳回那個圖層」的小連結(設計師的入口)
function figmaLink(designId) {
  if (!state.data.figmaFileKey || !designId) return null;
  const a = document.createElement('a');
  a.className = 'fig';
  a.textContent = '↗';
  a.title = 'Open this layer in Figma';
  a.target = '_blank';
  a.rel = 'noopener';
  a.href = `https://www.figma.com/design/${encodeURIComponent(state.data.figmaFileKey)}?node-id=${encodeURIComponent(designId.replaceAll(':', '-'))}`;
  a.onclick = (e) => e.stopPropagation();
  return a;
}

function renderStage() {
  const t = target();
  const img = $('#shot');
  const stage = $('#stage');

  // 截圖包一層 .frame 讓 rects 跟圖同寬高
  if (!img.parentElement.classList.contains('frame')) {
    const frame = document.createElement('div');
    frame.className = 'frame';
    stage.insertBefore(frame, img);
    frame.appendChild(img);
    frame.appendChild($('#rects'));
  }

  const src = t.screenshot ? `${t.screenshot}?v=${encodeURIComponent(state.data.generatedAt)}` : '';
  if (img.dataset.src !== src) {
    img.dataset.src = src;
    img.onload = () => {
      state.natural = { w: img.naturalWidth, h: img.naturalHeight };
      drawRects();
    };
    img.src = src;
  } else {
    drawRects();
  }
}

function drawRects() {
  const t = target();
  const rects = $('#rects');
  rects.innerHTML = '';
  const { w: NW, h: NH } = state.natural;
  const showDesign = $('#show-design').checked;
  const showRendered = $('#show-rendered').checked;
  const onlyDiffs = $('#only-diffs').checked;

  const place = (el, box, extra = { x: 0, y: 0 }) => {
    el.style.left = ((extra.x + box.x) / NW * 100) + '%';
    el.style.top = ((extra.y + box.y) / NH * 100) + '%';
    el.style.width = (box.width / NW * 100) + '%';
    el.style.height = (box.height / NH * 100) + '%';
  };

  // 配對模式下,已配對的框不攔截點擊——點擊要穿透到截圖做 hit-test
  const passthrough = state.mode === 'map';

  for (const n of t.nodes) {
    if (onlyDiffs && n.diffs.length === 0) continue;
    if (showRendered) {
      const el = document.createElement('div');
      el.className = `rect rendered ${n.severity}` + (state.selected === n.designId ? ' selected' : '');
      place(el, n.renderedBox, t.origin);
      el.innerHTML = `<span class="tag"></span>`;
      el.querySelector('.tag').textContent = `${n.designLayer} ‹${n.selector}›`;
      if (passthrough) el.style.pointerEvents = 'none';
      else el.onclick = (e) => { e.stopPropagation(); select(n.designId); };
      rects.appendChild(el);
    }
    if (showDesign) {
      const el = document.createElement('div');
      el.className = 'rect design' + (state.selected === n.designId ? ' selected' : '');
      place(el, n.designBox, t.origin);
      if (passthrough) el.style.pointerEvents = 'none';
      else el.onclick = (e) => { e.stopPropagation(); select(n.designId); };
      rects.appendChild(el);
    }
  }

  // 未配對:設計端虛線紅框(檢視與配對模式都畫)
  for (const u of t.unmatched) {
    const el = document.createElement('div');
    const isSel = state.mode === 'map' ? isMapLayer(u.designId) : state.selected === u.designId;
    el.className = 'rect unmatched' + (isSel ? ' selected' : '');
    place(el, u.designBox, t.origin);
    el.innerHTML = `<span class="tag"></span>`;
    el.querySelector('.tag').textContent = `${u.designLayer} (unmatched)`;
    if (state.mode === 'map' && isMapLayer(u.designId)) {
      el.style.pointerEvents = 'none'; // 已選中:點擊穿透到截圖 hit-test(框正好蓋在目標元素上)
    } else {
      el.onclick = (e) => {
        e.stopPropagation();
        if (state.mode === 'map') { state.mapLayer = u; state.candidate = null; render(); }
        else select(u.designId);
      };
    }
    rects.appendChild(el);
  }

  // 配對模式:候選元素高亮(不攔截點擊,可re-hit-test)
  if (state.mode === 'map' && state.candidate) {
    const el = document.createElement('div');
    el.className = 'rect rendered selected candidate';
    el.style.pointerEvents = 'none';
    place(el, state.candidate.box, t.origin);
    rects.appendChild(el);
  }
}

function select(designId, rerender = true) {
  state.selected = designId;
  // 右側疊框一定要重畫,套用 .selected——即使清單那邊不整個 rerender
  if (rerender) {
    render();
  } else {
    drawRects();
    // 左側清單同步高亮(不重建 DOM——重建或改 open 都會打斷 <summary> 的原生開合:
    // listener 裡設 open=true 會被緊接著的預設 toggle 動作翻回去,落差表就永遠展不開)
    for (const el of document.querySelectorAll('#sidebar .node, #sidebar .unmatched-item'))
      el.classList.toggle('selected', el.dataset.id === designId);
  }

  // 關鍵:把右側對應的框捲到中央並閃一下,讓「左邊點的 → 右邊在這」一目了然
  requestAnimationFrame(() => {
    const rect = $('#rects .rect.rendered.selected')
      || $('#rects .rect.unmatched.selected')
      || $('#rects .rect.selected');
    if (rect) {
      rect.scrollIntoView({ block: 'center', inline: 'center', behavior: 'smooth' });
      rect.classList.remove('flash');
      void rect.offsetWidth;      // 重觸發動畫
      rect.classList.add('flash');
    }
  });
}

// ---------- 配對模式 ----------

function renderMapBar() {
  const bar = $('#map-bar');
  if (state.mode !== 'map') { bar.hidden = true; return; }
  bar.hidden = false;

  if (!state.mapLayer) {
    bar.innerHTML = 'Start by picking an unmatched design layer on the left.';
    return;
  }
  if (!state.candidate) {
    bar.innerHTML = '';
    const strong = document.createElement('b');
    strong.textContent = state.mapLayer.designLayer;
    bar.append(strong, ' — click the matching element on the screenshot…');
    return;
  }
  bar.innerHTML = '';
  const strong = document.createElement('b');
  strong.textContent = state.mapLayer.designLayer;
  const code = document.createElement('code');
  code.textContent = state.candidate.selector;
  const spacer = document.createElement('span'); spacer.className = 'spacer';
  const ok = document.createElement('button'); ok.className = 'primary'; ok.textContent = 'Confirm mapping';
  ok.onclick = confirmMapping;
  const cancel = document.createElement('button'); cancel.className = 'ghost'; cancel.textContent = 'Cancel';
  cancel.onclick = () => { state.candidate = null; render(); };
  bar.append(strong, ' → ', code, spacer, ok, cancel);
}

$('#stage').addEventListener('click', async (e) => {
  if (state.mode !== 'map' || !state.mapLayer) return;
  const img = $('#shot');
  const r = img.getBoundingClientRect();
  if (e.clientX < r.left || e.clientX > r.right || e.clientY < r.top || e.clientY > r.bottom) return;

  // 點擊 → 截圖原始像素座標 → 相對 body 座標 → hit-test 實作樹
  const t = target();
  const px = (e.clientX - r.left) / r.width * state.natural.w - t.origin.x;
  const py = (e.clientY - r.top) / r.height * state.natural.h - t.origin.y;

  const detail = await loadDetail();
  const hit = hitTest(detail.renderedTree, px, py);
  if (hit) {
    state.candidate = { selector: hit.selector, box: hit.box };
    render();
  }
});

function hitTest(node, x, y) {
  // 深度優先:回傳包含點擊點、面積最小的節點
  let best = null;
  const visit = (n) => {
    const b = n.box;
    if (x >= b.x && x <= b.x + b.width && y >= b.y && y <= b.y + b.height && b.width > 0 && b.height > 0) {
      if (!best || b.width * b.height <= best.box.width * best.box.height) best = n;
    }
    for (const c of n.children ?? []) visit(c);
  };
  visit(node);
  return best;
}

async function confirmMapping() {
  const res = await fetch('/api/map', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ layer: state.mapLayer.designLayer, designId: state.mapLayer.designId, selector: state.candidate.selector }),
  });
  if (res.ok) {
    toast(`mapped ${state.mapLayer.designLayer} → ${state.candidate.selector}`);
    state.mapLayer = null;
    state.candidate = null;
    // SSE 會推 reload;這裡不主動重抓,避免 double render
  } else {
    toast('mapping failed: ' + (await res.text()));
  }
}

function toast(msg) {
  const el = document.createElement('div');
  el.className = 'toast';
  el.textContent = msg;
  document.body.appendChild(el);
  setTimeout(() => el.remove(), 3500);
}

// ---------- 事件 ----------

$('#rerun').onclick = async () => {
  $('#rerun').disabled = true;
  try { await fetch('/api/rerun', { method: 'POST' }); }
  finally { $('#rerun').disabled = false; }
};

$('#mode-inspect').onclick = () => setMode('inspect');
$('#mode-map').onclick = () => setMode('map');
function setMode(mode) {
  state.mode = mode;
  state.candidate = null;
  $('#mode-inspect').classList.toggle('active', mode === 'inspect');
  $('#mode-map').classList.toggle('active', mode === 'map');
  render();
}

for (const id of ['show-design', 'show-rendered', 'only-diffs'])
  $('#' + id).addEventListener('change', drawRects);

// SSE:掃描完成自動更新
new EventSource('/api/events').onmessage = () => load();

// 啟動;parity map 開的 #map 直接進配對模式
load().then(() => { if (location.hash === '#map') setMode('map'); });
