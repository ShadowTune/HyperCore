'use strict';
const $ = (selector) => document.querySelector(selector);

let token = null;        // kept only in memory: reloading the page signs you out
let connection = null;
let timer = null;
let chosen = [];
const images = new Map();   // job id -> object URL, so each result is downloaded once
const cards = new Map();    // batch id -> its elements

// One function for all requests: adds the token and turns error replies into exceptions.
async function api(path, options = {}) {
  const headers = { ...options.headers, ...(token && { Authorization: `Bearer ${token}` }) };
  const response = await fetch(path, { ...options, headers });
  if (response.ok) return response;
  if (response.status === 429) throw new Error('Too many requests. Wait a minute and try again.');
  if (response.status === 401) throw new Error('Wrong username or password, or your session expired.');
  const body = await response.json().catch(() => null);
  throw new Error(body?.error ?? `Request failed (${response.status})`);
}

const guard = (work) => async (...args) => {
  try { $('#message').textContent = ''; await work(...args); }
  catch (error) { $('#message').textContent = error.message; }
};

// Elements are built with textContent, never innerHTML, so data cannot inject markup.
function element(tag, text, className) {
  const node = document.createElement(tag);
  if (text) node.textContent = text;
  if (className) node.className = className;
  return node;
}

function cardFor(batch) {
  if (cards.has(batch.id)) return cards.get(batch.id);
  const root = element('section', '', 'card');
  const title = element('strong');
  const download = element('button', 'Download ZIP');
  const head = element('div', '', 'batch-head');
  head.append(title, download);
  const bar = element('progress');
  bar.max = 100;
  const thumbs = element('div', '', 'thumbs');
  root.append(head, bar, thumbs);

  download.addEventListener('click', guard(async () => {
    const blob = await (await api(`/batches/${batch.id}/download`)).blob();
    const link = element('a');
    link.href = URL.createObjectURL(blob);
    link.download = `batch-${batch.id}.zip`;
    link.click();
    URL.revokeObjectURL(link.href);
  }));
  const card = { root, title, download, bar, thumbs };
  cards.set(batch.id, card);
  return card;
}

async function showBatch(id) {
  const { progress, jobs } = await (await api(`/batches/${id}`)).json();
  const card = cardFor({ id });
  const failed = progress.failed ? `, ${progress.failed} failed` : '';
  card.title.textContent = `${jobs[0].type}: ${progress.succeeded} of ${progress.total} done${failed}`;
  card.bar.value = progress.percent;
  card.download.disabled = !progress.finished || progress.succeeded === 0;

  for (const job of jobs) {
    // Checked here, inside the loop: another update may have started this download while we waited.
    if (job.status !== 'Succeeded' || images.has(job.id)) continue;
    images.set(job.id, '');   // marks it as loading, so it is not fetched twice
    try {
      // An <img> tag cannot send a token, so fetch the bytes and display them from memory.
      const blob = await (await api(`/jobs/${job.id}/result`)).blob();
      const img = element('img');
      img.src = URL.createObjectURL(blob);
      img.alt = `Result ${job.position}`;
      img.style.order = job.position;
      images.set(job.id, img.src);
      card.thumbs.append(img);
    } catch (error) {
      images.delete(job.id);
      throw error;
    }
  }
  return progress;
}

async function showAll() {
  const list = await (await api('/batches')).json();
  for (const batch of list) {
    const card = cardFor(batch);
    if (!card.root.isConnected) $('#batches').append(card.root);
    await showBatch(batch.id);
  }
}

async function start(username) {
  $('#auth').hidden = true;
  $('#app').hidden = false;
  $('#session').hidden = false;
  $('#who').textContent = username;

  connection = new signalR.HubConnectionBuilder()
    .withUrl('/hub', { accessTokenFactory: () => token })
    .withAutomaticReconnect()
    .build();
  connection.on('batchChanged', guard(async (id) => { if (cards.has(id)) await showBatch(id); }));
  connection.onreconnecting(() => { $('#live').textContent = '(reconnecting)'; });
  connection.onreconnected(guard(async () => { $('#live').textContent = '(live)'; await showAll(); }));
  await connection.start();
  $('#live').textContent = '(live)';
  await showAll();
  // Safety net in case a live message is missed.
  timer = setInterval(guard(async () => {
    for (const [id, card] of cards) if (card.bar.value < 100) await showBatch(id);
  }), 5000);
}

$('#auth').addEventListener('submit', guard(async (event) => {
  event.preventDefault();
  const form = event.target;
  const username = form.username.value.trim();
  const request = {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ username, password: form.password.value }),
  };
  if (event.submitter?.value === 'register') await api('/auth/register', request);
  token = (await (await api('/auth/login', request)).json()).accessToken;
  form.reset();
  await start(username);
}));

function choose(files) {
  chosen = [...files];
  $('#chosen').textContent = chosen.length ? `${chosen.length} image(s) chosen` : 'No images chosen';
}
$('#files').addEventListener('change', (event) => choose(event.target.files));
for (const type of ['dragover', 'dragleave', 'drop']) {
  $('#drop').addEventListener(type, (event) => {
    event.preventDefault();
    $('#drop').classList.toggle('over', type === 'dragover');
    if (type === 'drop') choose(event.dataTransfer.files);
  });
}

$('#upload').addEventListener('submit', guard(async (event) => {
  event.preventDefault();
  if (!chosen.length) throw new Error('Choose at least one image first.');
  if (chosen.reduce((sum, file) => sum + file.size, 0) > 80 * 1024 * 1024)
    throw new Error('A batch can be at most 80 MB in total.');
  const data = new FormData();
  data.append('operation', event.target.operation.value);
  for (const file of chosen) data.append('images', file);
  const button = event.target.querySelector('button');
  button.disabled = true;
  try {
    const { id } = await (await api('/batches', { method: 'POST', body: data })).json();
    $('#batches').prepend(cardFor({ id }).root);
    choose([]);
    event.target.reset();
    await showBatch(id);
  } finally {
    button.disabled = false;
  }
}));

$('#signout').addEventListener('click', async () => {
  clearInterval(timer);
  await connection?.stop();
  location.reload();
});
