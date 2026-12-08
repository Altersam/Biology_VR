document.querySelector("#print-plan").addEventListener("click", () => window.print());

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
