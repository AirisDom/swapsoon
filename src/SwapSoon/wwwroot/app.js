"use strict";

// All user-provided text is rendered with textContent, never innerHTML.

const URGENCY = {
  Overdue: { label: "Overdue", css: "overdue" },
  DueThisWeek: { label: "Due this week", css: "due-this-week" },
  Fine: { label: "Fine", css: "fine" },
};

const COLUMN_COUNT = 7;

const els = {
  form: document.getElementById("add-form"),
  name: document.getElementById("name"),
  interval: document.getElementById("interval"),
  lastReplaced: document.getElementById("last-replaced"),
  formMessage: document.getElementById("form-message"),
  table: document.getElementById("items-table"),
  items: document.getElementById("items"),
  empty: document.getElementById("empty"),
  listMessage: document.getElementById("list-message"),
};

// Item ids whose history panel is open, so it stays open across reloads.
const openHistory = new Set();

// ---------- Formatting ----------

function todayIso() {
  const now = new Date();
  const month = String(now.getMonth() + 1).padStart(2, "0");
  const day = String(now.getDate()).padStart(2, "0");
  return `${now.getFullYear()}-${month}-${day}`;
}

function formatDate(iso) {
  // Build the date from its parts so it isn't shifted by the UTC parsing of "yyyy-mm-dd".
  const [year, month, day] = iso.split("-").map(Number);
  return new Date(year, month - 1, day).toLocaleDateString(undefined, {
    year: "numeric",
    month: "short",
    day: "numeric",
  });
}

function days(count) {
  return `${count} ${count === 1 ? "day" : "days"}`;
}

function describeDaysLeft(daysUntilDue) {
  if (daysUntilDue < 0) {
    return `${days(-daysUntilDue)} overdue`;
  }
  return daysUntilDue === 0 ? "Due today" : days(daysUntilDue);
}

function describeStats(stats) {
  if (stats.averageActualDays == null) {
    const logged = stats.replacementCount === 1 ? "1 replacement" : `${stats.replacementCount} replacements`;
    return `${logged} logged so far. Mark it as replaced again to compare how often you really ` +
      `replace it with the ${days(stats.setIntervalDays)} you set.`;
  }

  const difference = stats.differenceDays;
  let comparison;
  if (difference > 0) {
    comparison = `${days(difference)} longer than planned`;
  } else if (difference < 0) {
    comparison = `${days(-difference)} sooner than planned`;
  } else {
    comparison = "right on schedule";
  }

  return `You replace it every ${days(stats.averageActualDays)} on average, ` +
    `compared with the ${days(stats.setIntervalDays)} you set (${comparison}).`;
}

// ---------- API ----------

async function request(method, url, body) {
  const options = { method, headers: { Accept: "application/json" } };
  if (body !== undefined) {
    options.headers["Content-Type"] = "application/json";
    options.body = JSON.stringify(body);
  }

  const response = await fetch(url, options);
  if (!response.ok) {
    const error = new Error(await errorMessage(response));
    error.status = response.status;
    throw error;
  }

  return response.status === 204 ? null : response.json();
}

async function errorMessage(response) {
  try {
    const problem = await response.json();
    if (problem.errors) {
      return Object.values(problem.errors).flat().join(" ");
    }
    if (problem.title) {
      return problem.title;
    }
  } catch {
    // The body was empty or not JSON; fall through to the generic message.
  }
  return `Request failed (${response.status}).`;
}

// ---------- Rendering ----------

function showMessage(element, text) {
  element.textContent = text;
}

function cell(text, className) {
  const td = document.createElement("td");
  td.textContent = text;
  if (className) {
    td.className = className;
  }
  return td;
}

function button(label, onClick, className) {
  const element = document.createElement("button");
  element.type = "button";
  element.textContent = label;
  if (className) {
    element.className = className;
  }
  element.addEventListener("click", onClick);
  return element;
}

function badgeCell(urgency) {
  const badge = document.createElement("span");
  badge.className = `badge ${urgency.css}`;
  badge.textContent = urgency.label;

  const td = document.createElement("td");
  td.append(badge);
  return td;
}

function actionsCell(item, row) {
  const replaced = button("Replaced", () => markReplaced(item, replaced));
  replaced.title = `Mark ${item.name} as replaced today`;

  const history = button("History", () => toggleHistory(item, row, history));
  history.setAttribute("aria-expanded", String(openHistory.has(item.id)));

  const remove = button("Delete", () => deleteItem(item, remove), "danger");

  const actions = document.createElement("div");
  actions.className = "actions";
  actions.append(replaced, history, remove);

  const td = document.createElement("td");
  td.append(actions);
  return td;
}

function buildRow(item) {
  const urgency = URGENCY[item.urgency] ?? { label: String(item.urgency), css: "" };

  const row = document.createElement("tr");
  row.className = urgency.css;
  row.append(
    cell(item.name),
    cell(days(item.intervalDays), "hide-narrow"),
    cell(formatDate(item.lastReplacedOn), "hide-narrow"),
    cell(formatDate(item.nextDue)),
    cell(describeDaysLeft(item.daysUntilDue)),
    badgeCell(urgency),
    actionsCell(item, row),
  );
  return row;
}

function renderItems(items) {
  const ids = new Set(items.map((item) => item.id));
  for (const id of openHistory) {
    if (!ids.has(id)) {
      openHistory.delete(id);
    }
  }

  const rows = items.map((item) => ({ item, row: buildRow(item) }));
  els.items.replaceChildren(...rows.map(({ row }) => row));
  els.table.hidden = items.length === 0;
  els.empty.hidden = items.length > 0;

  for (const { item, row } of rows) {
    if (openHistory.has(item.id)) {
      showHistory(item, row);
    }
  }
}

function renderHistory(history) {
  const summary = document.createElement("p");
  summary.className = "history-stats";
  summary.textContent = describeStats(history.stats);

  const list = document.createElement("ul");
  list.className = "history-dates";
  list.setAttribute("aria-label", "Replacement dates, newest first");
  for (const date of history.replacedOn) {
    const entry = document.createElement("li");
    entry.textContent = formatDate(date);
    list.append(entry);
  }

  return [summary, list];
}

// ---------- Actions ----------

async function loadItems() {
  let items;
  try {
    items = await request("GET", "/api/items");
  } catch (error) {
    showMessage(els.listMessage, `Could not load items. ${error.message}`);
    return;
  }

  showMessage(els.listMessage, "");
  renderItems(items);
}

async function markReplaced(item, trigger) {
  trigger.disabled = true;
  try {
    await request("POST", `/api/items/${item.id}/replacements`);
  } catch (error) {
    showMessage(els.listMessage, `Could not mark "${item.name}" as replaced. ${error.message}`);
    trigger.disabled = false;
    return;
  }
  await loadItems();
}

async function deleteItem(item, trigger) {
  if (!window.confirm(`Delete "${item.name}" and its replacement history?`)) {
    return;
  }

  trigger.disabled = true;
  try {
    await request("DELETE", `/api/items/${item.id}`);
  } catch (error) {
    // A 404 means it is already gone, so just refresh the list.
    if (error.status !== 404) {
      showMessage(els.listMessage, `Could not delete "${item.name}". ${error.message}`);
      trigger.disabled = false;
      return;
    }
  }

  openHistory.delete(item.id);
  await loadItems();
}

function toggleHistory(item, row, trigger) {
  const next = row.nextElementSibling;
  if (next && next.classList.contains("history")) {
    next.remove();
    openHistory.delete(item.id);
    trigger.setAttribute("aria-expanded", "false");
    return;
  }

  openHistory.add(item.id);
  trigger.setAttribute("aria-expanded", "true");
  showHistory(item, row);
}

async function showHistory(item, row) {
  const td = document.createElement("td");
  td.colSpan = COLUMN_COUNT;
  td.textContent = "Loading history…";

  const historyRow = document.createElement("tr");
  historyRow.className = "history";
  historyRow.append(td);
  row.after(historyRow);

  try {
    const history = await request("GET", `/api/items/${item.id}/history`);
    td.replaceChildren(...renderHistory(history));
  } catch (error) {
    td.textContent = `Could not load history. ${error.message}`;
  }
}

function resetDateField() {
  const today = todayIso();
  els.lastReplaced.max = today;
  els.lastReplaced.value = today;
}

els.form.addEventListener("submit", async (event) => {
  event.preventDefault();

  const submit = els.form.querySelector("button[type=submit]");
  submit.disabled = true;
  showMessage(els.formMessage, "");

  try {
    await request("POST", "/api/items", {
      name: els.name.value.trim(),
      intervalDays: Number(els.interval.value),
      lastReplacedOn: els.lastReplaced.value,
    });
  } catch (error) {
    showMessage(els.formMessage, `Could not add the item. ${error.message}`);
    return;
  } finally {
    submit.disabled = false;
  }

  els.form.reset();
  resetDateField();
  els.name.focus();
  await loadItems();
});

resetDateField();
loadItems();
