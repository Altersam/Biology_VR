"""File-level check of the Biology VR 2 release APKs. Writes Reports/AndroidApkVerification.json."""
import hashlib
import json
import re
import subprocess
import sys
import zipfile
from datetime import datetime, timezone
from pathlib import Path

EXPECTED_VERSION = "0.26.0"
EXPECTED_CODE = 27

ROOT = Path(__file__).resolve().parent.parent
ANDROID = Path(r"C:\Program Files\Unity\Hub\Editor\6000.1.9f1\Editor\Data\PlaybackEngines\AndroidPlayer")
REPORTS = ROOT / "Assets/BiologyVR/BiologyVR2/Reports"
BUILD = json.loads((REPORTS / "AndroidBuild.json").read_text(encoding="utf-8-sig"))
TOOLS = ANDROID / "SDK/build-tools/34.0.0"


def run(*args):
    result = subprocess.run([str(a) for a in args], capture_output=True, text=True, encoding="utf-8", errors="replace")
    return result.returncode, result.stdout + result.stderr


def sha256(path):
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for chunk in iter(lambda: stream.read(1 << 20), b""):
            digest.update(chunk)
    return digest.hexdigest()


COMBAT_RESOURCES = {b"BVR2_AntibodyPulse", b"BVR2_SignalPulse", b"BVR2_ArmourHit", b"BVR2_CapsidBurst", b"Bvr2MarkedEndothelium", b"T_Receptor_"}


def packaged_content(archive):
    # Scene assets may be split into 1 MiB chunks. Resources also ship in GUID-named files.
    chunks = []
    for name in archive.namelist():
        match = re.fullmatch(r"(assets/bin/Data/(?:[^/]+\.assets|[a-f0-9]{32}))(?:\.split(\d+))?", name)
        if match:
            chunks.append((match[1], int(match[2] or 0), name))
    names = set()
    resources = set()
    previous, tail = "", b""
    for asset, _, name in sorted(chunks):
        data = (tail if asset == previous else b"") + archive.read(name)
        names.update(m.decode("ascii") for m in re.findall(rb"VO_[A-Za-z0-9_]+?_[a-f0-9]{8}", data))
        resources.update(marker for marker in COMBAT_RESOURCES if marker in data)
        previous, tail = asset, data[-128:]
    return names, resources


def one(entry):
    apk = Path(str(entry["path"]).replace("\\", "/"))
    if not apk.is_file():
        apk = ROOT / "Builds/BiologyVR2" / entry["file"]
    code, badging = run(TOOLS / "aapt.exe", "dump", "badging", apk)
    xmlcode, xml = run(TOOLS / "aapt.exe", "dump", "xmltree", apk, "AndroidManifest.xml")
    signcode, signature = run(ANDROID / "OpenJDK/bin/java.exe", "-jar", TOOLS / "lib/apksigner.jar", "verify", "--verbose", "--min-sdk-version", "29", apk)
    digest = sha256(apk)
    with zipfile.ZipFile(apk) as archive:
        bad = archive.testzip()
        names = archive.namelist()
        metadata = archive.read("assets/bin/Data/Managed/Metadata/global-metadata.dat")
        native = [name for name in names if name.startswith("lib/") and name.endswith(".so")]
        pico = entry["headset"] == "Pico"
        splash_name = "assets/pico_splash.png" if pico else "assets/vr_splash.png"
        splash_setting = "pvr.app.splash" if pico else "com.oculus.ossplash"
        splash = ROOT / "Assets/BiologyVR/BiologyVR2/Art/Branding/Launch.png"
        binding = json.loads((REPORTS / "VoiceLiveBinding.json").read_text(encoding="utf-8-sig"))
        expected = {Path(line["file"]).stem for line in binding["lines"]}
        shipped_clips, resources = packaged_content(archive)
        missing_clips = sorted(expected - shipped_clips)
        checks = {
            "chapter5_combat_in_player": all(marker in metadata for marker in (b"Combat projectiles", b"Bvr2MarkedEndothelium", b"Bvr2SideBranch", b"Bare spike")),
            "combat_sounds_and_marked_cell": resources == COMBAT_RESOURCES,
            "opens_as_zip": bad is None and apk.stat().st_size > 1_000_000,
            "application_id": "package: name='com.biologyvr.biologyvr2'" in badging,
            "headset_splash_image": {name for name in names if name in {"assets/pico_splash.png", "assets/vr_splash.png"}} == {splash_name}
                and archive.read(splash_name) == splash.read_bytes(),
            "headset_splash_enabled": xmlcode == 0 and bool(re.search(
                rf'android:name[^\n]*="{re.escape(splash_setting)}"[^\n]*\n\s*A: android:value\([^)]*\)=(?:\(type 0x[0-9a-f]+\)0x(?:ffffffff|1)\b|"(?:true|1)")', xml)),
            "app_name": "application-label:'Biology VR'" in badging,
            "version": f"versionName='{EXPECTED_VERSION}'" in badging and f"versionCode='{EXPECTED_CODE}'" in badging,
            "min_sdk_29": "sdkVersion:'29'" in badging,
            "target_sdk_34": "targetSdkVersion:'34'" in badging,
            "arm64_only": "native-code: 'arm64-v8a'" in badging and native and all("/arm64-v8a/" in name for name in native),
            "unity_runtime": "lib/arm64-v8a/libunity.so" in names,
            "il2cpp_runtime": "lib/arm64-v8a/libil2cpp.so" in names,
            "openxr_runtime": any("openxr" in name.lower() for name in native),
            "signed_v2_or_v3": signcode == 0 and bool(re.search(r"verified using v[23] scheme.*: true", signature, re.I)),
            "one_scene_level0": "assets/bin/Data/level0" in names and not any(name.startswith("assets/bin/Data/level") and name != "assets/bin/Data/level0" for name in names),
            "all_recorded_clips": len(expected) == binding["count"] and bool(expected) and not missing_clips,
            "matches_build_report_sha": digest == entry.get("sha256"),
            "not_debuggable": "application-debuggable" not in badging,
        }
        if pico:
            checks["pico_vr_manifest"] = "pvr.app.type" in xml and xmlcode == 0
        else:
            checks["quest_devices_manifest"] = "com.oculus.supportedDevices" in xml and xmlcode == 0
            checks["no_pico_plugins"] = not any("pico" in name.lower() or "pvr" in name.lower() for name in native)
    return {
        "file": apk.name, "bytes": apk.stat().st_size, "sha256": digest, "path": str(apk),
        "headset": entry["headset"], "checks": checks, "passed": all(checks.values()),
        "recorded_clips": len(expected) - len(missing_clips), "missing_clips": missing_clips,
        "native": native, "badging_ok": code == 0, "signature_head": signature[:500],
    }


def main():
    if (BUILD.get("result"), BUILD.get("version"), BUILD.get("versionCode")) != ("Succeeded", EXPECTED_VERSION, EXPECTED_CODE):
        raise SystemExit(f"AndroidBuild.json is not a successful {EXPECTED_VERSION} ({EXPECTED_CODE}) report: {BUILD.get('result')} {BUILD.get('version')}")
    if sorted(entry["headset"] for entry in BUILD["results"]) != ["Pico", "Quest"]:
        raise SystemExit("Expected one PICO build and one Quest build")
    apks = [one(entry) for entry in BUILD["results"]]
    report = {
        "utc": datetime.now(timezone.utc).isoformat(),
        "version": EXPECTED_VERSION,
        "version_code": EXPECTED_CODE,
        "application_id": "com.biologyvr.biologyvr2",
        "passed": all(item["passed"] for item in apks),
        "apks": apks,
        "headset_verified": False,
        "note": "file-level checks only; not a headset test",
    }
    (REPORTS / "AndroidApkVerification.json").write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding="utf-8")
    print(json.dumps({"passed": report["passed"], "apks": [{k: a[k] for k in ("file", "bytes", "sha256", "passed", "checks")} for a in apks]}, ensure_ascii=False, indent=2))
    return 0 if report["passed"] else 1


if __name__ == "__main__":
    sys.exit(main())
