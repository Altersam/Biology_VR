document.querySelector("#print-plan").addEventListener("click", () => window.print());

const cover = document.querySelector(".vessel");
if (cover) {
  const holdCover = () => {
    cover.closest(".hero").classList.add("is-waiting");
    cover.alt = "";
  };
  cover.addEventListener("error", holdCover);
  if (cover.complete && cover.naturalWidth === 0) holdCover();
}

const clips = document.querySelectorAll(".film video");
for (const clip of clips) {
  clip.addEventListener("play", () => {
    for (const other of clips) {
      if (other !== clip && !other.paused) other.pause();
    }
  });
}

function openLinkedSection() {
  const section = location.hash;
  if (["#concept", "#education", "#scenes", "#presets", "#presetSearch", "#presetCategory"].includes(section)) {
    location.replace("catalog.html" + section);
  } else if (section === "#release") {
    document.getElementById("release").open = true;
  }
}
openLinkedSection();
window.addEventListener("hashchange", openLinkedSection);

function bindTabs(list, onSelect) {
  const tabs = [...list.querySelectorAll('[role="tab"]')];
  const select = (index, moveFocus) => {
    tabs.forEach((tab, i) => {
      const on = i === index;
      tab.setAttribute("aria-selected", on ? "true" : "false");
      tab.tabIndex = on ? 0 : -1;
      if (on && moveFocus) tab.focus();
    });
    onSelect(tabs[index]);
  };
  list.addEventListener("click", (event) => {
    const tab = event.target.closest('[role="tab"]');
    if (!tab || !list.contains(tab)) return;
    select(tabs.indexOf(tab), false);
  });
  list.addEventListener("keydown", (event) => {
    const keys = ["ArrowRight", "ArrowDown", "ArrowLeft", "ArrowUp", "Home", "End"];
    if (!keys.includes(event.key)) return;
    const current = tabs.findIndex((tab) => tab.getAttribute("aria-selected") === "true");
    let next = current;
    if (event.key === "ArrowRight" || event.key === "ArrowDown") next = (current + 1) % tabs.length;
    else if (event.key === "ArrowLeft" || event.key === "ArrowUp") next = (current - 1 + tabs.length) % tabs.length;
    else if (event.key === "Home") next = 0;
    else next = tabs.length - 1;
    event.preventDefault();
    select(next, true);
  });
}

const stage = document.querySelector("#shot-stage");
const shotCaption = document.querySelector("#shot-caption");
const shotList = document.querySelector(".shot-controls");
if (stage && shotList) {
  bindTabs(shotList, (tab) => {
    stage.src = tab.dataset.src;
    document.getElementById("shot-open").href = tab.dataset.src;
    document.getElementById("shot-panel").setAttribute("aria-labelledby", tab.id);
    stage.alt = tab.dataset.alt;
    shotCaption.textContent = tab.dataset.caption;
  });
}

const modelList = document.querySelector(".model-picker");
if (modelList) {
  bindTabs(modelList, (tab) => {
    for (const viewer of document.querySelectorAll("model-viewer")) {
      const active = viewer.id === tab.dataset.model;
      viewer.closest(".object").hidden = !active;
      if (active && !viewer.hasAttribute("src")) viewer.setAttribute("src", viewer.dataset.src);
      else if (!active && viewer.hasAttribute("src")) viewer.removeAttribute("src");
    }
  });
}

const shotDialog = document.getElementById("shot-dialog");
const shotOpener = document.getElementById("shot-open");
const largeShot = document.getElementById("shot-large");
const largeCaption = document.getElementById("shot-large-caption");
const shotButtons = [...shotList.querySelectorAll('[role="tab"]')];

function refreshLargeShot() {
  const active = shotButtons.find(tab => tab.getAttribute("aria-selected") === "true");
  largeShot.src = active.dataset.src;
  largeShot.alt = active.dataset.alt;
  largeCaption.textContent = active.dataset.caption;
}

function advanceLargeShot(step) {
  const current = shotButtons.findIndex(tab => tab.getAttribute("aria-selected") === "true");
  shotButtons[(current + step + shotButtons.length) % shotButtons.length].click();
  refreshLargeShot();
}

shotOpener.addEventListener("click", event => {
  if (!shotDialog.showModal || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) return;
  event.preventDefault();
  refreshLargeShot();
  shotDialog.showModal();
  shotDialog.querySelector("[data-close]").focus();
});
shotDialog.addEventListener("click", event => {
  const control = event.target.closest("button");
  if (event.target === shotDialog || control?.hasAttribute("data-close")) shotDialog.close();
  else if (control?.dataset.step) advanceLargeShot(Number(control.dataset.step));
});
shotDialog.addEventListener("keydown", event => {
  if (event.key === "ArrowRight" || event.key === "ArrowLeft") {
    event.preventDefault();
    advanceLargeShot(event.key === "ArrowRight" ? 1 : -1);
  }
});
shotDialog.addEventListener("close", () => shotOpener.focus({ preventScroll: true }));
